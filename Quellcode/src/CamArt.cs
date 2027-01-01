using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Studio;

internal static class CamArt{
    internal static BitmapSource Paint(Layer l,int width,int height,BitmapSource? source){
        var s=l.Cam!;
        var (w,h)=Engine.CamSize(l,width,height);
        var b=Engine.FaceBox(w,h,s);
        bool mask=l.Kind=="Mask",rim=l.Kind=="Rim";
        byte[] data=new byte[w*h*4];
        if(!mask&&!rim){
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen()){
                var image=source!;
                double z=Math.Max(b.width/(double)image.PixelWidth,b.height/(double)image.PixelHeight);
                double wi=image.PixelWidth*z,he=image.PixelHeight*z;
                dc.DrawImage(image,new Rect((w-wi)*.5,(h-he)*.5,wi,he));
            }
            var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            target.Render(v);target.CopyPixels(data,w*4,0);
        }
        var ink=(Color)ColorConverter.ConvertFromString(s.Ink);
        var key=(Color)ColorConverter.ConvertFromString(s.Color);
        double small=Math.Min(b.width,b.height);
        double radius=s.Shape==2?small/2:s.Shape==1?.17*small:0;
        double border=s.Border>0?Math.Max(1,small*s.Border*.01):0;
        double blur=Math.Max(1,b.x),dx=b.width*.5-radius,dy=b.height*.5-radius;
        static double Unit(double v)=>Math.Clamp(v,0,1);
        static double Distance(double x,double y,double radius){
            if(x<=0||y<=0)return Math.Max(x,y)-radius;
            return Math.Sqrt(x*x+y*y)-radius;
        }
        Parallel.For(0,h,y=>{
            double yy=Math.Abs(y+.5-h*.5)-dy;
            for(int x=0;x<w;x++){
                int k=(y*w+x)*4;
                double xx=Math.Abs(x+.5-w*.5)-dx,d=Distance(xx,yy,radius);
                double cover=Unit(.5-d);
                if(mask){
                    byte g=(byte)Math.Round(255*cover);
                    data[k]=data[k+1]=data[k+2]=g;data[k+3]=255;continue;
                }
                double edge=border==0?0:cover*Unit(.5+d+border);
                double shadow=s.Shadow&&cover<1?.65*(1-cover)*Math.Pow(Unit(1-Math.Max(0,Distance(xx,Math.Abs(y+.5-h*.5-.3*blur)-dy,radius))/blur),2):0;
                double alpha=rim?0:cover;
                if(s.Key&&alpha>0){
                    double blue=data[k]-key.B,green=data[k+1]-key.G,red=data[k+2]-key.R;
                    double dist=Math.Sqrt((blue*blue+green*green+red*red)/3)/255;
                    alpha*=s.Soft==0?(dist>s.Tolerance*.01?1:0):Unit((dist-s.Tolerance*.01)/(s.Soft*.01));
                }
                double baseAlpha=alpha*(1-edge-shadow);
                double a=edge+shadow+baseAlpha;
                if(a>0){
                    data[k]=(byte)Math.Clamp((ink.B*edge+data[k]*baseAlpha)/a,0,255);
                    data[k+1]=(byte)Math.Clamp((ink.G*edge+data[k+1]*baseAlpha)/a,0,255);
                    data[k+2]=(byte)Math.Clamp((ink.R*edge+data[k+2]*baseAlpha)/a,0,255);
                }
                data[k+3]=(byte)Math.Round(255*a);
            }
        });
        var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,data,w*4);result.Freeze();return result;
    }
}

