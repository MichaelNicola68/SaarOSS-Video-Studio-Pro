using System.Diagnostics;
using System.Text.RegularExpressions;
using NAudio.Wave;
using System.Windows;
namespace Studio;

internal sealed record AudioTrack(int Id,string Name,Clip Source,double At){
    public override string ToString()=>Name;
    public double End=>At+Source.Length;
    public SoundProfile Profile=>Source.Level?.Fx??new();
    public bool Silent=>Source.Level?.Muted==true||Source.Volume==0;
    public Project Apply(Project p,SoundProfile profile){
        var level=(Source.Level??new()) with{Fx=profile==new SoundProfile()?null:profile};
        Automation? saved=level==new Automation()?null:level;
        if(Id<0){
            var clips=p.Clips.ToArray();clips[-1-Id]=clips[-1-Id] with{Level=saved};return p with{Clips=clips};
        }
        var a=p.Lanes.ToArray();a[Id]=a[Id] with{Level=saved};return p with{Layers=a};
    }
    public Project Solo(Project p){
        var c=Id<0?p.Clips[-Id-1]:Source with{Level=p.Lanes[Id].Level};
        return new([c with{Transition=0,Blend=null}],Fps:p.Fps);
    }
}
internal record Loudness(double Integrated,double Peak){
    public string Label=>$"{Integrated:0.0} LUFS   ·   {Peak:0.0} dBTP";
    public double Adjust(int goal,double limit)=>Math.Floor(Math.Clamp(Math.Min(goal-Integrated,limit-Peak),-48,18)*10+.00001)/10;
}
internal record Passage(double Start,double End);

public partial class Editor
{
    internal AudioTrack[] SoundSources(){
        var starts=CutPlanner.Times(state);
        List<AudioTrack> tracks=[];
        for(int i=0;i<Clips.Length;i++){
            var c=Clips[i];
            if(c.Media.Audio&&!c.Detached)tracks.Add(new(ClipBus(i),$"V1 / A1  ·  Clip {i+1}  ·  {NameOf(c.Media)}",c,starts[i]));
        }
        for(int i=0;i<Lanes.Length;i++){
            var l=Lanes[i];if(!Engine.HasSound(l)||l.Hidden||l.At>=Duration)continue;
            var clip=new Clip(l.Input!,l.Offset,l.Offset+Math.Min(Duration-l.At,l.Duration),Volume:l.Gain,Ramp:l.Ramp,Level:l.Level);
            tracks.Add(new(i,LaneId(i)+"  ·  "+l.Name,clip,l.At));
        }
        return tracks.OrderBy(t=>t.Id==ClipBus(index)?0:t.Id>=0?1:2).ToArray();
    }
    void OpenAudioLab(object sender,RoutedEventArgs e)=>Audio26(false);
    void Audio26(bool game){
        if(busy||Current==null||levelDrag!=null)return;
        Pause();ReturnToEdit();
        var tracks=SoundSources();
        if(tracks.Length==0){Note("Keine aktive Tonquelle. Füge eine Tonspur oder ein Video mit Ton hinzu.");return;}
        if(Item!=null)tracks=tracks.OrderBy(t=>t.Id==selected?0:1).ToArray();
        var dialog=new AudioDesk(this,state,tracks,ProjectTime);if(game)dialog.SelectMode(4);
        if(dialog.ShowDialog()==true&&dialog.Result is Project next)CommitAudio(next,dialog.Position);
    }
    void CommitAudio(Project next,double at){
        if((state.Rows is {LockAudio:true} or {LockVideo:true})&&!Clips.SequenceEqual(next.Clips)||Lanes.Any(l=>l.Locked&&!next.Lanes.Contains(l))){LockedNote();return;}
        Remember();state=next;selected=-1;Refresh();Jump(Math.Min(Duration,at));SwitchPage(1);
        Note("Audio-Assistent   ·   Übernommen. Rückgängig mit "+KeyName("Strg+Z")+".");
    }
    internal static async Task<Loudness> ScanMix(Project project,IProgress<double>? progress,CancellationToken ct){
        double duration=Engine.Length(project);
        if(duration<.4)throw new IOException("Für die Messung mindestens 0,4 Sekunden wählen.");
        ct.ThrowIfCancellationRequested();
        using var mix=new LiveMix(project,0,duration);
        if(!mix.Available)throw new IOException("Keine aktive Tonspur gefunden.");
        var psi=new ProcessStartInfo(Engine.Tool("ffmpeg")){
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardError=true,
            ArgumentList={"-hide_banner","-nostats","-v","info","-f","f32le","-ar","48000","-ac","2","-i","pipe:0","-af","ebur128=peak=true:framelog=verbose","-f","null","-" }
        };
        using var meter=Process.Start(psi)??throw new IOException("Pegelmessung konnte nicht starten.");
        void Stop(){try{if(!meter.HasExited)meter.Kill();}catch{}}
        using var reg=ct.Register(Stop);
        var report=meter.StandardError.ReadToEndAsync();
        try{
            byte[] pcm=new byte[3840],bytes=new byte[7680];float[] floats=new float[1920];
            long total=0;int n,blocks=0;
            while((n=await mix.Read(project,pcm,ct,floats).ConfigureAwait(false))>0){
                Buffer.BlockCopy(floats,0,bytes,0,n*2);
                await meter.StandardInput.BaseStream.WriteAsync(bytes.AsMemory(0,n*2),ct).ConfigureAwait(false);
                total+=n;if(++blocks%50==0)progress?.Report(total/(192000d*duration));
            }
            meter.StandardInput.Close();
            await meter.WaitForExitAsync(ct).ConfigureAwait(false);var log=await report.ConfigureAwait(false);
            if(meter.ExitCode!=0)throw new IOException("FFmpeg konnte die Lautheit nicht messen.");
            var i=Regex.Match(log,@"\bI:\s+(-?\d+(?:\.\d+)?) LUFS");
            var pk=Regex.Match(log,@"Peak:\s+(-?\d+(?:\.\d+)?) dBFS");
            if(!i.Success||!pk.Success||double.Parse(i.Groups[1].Value,CultureInfo.InvariantCulture)<=-69.9)
                throw new IOException("Kein messbarer Ton. Prüfe Stummschaltung, Regler und Länge der Aufnahme.");
            return new(double.Parse(i.Groups[1].Value,CultureInfo.InvariantCulture),double.Parse(pk.Groups[1].Value,CultureInfo.InvariantCulture));
        }catch{ct.ThrowIfCancellationRequested();throw;}finally{Stop();}
    }

