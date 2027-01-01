namespace Studio;

public record CamStyle(int Shape=0,int Border=0,string Ink="#63E6D1",bool Shadow=false,
    bool Key=false,string Color="#00FF00",int Tolerance=18,int Soft=8,int Zoom=0);
public record CamCut(double At,string Target,double Fade);
public record CamPreset(CamStyle Style,double X,double Y,double Scale,int Alpha);
public static partial class Engine{
    public const string MainView="V1",LayoutView="PiP";
    public static bool ValidCam(CamStyle? s)=>s is {Shape:>=0 and <=2,Border:>=0 and <=12,Tolerance:>=1 and <=80,Soft:>=0 and <=50,Zoom:>=0 and <=100}&&Colour(s.Ink)&&Colour(s.Color);
    public static bool ValidCamPreset(CamPreset? p)=>p is {X:>=0 and <=1,Y:>=0 and <=1,Scale:>=1 and <=100,Alpha:>=0 and <=100}&&ValidCam(p.Style);
    public static bool UsesCam(Project p)=>p.Switches.Length>0||p.Lanes.Any(l=>l.Cam!=null||l.CameraId!=null);
    public static void ValidateCams(Project p){
        if(p.Switches.Length>300)throw new IOException("Höchstens 300 Kamerawechsel je Projekt.");
        double prev=-1;
        foreach(var c in p.Switches){
            if(c==null||!(c.At>=0&&c.At<=8640000&&c.At>prev&&c.Fade>=0&&c.Fade<=2)||
                c.Target is not (MainView or LayoutView)&&!Guid.TryParseExact(c.Target,"N",out _))
                throw new IOException("Ungültiger Kamerawechsel.");
            prev=c.At;
        }
        foreach(var l in p.Lanes)if(l==null||l.Cam!=null&&(l.Kind!="Video"||!ValidCam(l.Cam))||
            l.CameraId!=null&&(l.Kind!="Video"||!Guid.TryParseExact(l.CameraId,"N",out _)))
            throw new IOException("Ungültige Kameraeinstellungen.");
    }
    public static double CamTime(Project p,double t)=>Math.Clamp(Math.Round(t*p.Fps)/p.Fps,0,Math.Max(0,Length(p)-1d/p.Fps));
    public static string ViewAt(Project p,double t)=>p.Switches.LastOrDefault(x=>x.At<=t+.000001)?.Target??LayoutView;
    public static bool Available(Layer l,double t)=>l.Kind=="Video"&&!l.Hidden&&t>=l.At-.000001&&t<l.End-.000001;
    public static Project ChangeCamera(Project p,double time,int index,double fade){
        double t=CamTime(p,time);
        var a=p.Lanes.ToArray();string target=index==-2?LayoutView:MainView;
        if(index>=0){
            if(index>=a.Length||!Available(a[index],t))throw new IOException("Die Kamera ist hier nicht sichtbar.");
            target=a[index].CameraId??Guid.NewGuid().ToString("N");a[index]=a[index] with{CameraId=target};
        }
        var shots=p.Switches.Where(x=>Math.Abs(x.At-t)>.5/p.Fps).Append(new(t,target,fade)).OrderBy(x=>x.At).ToArray();
        var result=p with{Layers=a,Cuts=shots};ValidateCams(result);return result;
    }
    // A higher layer fades over the lower one. Outside an active source V1 is used.
    public record ViewPoint(double At,int Rank,double Fade);
    public static ViewPoint[] Program(Project p){
        double total=Length(p);
        var marks=p.Switches.Where(c=>c.At<total).ToDictionary(c=>c.At);
        var times=new SortedSet<double>(marks.Keys){0,total};
        foreach(var l in p.Lanes.Where(l=>l.CameraId!=null&&!l.Hidden)){
            if(l.At<total)times.Add(l.At);
            if(l.End<total)times.Add(l.End);
        }
        int Rank(string target,double at){
            if(target==LayoutView)return 0;
            int idx=Array.FindIndex(p.Lanes,l=>l.CameraId==target&&Available(l,at));
            return idx<0?1:idx+2;
        }
        var points=new List<ViewPoint>();int last=0;
        foreach(double t in times){
            if(t>=total)break;
            int rank=Rank(ViewAt(p,t),t);
            if(last==rank)continue;
            double fade=marks.TryGetValue(t,out var c)&&t>0?c.Fade:0;
            if(last>=2)fade=Math.Min(fade,Math.Max(0,p.Lanes[last-2].End-t));
            points.Add(new(t,rank,fade));last=rank;
        }
        for(int i=0;i<points.Count;i++){
            double space=(i+1<points.Count?points[i+1].At:total)-points[i].At;
            points[i]=points[i] with{Fade=Math.Min(space,points[i].Fade)};
        }
        return points.ToArray();
    }
    public static (int from,int to,double mix) MixView(ViewPoint[] plan,double t){
        int i=Array.FindLastIndex(plan,m=>m.At<=t+.000001);
        if(i<0)return (0,0,1);
        var c=plan[i];double ratio=c.Fade>0?Math.Clamp((t-c.At)/c.Fade,0,1):1;
        return (i>0?plan[i-1].Rank:0,c.Rank,ratio);
    }
    public static double ZoomRatio(Layer l,double seconds)=>1+(l.Cam?.Zoom??0)*.01*Math.Min(1,Math.Max(0,seconds)/Math.Min(1.0,l.Duration));
    public static (int width,int height) CamSize(Layer l,int w,int h){
        var s=l.Cam??new();
        double ratio=s.Shape==2?1:l.Input!.Width/(double)l.Input.Height;
        var width=Math.Min(w*l.Scale/100d,Math.Min(w,ratio*h)/(1+.01*s.Zoom));
        return (Math.Max(2,2*(int)(width/2)),Math.Max(2,2*(int)(width/ratio/2)));
    }
    // The mask is sampled on a tiny grayscale stream, then scaled to canvas size.
    // Expressions only contain formatted numeric values generated here.
    static string Curve(ViewPoint[] cuts,int rank,double offset,double total){
        List<string> spans=[];
        for(int i=0;i<cuts.Length;i++){
            if(cuts[i].Rank!=rank)continue;
            var pt=cuts[i];var next=i+1<cuts.Length?cuts[i+1]:new ViewPoint(total,0,0);
            double begin=pt.At-offset,stop=next.At-offset+next.Fade;
            string alpha=$"gte(T+0.000001,{N(begin)})*lt(T+0.000001,{N(stop)})";
            if(pt.Fade>0&&(i==0||cuts[i-1].Rank<rank))
                alpha+=$"*clip((T-({N(begin)}))/{N(pt.Fade)},0,1)";
            if(next.Fade>0&&next.Rank<rank)
                alpha+=$"*clip(({N(stop)}-T)/{N(next.Fade)},0,1)";
            spans.Add(alpha);
        }
        return string.Join("+",spans);
    }
    static string Direct(Project p,int w,int h,string layout,string clean,List<(int index,string tag)> feeds,List<string> steps){
        double total=Length(p);
        var cuts=Program(p);
        string current=layout;
        foreach(var (index,tag) in feeds.Prepend((-1,clean))){
            int rank=index+2;double at=index<0?0:p.Lanes[index].At;
            string curve=Curve(cuts,rank,at,total);
            if(curve.Length==0){steps.Add($"[{tag}]nullsink");continue;}
            double length=index<0?total:Math.Min(p.Lanes[index].Duration,total-at);
            string id="angle"+rank;
            steps.Add($"color=black:s=4x4:r={p.Fps}:d={N(length+1d/p.Fps)},format=gray,geq=lum='255*clip({curve},0,1)',scale={w}:{h}:flags=neighbor,format=gray[{id}mix]");
            string filter=index<0?"":$"fps={p.Fps},scale={w}:{h}:force_original_aspect_ratio=decrease:force_divisible_by=2,pad={w}:{h}:(ow-iw)/2:(oh-ih)/2,setsar=1,";
            steps.Add($"[{tag}]setpts=PTS-STARTPTS,{filter}format=yuv420p[{id}v]");
            steps.Add($"[{id}v][{id}mix]alphamerge,format=yuva420p,settb=AVTB,setpts=PTS+{N(at)}/TB[{id}src]");
            steps.Add($"[{current}][{id}src]overlay=eof_action=pass:repeatlast=0:enable='gte(t+0.000001,{N(at)})*lt(t+0.000001,{N(at+length)})'[{id}]");
            current=id;
        }
        return current;
    }
}

