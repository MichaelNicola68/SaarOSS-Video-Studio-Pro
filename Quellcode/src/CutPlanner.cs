namespace Studio;
internal record Gap(int Index,double Start,double End,double At,bool HasSound);
internal record Plan(Project Next,int Cuts,int NewFades,int Skipped,int Shifted,int Protected,int Stylized,int Reframed)
{
    internal bool Changed(Project p)=>Cuts>0||NewFades>0||Stylized>0||Reframed>0||p.Format!=Next.Format||p.Mbit!=Next.Mbit||p.Cq!=Next.Cq;
}
internal static class CutPlanner
{
    internal static double Span(Clip c,int fps)=>Math.Round(c.Length*fps)/fps;
    internal static double[] Times(Project p){
        double t=0;var result=new double[p.Clips.Length];
        for(int i=0;i<result.Length;i++){
            t-=Engine.Fade(p.Clips,i,p.Fps);result[i]=t;
            t+=Span(p.Clips[i],p.Fps);
        }
        return result;
    }
    internal static bool Protected(Project p,double start,double end)=>
        p.Lanes.Any(l=>l.At<end&&l.End>start)||p.Subs.Any(s=>s.From<end&&s.To>start);
    internal static Plan Make(Project p,Request req,IEnumerable<Gap> selected,bool center){
        int fps=p.Fps;
        var times=Times(p);var keep=new List<Clip>();var shifts=new List<(double after,double length)>();
        int cuts=0,newFades=0,skipped=0,locked=0,stylized=0,reframed=0;
        var gaps=selected.OrderBy(g=>g.Start).ToLookup(g=>g.Index);
        int format=req.Height switch{720=>1,1080=>2,1440=>6,2160=>5,_=>p.Format};
        for(int i=0;i<p.Clips.Length;i++){
            var orig=p.Clips[i];var clip=orig;
            if(req.Look!=0&&clip.Look==0){clip=clip with{Look=req.Look};stylized++;}
            if(center&&req.Height!=0&&Engine.Wide(clip.Media)&&clip.FocusX==null){
                clip=clip with{FocusX=500};reframed++;
            }
            void Append(Clip part,double before,double after){
                if(keep.Count>0&&req.Blend>0&&part.Transition==0){
                    double duration=Math.Floor(Math.Min(.5,Math.Min(keep[^1].Length,part.Length)*.45)*fps+1e-6)/fps;
                    if(duration<.1||Protected(p,before-duration,after+duration))skipped++;
                    else{
                        part=part with{Transition=req.Blend,Fade=duration};
                        shifts.Add((after+duration,duration));newFades++;
                    }
                }
                keep.Add(part);
            }
            double prev=times[i],at=prev;
            foreach(var g in gaps[i]){
                double end=g.At+g.End-g.Start;
                if(g.Start<clip.Start+.099||g.End>orig.End-.099||g.End<=g.Start||Protected(p,g.At,end)){locked++;continue;}
                var piece=clip with{End=g.Start};
                var next=clip with{Start=g.End,Transition=0,Blend=null};
                double removed=Span(clip,fps)-Span(piece,fps)-Span(next,fps);
                if(removed<=0){locked++;continue;}
                Append(piece,prev,at);clip=next;prev=g.At;at=end;
                shifts.Add((end,removed));cuts++;
            }
            Append(clip,prev,at);
        }
        if(keep.Count>5000)throw new IOException("Zu viele Schnitte. Bitte weniger Stellen auswählen.");
        var sorted=shifts.OrderBy(e=>e.after).ToArray();
        int shifted=0;
        double Move(double time){
            double delta=0;
            foreach(var s in sorted){if(time+1e-7<s.after)break;delta+=s.length;}
            if(delta>0)shifted++;
            return Math.Max(0,time-delta);
        }
        var result=p with{Clips=keep.ToArray(),Format=format,Mbit=req.Cq==0?p.Mbit:0,Cq=req.Cq==0?p.Cq:req.Cq};
        if(shifts.Count>0){
            if(Math.Abs(Engine.Length(p)-Engine.Length(result)-shifts.Sum(s=>s.length))>.001)
                throw new IOException("Eine bestehende Blende würde verkürzt. Bitte diese Schnittstelle abwählen.");
            var layers=p.Lanes.Select(l=>l with{At=Move(l.At)}).ToArray();
            var subs=p.Subs.Select(s=>{double from=Move(s.From);return s with{From=from,To=from+(s.To-s.From)};}).ToArray();
            result=result with{Layers=layers,Captions=subs,Cuts=p.Cuts?.Select(c=>c with{At=Move(c.At)}).GroupBy(c=>c.At).Select(g=>g.Last()).OrderBy(c=>c.At).ToArray()};
        }
        return new(result,cuts,newFades,skipped,shifted,locked,stylized,reframed);
    }
}
public partial class Editor
{
    // One block per quarter second, using the visible crop and the first original audio stream.
    internal readonly record struct ScanProgress(int Clip,bool Audio,double Position,double Length,double Fraction);
    static async Task<List<double>> Measure(Clip c,bool audio,CancellationToken ct,Action<double>? update=null){
        string[] output=audio?["-vn","-map",$"0:a:{c.Media.Stream22}","-ar","8000","-ac","1","-f","s16le","pipe:1"]:
            ["-an","-map","0:v:0","-vf","fps=4,"+Engine.Motion(c,4,270)+"scale=48:27:flags=area,format=gray","-f","rawvideo","pipe:1"];
        using var pipe=new Pipe(["-nostdin","-v","error",..Engine.Input(c),..output],ct);
        int size=audio?4000:48*27;
        byte[] current=new byte[size],last=new byte[size];List<double> values=[];
        long lastReport=0;
        while(true){
            int n=await pipe.Stream.ReadAtLeastAsync(current,size,false,ct).ConfigureAwait(false);
            if(n!=size)break;
            if(audio){
                double sum=0;int peak=0;
                for(int i=0;i<size;i+=2){
                    int sample=(short)(current[i]|(current[i+1]<<8));sum+=(double)sample*sample;peak=Math.Max(peak,Math.Abs(sample));
                }
                values.Add(Math.Max(Math.Sqrt(sum/(size/2)),peak/6d));
            }else{
                int diff=0,changing=0;
                for(int k=0;k<size;k++){int d=Math.Abs(current[k]-last[k]);diff+=d;if(d>12)changing++;}
                values.Add(values.Count==0?255:Math.Max(diff/(double)size,changing/9d));
                (last,current)=(current,last);
            }
            if(update!=null){
                long now=Environment.TickCount64;
                if(values.Count==1||now-lastReport>=100){
                    update(Math.Min(c.Length,values.Count*.25));lastReport=now;
                }
            }
        }
        await pipe.Process.WaitForExitAsync(ct).ConfigureAwait(false);
        if(pipe.Process.ExitCode!=0)throw new IOException("Eine Quelle konnte nicht vollständig analysiert werden. Bitte den Clip in der Vorschau prüfen.");
        return values;
    }
    internal static async Task<(List<Gap> gaps,int blocked,bool limited)> FindGaps(Project p,IProgress<ScanProgress>? progress,CancellationToken ct){
        var times=CutPlanner.Times(p);List<Gap> result=[];int blocked=0;
        // A second of video and a second of audio are two units of work.
        double total=p.Clips.Where(c=>c.Length>=3).Sum(c=>c.Length*(c.Media.Audio?2:1));
        double done=0;
        for(int i=0;i<p.Clips.Length;i++){
            ct.ThrowIfCancellationRequested();var c=p.Clips[i];if(c.Length<3)continue;
            async Task<List<double>> Scan(bool sound){
                void Report(double pos)=>progress?.Report(new(i,sound,pos,c.Length,Math.Clamp((done+pos)/total,0,1)));
                Report(0);
                var blocks=await Measure(c,sound,ct,progress==null?null:Report).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                Report(c.Length);done+=c.Length;
                return blocks;
            }
            var motion=await Scan(false).ConfigureAwait(false);
            var audio=c.Media.Audio?await Scan(true).ConfigureAwait(false):null;
            int first=-1;
            for(int j=0;j<=motion.Count;j++){
                bool still=j<motion.Count&&motion[j]<=1.1&&(audio==null||j<audio.Count&&audio[j]<105);
                if(still){if(first<0)first=j;continue;}
                if(first<0)continue;
                int start=first;first=-1;if(j-start<12)continue;
                // Keep one second on each side and preserve the original crossfade lengths.
                double left=Math.Max(start/4d+.75,Math.Max(1,Engine.Fade(p.Clips,i,p.Fps)/.45+.05));
                double tail=i+1<p.Clips.Length?Engine.Fade(p.Clips,i+1,p.Fps):0;
                double right=Math.Min(j/4d-.75,c.Length-Math.Max(1,tail/.45+.05));
                left=Math.Ceiling(left*p.Fps)/p.Fps;right=Math.Floor(right*p.Fps)/p.Fps;
                if(right-left<.75)continue;
                if(CutPlanner.Protected(p,times[i]+left-.05,times[i]+right+.05)){blocked++;continue;}
                if(result.Count>=60)return (result,blocked,true);
                result.Add(new(i,c.Start+left,c.Start+right,times[i]+left,audio!=null));
            }
        }
        return (result,blocked,false);
    }
}