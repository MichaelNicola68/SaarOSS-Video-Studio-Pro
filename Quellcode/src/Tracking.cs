using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using static System.Math;
namespace Studio;

internal static class Tracking {
    internal record Sample(double Time,double X,double Y);
    internal record Result(Sample[] Points,int Held,int Frames);
    public static async Task<BitmapSource> Still(Clip clip,double time,int edge,bool original,CancellationToken ct,bool accelerated23=false){
        var c=original?new Clip(clip.Media,clip.Start,clip.End):clip;
        double start=Clamp(time,c.Start,Max(c.Start,c.End-.049));
        c=Engine.AtTime(c,start) with{Start=start,End=Min(c.Media.Duration,start+.5)};
        var (w,h)=MotionCanvas.Size(Engine.ViewWidth(c),c.Media.Height,edge);
        string vf=Engine.Filter(c);
        using var pipe=new Editor.Pipe(["-v","error","-nostdin",..Engine.PreviewInput222(c,accelerated23),"-an","-vf",Engine.Crop(c)+$"scale={w}:{h},"+Engine.PixelArea(c,0,w)+(vf==""?"":vf+",")+"format=bgra","-frames:v","1","-f","rawvideo","pipe:1"],ct);
        byte[] raw=new byte[w*h*4];await pipe.Stream.ReadExactlyAsync(raw,ct);
        var bmp=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,raw,w*4);bmp.Freeze();return bmp;
    }
    // Local grayscale patch matching. Reject weak matches instead of chasing background noise.
    public static Task<Result> Track(Clip c,Point? selected,IProgress<double> progress,CancellationToken ct)=>Task.Run(async ()=>{
        int w=384,h=Clamp(2*(int)Round(w*c.Media.Height/(2d*c.Media.Width)),64,480);
        int rate=c.Length>600?2:c.Length>120?4:10;
        using var pipe=new Editor.Pipe(["-v","error","-nostdin",..Engine.Input(c),"-an","-vf",$"fps={rate}:round=up,scale={w}:{h}:flags=bilinear,format=gray","-f","rawvideo","pipe:1"],ct);
        byte[] frame=new byte[w*h],prev=new byte[w*h],seed=new byte[w*h];
        const int radius=10;
        int x=Clamp((int)((selected?.X??.5)*w),radius,w-1-radius),y=Clamp((int)((selected?.Y??.5)*h),radius,h-1-radius);
        int startX=x,startY=y,held=0,count=0;
        double sx=x,sy=y;
        var list=new List<Sample>();
        while(true){
            int n=await pipe.Stream.ReadAsync(frame,ct);if(n==0)break;
            if(n<frame.Length)await pipe.Stream.ReadExactlyAsync(frame.AsMemory(n),ct);
            ct.ThrowIfCancellationRequested();
            if(count==0){
                frame.CopyTo(seed,0);
                if(selected!=null){
                    int low=255,high=0;
                    for(int j=-radius;j<=radius;j++)for(int i=-radius;i<=radius;i++){
                        int tone=seed[(y+j)*w+x+i];low=Min(low,tone);high=Max(high,tone);
                    }
                    if(high-low<22)throw new IOException("Hier ist kaum Kontrast. Bitte eine markante Kante oder ein Muster anklicken.");
                }
            }else if(selected!=null){
                int bx=x,by=y;
                double best=1e9;
                void Check(int xx,int yy,int step){
                    if(xx<radius||xx>=w-radius||yy<radius||yy>=h-radius)return;
                    int sum=0,pixels=0;
                    for(int j=-radius;j<=radius;j+=step){
                        int a=(yy+j)*w+xx,b=(startY+j)*w+startX,m=(y+j)*w+x;
                        for(int i=-radius;i<=radius;i+=step){
                            int value=frame[a+i];
                            sum+=2*Abs(value-seed[b+i])+Abs(value-prev[m+i]);pixels++;
                        }
                    }
                    double cost=sum/(3d*pixels)+.09*(Abs(xx-x)+Abs(yy-y));
                    if(cost<best){best=cost;bx=xx;by=yy;}
                }
                for(int yy=y-32;yy<=y+32;yy+=3)for(int xx=x-32;xx<=x+32;xx+=3)Check(xx,yy,2);
                int ox=bx,oy=by;best=1e9;
                for(int j=oy-3;j<=oy+3;j++)for(int i=ox-3;i<=ox+3;i++)Check(i,j,1);
                if(best<33){x=bx;y=by;}else held++;
                sx=x;sy=y;
            }else{
                double mass=0,tx=0,ty=0;
                for(int j=h/10;j<h*9/10;j+=2)for(int i=5;i<w-5;i+=2){
                    int k=j*w+i;double diff=Min(100,Abs(frame[k]-prev[k])-20);
                    if(diff<=0)continue;
                    mass+=diff;tx+=i*diff;ty+=j*diff;
                }
                if(mass>w*h*.017&&mass<w*h*11){
                    double gain=1-Exp(-3d/rate);
                    sx+=Clamp(tx/mass-sx,-w*.22,w*.22)*gain;sy+=Clamp(ty/mass-sy,-h*.22,h*.22)*gain;
                }else held++;
            }
            list.Add(new(count/(double)rate,sx/w,sy/h));(frame,prev)=(prev,frame);count++;
            if(count%rate==0)progress.Report(Min(.99,count/(rate*c.Length)));
        }
        await pipe.Process.WaitForExitAsync(ct);ct.ThrowIfCancellationRequested();
        if(pipe.Process.ExitCode!=0||count<2||count/(double)rate+.4<c.Length)throw new IOException("Zu wenige lesbare Bilder. Einen längeren Ausschnitt wählen.");
        if(selected==null&&held>=count-1)throw new IOException("Keine klare Bewegung erkannt. Wähle ein Motiv mit der Maus.");
        // Retain turning points at a bounded number of editable keys.
        List<int> keep=[0,count-1];
        while(keep.Count<80){
            double largest=.004;int insert=-1;
            for(int i=1;i<keep.Count;i++){
                int a=keep[i-1],b=keep[i];var p=list[a];var q=list[b];
                for(int j=a+1;j<b;j++){
                    double f=(j-a)/(double)(b-a);
                    double diff=Max(Abs(list[j].X-p.X-f*(q.X-p.X)),Abs(list[j].Y-p.Y-f*(q.Y-p.Y)));
                    if(diff>largest){largest=diff;insert=j;}
                }
            }
            if(insert<0)break;keep.Add(insert);keep.Sort();
        }
        return new Result(keep.Select(i=>list[i]).ToArray(),held,count);
    },ct);
    public static Clip Follow(Clip c,Result r,double start,double zoom,bool wide){
        var next=c with{FocusX=wide?500:c.FocusX,LinearCamera=true};
        double width=Engine.ViewWidth(next),margin=c.Media.Width-width;
        double Center(double value,double z)=>z<=1?.5:Clamp((value*z-.5)/(z-1),0,1);
        var keys=r.Points.Select(p=>{
            double left=Clamp(p.X*c.Media.Width-width/2,0,margin);
            int focus=margin>0?(int)Round(left/margin*1000):500;
            return new CameraKey(start+p.Time,zoom,Center((p.X*c.Media.Width-left)/width,zoom),Center(p.Y,zoom),focus);
        }).ToArray();
        next=next with{Camera=keys};Engine.CheckCamera(next);return next;
    }
    public static Rect View(Clip clip,double t,double w,double h){
        var c=Engine.AtTime(clip,t);
        double width=Engine.ViewWidth(c),left=Engine.LeftPixel(c)+width*(1-1/c.Zoom)*c.PanX;
        return new(w*left/c.Media.Width,h*(1-1/c.Zoom)*c.PanY,w*width/c.Media.Width/c.Zoom,h/c.Zoom);
    }
}
