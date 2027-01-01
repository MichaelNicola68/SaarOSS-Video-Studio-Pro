using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;
namespace Studio;
public partial class MotionDesk {
    CancellationTokenSource? run;
    bool ticking;
    sealed class PreviewFeed:IDisposable {
        const int Fps=20;
        readonly Editor.Pipe pipe;
        readonly int width,height;
        readonly byte[] data;
        public PreviewFeed(Clip c,bool original,CancellationToken cancel){
            var v=original?new Clip(c.Media,c.Start,c.End):c;
            (width,height)=MotionCanvas.Size(Engine.ViewWidth(v),v.Media.Height,900);
            string look=Engine.Filter(v);
            string filter=$"fps={Fps},"+Engine.Motion(v,Fps,height)+$"scale={width}:{height},"+Engine.PixelArea(v,0,width)+(look==""?"":look+",")+"format=bgra,tpad=stop_mode=clone:stop_duration=0.25";
            pipe=new(["-nostdin","-v","error",..Engine.Input(v),"-an","-vf",filter,"-f","rawvideo","pipe:1"],cancel);
            data=new byte[4*width*height];
        }
        public async Task<BitmapSource> Read(CancellationToken ct){
            await pipe.Stream.ReadExactlyAsync(data,ct);ct.ThrowIfCancellationRequested();
            var img=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,data,width*4);
            img.Freeze();return img;
        }
        public void Dispose()=>pipe.Dispose();
    }
    void Stop(){
        if(run==null)return;
        run.Cancel();run=null;Play.Content="▷   Bewegung";
        if(!closed){Paint();LoadStill();}
    }
    async void Run(object s,RoutedEventArgs e){
        if(run!=null){Stop();return;}
        if(mode!=""||scan!=null)return;
        if(T>=Scrub.Maximum-.05)Scrub.Value=0;
        var job=run=new();var ct=job.Token;
        loading?.Cancel();generation++;
        var (clip,t)=MainHere();
        double begin=T,end=Min(Scrub.Maximum,T+clip.End-t);
        if(!Camera){
            double next=starts.FirstOrDefault(x=>x>ProjectTime+.001,double.MaxValue);
            end=Min(end,next-start);
        }
        Play.Content="Ⅱ   Pause";
        try{
            using var back=new PreviewFeed(clip with{Start=t,End=Min(clip.End,t+end-begin)},Camera,ct);
            using var video=!Camera&&L.Kind=="Video"?new PreviewFeed(new Clip(L.Input!,L.Offset+T,L.Offset+end),true,ct):null;
            var watch=new System.Diagnostics.Stopwatch();
            for(int i=0;begin+i/20d<end;i++){
                var bg=await back.Read(ct);
                var fg=video==null?source:await video.Read(ct);
                if(!watch.IsRunning)watch.Start();
                int delay=(int)(i*50-watch.Elapsed.TotalMilliseconds);
                if(delay>0)await Task.Delay(delay,ct);
                ct.ThrowIfCancellationRequested();
                Back.Source=bg;source=fg;
                ticking=true;
                try{if(i==0)Paint();else Scrub.Value=begin+i/20d;}finally{ticking=false;}
            }
        }catch(OperationCanceledException){}
        catch(Exception ex){if(!ct.IsCancellationRequested)Status.Text="Bewegungsvorschau unterbrochen. "+ex.Message;}
        finally{if(run==job)Stop();job.Dispose();}
    }
}
