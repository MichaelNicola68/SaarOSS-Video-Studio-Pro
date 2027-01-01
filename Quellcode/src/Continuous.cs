namespace Studio;
public static partial class Engine
{
    // A small rolling group bounds the number of open decoders.
    public record RunPreview(string[] Video,double Start,double Stop,int Last,int Width,int Height,Phase[] Phases);
    public static RunPreview StreamPreview(Project project,double start,int edge,bool av1Preview=false,(int w,int h)? canvas29=null){
        var clips=project.Clips;
        int fps=project.Fps;
        var (w,h)=canvas29??Size(project);
        double ratio=Math.Min(1,edge/(double)Math.Max(w,h));
        w=Math.Max(2,(int)(w*ratio/2)*2);h=Math.Max(2,(int)(h*ratio/2)*2);
        double Len(int i)=>Math.Round(clips[i].Length*fps)/fps;
        double at=0;int first=0;
        while(first+1<clips.Length&&at+Len(first)<=start+.000001){
            at+=Len(first)-Fade(clips,first+1,fps);first++;
        }
        int last=Math.Min(clips.Length-1,first+4);
        // Preview output runs at 30 Hz. Preserve the 60 Hz grid for half-frame cuts and fades.
        if(av1Preview&&fps==60){
            bool aligned=true;
            for(int j=first;j<=Math.Min(last+1,clips.Length-1);j++){
                if(Math.Round(clips[j].Length*60)%2!=0||Math.Round(Fade(clips,j,60)*60)%2!=0){aligned=false;break;}
            }
            if(aligned)fps=30;
        }
        double elapsed=Math.Max(0,start-at);
        double tail=first+1<clips.Length?Fade(clips,first+1,fps):0;
        double offset=Math.Max(0,Math.Floor(Math.Min(elapsed,Len(first)-tail-1d/fps)*fps)/fps);
        double skip=Math.Max(0,elapsed-offset);
        int skipFrames=(int)Math.Round(skip*fps);
        List<string> args=["-nostdin","-v","error","-filter_complex_threads","4"];
        List<string> video=[];
        var phases=new List<Phase>();
        List<string> sideInputs=[],side=[];
        int cursor=0;
        string resize=av1Preview&&edge==960?":flags=lanczos":"";
        double length=0;
        for(int i=first;i<=last;i++){
            int n=i-first;double cut=n==0?offset:0;
            var c=clips[i] with{Start=clips[i].Start+cut};
            args.AddRange(PreviewInput222(c,av1Preview));
            double len=Len(i)-cut,fade=n==0?0:Fade(clips,i,fps);
            var effects=Filter(c);
            video.Add($"[{n}:v:0]setpts=PTS-STARTPTS,fps={fps},{PlaybackMotion271(c,fps,h,n)}scale={w}:{h}:force_original_aspect_ratio=decrease:force_divisible_by=2{resize},{PixelArea(c,n,Math.Min(w,(int)Math.Round((double)h*ViewWidth(c)/c.Media.Height)))}pad={w}:{h}:(ow-iw)/2:(oh-ih)/2,setsar=1,format=yuv420p,"+(effects==""?"":effects+",")+$"tpad=stop_mode=clone:stop_duration={N(len)},trim=end_frame={Math.Round(len*fps)},settb=AVTB,setpts=PTS-STARTPTS[v{n}]");
            if(n==0){video.Add("[v0]null[V0]");}
            else{
                string left=$"V{n-1}";
                bool animated=fade>0&&c.Transition is (>=21 and <=30) or >=51;
                if(animated){
                    int j=phases.Count, input=last-first+1+j;
                    int firstFrame=(int)Math.Round((length-fade)*fps),count=(int)Math.Round(fade*fps);
                    if(cursor<firstFrame){
                        video.Add($"color=c=black:s={w}x{h}:r={fps},trim=end_frame={firstFrame-cursor},settb=AVTB[gap{j}]");
                        side.Add($"[gap{j}]");
                    }
                    var prev=clips[i-1];
                    var tailClip=prev with{Start=Math.Max(prev.Start,prev.End-fade)};
                    var vf=Filter(tailClip);
                    sideInputs.AddRange(PreviewInput222(tailClip,av1Preview));
                    video.Add($"[{input}:v:0]setpts=PTS-STARTPTS,fps={fps},{PlaybackMotion271(tailClip,fps,h,input)}scale={w}:{h}:force_original_aspect_ratio=decrease:force_divisible_by=2{resize},{PixelArea(tailClip,input,Math.Min(w,(int)Math.Round((double)h*ViewWidth(prev)/prev.Media.Height)))}pad={w}:{h}:(ow-iw)/2:(oh-ih)/2,setsar=1,format=yuv420p,"+(vf==""?"":vf+",")+$"tpad=stop_mode=clone:stop_duration=2,trim=end_frame={count},settb=AVTB,setpts=PTS-STARTPTS[part{j}]");
                    side.Add($"[part{j}]");cursor=firstFrame+count;
                    phases.Add(new(length-fade-skipFrames/(double)fps,fade,c.Transition,c.Blend));
                    video.Add($"[{left}]trim=end_frame={firstFrame}[short{j}]");
                    left=$"short{j}";
                }
                string join=fade>0&&!animated?JoinFilter(c.Transition,fade,length-fade):"concat=n=2:v=1:a=0";
                video.Add($"[{left}][v{n}]{join},"+(animated?$"settb=AVTB,setpts=N/({fps}*TB),":"")+$"fps={fps},trim=end_frame={Math.Round((length+len-fade)*fps)},settb=AVTB,setpts=PTS-STARTPTS[V{n}]");
            }
            length+=len-fade;
        }
        double end=length-(last+1<clips.Length?Fade(clips,last+1,fps):0);
        int k=last-first;
        string main=$"V{k}";
        if(phases.Count>0){
            video.Add(string.Concat(side)+$"concat=n={side.Count}:v=1:a=0,settb=AVTB,setpts=N/({fps}*TB),fps={fps},tpad=stop_mode=add:stop=-1[aux]");
            video.Add($"[{main}][aux]vstack=shortest=1[duo]");
            main="duo";
        }
        video.Add(phases.Count>0?$"[{main}]trim=start_frame={skipFrames}:end_frame={Math.Round(end*fps)},setpts=PTS-STARTPTS,fps=30:round=up,format=bgra[out]":$"[{main}]trim=start={N(skip)}:end={N(end)},setpts=PTS-STARTPTS,fps=30,format=bgra[out]");
        string[] v=[..args,..sideInputs,"-an","-filter_complex",string.Join(";",video),"-map","[out]","-f","rawvideo","pipe:1"];
        return new(v,start,at+offset+end,last,w,h,phases.ToArray());
    }
}
public partial class Editor
{
    void ShowFlowTime(double time,int last){
        int next=index;
        while(next<last&&ClipStart(next+1)<=time+.000001)next++;
        var clip=Clips[next];
        double local=Math.Clamp(clip.Start+time-ClipStart(next),clip.Start,clip.End);
        if(next!=index){
            index=next;Refresh(local,true);
        }else{
            sync=true;Seek.Value=local;sync=false;Position();
        }
    }
    void ReplayJoin(){
        if(index<1||whole)return;
        // Start on the preceding clip so the viewer sees the entire blend.
        double pre=Math.Min(.45,Math.Max(0,Clips[index-1].Length-Engine.Fade(Clips,index,state.Fps)-.02));
        Jump(Math.Max(0,ClipStart(index)-pre));
        Play(this,new());
    }
}