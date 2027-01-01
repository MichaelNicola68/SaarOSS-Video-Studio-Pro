using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using NAudio.Wave;
namespace Studio;

public partial class Editor
{
    Source? previewSource;
    Clip? Viewing=>whole&&previewSource!=null?new Clip(previewSource,0,previewSource.Duration):Current;
    CancellationTokenSource? playJob;
    void ToggleVideo(object s,MouseButtonEventArgs e)=>Play(s,e);
    void Pause(){
        replayDelay.Stop();playing=false;ResetMeters();ShowCorners();
        playJob?.Cancel();playJob=null;
        PlayBtn.Content="▶";
    }
    void BackFrame(object s,RoutedEventArgs e){Pause();Seek.Value=Math.Max(Seek.Minimum,Seek.Value-1d/state.Fps);}
    void NextFrame(object s,RoutedEventArgs e){Pause();Seek.Value=Math.Min(Seek.Maximum,Seek.Value+1d/state.Fps);}
    void SeekChanged(object s,RoutedPropertyChangedEventArgs<double> e){
        if(sync)return;
        Pause();Position();ShowStill();
    }
    void Play(object s,RoutedEventArgs e){
        replayDelay.Stop();if(Viewing is not Clip c)return;
        if(playing){Pause();ShowStill();return;}
        if(Seek.Value>=Seek.Maximum-.04){
            if(!whole&&index+1<Clips.Length){Jump(ClipStart(index+1));c=Current!;}
            else if(!whole&&Clips.Length>1){Jump(0);c=Current!;}
            else Seek.Value=Seek.Minimum;
        }
        stillJob?.Cancel();playing=true;ShowCorners();PlayBtn.Content="Ⅱ";
        Note(whole?"Projektvorschau mit Übergängen und Effekten.":"Durchlaufende Vorschau mit Übergängen. Für Bewegung im Zweitvideo die Projektvorschau wählen.");
        var op=playJob=new();
        var cut=c with{Start=Seek.Value};
        _=PlayFrames(cut,op);
    }
    internal sealed class Pipe:IDisposable {
        public readonly Process Process;
        public Stream Stream=>Process.StandardOutput.BaseStream;
        public readonly Task<string> Errors;
        readonly CancellationTokenRegistration stop;
        readonly string? script;
        public Pipe(string[] args,CancellationToken ct){
            args=Engine.Encode251(args);
            var info=new ProcessStartInfo(Engine.Tool("ffmpeg")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
            try{
                for(int i=0;i<args.Length;i++){
                    if(args[i] is "-vf" or "-filter_complex" && args[i+1].Length>12000){
                        script=Path.Combine(Engine.Work25,"svs-motion-"+Guid.NewGuid().ToString("N")+".txt");
                        info.ArgumentList.Add(Engine.FilterOption(args[i]=="-vf"?"-filter_script:v":"-filter_complex_script",info.FileName));
                        File.WriteAllText(script,args[++i],new System.Text.UTF8Encoding(false));info.ArgumentList.Add(script);
                    }else info.ArgumentList.Add(args[i]);
                }
                Process=Process.Start(info)!;
            }catch{if(script!=null)Engine.Clean(script);throw;}
            Errors=Process.StandardError.ReadToEndAsync();
            stop=ct.Register(Kill);
        }
        void Kill(){try{if(!Process.HasExited)Process.Kill();}catch{}}
        public void Dispose(){stop.Dispose();Kill();if(script!=null){try{Process.WaitForExit(1200);}catch{}Engine.Clean(script);}Process.Dispose();}
    }
    async Task PlayFrames(Clip c,CancellationTokenSource op){
        var ct=op.Token;
        try{
            if(!whole&&Quality.SelectedIndex<3)c=OfflineView(c);
            int edge=PreviewEdge;
            var source=state;double mixFrom=ProjectTime;
            var timeline=!whole&&(Clips.Length>1||Lanes.Any(l=>Engine.HasSound(l)&&!l.Hidden))?(Quality.SelectedIndex>=3?state:OfflineView(state)):null;
            var flow=timeline==null?null:Engine.StreamPreview(timeline,mixFrom,edge,true);
            bool rolling=flow!=null&&flow.Last+1<Clips.Length&&!Clips.Any(x=>x.Transition is (>=21 and <=30) or >=51);
            double mixTo=rolling?Duration:flow?.Stop??Duration;
            double scale=Math.Min(1,(double)PreviewEdge/Math.Max(Engine.ViewWidth(c),c.Media.Height));
            int w=Math.Max(2,(int)(Engine.ViewWidth(c)*scale/2)*2),h=Math.Max(2,(int)(c.Media.Height*scale/2)*2);
            if(flow!=null){w=flow.Width;h=flow.Height;}
            WriteableBitmap frame=new(w,h,96,96,PixelFormats.Bgra32,null);
            var area=new Int32Rect(0,0,w,h);
            string resize=edge==960?":flags=lanczos":"";var vf=Engine.Filter(c);const int fps=30;
            await Task.Run(async ()=>{
                string[] videoArgs=flow?.Video??["-nostdin","-v","error",..Engine.PreviewInput222(c,true),"-an","-vf",$"fps={fps},{Engine.PlaybackMotion271(c,fps,h)}scale={w}:{h}{resize},{Engine.PixelArea(c,0,w)}"+(vf==""?"":vf+",")+"format=bgra","-f","rawvideo","pipe:1"];
                bool planar=(flow?.Phases.Length is null or 0)&&Pixels271.Use(w,h);
                bool useQueue=rolling||videoArgs.Contains("-hwaccel")||w*h>=900000;
                int bytes=planar?w*h*3/2:w*h*4*(flow?.Phases.Length>0?2:1);
                await using var queue=useQueue?new PlaybackSeries271(rolling?timeline:null,flow,edge,videoArgs,bytes,planar,ct):null;
                using var video=useQueue?null:new Pipe(videoArgs,ct);
                using var pcm=new LiveMix(source,mixFrom,mixTo);
                var phases=flow?.Phases??[];byte[] buffer=useQueue?[]:new byte[bytes];var frameOut=planar||phases.Length>0?new byte[w*h*4]:Array.Empty<byte>();
                var sound=new BufferedWaveProvider(new WaveFormat(48000,16,2)){BufferDuration=TimeSpan.FromSeconds(2)};
                using var output=pcm.Available?OpenPreviewSound222(sound):null;
                if(pcm.Available&&output==null)await Dispatcher.InvokeAsync(()=>{if(playJob==op)Note("Kein Wiedergabegerät für die Tonvorschau.");});
                var stopped=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                bool outputStarted=false;
                if(output!=null)output.PlaybackStopped+=(_,_)=>stopped.TrySetResult();
                var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                async Task Pump(){
                    if(output==null)return;
                    try{
                        byte[] samples=new byte[3840];int ticks=0;
                        while(!ct.IsCancellationRequested){
                            while(sound.BufferedBytes>15360)await Task.Delay(6,ct);
                            int n=await pcm.Read(audition??state,samples,ct);
                            if(n==0)break;
                            sound.AddSamples(samples,0,n);
                            if(sound.BufferedBytes>=11520)started.TrySetResult();
                            if(++ticks%3==0||n<samples.Length){
                                var peaks=new Dictionary<int,float>(pcm.Peaks);pcm.Peaks.Clear();
                                _=Dispatcher.BeginInvoke(()=>{if(playJob==op&&!ct.IsCancellationRequested)ShowMeters(peaks);});
                            }
                        }
                        
                    }catch(Exception e)when(!ct.IsCancellationRequested){
                        await Dispatcher.InvokeAsync(()=>{if(!ct.IsCancellationRequested)Note("Tonvorschau nicht verfügbar · "+e.Message);});
                    }finally{started.TrySetResult();}
                }

                using var cadence=new PreviewClock222();
                var audio=Pump();
                var clock=new Stopwatch();int i=0;double lastShown=-1;
                bool completed=false;
                try{
                    while(!ct.IsCancellationRequested){
                        if(queue!=null){
                            var next=await queue.Next(ct);
                            if(next==null)break;
                            buffer=next;
                            if(i==0&&videoArgs.Contains("-hwaccel"))await Dispatcher.InvokeAsync(()=>{
                                if(playJob==op&&!ct.IsCancellationRequested&&(!pcm.Available||output!=null))
                                    Note(queue.Accelerated?"AV1   ·   Grafikbeschleunigung aktiv   ·   D3D11VA":"AV1   ·   Standarddecoder aktiv. Bei Ruckeln unter Studio → Proxys für große V1-Videos erstellen.");
                            });
                        }else{
                            int n=await video!.Stream.ReadAtLeastAsync(buffer,buffer.Length,false,ct);
                            if(n<buffer.Length)break;
                        }
                        if(i==0){
                            if(output!=null){
                                await started.Task.WaitAsync(ct);
                                if(sound.BufferedBytes>0)try{output.Play();outputStarted=true;}catch(Exception){await Dispatcher.InvokeAsync(()=>Note("Kein Wiedergabegerät für die Tonvorschau."));}
                            }
                            clock.Start();
                        }
                        double t=queue?.Time??(double)i/fps;i++;
                        double wait=t-clock.Elapsed.TotalSeconds;
                        if(wait>.001&&cadence?.Wait(wait)!=true)await Task.Delay(TimeSpan.FromSeconds(wait),ct);
                        // Drop only superseded frames. A slow decoder still presents fresh frames as they arrive.
                        if(wait<-.045&&queue?.Buffered271==true&&clock.Elapsed.TotalSeconds-lastShown<.025)continue;
                        lastShown=clock.Elapsed.TotalSeconds;
                        if(planar)Pixels271.Convert(buffer,frameOut,w,h);
                        var shown=planar?frameOut:phases.Length>0?Engine.Frame(buffer,frameOut,w,h,t,phases):buffer;
                        await Dispatcher.InvokeAsync(()=>{
                            if(ct.IsCancellationRequested)return;
                            frame.WritePixels(area,shown,w*4,0);Still.Source=frame;if(Testing)measure271?.Invoke(w,t);
                            if(flow!=null)ShowFlowTime(flow.Start+t,queue?.Last??flow.Last);
                            else{sync=true;Seek.Value=Math.Min(Seek.Maximum,c.Start+t);sync=false;Position();}
                        });
                    }
                    ct.ThrowIfCancellationRequested();
                    if(video!=null){
                        await video.Process.WaitForExitAsync(ct);
                        if(video.Process.ExitCode!=0||i==0)throw new IOException("Keine Vorschau möglich. "+await video.Errors);
                    }
                    await Task.Delay(32,ct);completed=true;
                }finally{
                    if(completed&&!ct.IsCancellationRequested)await Dispatcher.InvokeAsync(()=>{if(playJob==op){
                        if(!rolling&&flow!=null&&flow.Last+1<Clips.Length&&source.Clips.Length==Clips.Length){
                            Pause();Jump(flow.Stop);Play(this,new());
                        }else{
                            if(flow!=null)ShowFlowTime(mixTo,queue?.Last??flow.Last);
                            sync=true;Seek.Value=Seek.Maximum;sync=false;Position();Pause();
                        }
                    }});
                    op.Cancel();
                    try{await audio;}catch(OperationCanceledException){}
                    if(output!=null&&outputStarted){
                        output.Stop();
                        await Task.WhenAny(stopped.Task,Task.Delay(500));
                    }
                }
            });
        }catch(OperationCanceledException){}
        catch(Exception e){if(Testing)playbackFault222=e;if(playJob==op||playJob==null&&!quitting)Note("Vorschau · "+e.Message);}
        finally{if(playJob==op)Pause();op.Dispose();}
    }
}
