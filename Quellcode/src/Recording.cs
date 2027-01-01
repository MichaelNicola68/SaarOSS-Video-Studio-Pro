using System.Diagnostics;
using System.Text.RegularExpressions;
using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace Studio;

// All streams in one take share a monotonic time base. Video device timestamps
// are translated from FFmpeg wall time once, never from preview arrival order.
internal sealed class TakeClock{
    readonly Stopwatch watch=Stopwatch.StartNew();
    public readonly double Epoch=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()/1000d;
    public double Now=>watch.Elapsed.TotalSeconds;
}
internal sealed class RawSound:IDisposable{
    readonly WaveFileWriter writer;
    readonly WaveFormat format;
    readonly object gate=new();
    readonly byte[] zero=new byte[32768];
    double flushed;
    bool closed;
    public volatile float Peak;
    public RawSound(string file,WaveFormat format){
        this.format=format;
        writer=new WaveFileWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read),format);
    }
    void Pad(double until){
        long target=(long)Math.Round(Math.Max(0,until)*format.SampleRate)*format.BlockAlign;
        while(target>writer.Length)writer.Write(zero,0,(int)Math.Min(zero.Length,target-writer.Length));
    }
    public void Append(byte[] data,int size,double now){
        lock(gate){
            if(closed)return;
            if(writer.Length>3_800_000_000)throw new IOException("Die WAV-Datei erreicht ihre Größenbegrenzung. Bitte einen neuen Abschnitt beginnen.");
            double start=now-(double)size/format.AverageBytesPerSecond;
            if(writer.Length==0||start>writer.Length/(double)format.AverageBytesPerSecond+.105)Pad(start);
            writer.Write(data,0,size);
            if(now-flushed>=1){writer.Flush();flushed=now;}
            float peak=0;
            if(format.BitsPerSample==32&&format.Encoding==WaveFormatEncoding.IeeeFloat){
                for(int i=0;i+3<size;i+=4){float v=BitConverter.ToSingle(data,i);if(float.IsFinite(v))peak=Math.Max(peak,Math.Abs(v));}
            }else if(format.BitsPerSample==16)for(int i=0;i+1<size;i+=2)peak=Math.Max(peak,Math.Abs(BitConverter.ToInt16(data,i)/32768f));
            Peak=Math.Min(1,peak);
        }
    }
    public void FlushSilence(double time){
        lock(gate){
            if(closed)return;
            if(time*format.AverageBytesPerSecond>=3_800_000_000)throw new IOException("WAV-Datei zu groß. Bitte neuen Abschnitt beginnen.");
            if(writer.Length/(double)format.AverageBytesPerSecond+1<time){Pad(time-.4);writer.Flush();}
        }
    }
    public void Finish(double time){
        lock(gate){
            if(closed)return;
            closed=true;
            try{if(time*format.AverageBytesPerSecond<3_900_000_000)Pad(time);}
            finally{writer.Dispose();}
        }
    }
    public void Dispose()=>Finish(0);
}
internal sealed class RecordingSound(SoundDevice device,TakeClock clock,string file)
{
    readonly TaskCompletionSource stopped=new(TaskCreationOptions.RunContinuationsAsynchronously);
    WasapiCapture? input;
    MMDevice? endpoint;
    RawSound? store;
    volatile bool closing;
    volatile string? error;
    double last;
    internal string? Error=>error;
    internal float Peak=>clock.Now-Volatile.Read(ref last)<.35?store?.Peak??0:0;
    internal string FileName=>file;
    public void Heartbeat(){
        if(closing||error!=null)return;
        try{store?.FlushSilence(clock.Now);}catch(Exception e){error=e.Message;}
    }
    public void Start(){
        if(device.TestSilence){
            store=new(file,new WaveFormat(48000,16,2));return;
        }
        using var access=new MMDeviceEnumerator();
        endpoint=access.GetDevice(device.Id);
        input=device.Loop?new WasapiLoopbackCapture(endpoint):new WasapiCapture(endpoint,false,50);
        var format=input.WaveFormat;
        store=new(file,format);
        input.DataAvailable+=(_,e)=>{
            if(closing||error!=null)return;
            try{var time=clock.Now;store.Append(e.Buffer,e.BytesRecorded,time);Volatile.Write(ref last,time);}
            catch(Exception ex){error=ex.Message;}
        };
        input.RecordingStopped+=(_,e)=>{if(e.Exception!=null||!closing)error=e.Exception?.Message??"Tonquelle getrennt.";stopped.TrySetResult();};
        input.StartRecording();
    }
    internal void EndInput()=>closing=true;
    public async Task Stop(double end){
        closing=true;
        try{
            if(input!=null&&input.CaptureState!=CaptureState.Stopped){
                input.StopRecording();await stopped.Task.WaitAsync(TimeSpan.FromSeconds(4)).ConfigureAwait(false);
            }
        }finally{
            try{store?.Finish(end);}finally{input?.Dispose();endpoint?.Dispose();}
        }
    }
}
internal sealed class RecordingVideo(CaptureSource source,CaptureSetup options,TakeClock clock,string? path)
{
    internal const int Width=480,Height=270;
    readonly TaskCompletionSource ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
    Process? proc;
    Microsoft.Win32.SafeHandles.SafeFileHandle? lifetime;
    Task? reader,log;
    byte[]? frame;
    volatile string lastMessage="";
    volatile bool stopping;
    double lastTime;
    public double StartTime{get;private set;}
    public string? FileName=>path;
    public string Name=>source.ToString();
    public byte[]? Preview=>Interlocked.Exchange(ref frame,null);
    internal string? Problem{
        get{
            if(stopping||proc==null)return null;
            if(source.Phone is {Connected:false})return Name+" getrennt. Bitte neu koppeln.";
            if(proc.HasExited)return Failure();
            if(ready.Task.IsCompletedSuccessfully&&clock.Now-Volatile.Read(ref lastTime)>7)return Name+" liefert keine Bilder mehr.";
            return null;
        }
    }
    string Failure()=>Name+"   ·   "+(lastMessage.Length==0?"Gerät nicht verfügbar. Auflösung und Zugriff prüfen.":lastMessage);
    async Task Monitor(Process p){
        while(await p.StandardError.ReadLineAsync().ConfigureAwait(false) is string s){
            var m=Regex.Match(s,@"\bstart:\s*(\d+\.\d+)");
            if(source.Phone==null&&m.Success&&double.TryParse(m.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out var stamp)){
                double rel=stamp-clock.Epoch;
                if(rel>=-.3&&rel<=clock.Now+1)StartTime=Math.Max(0,rel);
            }
            if(s.Contains("error",StringComparison.OrdinalIgnoreCase)||s.Contains("failed",StringComparison.OrdinalIgnoreCase)||s.Contains("not found",StringComparison.OrdinalIgnoreCase)||s.Contains("cannot",StringComparison.OrdinalIgnoreCase)||s.Contains("could not",StringComparison.OrdinalIgnoreCase))
                lastMessage=s[..Math.Min(s.Length,165)];
        }
    }
    async Task Frames(Process p){
        try{
            while(true){
                byte[] data=new byte[Width*Height*3];
                if(await p.StandardOutput.BaseStream.ReadAtLeastAsync(data,data.Length,false).ConfigureAwait(false)!=data.Length)break;
                Interlocked.Exchange(ref frame,data);Volatile.Write(ref lastTime,clock.Now);ready.TrySetResult();
            }
        }catch(Exception e){lastMessage=e.Message;}
        finally{
            if(!ready.Task.IsCompleted){if(log!=null)await log.ConfigureAwait(false);ready.TrySetException(new IOException(Failure()));}
        }
    }
    readonly CancellationTokenSource cancelFeed=new();
    Task? feed;
    async Task Feed(PhoneLink phone,Process process,int fps){
        var token=cancelFeed.Token;
        phone.SetMode(path==null?3:4);
        try{
            var input=process.StandardInput.BaseStream;
            while(phone.Latest==null){
                if(!phone.Connected)throw new IOException("Handy getrennt.");
                await Task.Delay(6,token);
            }
            var first=phone.Latest??throw new IOException("Keine Handybilder.");
            StartTime=Math.Max(0,clock.Now-Stopwatch.GetElapsedTime(first.Timestamp).TotalSeconds);
            // Produce a fixed-rate stream against the same monotonic clock as screen and sound.
            // Reuse a frame if the phone is slower and skip stale frames in the network queue.
            for(long index=0;;index++){
                token.ThrowIfCancellationRequested();
                double wait=StartTime+index/(double)fps-clock.Now;
                if(wait>0)await Task.Delay(TimeSpan.FromSeconds(wait),token);
                var frame=phone.Latest;
                if(!phone.Connected||frame==null||Stopwatch.GetElapsedTime(frame.Timestamp).TotalSeconds>3)
                    throw new IOException("Verbindung zum Handy unterbrochen.");
                if(wait < -3)throw new IOException("Encoder zu langsam. HD ausschalten oder 30 Bilder/s wählen.");
                await input.WriteAsync(frame.Data,token);
            }
        }catch(OperationCanceledException)when(token.IsCancellationRequested){}
        catch(Exception ex){lastMessage=ex.Message;}
        finally{
            phone.SetMode(2);
            try{process.StandardInput.Close();}catch{}
        }
    }
    internal async Task Start(CancellationToken ct){
        var fps=source.Phone!=null&&path==null?8:options.Fps;
        string angle=source.Rotate?"hflip,vflip,":"";
        var args=new List<string>{"-hide_banner","-nostats","-v","info","-n","-filter_threads","3","-thread_queue_size","8"};
        args.AddRange(source.Input(fps,options.Pointer,options.CameraSize));
        if(path!=null){
            string encoder=source.Kind is "Kamera" or "Testkamera" or "Handy"?"h264_nvenc":"hevc_nvenc";
            args.AddRange(["-map","0:v:0","-an","-vf",$"{angle}setpts=PTS-STARTPTS,fps={fps},crop=trunc(iw/2)*2:trunc(ih/2)*2,format=yuv420p",
                "-c:v",encoder,"-preset","p3","-tune","ll","-rc","vbr","-cq","20","-b:v","0","-g",(fps*2).ToString(),"-bf","0","-cluster_time_limit","1000","-flush_packets","1","-f","matroska",path]);
        }
        args.AddRange(["-map","0:v:0","-an","-vf",$"{angle}setpts=PTS-STARTPTS,fps=4,scale={Width}:{Height}:force_original_aspect_ratio=decrease:flags=fast_bilinear,pad={Width}:{Height}:(ow-iw)/2:(oh-ih)/2,format=bgr24",
            "-c:v","rawvideo","-threads","1","-f","rawvideo","pipe:1"]);
        var psi=new ProcessStartInfo(Engine.Tool("ffmpeg")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in Engine.Encode251(args))psi.ArgumentList.Add(arg);
        ct.ThrowIfCancellationRequested();StartTime=clock.Now;
        proc=Process.Start(psi)??throw new IOException("Aufnahme konnte nicht gestartet werden.");
        lifetime=CaptureLifetime.Attach(proc);
        log=Monitor(proc);reader=Frames(proc);
        if(source.Phone is {} phone)feed=Task.Run(()=>Feed(phone,proc,fps));
        try{await ready.Task.WaitAsync(TimeSpan.FromSeconds(14),ct).ConfigureAwait(false);}
        catch(TimeoutException){throw new IOException(Name+" liefert keine Vorschau. Kamera freigeben oder Auflösung ändern.");}
    }
    internal async Task Stop(){
        stopping=true;
        if(proc is not {} p)return;
        try{
            if(!p.HasExited){
                if(source.Phone!=null){
                    cancelFeed.Cancel();
                    if(feed!=null){
                        try{await feed.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);}
                        catch(TimeoutException){
                            if(!p.HasExited)p.Kill();
                            throw new IOException("Handy-Encoder reagiert nicht. Aufnahmeordner prüfen.");
                        }
                    }
                }else try{await p.StandardInput.WriteLineAsync("q").ConfigureAwait(false);await p.StandardInput.FlushAsync().ConfigureAwait(false);}catch(IOException){}
                try{await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(7)).ConfigureAwait(false);}
                catch(TimeoutException){p.Kill();await p.WaitForExitAsync().ConfigureAwait(false);throw new IOException("Quelle antwortet nicht. Aufnahmeordner prüfen.");}
            }
            if(reader!=null)await reader.ConfigureAwait(false);
            if(log!=null)await log.ConfigureAwait(false);
            if(p.ExitCode!=0&&path!=null)throw new IOException(Failure());
        }finally{
            cancelFeed.Cancel();
            if(feed!=null)await feed.ConfigureAwait(false);
            cancelFeed.Dispose();
            try{if(!p.HasExited)p.Kill();}catch{}lifetime?.Dispose();p.Dispose();proc=null;
        }
    }
}