    internal static async Task<List<Passage>> DetectPauses(AudioTrack track,double threshold,double minLength,IProgress<double>? progress,CancellationToken ct){
        var c=track.Source;
        using var pipe=new Pipe(Engine.MonitorInput(c.Media.Path,c.Start,c.Length,track:c.Media.Stream22),ct);
        byte[] raw=new byte[7680];var pcm=new float[1920];
        double limit=Math.Pow(10,threshold/20),start=-1;
        List<Passage> pauses=[];long frames=0;int blocks=0;
        while(true){
            int n=await pipe.Stream.ReadAtLeastAsync(raw,raw.Length,false,ct).ConfigureAwait(false);
            if(n==0)break;
            Buffer.BlockCopy(raw,0,pcm,0,n);
            double peak=0;
            for(int j=0;j<n/4;j++)peak=Math.Max(peak,Math.Abs(pcm[j]));
            double time=frames/48000d;
            if(peak<=limit){if(start<0)start=time;}
            else if(start>=0){
                if(start>.01&&time-start>=minLength-.00001)pauses.Add(new(start,time));
                start=-1;
            }
            frames+=n/8;
            if(++blocks%50==0)progress?.Report(time/c.Length);
        }
        await pipe.Process.WaitForExitAsync(ct).ConfigureAwait(false);
        if(pipe.Process.ExitCode!=0)throw new IOException("Tonquelle konnte nicht gelesen werden.");
        return pauses;
    }
    internal static (List<Gap> usable,int blocked) SafePauses(Project p,AudioTrack track,List<Passage> intervals){
        int i=-track.Id-1;
        if(i<0)throw new IOException("Für einen Bildschnitt einen V1-Clip mit verbundenem Ton wählen.");
        var c=track.Source;double beginning=Math.Max(.20,Engine.Fade(p.Clips,i,p.Fps)/.45+.05);
        double tail=i+1<p.Clips.Length?Engine.Fade(p.Clips,i+1,p.Fps):0;
        double end=c.Length-Math.Max(.20,tail/.45+.05);
        var result=new List<Gap>();int blocked=0;
        foreach(var interval in intervals){
            double a=Math.Ceiling(Math.Max(beginning,interval.Start+.16)*p.Fps)/p.Fps;
            double b=Math.Floor(Math.Min(end,interval.End-.16)*p.Fps)/p.Fps;
            if(b-a<.1||CutPlanner.Protected(p,track.At+a-.04,track.At+b+.04)){blocked++;continue;}
            result.Add(new(i,c.Start+a,c.Start+b,track.At+a,true));
        }
        return(result,blocked);
    }
    internal async Task<List<Passage>> Speaking(AudioTrack voice,AudioTrack bed,int language,Action<double,string> update,CancellationToken ct){
        if(voice.Id==bed.Id)throw new IOException("Kommentar und Hintergrund brauchen zwei verschiedene Tonquellen.");
        double start=Math.Max(voice.At,bed.At),end=Math.Min(voice.End,bed.End);
        if(end-start<.1)throw new IOException("Die Spuren überlappen sich nicht.");
        if(voice.Silent)throw new IOException("Schalte den Kommentar zuerst hörbar.");
        var report=await Listen(new([voice.Source]),0,language,update,ct);
        var spans=report.Lines.Where(x=>x.Text.Any(char.IsLetterOrDigit)).Select(x=>new Passage(voice.At+x.From,voice.At+x.To));
        return MergeSpeech(spans,bed);
    }
    internal static List<Passage> MergeSpeech(IEnumerable<Passage> spans,AudioTrack bed){
        var list=new List<Passage>();
        foreach(var t in spans.OrderBy(x=>x.Start)){
            double a=Math.Max(bed.At,t.Start),b=Math.Min(bed.End,t.End);
            if(b-a<.04)continue;
            if(list.Count>0&&a-list[^1].End<.68)list[^1]=list[^1] with{End=Math.Max(b,list[^1].End)};
            else list.Add(new(a,b));
        }
        return list;
    }
    internal static LevelPoint[] LowerAt(AudioTrack bed,IEnumerable<Passage> spans,int percent){
        var keys=new List<LevelPoint>();
        void Add(double time,int value){
            double t=Math.Round(time-bed.At+bed.Source.Start,6);
            if(keys.Count>0&&t-keys[^1].Time<.0001)keys[^1]=new(t,value);else keys.Add(new(t,value));
        }
        foreach(var s in MergeSpeech(spans,bed)){
            if(s.Start>bed.At+.005)Add(Math.Max(bed.At,s.Start-.18),100);
            Add(s.Start,percent);Add(s.End,percent);
            if(s.End<bed.End-.005)Add(Math.Min(bed.End,s.End+.45),100);
        }
        if(keys.Count>Engine.LevelLimit)throw new IOException("Maximal 64 Sprachbereiche auf einmal auswählen oder den Hintergrund vorher teilen.");
        return keys.ToArray();
    }
    internal static async Task ListenBack(Project p,double from,CancellationToken ct){
        double end=Math.Min(from+10,Engine.Length(p));
        using var mix=new LiveMix(p,from,end);
        if(!mix.Available)throw new IOException("An dieser Stelle ist kein Ton vorhanden.");
        using var buffer=new MemoryStream(1920100);
        using var target=new WaveFileWriter(buffer,new WaveFormat(48000,16,2));
        byte[] block=new byte[3840];
        while(true){
            ct.ThrowIfCancellationRequested();
            int n=await mix.Read(p,block,ct).ConfigureAwait(false);
            if(n==0)break;
            target.Write(block,0,n);
        }
        target.Flush();
        using var audio=new MemoryStream(buffer.ToArray(),false);
        using var player=new System.Media.SoundPlayer(audio);
        player.Load();
        ct.ThrowIfCancellationRequested();
        try{
            player.Play();
            await Task.Delay(TimeSpan.FromSeconds(end-from+.14),ct).ConfigureAwait(false);
        }finally{player.Stop();}
    }
}
