using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;
namespace Studio;

internal static class MotionCanvas {
    internal record Layout(BitmapSource Source,Rect Box,PoseKey Key,double Alpha){
        public Point Mid=>new(Box.X+Box.Width/2,Box.Y+Box.Height/2);
        public Point Rotate(Point pt,bool inverse=false)=>new RotateTransform(inverse?-Key.Turn:Key.Turn,Mid.X,Mid.Y).Transform(pt);
        public Point Map(MaskPoint p)=>Rotate(new(Box.X+p.X*Box.Width,Box.Y+p.Y*Box.Height));
        public MaskPoint Local(Point pt){
            var v=Rotate(pt,true);
            return new((v.X-Box.X)/Box.Width,(v.Y-Box.Y)/Box.Height);
        }
    }
    public static (int width,int height) Size(int w,int h,int limit){
        double r=Min(1,limit/(double)Max(w,h));
        return(Max(2,2*(int)Round(w*r/2)),Max(2,2*(int)Round(h*r/2)));
    }
    public static Layout Place(Layer l,int w,int h,double t,BitmapSource? source){
        var k=MotionPath.Init(l).At(t);
        var obj=l with{Scale=k.Scale};
        BitmapSource bmp;double width,height;
        if(l.Art>0){
            bmp=ArtStudio.Paint(obj,w,h,t,1920);
            (width,height)=Engine.ArtSize(obj,w,h);
        }else if(l.Kind=="Text"){
            bmp=Editor.Artwork(l,w,h);
            double b=Min(k.Scale/26,Min(w/(double)bmp.PixelWidth,h/(double)bmp.PixelHeight));
            width=bmp.PixelWidth*b;height=bmp.PixelHeight*b;
        }else{
            bmp=l.Cam==null?source!:CamArt.Paint(obj,w,h,source);
            double r=Min(w*k.Scale*.01/bmp.PixelWidth,h/(double)bmp.PixelHeight);
            if(l.Cam!=null)r=Engine.ZoomRatio(l,t);
            width=bmp.PixelWidth*r;height=bmp.PixelHeight*r;
        }
        double x=(w-width)*k.X,y=(h-height)*k.Y,alpha=k.Alpha*.01;
        double phase=Clamp(t/Engine.MotionTime(l),0,1);
        if(l.Motion==1)alpha*=Clamp(Min(phase,(l.Duration-t)/Engine.MotionTime(l)),0,1);
        if(l.Motion==2)x=-width+(width+x)*phase;
        if(l.Motion==3)y=h+(y-h)*phase;
        if(l.Motion==4)x=w-(w+width)*t/l.Duration;
        return new(bmp,new Rect(x,y,width,height),k,alpha);
    }
    static void Picture(DrawingContext dc,Layout o,MotionPath path){
        if(path.Mask.Length>=3){
            var g=new StreamGeometry();
            using(var ctx=g.Open()){
                for(int i=0;i<path.Mask.Length;i++){
                    var p=path.Mask[i];var v=new Point(o.Box.X+p.X*o.Box.Width,o.Box.Y+p.Y*o.Box.Height);
                    if(i==0)ctx.BeginFigure(v,true,true);else ctx.LineTo(v,true,false);
                }
            }
            dc.PushClip(g);
        }
        dc.DrawImage(o.Source,o.Box);
        if(path.Mask.Length>=3)dc.Pop();
    }
    public static BitmapSource Render(Layout o,MotionPath path,int w,int h){
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.PushOpacity(o.Alpha);dc.PushTransform(new RotateTransform(o.Key.Turn,o.Mid.X,o.Mid.Y));
            if(path.Mirror){
                double length=o.Box.Height*.4;
                dc.PushOpacityMask(new LinearGradientBrush(Color.FromArgb(110,255,255,255),Colors.Transparent,90));
                dc.PushTransform(new TranslateTransform(0,o.Box.Bottom*1.4+h*.006));
                dc.PushTransform(new ScaleTransform(1,-.4));Picture(dc,o,path);dc.Pop();dc.Pop();dc.Pop();
            }
            if(path.Shadow||path.Glow){
                // Soft silhouette from actual image alpha, including the freehand mask.
                var halo=new DrawingVisual();
                double unit=Max(1,Max(w,h)/420d);
                int bw=(int)Ceiling(o.Box.Width/unit)+24,bh=(int)Ceiling(o.Box.Height/unit)+24;
                using(var b=halo.RenderOpen()){
                    b.PushTransform(new TranslateTransform(12-o.Box.X/unit,12-o.Box.Y/unit));
                    b.PushTransform(new ScaleTransform(1/unit,1/unit));Picture(b,o,path);b.Pop();b.Pop();
                }
                var tiny=new RenderTargetBitmap(bw,bh,96,96,PixelFormats.Pbgra32);
                tiny.Render(halo);
                byte[] pix=new byte[bw*bh*4];tiny.CopyPixels(pix,bw*4,0);
                int[] sum=new int[(bw+1)*(bh+1)];
                for(int y=0;y<bh;y++){
                    int row=0;
                    for(int x=0;x<bw;x++){
                        row+=pix[4*(y*bw+x)+3];
                        sum[(y+1)*(bw+1)+x+1]=sum[y*(bw+1)+x+1]+row;
                    }
                }
                int Area(int x,int y,int r){
                    int a=Max(0,x-r),b=Max(0,y-r)*(bw+1),c=Min(bw,x+r+1),d=Min(bh,y+r+1)*(bw+1);
                    return (sum[c+d]+sum[a+b]-sum[a+d]-sum[c+b])/((2*r+1)*(2*r+1));
                }
                void Soft(Color ink,double dx,double dy,bool glow){
                    for(int i=0;i<bw*bh;i++){
                        int x=i%bw,y=i/bw;
                        var a=glow?Min(255,Area(x,y,2)*2+Area(x,y,6)/2):Area(x,y,5)*2/3;
                        pix[i*4]=ink.B;pix[i*4+1]=ink.G;pix[i*4+2]=ink.R;pix[i*4+3]=(byte)a;
                    }
                    var blur=BitmapSource.Create(bw,bh,96,96,PixelFormats.Bgra32,null,pix,bw*4);
                    dc.DrawImage(blur,new Rect(o.Box.X+(dx-12)*unit,o.Box.Y+(dy-12)*unit,bw*unit,bh*unit));
                }
                if(path.Shadow)Soft(Colors.Black,2,4,false);
                if(path.Glow)Soft((Color)ColorConverter.ConvertFromString(path.Ink),0,0,true);
            }
            Picture(dc,o,path);dc.Pop();dc.Pop();
        }
        var result=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        result.Render(visual);result.Freeze();return result;
    }
    internal sealed class SourceFrames:IDisposable {
        readonly Layer layer;
        readonly int w,h,vw,vh;
        readonly Editor.Pipe? pipe;
        readonly CancellationToken cancel;
        readonly byte[]? data;
        BitmapSource? source;
        public SourceFrames(Layer l,int width,int height,int rate,double seconds,CancellationToken ct){
            layer=l;cancel=ct;(w,h)=Size(width,height,1920);
            if(l.Kind=="Bild")source=Editor.DecodePicture(l.Value);
            if(l.Kind!="Video")return;
            var input=l.Input!;
            (vw,vh)=Size(input.Width,input.Height,1920);
            data=new byte[vw*vh*4];
            pipe=new(["-nostdin","-v","error",..Engine.Input(new Clip(input,l.Offset,l.Offset+seconds)),"-an","-vf",$"fps={rate},scale={vw}:{vh},format=bgra,tpad=stop_mode=clone:stop_duration=1","-f","rawvideo","pipe:1"],ct);
        }
        public BitmapSource Next(double seconds){
            if(pipe!=null){
                try{pipe.Stream.ReadExactly(data!);}catch(EndOfStreamException){cancel.ThrowIfCancellationRequested();throw new IOException("Die animierte Videospur endete vorzeitig.");}
                source=BitmapSource.Create(vw,vh,96,96,PixelFormats.Bgra32,null,data!,vw*4);
            }
            return Render(Place(layer,w,h,seconds,source),layer.PathFx!,w,h);
        }
        public void Dispose()=>pipe?.Dispose();
    }
}
