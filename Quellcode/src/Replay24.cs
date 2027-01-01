using System.Diagnostics;
using System.Text.RegularExpressions;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using static System.Math;
namespace Studio;

// Position PCM on the same monotonic time line as desktop frames. One independent buffer per selected source.
internal sealed class RingSound24 : IDisposable {
    readonly object gate=new();
    readonly WaveFormat format;
    readonly byte[] ring;
    readonly MMDevice? endpoint;
    readonly WasapiCapture? input;
    long head;
    bool closed;
    internal volatile string? Error;
    internal RingSound24(SoundDevice d,TakeClock clock,int seconds){
        
        try{
            if(d.TestSilence)format=new WaveFormat(48000,16,2);
            else{
                using var access=new MMDeviceEnumerator();endpoint=access.GetDevice(d.Id);
                input=d.Loop?new WasapiLoopbackCapture(endpoint):new WasapiCapture(endpoint,false,50);format=input.WaveFormat;
            }
            long bytes=(long)(seconds+18)*format.AverageBytesPerSecond;
            if(bytes>320_000_000)throw new IOException("Bitte ein Stereo-Ausgabegerät oder kürzere Pufferdauer wählen.");
            ring=new byte[bytes];
            if(input!=null){
                input.DataAvailable+=(_,e)=>{try{Write(e.Buffer,e.BytesRecorded,clock.Now);}catch{Error=d.Loop?"Systemton unterbrochen.":"Mikrofon unterbrochen.";}};
                input.RecordingStopped+=(_,e)=>{if(!closed)Error="Audiogerät getrennt.";};
                input.StartRecording();
            }
        }catch{input?.Dispose();endpoint?.Dispose();throw;}
    }
    long Pos(double t)=>Max(0,(long)Round(t*format.SampleRate))*format.BlockAlign;
    void Pad(long end){
        if(end-head>=ring.Length)head=end-ring.Length;
        while(head<end){int i=(int)(head%ring.Length),len=(int)Min(end-head,ring.Length-i);Array.Clear(ring,i,len);head+=len;}
    }
    internal void Write(byte[] data,int size,double now){
        lock(gate){
            if(closed)return;
            long start=Pos(now)-size;
            if(start-head>format.AverageBytesPerSecond*.045||head==0)Pad(start);
            int k=0;
            while(k<size){int i=(int)(head%ring.Length),count=Min(size-k,ring.Length-i);Buffer.BlockCopy(data,k,ring,i,count);head+=count;k+=count;}
        }
    }
    internal void Extract(string file,double start,double duration){
        var from=Pos(start);var data=new byte[checked((int)Pos(duration))];
        lock(gate){
            if(from<head-ring.Length)throw new IOException("Tonpuffer abgelaufen. Bitte erneut sichern.");
            int k=0;
            while(k<data.Length&&from+k<head){
                int i=(int)((from+k)%ring.Length),count=(int)Min(head-from-k,Min(data.Length-k,ring.Length-i));
                Buffer.BlockCopy(ring,i,data,k,count);k+=count;
            }
        }
        using var wav=new WaveFileWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write),format);
        wav.Write(data,0,data.Length);
    }
    public void Dispose(){
        lock(gate){if(closed)return;closed=true;Array.Clear(ring);}
        try{input?.StopRecording();}finally{input?.Dispose();endpoint?.Dispose();}
    }
}

