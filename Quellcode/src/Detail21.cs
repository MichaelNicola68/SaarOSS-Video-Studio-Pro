using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    // Example-based 2x reconstruction. Fit a small quantized regression table per source.
    internal sealed class Detail21 {
        readonly float[] predictions=new float[4*17*17*9];
        readonly int[] samples=new int[4*17*17*9];
        static int Bin(int x)=>Clamp(8+x/5,0,16);
        static int Bucket(int phase,int gx,int gy,int curvature)=>(((phase*17+Bin(gx))*17+Bin(gy))*9+Clamp(4+curvature/7,0,8));
        internal Detail21(byte[] image,int w,int h){
            int Y(int k)=>(image[4*k]+image[4*k+1]*2+image[4*k+2]+2)>>2;
            for(int offset=0;offset<4;offset++){
                int dx=offset&1,dy=offset>>1,n=(w-dx)/2,m=(h-dy)/2;
                var small=new int[n*m];
                for(int y=0;y<m;y++)for(int x=0;x<n;x++){
                    int k=2*x+dx+(2*y+dy)*w;
                    small[x+y*n]=(Y(k)+Y(k+1)+Y(k+w)+Y(k+w+1)+2)>>2;
                }
                for(int y=1;y<m-1;y++)for(int x=1;x<n-1;x++){
                    int j=y*n+x,mid=small[j],gx=small[j+1]-small[j-1],gy=small[j+n]-small[j-n],d=mid*4-small[j-1]-small[j+1]-small[j-n]-small[j+n];
                    for(int phase=0;phase<4;phase++){
                        int u=phase&1,v=phase>>1,s=u*2-1,t=(v*2-1)*n;
                        int k=2*x+dx+u+(2*y+dy+v)*w;
                        var estimate=(9*mid+3*small[j+s]+3*small[j+t]+small[j+s+t]+8)>>4;
                        int id=Bucket(phase,gx,gy,d);
                        predictions[id]+=Clamp(Y(k)-estimate,-24,24);samples[id]++;
                    }
                }
            }
            for(int i=0;i<samples.Length;i++)predictions[i]=Clamp(predictions[i]/(samples[i]+12),-12,12);
        }
        internal void Refine(byte[] enlarged,int w,int h,CancellationToken ct){
            var luma=new byte[w*h];Buffer.BlockCopy(enlarged,0,luma,0,luma.Length);
            Parallel.For(2,h-2,new ParallelOptions{CancellationToken=ct,MaxDegreeOfParallelism=Max(1,Environment.ProcessorCount/2)},y=>{
                for(int x=2;x<w-2;x++){
                    int j=y*w+x,a=luma[j],gx=luma[j+2]-luma[j-2],gy=luma[j+w*2]-luma[j-w*2];
                    int id=Bucket((x&1)+2*(y&1),gx,gy,a*4-luma[j+2]-luma[j-2]-luma[j+2*w]-luma[j-2*w]);
                    enlarged[j]=(byte)Clamp(a+(int)MathF.Round(predictions[id]),0,255);
                }
            });
        }
    }
    static async Task Learned21(Clip c,string output,Detail21 detail,bool clean,int fps,CancellationToken ct,Action<int> onFrame){
        int width=c.Media.Width*2,height=c.Media.Height*2;
        if(!Engine.Local(output)||File.Exists(output)||width>7680||height>4320)throw new IOException("Neue lokale MP4 wählen. Maximal 7680 × 4320 nach der Verdopplung.");
        string tmp=Path.Combine(Path.GetDirectoryName(output)!,".lernen-"+Guid.NewGuid().ToString("N")+".mp4");
        try{
            var inputArgs=Engine.Input(c);
            var filter=$"fps={fps},"+(clean?"hqdn3d=3:2:4:3,":"")+$"scale={width}:{height}:flags=bilinear,format=yuv420p";
            using var input=new Pipe(["-nostdin","-v","error",..inputArgs,"-an","-vf",filter,"-f","rawvideo","pipe:1"],ct);
            var spec=new System.Diagnostics.ProcessStartInfo(Engine.Tool("ffmpeg")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true};
            List<string> args=["-v","error","-nostdin","-n","-f","rawvideo","-pix_fmt","yuv420p","-video_size",$"{width}x{height}","-framerate",fps.ToString(),"-i","pipe:0"];
            if(c.Media.Audio)args.AddRange([..Engine.Input(c),"-map","0:v:0","-map","1:a:0","-c:a","aac","-b:a","192k"]);
            args.AddRange(["-c:v","h264_nvenc","-preset","p5","-cq","17","-b:v","0",tmp]);
            foreach(string item in Engine.Encode251(args))spec.ArgumentList.Add(item);
            using var proc=System.Diagnostics.Process.Start(spec)??throw new IOException("Encoder fehlt.");
            var errors=proc.StandardError.ReadToEndAsync();
            void Stop(){try{if(!proc.HasExited)proc.Kill(true);}catch{}}
            using var stop=ct.Register(Stop);
            try{
                byte[] frame=new byte[width*height*3/2];int count=0;
                using(var writer=proc.StandardInput.BaseStream){
                    while(await input.Stream.ReadAsync(frame.AsMemory(0,1),ct)>0){
                        await input.Stream.ReadExactlyAsync(frame.AsMemory(1),ct);detail.Refine(frame,width,height,ct);
                        await writer.WriteAsync(frame,ct);if(++count%5==0)onFrame(count);
                    }
                }
                await input.Process.WaitForExitAsync(ct);await proc.WaitForExitAsync(ct);ct.ThrowIfCancellationRequested();
                if(input.Process.ExitCode!=0||proc.ExitCode!=0||count==0)throw new IOException("Bildberechnung abgebrochen. "+await input.Errors+await errors);
                File.Move(tmp,output,false);
            }catch{Stop();await proc.WaitForExitAsync();ct.ThrowIfCancellationRequested();throw;}
        }finally{Engine.Clean(tmp);}
    }
}
