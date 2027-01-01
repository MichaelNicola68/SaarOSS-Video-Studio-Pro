using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace Studio;

internal sealed record SmartTools(string FF,string Probe){
    // Nur bereits geprüfte statische Programme aus Smart Encoder 0.7.0 verwenden.
    static async Task<bool> Is(string file,string hash,CancellationToken ct){
        if(!File.Exists(file)||!Engine.Local(file))return false;
        using var stream=File.OpenRead(file);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream,ct))==hash;
    }
    public static async Task<SmartTools> Locate(CancellationToken ct){
        string app=Path.Combine("Programs","SaarOSS Smart Encoder","FFmpeg");
        string shared=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SaarOSS","VideoTools","Gyan-9.1");
        foreach(var dir in new[]{Path.Combine(AppContext.BaseDirectory,"SmartTools"),shared,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),app),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"AppData","Local",app)}.Distinct()){
            var pair=new SmartTools(Path.Combine(dir,"ffmpeg.exe"),Path.Combine(dir,"ffprobe.exe"));
            if(await Is(pair.FF,"3AB4A9C404504EBFF6662D6A48661DB952F88EE7FB7D5949A711CAD7A763B2CF",ct)
              &&await Is(pair.Probe,"FF181A5B52664AAE7A9F673C3A718440706B33511E8A3E38064FF4F21F1A7BED",ct))return pair;
        }
        throw new IOException("Bitte mit Videowerkzeuge.exe die geprüfte Ausgabe FFmpeg 9.1 Full einrichten. Der klassische Export bleibt verfügbar.");
    }
    internal static async Task<string> Run(string exe,IEnumerable<string> args,CancellationToken ct,Action<double>? progress=null,MemoryStream? binary=null){
        ct.ThrowIfCancellationRequested();
        var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,StandardErrorEncoding=Encoding.UTF8};
        foreach(var x in args)psi.ArgumentList.Add(x);
        using var p=Process.Start(psi)??throw new IOException("Videowerkzeug startet nicht.");
        using var stop=ct.Register(()=>{try{p.Kill(true);}catch{}});
        var drain=p.StandardError.ReadToEndAsync();
        var result=new StringBuilder();
        try{
            if(binary!=null)await p.StandardOutput.BaseStream.CopyToAsync(binary);
            else while(await p.StandardOutput.ReadLineAsync() is string line){
                if(line.StartsWith("out_time_us=")&&long.TryParse(line[12..],out var us))progress?.Invoke(us/1e6);
                if(result.Length<200000)result.AppendLine(line);
            }
            await p.WaitForExitAsync();var error=await drain;ct.ThrowIfCancellationRequested();
            if(p.ExitCode!=0)throw new IOException(string.IsNullOrWhiteSpace(error)?"Der Videoprozess ist fehlgeschlagen.":error[^Math.Min(800,error.Length)..]);
            return progress!=null?error:result.ToString();
        }finally{if(!p.HasExited){try{p.Kill(true);await p.WaitForExitAsync();}catch{}}}
    }
    internal async Task<SmartFilm> Analyze(Project project,CancellationToken ct){
        int count=Math.Clamp((int)Math.Ceiling(Engine.Length(project)/15),1,8);
        double move=0,detail=0;int samples=0;
        var a=project.Clips;
        for(int i=0;i<count;i++){
            double pos=Engine.Length(project)*(i+.5)/count;
            int k=0;
            while(k<a.Length-1 && pos>=a[k].Length-Engine.Fade(a,k+1,project.Fps)){
                pos-=a[k].Length-Engine.Fade(a,k+1,project.Fps);k++;
            }
            var clip=a[k];
            using var raw=new MemoryStream();
            using var stop=CancellationTokenSource.CreateLinkedTokenSource(ct);stop.CancelAfter(TimeSpan.FromSeconds(25));
            await Run(FF,["-v","error","-nostdin","-protocol_whitelist","file","-ss",Engine.N(clip.Start+Math.Clamp(pos,0,Math.Max(0,clip.Length-.1))),"-i",clip.Media.Path,
                "-map","0:V:0","-frames:v","2","-vf","scale=160:48:flags=area,format=gray","-fps_mode","passthrough","-f","rawvideo","pipe:1"],stop.Token,null,raw);
            if(raw.Length<7680)continue;
            var pair=SmartFilm.saar_analyse(raw.ToArray(),(nuint)raw.Length);
            if(pair==ulong.MaxValue)continue;
            samples++;move+=(pair>>32)/10000d;detail+=(uint)pair/10000d;
        }
        if(samples==0)throw new IOException("Kein Messbild verfügbar. Bitte die Quellen prüfen.");
        return new(move/samples,detail/samples,samples);
    }
    internal async Task<string> Detect(int k,int w,int h,int fps,CancellationToken ct){
        if(k==3&&w>4096)throw new IOException("Für 5120 Pixel bitte HEVC oder AV1 wählen. Für H.264 eignet sich 2560 × 1440.");
        string name=SmartJob.Names[k];
        var options=k==2?new[]{"libvvenc"}:new[]{name+"_nvenc",name+"_qsv",name+"_amf",new[]{"libsvtav1","libx265","libvvenc","libx264"}[k]};
        string why="";
        foreach(var enc in options){
            using var stop=CancellationTokenSource.CreateLinkedTokenSource(ct);stop.CancelAfter(TimeSpan.FromSeconds(25));
            try{
                await Run(FF,["-v","error","-nostdin","-f","lavfi","-i",$"color=black:s={w}x{h}:r={fps}","-frames:v","2",..SmartJob.Params(enc,k,10),"-f","null","-"],stop.Token);
                return enc;
            }catch(Exception e)when(!ct.IsCancellationRequested && e is IOException or OperationCanceledException){why=e.Message;}
        }
        throw new IOException("Kein passender Encoder für dieses Format gefunden. "+why);
    }
}
internal record SmartFilm(double Move,double Detail,int Count){
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [DllImport("SaarOSS.Analysis.dll",ExactSpelling=true)]
    internal static extern ulong saar_analyse(byte[] data,nuint len);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)]
    [DllImport("SaarOSS.Analysis.dll",ExactSpelling=true)]
    static extern uint saar_rate(uint w,uint h,uint fps,double motion,double detail,nuint codec,nuint profile);
    internal int Rate(int w,int h,int fps,int k,int q,int goal){
        int target=(int)saar_rate((uint)w,(uint)h,(uint)fps,Move,Detail,(nuint)k,(nuint)q);
        if(goal==0){
            // Größere Reserve für die erneute Kodierung bei YouTube.
            double baseRate=24*Math.Pow(w*h/3686400d,.90)*Math.Pow(fps/60d,.6);
            int floor=(int)Math.Round(baseRate*new[]{.7,.85,.7,1.0}[k]*new[]{.78,1,1.25}[q]);
            target=Math.Max(target,floor);
        }
        return Math.Clamp(target,1,240);
    }
}
public sealed class SmartJob {
    internal static readonly string[] Names=["av1","hevc","vvc","h264"];
    internal static readonly string[] Codecs=["AV1","HEVC","H.266","H.264"];
    internal static readonly string[] Profiles=["Kompakt","Gaming","Details"];
    internal readonly SmartTools Tools;
    internal readonly (int w,int h) Size;
    internal readonly int Codec,Rate,Review;
    internal readonly string Encoder;
    internal readonly double Limit;
    internal double? Score;
    internal long Frames, Compared;
    internal string Phase="Schnitt wird berechnet";
    internal SmartJob(SmartTools tools,(int,int) size,int codec,int rate,int review,string encoder,double limit=0){
        Tools=tools;Size=size;Codec=codec;Rate=rate;Review=review;Encoder=encoder;Limit=limit;
    }
    internal static string[] Params(string enc,int k,int rate){
        List<string> args=["-c:v",enc,"-pix_fmt",k==2?"yuv420p10le":"yuv420p","-b:v",rate+"M"];
        if(enc.EndsWith("_nvenc"))args.AddRange(["-preset","p5","-rc","vbr","-spatial-aq","1","-maxrate",rate*2+"M","-bufsize",rate*2+"M"]);
        else if(enc=="libvvenc")args.AddRange(["-preset","faster","-threads:v",Math.Min(24,Environment.ProcessorCount).ToString()]);
        else if(enc=="libsvtav1")args.AddRange(["-preset","9"]);
        else if(enc is "libx264" or "libx265")args.AddRange(["-preset","veryfast"]);
        if(k==1||k==2)args.AddRange(["-tag:v",k==1?"hvc1":"vvc1"]);
        return args.ToArray();
    }
    internal async Task Write(List<string> source,string graph,string video,string? audio,bool subtitles,string temp,double seconds,int fps,Action<double> progress,CancellationToken ct){
        var len=Limit>0?Math.Min(seconds,Limit):seconds;
        var args=new List<string>();
        // Keine feste Zahl paralleler CUVID-Sitzungen pro Schnitt voraussetzen.
        for(int i=0;i<source.Count;i++){
            var arg=source[i];
            if(arg=="-c:v" && i+1<source.Count && (source[i+1].EndsWith("_cuvid")||source[i+1].EndsWith("_qsv"))){i++;continue;}
            if(arg=="-i")args.AddRange(["-threads","2"]);
            args.Add(arg=="-filter_complex_script"?"-/filter_complex":arg=="192k"?"320k":arg);
        }
        var filterIndex=args.IndexOf("-/filter_complex");
        if(filterIndex<0)throw new IOException("Filtergraph fehlt.");
        var inputs=args.Take(filterIndex).ToArray();
        if(Limit>0)args.AddRange(["-t",Engine.N(len)]);
        args.AddRange([..Params(Encoder,Codec,Rate),"-r",fps.ToString(),"-fps_mode","cfr","-map_metadata","-1","-map_chapters","-1","-movflags","+faststart",temp]);
        var part=Review==0?0.98:0.66;
        Phase="Direktexport · "+Codecs[Codec];
        await SmartTools.Run(Tools.FF,args,ct,t=>progress(part*Math.Clamp(t/len,0,1)));
        Phase="Technische Prüfung";progress(part);
        var json=await SmartTools.Run(Tools.Probe,["-v","error","-protocol_whitelist","file","-show_entries","stream=codec_name,codec_type,width,height,nb_frames,duration:format=duration","-of","json",temp],ct);
        using var doc=JsonDocument.Parse(json);
        var streams=doc.RootElement.GetProperty("streams").EnumerateArray().ToArray();
        var vid=streams.Single(e=>e.GetProperty("codec_type").GetString()=="video");
        if(!long.TryParse(vid.GetProperty("nb_frames").GetString(),out Frames) || Math.Abs(Frames-Math.Round(len*fps))>0 ||
           vid.GetProperty("width").GetInt32()!=Size.w || vid.GetProperty("height").GetInt32()!=Size.h ||
           vid.GetProperty("codec_name").GetString()!=Names[Codec] ||
           !double.TryParse(vid.GetProperty("duration").GetString(),CultureInfo.InvariantCulture,out var actual) || Math.Abs(actual-len)>.1 ||
           streams.Count(x=>x.GetProperty("codec_type").GetString()=="audio")!=(audio==null?0:1) ||
           streams.Where(x=>x.GetProperty("codec_type").GetString()=="audio").Any(x=>x.GetProperty("codec_name").GetString()!="aac"||
             !double.TryParse(x.GetProperty("duration").GetString(),CultureInfo.InvariantCulture,out var length)||Math.Abs(length-len)>.13) ||
           (subtitles&&Limit==0&&!streams.Any(x=>x.GetProperty("codec_name").GetString()=="mov_text")))
            throw new IOException($"MP4-Prüfung fehlgeschlagen. Erwartet {Size.w} × {Size.h}, {len:F2} s, {Names[Codec]}. Erhalten {Frames} Bilder.");
        if(Review==0)return;
        // Für SSIM wird der unveränderte Schnitt erneut gerendert, aber nicht wieder kodiert.
        Phase=Review==1?"SSIM · jedes 12. Bild":"SSIM · alle Bilder";progress(part);
        var steps=await File.ReadAllTextAsync(graph,ct);
        int slot=inputs.Count(a=>a=="-i");
        string select=Review==1?",select='not(mod(n,12))'":"";
        string norm=$"trim=end_frame={Frames},format=yuv420p{select},settb=AVTB,setpts=N/({fps}*TB)";
        if(audio!=null)steps+=$";[{audio}]anullsink";
        steps+=$";[{video}]{norm}[ref2];[{slot}:v:0]{norm}[enc2];[ref2][enc2]ssim=shortest=1[check2]";
        await File.WriteAllTextAsync(graph,steps,new UTF8Encoding(false),ct);
        var check=inputs.ToList();check[check.IndexOf("-v")+1]="info";
        check.AddRange(["-protocol_whitelist","file","-i",temp,"-/filter_complex",graph,"-map","[check2]","-fps_mode","passthrough","-f","null","-"]);
        var log=await SmartTools.Run(Tools.FF,check,ct,x=>progress(part+.33*Math.Clamp(x*(Review==1?12:1)/len,0,1)));
        var hit=Regex.Match(log,@"SSIM [^\r\n]*?All:([-0-9.]+)");
        var matches=Regex.Matches(log,@"frame=\s*(\d+)");
        if(!double.TryParse(hit.Groups[1].Value,CultureInfo.InvariantCulture,out var score)||!double.IsFinite(score)||matches.Count==0||
            !long.TryParse(matches[^1].Groups[1].Value,out Compared)||Compared!=(Review==1?(Frames+11)/12:Frames))
            throw new IOException("Der Bildvergleich der Timeline war unvollständig. Bitte technische Prüfung oder einen kürzeren Schnitt versuchen.");
        Score=score;
    }
}