internal sealed class Replay24 {
    record Part(string Name,double Start,double End,long Bytes);
    readonly List<Part> parts=[];
    readonly object gate=new();
    readonly TakeClock clock=new();
    readonly CaptureSource source;
    readonly string folder,cache;
    readonly int seconds,fps;
    readonly CancellationTokenSource stop=new();
    readonly SemaphoreSlim writer=new(1,1);
    Process? proc;
    Microsoft.Win32.SafeHandles.SafeFileHandle? job;
    RingSound24? audio,mic;
    readonly Options25 profile;
    double cpuAt,cpuSeconds;
    volatile string metrics="Warte auf erste Bilder …";
    internal string Metrics=>metrics;
    internal static long Recommended(int duration,int rate,int tracks){
        long high=rate==0?65:rate;
        return 600_000_000L+3L*(duration+6)*high*125_000L+tracks*(long)duration*400_000;
    }
    void Measure(Process p){
        double now=clock.Now,used=p.TotalProcessorTime.TotalSeconds;
        double percent=100*Max(0,used-cpuSeconds)/Max(.001,now-cpuAt)/Environment.ProcessorCount;
        cpuAt=now;cpuSeconds=used;
        Part[] recent;lock(gate)recent=parts.ToArray();
        if(recent.Length==0)return;
        long bytes=recent.Sum(s=>s.Bytes);
        double span=Max(.1,recent[^1].End-recent[0].Start);
        metrics=$"CPU Aufnahme  {percent:0.#} %    ·    Puffer  {bytes/1e6:0} MB    ·    Video  {8*bytes/1e6/span:0.0} Mbit/s    ·    Frei  {Options25.Display(Options25.Free(folder))}";
    }
    Task? reader,log;
    double offset,last;
    volatile string? error;
    volatile bool closing;
    int number;
    readonly HashSet<Part> pinned=new();
    public string Cache=>cache;
    internal double Available{get{lock(gate)return parts.Count==0?0:Min(seconds,parts[^1].End-parts[0].Start);}}
    internal string? Error=>error??audio?.Error??mic?.Error;
    public Replay24(CaptureSource monitor,string parent,int length,int rate,Options25? config=null){
        profile=config??new();profile.Validate();
        if(monitor.Kind is not ("Monitor" or "Test")||!Engine.Local(parent)||!Directory.Exists(parent)||parent.Length>178)
            throw new IOException("Bitte lokalen Zielordner mit kurzem Pfad und einen Monitor wählen.");
        if(length is not (30 or 60 or 120 or 180 or 300)&&!(monitor.Kind=="Test"&&length==4)||rate is not (30 or 60))throw new IOException("Ungültige Replay-Einstellung.");
        source=monitor;seconds=length;fps=rate;folder=Path.GetFullPath(parent);
        cache=Path.Combine(folder,".SaarOSS-Puffer-"+Guid.NewGuid().ToString("N"));
    }
    internal void Start(SoundDevice? device,SoundDevice? microphone=null){
        if(proc!=null||closing)throw new IOException("Replay wurde bereits gestartet.");
        if(device is {Loop:false}||microphone is {Loop:true})throw new IOException("Tonquelle prüfen.");
        long need=source.Kind=="Test"?600_000_000:Recommended(seconds,profile.Mbit,(device!=null?1:0)+(microphone!=null?1:0));
        if(Options25.Free(folder)<need)throw new IOException("Puffer und Speicherung benötigen etwa "+Options25.Display(need)+". Bitte einen größeren Zielordner oder kürzere Dauer wählen.");
        string scale=profile.Width>0&&source.Box!.Width>profile.Width?$",scale={profile.Width}:-2:flags=fast_bilinear":"";
        string[] quality=profile.Mbit==0?["-rc","vbr","-cq",profile.Cq.ToString(),"-b:v","0","-maxrate","65M","-bufsize","65M"]:
            ["-rc","cbr","-b:v",profile.Mbit+"M","-maxrate",profile.Mbit+"M","-bufsize",profile.Mbit+"M"];
        var psi=new ProcessStartInfo(Engine.Tool("ffmpeg")){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=cache,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        // Every segment starts with a keyframe. The CSV pipe announces only closed segments.
        string[] args=["-n","-hide_banner","-nostats","-loglevel","info",..source.Input(fps,false,""),
            "-map","0:v:0","-an","-vf",$"setpts=PTS-STARTPTS,fps={fps}{scale},format=yuv420p","-c:v","hevc_nvenc","-preset","p3","-tune","ll",..quality,"-g",(fps*2).ToString(),"-bf","0",
            "-f","segment","-segment_time","2","-segment_list_type","csv","-segment_list","pipe:1","-reset_timestamps","1","teil%08d.mkv"];
        foreach(var a in Engine.Encode251(args))psi.ArgumentList.Add(a);
        Directory.CreateDirectory(cache);
        if(device!=null)audio=new(device,clock,seconds);
        if(microphone!=null)mic=new(microphone,clock,seconds);
        offset=last=clock.Now;
        proc=Process.Start(psi)??throw new IOException("FFmpeg-Start fehlgeschlagen.");
        job=CaptureLifetime.Attach(proc);
        if(job==null){proc.Kill();throw new IOException("Windows konnte das sichere Beenden der Aufnahme nicht gewährleisten.");}
        log=Log(proc);reader=Read(proc);_=Guard();
    }
    async Task Log(Process p){
        try{
            while(await p.StandardError.ReadLineAsync().ConfigureAwait(false) is string s){
                var m=Regex.Match(s,@"\bstart:\s*(\d+\.\d+)");
                if(m.Success&&double.TryParse(m.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double t)&&t>=clock.Epoch&&t-clock.Epoch<clock.Now+1)
                    Volatile.Write(ref offset,t-clock.Epoch);
            }
        }catch{if(!closing)Fail("Aufnahmeprozess unterbrochen.");}
    }
    void Fail(string why){
        if(closing)return;
        error??=why;stop.Cancel();
        try{if(proc is {HasExited:false})proc.Kill(true);}catch{}
    }
    async Task Guard(){
        try{
            while(!closing){
                await Task.Delay(1100,stop.Token).ConfigureAwait(false);
                if(new DriveInfo(folder[..3]).AvailableFreeSpace<350_000_000)throw new IOException("Wenig Speicherplatz. Replay wurde angehalten.");
                if(clock.Now-Volatile.Read(ref last)>12)throw new IOException("Keine neuen Bilder. Monitor und HEVC-Encoder prüfen.");
                if((audio?.Error??mic?.Error) is {} e)throw new IOException(e);
                if(source.Kind=="Monitor"&&!CaptureDevices.Monitors().Any(m=>m.Handle==source.Handle&&m.Box==source.Box))throw new IOException("Monitoranordnung geändert.");
            }
        }catch(OperationCanceledException){}catch(Exception e){Fail(e.Message);}
    }
    async Task Read(Process p){
        try{
            while(await p.StandardOutput.ReadLineAsync().ConfigureAwait(false) is string line){
                if(closing)return;
                var a=line.Split(',');
                if(a.Length!=3||a[0]!=$"teil{number++:00000000}.mkv")throw new IOException("Ungültige Pufferfolge.");
                var piece=new Part(a[0],double.Parse(a[1],CultureInfo.InvariantCulture),double.Parse(a[2],CultureInfo.InvariantCulture),new FileInfo(Path.Combine(cache,a[0])).Length);
                lock(gate){
                    parts.Add(piece);
                    while(parts.Count>seconds/2+2){
                        if(!pinned.Contains(parts[0]))File.Delete(Path.Combine(cache,parts[0].Name));
                        parts.RemoveAt(0);
                    }
                }
                Volatile.Write(ref last,clock.Now);
                try{Measure(p);}catch{metrics="Messwerte kurzzeitig nicht verfügbar.";}
            }
            if(!closing)Fail("Aufnahme gestoppt. Monitor, HEVC-Encoder und freien Speicher prüfen.");
        }catch(Exception e){if(!closing)Fail(e.Message);}
    }

    internal async Task<Source> Save(){
        if(closing||!writer.Wait(0))throw new IOException("Speicherung läuft bereits.");
        try{
            double hit=clock.Now-Volatile.Read(ref offset);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(180));var ct=timeout.Token;
            double end=0;
            for(int i=0;i<45;i++){
                lock(gate)end=parts.Count==0?0:parts[^1].End;
                if(end>=hit-.02)break;
                await Task.Delay(100,ct).ConfigureAwait(false);
            }
            if(end<2||end<hit-1)throw new IOException("Videopuffer noch nicht bereit. Bitte erneut versuchen.");
            var uid=Guid.NewGuid().ToString("N")[..10];
            string final=Path.Combine(folder,"SaarOSS-Replay-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+uid+".mp4");
            string output=Path.Combine(cache,"clip.mp4");
            return await Task.Run(async ()=>{
                try{
                    Part[] chosen;
                    lock(gate){
                        chosen=parts.Where(p=>p.Start<end&&p.End>end-seconds+.001).ToArray();
                        if(chosen.Length==0)throw new IOException("Noch kein Replay verfügbar.");
                        // Closed segments are immutable. Retain them until muxing finishes, even during rollover.
                        pinned.UnionWith(chosen);
                    }
                    double length=Min(end,hit)-chosen[0].Start;
                    if(length<.1)throw new IOException("Puffer ist noch leer.");
                    File.WriteAllLines(Path.Combine(cache,"teile.txt"),chosen.Select(p=>"file "+p.Name),System.Text.Encoding.ASCII);
                    var soundInputs=new List<string>();
                    var soundMaps=new List<string>{"-map","0:v:0"};
                    int tracks=0;
                    void Sound(RingSound24? ring,string wav,string label){
                        if(ring==null)return;
                        ring.Extract(Path.Combine(cache,wav),Volatile.Read(ref offset)+chosen[0].Start,length);
                        soundInputs.AddRange(["-i",wav]);
                        soundMaps.AddRange(["-map",$"{tracks+1}:a:0",$"-metadata:s:a:{tracks}","handler_name="+label]);
                        tracks++;
                    }
                    Sound(audio,"mix.wav","Systemton");Sound(mic,"mic.wav","Mikrofon");
                    ct.ThrowIfCancellationRequested();
                    string[] sound=tracks==0?["-map","0:v:0","-an"]:[..soundInputs,..soundMaps,"-c:a","aac","-ac","2","-b:a","192k"];
                    await Engine.Run("ffmpeg",["-nostdin","-v","error","-n","-protocol_whitelist","file","-f","concat","-safe","1","-i","teile.txt",..sound,"-c:v","copy","-tag:v","hvc1","-t",Engine.N(length),"-movflags","+faststart","clip.mp4"],ct,null,cache);
                    var check=await Engine.Probe(output,ct);
                    if(Abs(check.Duration-length)>.3||check.Tracks22!=tracks)throw new IOException("Länge oder Ton des Replays stimmt nicht.");
                    ct.ThrowIfCancellationRequested();File.Move(output,final,false);
                    return check with{Path=final};
                }finally{
                    Part[] expired;
                    lock(gate){
                        expired=pinned.Except(parts).ToArray();
                        pinned.Clear();
                    }
                    foreach(var segment in expired)Engine.Clean(Path.Combine(cache,segment.Name));
                    foreach(var name in Directory.GetFiles(cache).Where(f=>Regex.IsMatch(Path.GetFileName(f),@"^(fixteil\d{8}\.mkv|teile\.txt|mix\.wav|mic\.wav|clip\.mp4)$")))
                        File.Delete(name);
                }
            },ct).ConfigureAwait(false);

        }finally{writer.Release();}
    }
    public async Task Stop(){
        closing=true;stop.Cancel();
        try{
            if(proc is {} p){
                try{if(!p.HasExited){p.StandardInput.WriteLine("q");p.StandardInput.Flush();await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));}}
                catch{try{p.Kill(true);}catch{}}
                job?.Dispose();
                if(reader!=null)await reader;if(log!=null)await log;
                p.Dispose();
            }
        }finally{
            try{try{audio?.Dispose();}finally{mic?.Dispose();}}finally{
                await writer.WaitAsync();
                try{
                    if(Directory.Exists(cache)){
                        foreach(string f in Directory.GetFiles(cache))
                            if(Regex.IsMatch(Path.GetFileName(f),@"^(teil\d{8}\.mkv)$"))File.Delete(f);
                        Directory.Delete(cache,false);
                    }
                }finally{writer.Release();}
            }
        }
    }
}
