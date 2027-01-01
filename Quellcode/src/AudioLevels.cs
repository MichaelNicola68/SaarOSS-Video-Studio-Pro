namespace Studio;

public record LevelPoint(double Time,int Percent);
public record Equalizer(int Bass=0,int Warmth=0,int Mid=0,int Presence=0,int Air=0){
    public int[] Values()=>[Bass,Warmth,Mid,Presence,Air];
    public static readonly int[] Hz=[90,300,1000,3200,10000];
    public string Filters(){
        var values=Values();
        if(values.Any(n=>n is < -12 or >12))throw new IOException("Equalizer außerhalb von ±12 dB.");
        return string.Concat(values.Select((db,i)=>db==0?"":$",equalizer=f={Hz[i]}:t=q:w=0.93:g={db.ToString(CultureInfo.InvariantCulture)}"));
    }
}
public record SoundProfile(int Noise=0,bool Clarity=false,double TrimDb=0,LevelPoint[]? Dip=null,Equalizer? Eq=null);
public record Automation(bool Muted=false, LevelPoint[]? Points=null,SoundProfile? Fx=null);

public static partial class Engine
{
    public const int LevelLimit=256;
    public static bool HasSound(Layer l)=>l.Moving&&l.Input?.Audio==true;
    public static bool HasOutput(Project project,double end)=>project.Clips.Any(c=>c.Media.Audio)||
        project.Lanes.Any(l=>!l.Hidden&&l.At<end&&HasSound(l)&&(l.Kind=="Audio"||l.Level?.Muted!=true));
    static bool UsesEq(Project p)=>p.Clips.Any(c=>c.Level?.Fx?.Eq!=null)||p.Lanes.Any(l=>l.Level?.Fx?.Eq!=null);
    static bool Enhanced(Project p)=>p.FinishDb!=0||p.Clips.Any(c=>c.Level?.Fx!=null)||p.Lanes.Any(l=>l.Level?.Fx!=null);
    public static double Finish(Project p)=>p.MasterMuted?0:p.Master/100d*Math.Pow(10,p.FinishDb/20);
    static bool NeedsMixer(Project p)=>Enhanced(p)||p.Master!=100||p.MainGain!=100||p.MasterMuted||p.MainMuted||
        p.Clips.Any(c=>c.Level!=null)||p.Lanes.Any(l=>l.Level!=null||l.Kind=="Video"&&HasSound(l));
    static void CheckLevel(Automation? a,double duration){
        if(a?.Fx is {} fx){
            if(fx.Eq?.Values().Any(n=>n is < -12 or >12)==true||fx.Noise is <0 or >3||!double.IsFinite(fx.TrimDb)||fx.TrimDb is < -48 or >18)
                throw new IOException("Ungültiges Audioprofil.");
            if(fx.Dip!=null){
                CheckLevel(new(Points:fx.Dip),duration);
                if(fx.Dip.Any(k=>k.Percent>100))throw new IOException("Ungültige Absenkung.");
            }
        }
        if(a?.Points is not {} keys)return;
        if(keys.Length>LevelLimit)throw new IOException("Zu viele Lautstärkepunkte.");
        double prev=-1;
        foreach(var k in keys){
            if(k==null||!double.IsFinite(k.Time)||k.Time<0||k.Time>duration+.001||k.Time-prev<.00001||k.Percent is <0 or >200)
                throw new IOException("Ungültige Lautstärkekurve.");
            prev=k.Time;
        }
    }
    // Points are anchored in source time. A split or trim keeps the interpolated level.
    public static double Curve(LevelPoint[]? points,double time){
        if(points is not {Length:>0})return 100;
        if(time<=points[0].Time)return points[0].Percent;
        if(time>=points[^1].Time)return points[^1].Percent;
        int left=0,right=points.Length-1;
        while(right-left>1){
            int mid=(left+right)/2;
            if(time<points[mid].Time)right=mid;else left=mid;
        }
        var a=points[left];var b=points[right];
        return a.Percent+(b.Percent-a.Percent)*((time-a.Time)/(b.Time-a.Time));
    }
    static string LevelFilter(LevelPoint[] points,double offset){
        // Balanced expression tree keeps the parser depth bounded for long envelopes.
        string At(int i)=>N(points[i].Time-offset);
        string Build(int lo,int hi){
            if(lo==hi)return N(points[lo].Percent/100d);
            if(hi-lo==1){
                var a=points[lo];var b=points[hi];
                return $"lerp({N(a.Percent/100d)},{N(b.Percent/100d)},clip((t-({At(lo)}))/{N(b.Time-a.Time)},0,1))";
            }
            int mid=(lo+hi)/2;
            return $"if(lt(t,{At(mid)}),{Build(lo,mid)},{Build(mid,hi)})";
        }
        return $",asetnsamples=n=240:p=0,volume='{Build(0,points.Length-1)}':eval=frame";
    }
    // Only validated numeric parameters can become part of the DSP graph.
    public static string Treatment(SoundProfile? fx,double from){
        if(fx==null)return "anull";
        var s="anull";
        if(fx.Noise>0){
            int db=fx.Noise==1?6:fx.Noise==2?10:16;
            s+=$",apad=pad_len=1200,afftdn=nr={db}:nf=-44:tn=1,atrim=start_sample=1200,asetpts=PTS-STARTPTS";
        }
        if(fx.Clarity)s+=",highpass=f=80,equalizer=f=3000:t=q:w=1:g=2.5,acompressor=threshold=0.15:ratio=2:attack=10:release=150";
        if(fx.Eq!=null)s+=fx.Eq.Filters();
        if(fx.TrimDb!=0)s+=",volume="+N(Math.Pow(10,fx.TrimDb/20));
        if(fx.Dip is {Length:>0} pts)s+=",asetpts=PTS-STARTPTS"+LevelFilter(pts,from);
        return s;
    }
    public static string Sound(Clip c,double elapsed=0,int bus=100){
        if(c.Detached||c.Level?.Muted==true||bus==0)return "volume=0";
        string s=Treatment(c.Level?.Fx,c.Start)+",volume="+N(bus*c.Volume/10000d);
        if(c.Level?.Points is {Length:>0} pts)s+=",asetpts=PTS-STARTPTS"+LevelFilter(pts,c.Start);
        if(c.Ramp<=0)return s;
        var ramp=Math.Min(c.Ramp,(c.Length+elapsed)/2);
        return s+$",asetpts=PTS-STARTPTS+{N(elapsed)}/TB,afade=t=in:st=0:d={N(ramp)},afade=t=out:st={N(c.Length+elapsed-ramp)}:d={N(ramp)},asetpts=PTS-STARTPTS";
    }
    public static string[] MonitorInput(string file,double offset,double duration,SoundProfile? fx=null,int track=0)=>[
        "-nostdin","-v","error",..AudioSafe,"-ss",N(offset),"-t",N(duration),"-i",file,
        "-vn","-sn","-dn","-map",$"0:a:{track}","-af","aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,asetpts=PTS-STARTPTS,"+Treatment(fx,offset),"-ar","48000","-ac","2","-f","f32le","pipe:1"];
}
