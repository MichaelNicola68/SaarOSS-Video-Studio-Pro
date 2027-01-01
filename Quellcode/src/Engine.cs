global using System.IO;
global using System.Globalization;
global using System.Text.Json;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Serialization;
namespace Studio;

public record Source(string Path, double Duration, int Width, int Height, string Codec, bool Audio,int Stream22=0){
    [JsonIgnore] public int Tracks22 {get;init;}
    [JsonIgnore] public double Rate22 {get;init;}
}
public record Clip(Source Media, double Start, double End, int Look=0, int Transition=0, double Fade=0.6, int Volume=100, int Light=0, string Caption="", int Align=2, int Tint=0, double Ramp=0, int? FocusX=null,double Zoom=1,double PanX=.5,double PanY=.5,bool Detached=false,CameraKey[]? Camera=null,bool LinearCamera=false,Mosaic? Area=null,Automation? Level=null,GameFrame? Game=null,bool Dark=false,FxDesign? Blend=null,Grade21? Grade=null,string? Link=null,string? Nested=null,Guid? AudioId22=null)
{
    [JsonIgnore] public double Length => End-Start;
}
public record Subtitle(double From,double To,string Text);
public record Project(Clip[] Clips,int Format=0,int Fps=30,int Version=4,Layer[]? Layers=null,int Mbit=0,int Cq=18,Subtitle[]? Captions=null,string SubLanguage="deu",int Master=100,bool MasterMuted=false,int MainGain=100,bool MainMuted=false,double FinishDb=0,CamCut[]? Cuts=null,TrackOptions? Rows=null,Bookmark[]? Notes=null){
    [JsonIgnore] public CamCut[] Switches=>Cuts??[];
    [JsonIgnore] public Subtitle[] Subs=>Captions??[];
    [JsonIgnore] public Layer[] Lanes=>Layers??[];
}
public static partial class Engine
{
    internal static bool UseGpu25=true;
    internal static string Work25=Path.GetTempPath();
    public static readonly string[] Looks=["Original","Kino","Schwarzweiß","Leuchtend","Vintage","Nacht","Vignette","Spiegel","Sepia","Negativ","Schärfen","Weichzeichner","Kontrast","Kanten","Kopfstand","Aquamarin","Kino Gold","HDR-Look","Kamerabeben","Bewegungsspur","Pixelraster"];
    static readonly string[] Effects=["","eq=contrast=1.13:saturation=0.84,colorbalance=bs=0.1:rh=0.09","hue=s=0","eq=saturation=1.52:contrast=1.08","eq=saturation=0.65:contrast=0.93,colorbalance=rs=0.14:bh=-0.14","eq=brightness=-0.09:saturation=0.72,colorbalance=bs=0.23:rm=-0.08","vignette=PI/4","hflip","colorchannelmixer=.393:.769:.189:0:.349:.686:.168:0:.272:.534:.131","negate","unsharp=5:5:0.9:5:5:0","gblur=sigma=3","eq=contrast=1.3:saturation=1.1","edgedetect=low=0.1:high=0.35","vflip","hue=h=25:s=1.15,colorbalance=bs=.09:gm=.05","colorbalance=bs=.12:rs=-.07:rh=.15:gh=.04:bh=-.08,eq=contrast=1.09:saturation=.92,vignette=PI/6","eq=contrast=1.12:gamma=1.14:saturation=1.18,unsharp=7:7:.95","perspective=x0=W*(.04+.033*sin(in*1.67)):x1=W*(.96+.033*sin(in*1.67)):x2=W*(.04+.033*sin(in*1.67)):x3=W*(.96+.033*sin(in*1.67)):y0=H*(.04+.03*cos(in*1.3)):y1=H*(.04+.03*cos(in*1.3)):y2=H*(.96+.03*cos(in*1.3)):y3=H*(.96+.03*cos(in*1.3)):eval=frame","tmix=frames=5:weights=1 2 3 4 5","pixelize=16:16"];
    public static readonly string[] Transitions=["Harter Schnitt","Überblenden","Durch Schwarz","Durch Weiß","Wischen","Schieben","Kreis öffnen","Auflösen","Pixel","Diagonal","Weiche Kante","Radial","Zoom hinein","Kreis zu","Wisch hoch","Wisch runter","Nach rechts","Nach oben","Querblende","Stauchen","Weich hoch","Explosion","Blitz","Lichtstrahlen","Rauch","Feuer","Glitch","3D-Würfel","Umblättern","Zoomstoß","Zoom diagonal","Rechts wischen", "Nach unten", "Kreisblende", "Rechteckblende", "Farbabstand", "Weich links", "Weich runter", "Vertikal öffnen", "Vertikal schließen", "Horizontal öffnen", "Horizontal schließen", "Diagonal rechts oben", "Diagonal links unten", "Diagonal rechts unten", "Lamellen links", "Lamellen rechts", "Lamellen hoch", "Lamellen runter", "Grauverlauf", "Vertikal stauchen","Neonwelle","Sternentor","Splitterband","Wabenfeld","Doppelkeil","Fächerlicht"];
    static readonly string[] ExtraJoins=["wiperight", "slidedown", "circlecrop", "rectcrop", "distance", "smoothleft", "smoothdown", "vertopen", "vertclose", "horzopen", "horzclose", "diagtr", "diagbl", "diagbr", "hlslice", "hrslice", "vuslice", "vdslice", "fadegrays", "squeezev"];
    static readonly string[] Joins=["","fade","fadeblack","fadewhite","wipeleft","slideleft","circleopen","dissolve","pixelize","diagtl","smoothright","radial","zoomin","circleclose","wipeup","wipedown","slideright","slideup","hblur","squeezeh","smoothup"];
    public static readonly string[] Formats=["Wie erster Clip","HD  ·  1280 × 720","Full HD  ·  1920 × 1080","Hochformat  ·  1080 × 1920","Quadrat  ·  1080 × 1080","UHD  ·  3840 × 2160","YouTube  ·  2560 × 1440"];
    public const string Audials=@"D:\Program Files\Audials\Audials 2024";
    // Cache only successful validation. A failed setup may be retried.
    static SmartTools? verifiedCommunity;
    public static string Tool(string name) {
        var local=Path.Combine(AppContext.BaseDirectory,"Werkzeuge",name+".exe");
        var installed=Path.Combine(Audials,name+"_x64.exe");
        if(File.Exists(local)&&File.Exists(Path.Combine(AppContext.BaseDirectory,"Werkzeuge","ffprobe.exe"))&&File.Exists(Path.Combine(AppContext.BaseDirectory,"Werkzeuge","ffmpeg.exe")))return local;
        if(File.Exists(installed)&&!(Environment.GetCommandLineArgs().Contains("--test")&&Directory.Exists(Path.Combine(AppContext.BaseDirectory,"SmartTools"))))return installed;
        if(name is "ffmpeg" or "ffprobe"){
            var tools=verifiedCommunity??=Task.Run(()=>SmartTools.Locate(default)).GetAwaiter().GetResult();
            return name=="ffmpeg"?tools.FF:tools.Probe;
        }
        throw new IOException("FFmpeg und FFprobe fehlen. Bitte die Hinweise in Liesmich.txt beachten.");
    }
    static bool Special=>Tool("ffmpeg").StartsWith(Audials,StringComparison.OrdinalIgnoreCase);
    // Legacy Audials uses the original script options. FFmpeg 9 reads a file via -/option.
    internal static string FilterOption(string option,string tool) =>
        tool.StartsWith(Audials,StringComparison.OrdinalIgnoreCase) ? option : option switch {
            "-filter_complex_script" => "-/filter_complex",
            "-filter_script:v" => "-/filter:v",
            _ => option
        };
    public static string N(double x)=>x.ToString("0.######",CultureInfo.InvariantCulture);
    static readonly string[] Allowed=[".mp4",".m4v",".mov",".avi",".mkv",".webm"];
    static string[] Safe=>["-protocol_whitelist","file","-format_whitelist","matroska,webm,avi,mov,mp4,m4a,3gp,3g2,mj2"];
    public static bool Local(string path)=>Path.IsPathFullyQualified(path)&&path.Length>3&&char.IsAsciiLetter(path[0])&&path[1]==':'&&new DriveInfo(path[..3]).DriveType!=DriveType.Network;
    internal static async Task<string> Run(string name,IEnumerable<string> args,CancellationToken cancel,Action<double>? progress=null,string? workingDirectory=null)
    {
        cancel.ThrowIfCancellationRequested();
        var psi=new ProcessStartInfo(Tool(name)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,StandardErrorEncoding=Encoding.UTF8,StandardOutputEncoding=Encoding.UTF8};
        if(workingDirectory!=null)psi.WorkingDirectory=workingDirectory;
        foreach(var item in name=="ffmpeg"?Encode251(args):args)psi.ArgumentList.Add(FilterOption(item,psi.FileName));
        using var p=Process.Start(psi)??throw new IOException(name);
        using var stop=cancel.Register(()=>{try{p.Kill(true);}catch{}});
        var error=p.StandardError.ReadToEndAsync();
        var sb=new StringBuilder();
        while(await p.StandardOutput.ReadLineAsync() is string line){
            if(line.StartsWith("out_time_us=")&&long.TryParse(line[12..],out var us))progress?.Invoke(us/1e6);
            if(sb.Length<1000000)sb.AppendLine(line);
        }
        await p.WaitForExitAsync();var msg=await error;cancel.ThrowIfCancellationRequested();
        if(p.ExitCode!=0)throw new IOException(string.IsNullOrWhiteSpace(msg)?name+" wurde beendet.":msg[..Math.Min(msg.Length,750)]);
        return sb.ToString();
    }
    public static async Task<Source> Probe(string path,CancellationToken ct=default)
    {
        if(!Local(path)||!Allowed.Contains(Path.GetExtension(path).ToLowerInvariant())||!File.Exists(path))throw new IOException("Lokale Videodatei fehlt oder Format ungeeignet.\n"+path);
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var json=await Run("ffprobe",["-v","error",..Safe,"-show_entries","stream=codec_name,codec_type,width,height,avg_frame_rate:stream_side_data=rotation:format=duration","-of","json",path],timeout.Token);
        using var doc=JsonDocument.Parse(json);
        var streams=doc.RootElement.GetProperty("streams").EnumerateArray().ToArray();
        var v=streams.FirstOrDefault(e=>e.GetProperty("codec_type").GetString()=="video");
        if(v.ValueKind==JsonValueKind.Undefined||!doc.RootElement.GetProperty("format").TryGetProperty("duration",out var val)||!double.TryParse(val.GetString(),CultureInfo.InvariantCulture,out double d)||!double.IsFinite(d)||d<0.09||d>86400)throw new IOException("Kein Video mit gültiger Laufzeit gefunden.");
        var codec=v.GetProperty("codec_name").GetString()!;
        int w=v.GetProperty("width").GetInt32(),h=v.GetProperty("height").GetInt32();
        if(v.TryGetProperty("side_data_list",out var sides)&&sides.EnumerateArray().Any(s=>s.TryGetProperty("rotation",out var a)&&Math.Abs(a.GetInt32())%180==90))(w,h)=(h,w);
        if(w<16||h<16||w>8192||h>8192)throw new IOException("Ungeeignete Bildgröße.");
        int count=streams.Count(e=>e.GetProperty("codec_type").GetString()=="audio");
        var parts=v.TryGetProperty("avg_frame_rate",out var fps)?fps.GetString()?.Split('/'):null;
        double rate=parts?.Length==2&&int.TryParse(parts[0],out int num)&&int.TryParse(parts[1],out int den)&&den>0?num/(double)den:0;
        return new(path,d,w,h,codec,count>0){Tracks22=count,Rate22=rate};
    }
    public static List<string> Input(Clip c)
    {
        List<string> a=[..Safe,"-ss",N(c.Start),"-t",N(c.Length)];
        if(c.Media.Codec is "h264" or "hevc"){
            string decoder=Route251?.Decoder(c.Media.Codec,true)??(Special?c.Media.Codec+"_cuvid":"");
            if(decoder!="")a.AddRange(["-c:v",decoder]);
        }
        a.AddRange(["-i",c.Media.Path]);return a;
    }
    public static bool Wide(Source m)=>(long)m.Width*9>(long)m.Height*16+18;
    public static int ViewWidth(Clip c)=>c.Game?.Vertical==true?Math.Min(c.Media.Width,Math.Max(2,c.Media.Height*9/32*2)):c.FocusX.HasValue&&Wide(c.Media)?c.Media.Height*8/9*2:c.Media.Width;
    public static int LeftPixel(Clip c)=>(int)Math.Round((c.Media.Width-ViewWidth(c))*c.FocusX.GetValueOrDefault()/2000.0)*2;
    static string RawCrop(Clip c){
        if(c.Zoom<=1&&ViewWidth(c)==c.Media.Width)return "";
        int w=ViewWidth(c)/2*2,h=c.Media.Height/2*2;
        int cw=Math.Max(2,2*(int)Math.Round(w/c.Zoom/2)),ch=Math.Max(2,2*(int)Math.Round(h/c.Zoom/2));
        int left=LeftPixel(c)+2*(int)Math.Round((w-cw)*c.PanX/2);
        int top=2*(int)Math.Round((h-ch)*c.PanY/2);
        return $"crop={cw}:{ch}:{left}:{top},";
    }
    public static string Filter(Clip c)=>c.Area==null?BaseLook(c):"";
    static string BaseLook(Clip c)=>c.Dark?"":string.Join(",",new[]{Effects[c.Look],c.Light==0?"":"eq=brightness="+N(c.Light/100.0),c.Grade?.Filter()??""}.Where(s=>s.Length>0));
    public static async Task Image(Clip c,string output,int width,CancellationToken ct){
        c=AtTime(c,c.Start);var vf=Filter(c);
        await Run("ffmpeg",["-v","error","-nostdin",..Input(c),"-an","-vf",Crop(c)+$"scale={width}:-2,"+PixelArea(c,0,width)+(vf==""?"null":vf),"-frames:v","1","-q:v","3","-update","1",output],ct);
    }
    public static int MaxFadeFrames(Clip[] a,int i,int fps)=>(int)Math.Floor(Math.Min(2,.45*Math.Min(a[i].Length,a[i-1].Length))*fps+1e-6);
    public static double Fade(Clip[] a,int i,int fps)=>i==0||a[i].Transition==0?0:Math.Min(Math.Floor(a[i].Fade*fps+1e-6),MaxFadeFrames(a,i,fps))/fps;
    public static double Length(Project p)=>p.Clips.Select((c,i)=>Math.Round(c.Length*p.Fps)/p.Fps-Fade(p.Clips,i,p.Fps)).Sum();
    public static (int w,int h) Size(Project p)=>p.Format switch{1=>(1280,720),2=>(1920,1080),3=>(1080,1920),4=>(1080,1080),5=>(3840,2160),6=>(2560,1440),_=>(p.Clips[0].Media.Width/2*2,p.Clips[0].Media.Height/2*2)};
    public static async Task Render(Project p,string destination,bool preview,CancellationToken ct,Action<double>? progress=null,int maxPreview=960,Action<Clip,int,int,string>? titleWriter=null,Action<Layer,int,int,string>? assetWriter=null,Func<Layer,int,int,int,string,double,Action<double>,CancellationToken,Task>? animator=null,SmartJob? smart=null)
    {
        if(!Local(destination)||File.Exists(destination)||Path.GetExtension(destination).ToLowerInvariant()!=".mp4")throw new IOException("Bitte einen neuen lokalen MP4-Dateinamen wählen. Vorhandene Dateien bleiben erhalten.");
        ValidateCams(p);ValidateStudio(p);ValidateAtelier(p);
        var (w,h)=smart?.Size??Size(p);int fps=p.Fps;
        if(preview){double r=Math.Min(1,(double)maxPreview/Math.Max(w,h));w=(int)(w*r/2)*2;h=(int)(h*r/2)*2;}
        var temp=Path.Combine(Path.GetDirectoryName(destination)!,".svs-"+Guid.NewGuid().ToString("N")+".mp4");
        var graph=Path.Combine(Work25,"svs-"+Guid.NewGuid().ToString("N")+".txt");
        List<string> args=["-v","error","-nostdin","-n","-progress","pipe:1","-filter_complex_threads","4"];
        var steps=new List<string>();var a=p.Clips;
        var titles=new List<(Clip clip,string file)>();
        var titleArgs=new List<string>();
        var joinParts=new List<(int i,double fade,string file)>();
        int joinBase=a.Length+a.Count(c=>!string.IsNullOrWhiteSpace(c.Caption));
        bool audio=HasOutput(p,Length(p));
        double total=0;
        for(int i=0;i<a.Length;i++){
            var c=a[i];args.AddRange(Input(c));double len=Math.Round(c.Length*fps)/fps;
            var filter=Filter(c);
            string tag=$"v{i}";
            if(!string.IsNullOrWhiteSpace(c.Caption)){
                if(titleWriter==null)throw new IOException("Titelmodul fehlt.");
                string file=graph+"-"+i+".png";
                int slot=a.Length+titles.Count;
                titles.Add((c,file));titleArgs.AddRange(["-protocol_whitelist","file","-i",file]);
                steps.Add($"[base{i}][{slot}:v:0]overlay=0:0:eof_action=repeat:repeatlast=1,format=yuv420p,settb=AVTB[v{i}]");
                tag=$"base{i}";
            }
            steps.Add($"[{i}:v:0]setpts=PTS-STARTPTS,fps={fps},{Motion(c,fps,preview?h:0,i)}scale={w}:{h}:force_original_aspect_ratio=decrease:force_divisible_by=2,{PixelArea(c,i,Math.Min(w,(int)Math.Round((double)h*ViewWidth(c)/c.Media.Height)))}pad={w}:{h}:(ow-iw)/2:(oh-ih)/2,setsar=1,format=yuv420p,"+(filter==""?"":filter+",")+$"tpad=stop_mode=clone:stop_duration={N(len)},trim=end_frame={Math.Round(len*fps)},settb=AVTB,setpts=PTS-STARTPTS[{tag}]");
            if(audio){
                string sound=c.Media.Audio?$"[{i}:a:0]aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,{Sound(c,0,p.MainMuted?0:p.MainGain)},apad":"anullsrc=r=48000:cl=stereo";
                steps.Add($"{sound},atrim=duration={N(len)},asetpts=PTS-STARTPTS[a{i}]");
            }
            double fade=Fade(a,i,fps);
            if(i==0){steps.Add("[v0]null[V0]");if(audio)steps.Add("[a0]anull[A0]");}
            else {
                if(fade>0&&c.Transition is (>=21 and <=30) or >=51){
                    int slot=joinBase+joinParts.Count;
                    int count=(int)Math.Round(fade*fps);
                    joinParts.Add((i,fade,temp+"-"+i+".mkv"));
                    steps.Add($"[V{i-1}]trim=end_frame={Math.Round((total-fade)*fps)},setpts=PTS-STARTPTS[before{i}]");
                    steps.Add($"[{slot}:v:0]setsar=1,format=yuv420p,settb=AVTB,setpts=N/({fps}*TB)[cut{i}]");
                    steps.Add($"[v{i}]trim=start_frame={count},setpts=PTS-STARTPTS[after{i}]");
                    steps.Add($"[before{i}][cut{i}][after{i}]concat=n=3:v=1:a=0,settb=AVTB,setpts=N/({fps}*TB)[V{i}]");
                }else{
                string fx=fade>0?JoinFilter(c.Transition,fade,total-fade):"concat=n=2:v=1:a=0";
                steps.Add($"[V{i-1}][v{i}]{fx},fps={fps},trim=end_frame={Math.Round((total+len-fade)*fps)},settb=AVTB,setpts=PTS-STARTPTS[V{i}]");
                }
                if(audio)steps.Add($"[A{i-1}][a{i}]"+(fade>0?$"acrossfade=d={N(fade)}":"concat=n=2:v=0:a=1")+$"[A{i}]");
            }
            total+=len-fade;
        }
        args.AddRange(titleArgs);
        foreach(var part in joinParts)args.AddRange(["-protocol_whitelist","file","-format_whitelist","matroska,webm","-i",part.file]);
        var assets=new List<(Layer item,string file)>();
        var output=Composite(p,w,h,joinBase+joinParts.Count,args,steps,graph,assets);
        if(args.Sum(s=>s.Length+3)>30000)throw new IOException("Zu viele Quelldateien für einen Durchgang. Bitte das Projekt in Abschnitten exportieren.");
        args.AddRange(["-filter_complex_script",graph,"-map",$"[{output.video}]"]);
        if(audio)args.AddRange(["-map",$"[{output.sound}]","-c:a","aac","-b:a","192k"]);
        string srt=graph+".srt";
        string captions=SubRip(p);
        if(captions.Length>0){
            int slot=args.Count(x=>x=="-i");
            int where=args.IndexOf("-filter_complex_script");
            args.InsertRange(where,["-protocol_whitelist","file","-f","srt","-i",srt]);
            args.AddRange(["-map",$"{slot}:s:0","-c:s","mov_text","-metadata:s:s:0","language="+(p.SubLanguage is "eng" or "und"?p.SubLanguage:"deu"),"-disposition:s:0","default"]);
        }
        if(smart==null){
        args.AddRange(["-c:v","h264_nvenc","-preset",preview?"p2":"p5"]);
        if(preview||p.Mbit==0)args.AddRange(["-cq",preview?"25":p.Cq.ToString(CultureInfo.InvariantCulture),"-b:v","0"]);
        else args.AddRange(["-rc","vbr","-b:v",p.Mbit+"M","-maxrate",(p.Mbit*2)+"M","-bufsize",(p.Mbit*3)+"M"]);
        args.AddRange(["-pix_fmt","yuv420p","-movflags","+faststart",temp]);
        }
        try{
            if(captions.Length>0)await File.WriteAllTextAsync(srt,captions,new UTF8Encoding(false),ct);
            double animTotal=assets.Where(a=>a.item.Art!=0||a.item.PathFx!=null).Sum(a=>Math.Min(a.item.Duration,total-a.item.At)),animated=0;
            double share=animTotal/(total+animTotal)*.85;
            void Rest(double ratio)=>progress?.Invoke(share+(1-share)*ratio);
            foreach(var obj in assets){
                ct.ThrowIfCancellationRequested();
                if(obj.item.Art!=0||obj.item.PathFx!=null){
                    if(animator==null)throw new IOException("Animationsmodul fehlt.");
                    double seconds=Math.Min(obj.item.Duration,total-obj.item.At);
                    await animator(obj.item,w,h,fps,obj.file,seconds,f=>progress?.Invoke(share*(animated+seconds*f)/animTotal),ct);
                    animated+=seconds;
                }else{
                    if(assetWriter==null)throw new IOException("Bildmodul fehlt.");
                    assetWriter(obj.item,w,h,obj.file);
                }
            }
            foreach(var entry in titles){ct.ThrowIfCancellationRequested();titleWriter!(entry.clip,w,h,entry.file);}
            double pre=joinParts.Count==0?0:Math.Min(.65,joinParts.Sum(j=>j.fade)*4/total);
            for(int j=0;j<joinParts.Count;j++){
                var (i,fade,file)=joinParts[j];
                string? TitleFile(int n)=>string.IsNullOrWhiteSpace(a[n].Caption)?null:graph+"-"+n+".png";
                await Stage(a[i-1],a[i],fade,fps,w,h,preview,file,TitleFile(i-1),TitleFile(i),ct,
                    done=>Rest(pre*(j+done)/joinParts.Count));
            }
            await File.WriteAllTextAsync(graph,string.Join(";\n",steps),new UTF8Encoding(false),ct);
            if(smart!=null){
                await smart.Write(args,graph,output.video,audio?output.sound:null,captions.Length>0,temp,total,fps,
                    ratio=>Rest(pre+(1-pre)*ratio),ct);
                ct.ThrowIfCancellationRequested();
                File.Move(temp,destination,false);
                progress?.Invoke(1);
                return;
            }
            await Run("ffmpeg",args,ct,t=>Rest(Math.Clamp(pre+(1-pre)*t/total,0,.99)));
            var info=await Probe(temp,ct);
            if(info.Width!=w||info.Height!=h||info.Audio!=audio||Math.Abs(info.Duration-total)>.13)throw new IOException($"Exportprüfung fehlgeschlagen. Erwartet {total:0.00} s, erhalten {info.Duration:0.00} s.");
            ct.ThrowIfCancellationRequested();File.Move(temp,destination,false);progress?.Invoke(1);
        }finally{foreach(var part in joinParts)Clean(part.file);Clean(temp);Clean(graph);Clean(srt);foreach(var entry in titles)Clean(entry.file);foreach(var obj in assets)Clean(obj.file);}
    }
    public static string SubRip(Project p){
        static string Stamp(double seconds){
            var t=TimeSpan.FromMilliseconds(Math.Round(seconds*1000));
            return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00},{t.Milliseconds:000}";
        }
        var result=new StringBuilder();int i=0;double end=Length(p);
        foreach(var c in p.Subs.OrderBy(x=>x.From)){
            if(c.From>=end||string.IsNullOrWhiteSpace(c.Text))continue;
            string words=string.Join("\r\n",c.Text.Replace("\r","").Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries));
            result.Append($"{++i}\r\n{Stamp(c.From)} --> {Stamp(Math.Min(end,c.To))}\r\n{words}\r\n\r\n");
        }
        return result.ToString();
    }
    public static Task ExtractSpeech(Clip clip,string wav,CancellationToken ct)=>Run("ffmpeg",["-nostdin","-v","error","-n",..AudioSafe,"-ss",N(clip.Start),"-t",N(clip.Length),"-i",clip.Media.Path,"-vn","-map",$"0:a:{clip.Media.Stream22}","-ac","1","-ar","16000","-c:a","pcm_s16le",wav],ct);
    public static void Clean(string path){try{File.Delete(path);}catch{}}
    public static void Save(Project p,string path,bool replace){
        if(!Local(path)||!path.EndsWith(".svs",StringComparison.OrdinalIgnoreCase))throw new IOException("Bitte ein lokales .svs-Projekt wählen.");
        ValidateCams(p);ValidateStudio(p);ValidateAtelier(p);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{var json=JsonSerializer.SerializeToUtf8Bytes(p with{Version=p.Lanes.Any(l=>l.Art>=45)?18:Uses22(p)?17:Uses21(p)?16:UsesRows20(p)?15:UsesEq(p)?14:UsesAtelier(p)?13:UsesStudio(p)?12:p.Lanes.Any(l=>l.PathFx!=null)?11:p.Lanes.Any(l=>l.Art!=0)||p.Clips.Any(c=>c.Transition>=31)?10:UsesCam(p)?9:Enhanced(p)?8:NeedsMixer(p)?7:p.Clips.Any(c=>c.Area!=null||c.Look>=16||c.Transition>=21)?6:p.Clips.Any(c=>c.Camera is {Length:>0})?5:4});if(json.Length>16000000)throw new IOException("Projekt über 16 MB. Bitte in Abschnitten speichern.");File.WriteAllBytes(tmp,json);if(replace&&File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);}
        finally{Clean(tmp);}
    }
    public static async Task<Project> Load(string path,CancellationToken ct=default){
        if(!Local(path)||new FileInfo(path).Length>16000000)throw new IOException("Ungültiges Projekt.");
        var p=JsonSerializer.Deserialize<Project>(await File.ReadAllTextAsync(path,ct))!;
        if(p.Version is not (1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 11 or 12 or 13 or 14 or 15 or 16 or 17 or 18)||!double.IsFinite(p.FinishDb)||p.FinishDb is < -48 or >18||p.Master is <0 or >200||p.MainGain is <0 or >200||p.Mbit is <0 or >200||p.Cq is <10 or >35||p.Subs.Length>10000||p.Subs.Any(s=>s==null||s.From<0||s.To<=s.From||s.To>8640000||s.Text is not {Length:>0 and <=1000})||p.Lanes.Length>500||p.Format<0||p.Format>=Formats.Length||p.Fps is not (30 or 60)||p.Clips.Length>5000)throw new IOException("Nicht unterstützte Projektversion oder Einstellungen.");
        ValidateCams(p);ValidateStudio(p);ValidateAtelier(p);
        var map=new Dictionary<string,Source>(StringComparer.OrdinalIgnoreCase);
        var result=new List<Clip>();
        foreach(var c in p.Clips){
            if(!map.TryGetValue(c.Media.Path,out var m))map[c.Media.Path]=m=await Probe(c.Media.Path,ct);
            if(c.Zoom is <1 or >5||c.PanX is <0 or >1||c.PanY is <0 or >1||c.FocusX is <0 or >1000||c.Caption==null||c.Caption.Length>96||c.Align is <0 or >2||c.Tint is <0 or >3||c.Ramp is <0 or >3||c.Start<0||c.End>m.Duration+.001||c.Length<.099||c.Volume<0||c.Volume>200||Math.Abs(c.Light)>40||c.Look<0||c.Look>=Looks.Length||c.Transition<0||c.Area?.Valid()==false||c.Transition>=Transitions.Length||c.Fade<.1||c.Fade>2)throw new IOException("Clip oder Quelldauer ungültig.");
            CheckLevel(c.Level,m.Duration);CheckCamera(c with{Media=m});result.Add(c with { Media=m });
        }
        var items=new List<Layer>();
        foreach(var item in p.Lanes){
            var lane=await ValidateLayer(item,ct);
            if(p.Version<7&&lane.Kind=="Video"&&HasSound(lane))lane=lane with{Level=new(true)};
            CheckLevel(lane.Level,lane.Input?.Duration??0);
            items.Add(lane);
        }
        return p with{Clips=result.ToArray(),Layers=items.ToArray()};
    }
    // Local adaptive scene-change suggestions. Two clusters of image differences.
    public static async Task<double[]> Scenes(Clip c,CancellationToken ct){
        var tmp=Path.Combine(Work25,Guid.NewGuid()+".raw");
        try{
            await Run("ffmpeg",["-v","error","-nostdin",..Input(c),"-an","-vf","fps=4,scale=16:9,format=gray","-f","rawvideo",tmp],ct);
            var data=await File.ReadAllBytesAsync(tmp,ct);
            return await Task.Run(()=>{
                List<double> diff=[];
                for(int j=144;j+144<=data.Length;j+=144){
                    int d=0;for(int k=0;k<144;k++)d+=Math.Abs(data[j+k]-data[j+k-144]);
                    diff.Add(d/144d);
                }
                if(diff.Count<2)return Array.Empty<double>();
                double lo=diff.Min(),hi=diff.Max();
                for(int i=0;i<12;i++){
                    var mid=(lo+hi)/2;
                    lo=diff.Where(x=>x<=mid).DefaultIfEmpty(lo).Average();hi=diff.Where(x=>x>mid).DefaultIfEmpty(hi).Average();
                }
                var marks=new List<double>();
                foreach(int i in Enumerable.Range(0,diff.Count).Where(i=>diff[i]>=Math.Max(12,(hi+lo)/2)&&diff[i]>lo*1.7).OrderByDescending(i=>diff[i])){
                    var t=c.Start+(i+1)*.25;
                    if(c.End-t>=.2&&marks.All(a=>Math.Abs(a-t)>=.75))marks.Add(t);
                    if(marks.Count>=30)break;
                }
                return marks.Order().ToArray();
            },ct);
        }finally{Clean(tmp);}
    }
}
