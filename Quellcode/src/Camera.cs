namespace Studio;

public sealed record CameraKey(double At,double Zoom,double PanX,double PanY,int Focus=500);
public static partial class Engine
{
    public const int MaxKeys=128;
    public static void CheckCamera(Clip c){
        if(c.Camera==null)return;
        if(c.Camera.Length>MaxKeys)throw new IOException("Zu viele Kamerapunkte pro Clip.");
        double previous=-1;
        foreach(var k in c.Camera){
            if(k==null||!double.IsFinite(k.At)||k.At<0||k.At>c.Media.Duration+.001||k.At-previous<.0001||
                !double.IsFinite(k.Zoom)||k.Zoom is <1 or >5||!double.IsFinite(k.PanX)||k.PanX is <0 or >1||
                !double.IsFinite(k.PanY)||k.PanY is <0 or >1||k.Focus is <0 or >1000)
                throw new IOException("Ungültige Zeit, Reihenfolge oder Position der Kamerapunkte.");
            previous=k.At;
        }
    }

    // Absolute source times preserve the path when trimming, splitting and seeking.
    public static CameraKey Pose(Clip c,double time){
        if(c.Camera is not {Length:>0} keys)return new(time,c.Zoom,c.PanX,c.PanY,c.FocusX??500);
        int right=Array.FindIndex(keys,k=>k.At>=time);
        if(right<=0)return keys[right==0?0:keys.Length-1] with{At=time};
        var a=keys[right-1];var b=keys[right];
        if(time==b.At)return b;
        double u=(time-a.At)/(b.At-a.At);
        if(!c.LinearCamera)u=.5-.5*Math.Cos(Math.PI*u);
        double Mix(double v,double w)=>v+u*(w-v);
        // Interpolate the crop edges, including when a point has no magnification.
        double ma=1-1/a.Zoom,mb=1-1/b.Zoom,m=Mix(ma,mb);
        double Pan(double x,double y)=>m<1e-10?.5:Math.Clamp(Mix(x*ma,y*mb)/m,0,1);
        return new(time,Math.Clamp(1/(1-m),1,5),Pan(a.PanX,b.PanX),Pan(a.PanY,b.PanY),(int)Math.Round(Mix(a.Focus,b.Focus)));
    }
    public static Clip AtTime(Clip c,double time){
        if(c.Camera is not {Length:>0})return c;
        var k=Pose(c,time);
        return c with{Zoom=k.Zoom,PanX=k.PanX,PanY=k.PanY,FocusX=c.FocusX.HasValue?k.Focus:null};
    }
    public static Clip PutKey(Clip c,CameraKey key,double tolerance){
        var old=c.Camera??[];
        var match=old.Where(k=>k.At>=c.Start&&k.At<=c.End&&Math.Abs(k.At-key.At)<=tolerance)
                     .MinBy(k=>Math.Abs(k.At-key.At));
        if(match==null&&old.Length>=MaxKeys)throw new IOException($"Pro Clip sind bis zu {MaxKeys} Kamerapunkte möglich.");
        if(match!=null)key=key with{At=match.At};
        if(key==match)return c;
        var result=c with{Camera=old.Where(k=>k!=match).Append(key).OrderBy(k=>k.At).ToArray()};
        CheckCamera(result);
        return result;
    }
    public static Clip Freeze(Clip c,double t)=>AtTime(c,t) with{Camera=null,LinearCamera=false};

    // FFmpeg perspective uses source coordinates. Crop its output to the chosen aspect
    // ratio after the transform, so 32:9 can pan seamlessly across the full source.
    internal static string PlaybackMotion271(Clip c,int fps,int height,int slot=0)=>
        Compose(c,RawMotion(c,fps,height,true),height,slot);
    static string RawMotion(Clip c,int fps,int previewHeight=0,bool interactive=false){
        if(c.Camera is not {Length:>0} keys)return RawCrop(c);
        if(keys.Length==1||keys[^1].At<=c.Start||keys[0].At>=c.End)return RawCrop(AtTime(c,c.Start));
        int width=c.Media.Width,height=c.Media.Height,view=ViewWidth(c);
        double ratio=previewHeight>0?Math.Min(1,Math.Max(540,previewHeight*1.25)/height):1;
        int w=Math.Max(2,(int)Math.Round(width*ratio/2)*2),h=Math.Max(2,(int)Math.Round(height*ratio/2)*2);
        int vw=Math.Max(2,(int)Math.Round(view*(double)w/width/2)*2);
        string before=w==width&&h==height?"":$"scale={w}:{h}:flags=bilinear,";
        int start=Math.Max(0,Array.FindIndex(keys,k=>k.At>c.Start)-1);
        int end=Array.FindIndex(keys,k=>k.At>=c.End);
        if(end<0)end=keys.Length-1;
        string PathFor(Func<CameraKey,double> coord){
            string Segment(int i,int j){
                if(j-i>1){
                    int mid=(i+j)/2;
                    return $"if(lt(in,{N((keys[mid].At-c.Start)*fps)}),{Segment(i,mid)},{Segment(mid,j)})";
                }
                var a=keys[i];var b=keys[j];double v=coord(a),delta=coord(b)-v;
                if(Math.Abs(delta)<.000001)return N(v);
                string phase=$"clip((in-({N((a.At-c.Start)*fps)}))/{N((b.At-a.At)*fps)},0,1)";
                if(!c.LinearCamera)phase=$"(.5-.5*cos(PI*{phase}))";
                return $"{N(v)}+({N(delta)})*{phase}";
            }
            return Segment(start,end);
        }
        // A pure pan needs only a moving window, no interpolation of the entire 32:9 picture.
        // Match LeftPixel's even offsets for chroma alignment. Never change rendered frames.
        if(interactive&&keys.All(k=>k.Zoom==1)){
            if(view==width)return "";
            string x=PathFor(k=>(width-view)*k.Focus/1000d).Replace("lt(in,","lt(n,").Replace("(in-","(n-");
            return $"crop={view}:{height}:'2*round(({x})/2)':0,";
        }
        double Left(CameraKey k)=>(w-vw)*k.Focus/1000d+vw*(1-1/k.Zoom)*k.PanX;
        double Top(CameraKey k)=>h*(1-1/k.Zoom)*k.PanY;
        string l=PathFor(Left),r=PathFor(k=>Left(k)+w/k.Zoom);
        string t=PathFor(Top),b=PathFor(k=>Top(k)+h/k.Zoom);
        string box=vw==w?"":$"crop={vw}:{h}:0:0,";
        return before+$"perspective=x0='{l}':y0='{t}':x1='{r}':y1='{t}':x2='{l}':y2='{b}':x3='{r}':y3='{b}':sense=source:eval=frame:interpolation=linear,"+box;
    }
}
