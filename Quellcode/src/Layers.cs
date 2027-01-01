namespace Studio;
public record Lettering(string Family="Segoe UI",double Size=76,bool Bold=true,bool Italic=false,bool Underline=false,
    string Ink="#FFFFFF",bool Shadow=true,bool Outline=false,bool Back=false,string Paper="#111828",int BackAlpha=75);
public record TitleLook28(string Accent,double Ramp);
public record Layer(string Kind,string Value,double At,double Duration,double X=.5,double Y=.76,double Scale=26,
    int Alpha=100,int Motion=0,Lettering? Style=null,double Offset=0,int Gain=100,bool Hidden=false,Source? Input=null,double Ramp=0,Automation? Level=null,CamStyle? Cam=null,string? CameraId=null,int Art=0,MotionPath? PathFx=null,string Alias="",bool Locked=false,FxDesign? Design=null,RowStyle20? Row=null,string? Link=null,bool Compact=false,bool Pin=false,Guid? Follow22=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TitleLook28? Title28 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore] public string Name=>!string.IsNullOrEmpty(Alias)?Alias:Kind=="Text"?Value.Replace('\n',' ').Trim():Path.GetFileName(Value);
    [System.Text.Json.Serialization.JsonIgnore] public double End=>At+Duration;
    [System.Text.Json.Serialization.JsonIgnore] public bool Moving=>Kind is "Video" or "Audio";
}
public static partial class Engine
{
    internal static string[] AudioSafe=>["-protocol_whitelist","file","-format_whitelist","matroska,webm,avi,mov,mp4,m4a,3gp,3g2,mj2,wav,flac,mp3,ogg,aac"];
    public static bool ImagePath(string file)=>new[]{".jpg",".jpeg",".png",".bmp"}.Contains(Path.GetExtension(file).ToLowerInvariant());
    public static async Task<Source> AudioSource(string file,CancellationToken ct,int track=0){
        if(track is <0 or >63)throw new IOException("Ungültige Nummer der Tonspur.");
        if(!Local(file)||!File.Exists(file)||!Allowed.Concat([".mp3",".wav",".m4a",".ogg",".aac",".flac"]).Contains(Path.GetExtension(file).ToLowerInvariant()))throw new IOException("Keine passende lokale Tonquelle.");
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);limit.CancelAfter(30000);
        var result=await Run("ffprobe",["-v","error",..AudioSafe,"-select_streams",$"a:{track}","-show_entries","stream=codec_name:format=duration","-of","json",file],limit.Token);
        using var doc=JsonDocument.Parse(result);
        var streams=doc.RootElement.GetProperty("streams");
        if(streams.GetArrayLength()==0||!doc.RootElement.GetProperty("format").TryGetProperty("duration",out var val)||!double.TryParse(val.GetString(),CultureInfo.InvariantCulture,out double d)||!double.IsFinite(d)||d<.1||d>86400)throw new IOException("Keine lesbare Tonspur oder Laufzeit.");
        return new(file,d,0,0,streams[0].GetProperty("codec_name").GetString()!,true,track);
    }
    public static bool ValidStyle(Lettering s)=>s.Family is {Length:>0 and <=160}&&s.Family.IndexOfAny(['/',':','\\','#'])<0&&s.Size is >=8 and <=300&&s.BackAlpha is >=0 and <=100&&Colour(s.Ink)&&Colour(s.Paper);
    public static bool Colour(string? c)=>c is {Length:7}&&c[0]=='#'&&c[1..].All(char.IsAsciiHexDigit);
    static async Task<Layer> ValidateLayer(Layer l,CancellationToken ct){
        l.PathFx?.Validate();
        if(l.Art>=45&&(l.Title28 is not {} look||!Colour(look.Accent)||!double.IsFinite(look.Ramp)||look.Ramp is <.1 or >2||l.Design!=null)
            ||l.Art<45&&l.Title28!=null)throw new IOException("Ungültige Einstellungen im Titelstudio.");
        if(l.PathFx!=null&&l.Kind=="Audio"||l.Art is <0 or >56||l.Art>0&&l.Kind!="Text"||l.At<0||l.At>86400*100||l.Duration is <.05 or >8640000||l.X is <0 or >1||l.Y is <0 or >1||l.Scale is <1 or >100||
           l.Alpha is <0 or >100||l.Motion is <0 or >4||l.Offset<0||l.Ramp is <0 or >3||l.Gain is <0 or >200||l.Value is not {Length:>0 and <=4000})
            throw new IOException("Ungültige Spurdaten.");
        Source? m=null;
        switch(l.Kind){
            case "Text":if(l.Style==null||!ValidStyle(l.Style)||l.Value.Length>400)throw new IOException("Ungültige Textvorlage.");break;
            case "Bild":if(!ImagePath(l.Value)||!Local(l.Value)||!File.Exists(l.Value))throw new IOException("Bild fehlt oder ungeeignet.\n"+l.Value);break;
            case "Audio":m=await AudioSource(l.Value,ct,l.Input?.Stream22??0);break;
            case "Video":m=await Probe(l.Value,ct);break;
            default:throw new IOException("Unbekannte Spurart.");
        }
        if(m!=null&&l.Duration+l.Offset>m.Duration+.001)throw new IOException("Zusatzspur länger als die Quelle.");
        return l with{Input=m,Style=l.Kind=="Text"?l.Style:null};
    }
    public static (int width,int height) ArtSize(Layer l,int w,int h){
        double r=l.Scale/100;
        double height=l.Art switch{>=45 and <=47=>Math.Min(h,w*.46),>=48 and <=50=>Math.Min(h,w*.29),>=51 and <=53=>Math.Min(h,w*.74),31 or 32 or 33 or 34 or 36 or 37 or 38 or 39 or 40 or 42=>Math.Min(h,w*.27),_=>h};
        return(Math.Max(2,2*(int)Math.Round(w*r/2)),Math.Max(2,2*(int)Math.Round(height*r/2)));
    }
    public static double MotionTime(Layer l)=>Math.Min(.55,l.Duration*.32);
    static (string video,string sound) Composite(Project p,int w,int h,int first,List<string> args,List<string> steps,string graph,List<(Layer item,string file)> assets){
        string v=$"V{p.Clips.Length-1}",sound=$"A{p.Clips.Length-1}";
        List<string> mix=[$"[{sound}]"];
        var total=Length(p);int slot=first;
        bool directing=p.Switches.Length>0,finished=false;
        List<(int,string)> feeds=[];
        if(directing){steps.Add($"[{v}]split=2[layout][clean]");v="layout";}
        IEnumerable<int> order=Enumerable.Range(0,p.Lanes.Length);
        if(directing)order=order.OrderBy(i=>p.Lanes[i].Kind is "Video" or "Audio"?0:1);
        foreach(int i in order){
            var l=p.Lanes[i];
            if(l.Hidden||l.At>=total)continue;
            double len=Math.Min(l.Duration,total-l.At);int id=slot++;
            if(HasSound(l)&&(l.Kind=="Audio"||l.Level?.Muted!=true)){
                var input=new Clip(l.Input!,l.Offset,l.Offset+len,Volume:l.Gain,Ramp:l.Ramp,Level:l.Level);
                steps.Add($"[{id}:a:{l.Input!.Stream22}]aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,asetpts=PTS-STARTPTS,{Sound(input)},adelay={Math.Round(l.At*48000)}S:all=1[m{id}]");
                mix.Add($"[m{id}]");
            }
            if(l.Kind=="Audio"){
                args.AddRange([..AudioSafe,"-ss",N(l.Offset),"-t",N(len),"-i",l.Value]);
                continue;
            }
            if(directing&&!finished&&l.Kind!="Video"){
                v=Direct(p,w,h,v,"clean",feeds,steps);finished=true;
            }
            if(l.PathFx!=null){
                // The original video still supplies audio and unmodified director feeds.
                if(l.Kind=="Video"){
                    args.AddRange(Input(new(l.Input!,l.Offset,l.Offset+len)));
                    if(directing&&l.CameraId!=null&&p.Switches.Any(c=>c.Target==l.CameraId))feeds.Add((i,$"{id}:v:0"));
                    id=slot++;
                }
                var path=graph+".motion"+id+".mkv";
                assets.Add((l,path));args.AddRange(["-protocol_whitelist","file","-i",path]);
                steps.Add($"[{id}:v:0]setpts=PTS-STARTPTS,fps={p.Fps},format=rgba,scale={w}:{h},setsar=1,settb=AVTB,setpts=PTS+{N(l.At)}/TB[anim{id}]");
                steps.Add($"[{v}][anim{id}]overlay=0:0:enable='gte(t,{N(l.At)})*lt(t,{N(l.At+len)})':eof_action=repeat:shortest=0[out{id}]");
                v=$"out{id}";continue;
            }
            string scale="",src=$"{id}:v:0";
            if(l.Kind=="Video"){
                args.AddRange(Input(new(l.Input!,l.Offset,l.Offset+len)));
                if(directing&&l.CameraId!=null&&p.Switches.Any(c=>c.Target==l.CameraId)){
                    steps.Add($"[{src}]split=2[normal{id}][full{id}]");
                    src="normal"+id;feeds.Add((i,"full"+id));
                }
                int bw=Math.Max(2,(int)(w*l.Scale/200)*2),bh=Math.Max(2,(int)(h*l.Scale/200)*2);
                // The long dimension is limited to the project canvas.
                int target=Math.Max(2,(int)(Math.Min(bw,h*l.Input!.Width/(double)l.Input.Height)/2)*2);
                scale=$"scale={target}:-2,setsar=1,";
            }else if(l.Art>0){
                string movie=graph+".fx"+id+".mkv";
                assets.Add((l,movie));
                args.AddRange(["-protocol_whitelist","file","-i",movie]);
                var (fw,fh)=ArtSize(l,w,h);
                scale=$"scale={fw}:{fh},setsar=1,";
            }else{
                var file=graph+".layer"+id+".png";assets.Add((l,file));
                args.AddRange(["-protocol_whitelist","file","-loop","1","-framerate",p.Fps.ToString(),"-t",N(len+1d/p.Fps),"-i",file]);
            }
            string at=N(l.At),end=N(l.At+len),t=$"(t-{at})",ramp=N(MotionTime(l)),progress=$"min(1,{t}/{ramp})";
            string x=$"(W-w)*{N(l.X)}",y=$"(H-h)*{N(l.Y)}";
            if(l.Motion==2)x=$"-w+({x}+w)*{progress}";
            if(l.Motion==3)y=$"H+({y}-H)*{progress}";
            if(l.Motion==4)x=$"W-(W+w)*{t}/{N(l.Duration)}";
            var fade=l.Motion==1?$"fade=t=in:st=0:d={ramp}:alpha=1,fade=t=out:st={N(l.Duration-MotionTime(l))}:d={ramp}:alpha=1,":"";
            string videoIn=l.Cam==null?$"[{src}]setpts=PTS-STARTPTS,fps={p.Fps},{scale}":$"[{Skin(l,w,h,id,src,p.Fps,graph,args,steps,assets,ref slot)}]";
            string motion="";
            if(l.Cam is {Zoom:>0} skin){
                var (cw,ch)=CamSize(l,w,h);
                var mult=$"(1+{N(.01*skin.Zoom)}*clip(t/{N(Math.Min(1,l.Duration))},0,1))";
                motion=$"format=yuva420p,scale=w='2*trunc({cw/2}*{mult})':h='2*trunc({ch/2}*{mult})':eval=frame,";
            }
            steps.Add($"{videoIn}format=rgba,{fade}colorchannelmixer=aa={N(l.Alpha/100d)},{motion}settb=AVTB,setpts=PTS+{at}/TB[obj{id}]");
            steps.Add($"[{v}][obj{id}]overlay=x='{x}':y='{y}':enable='gte(t,{at})*lt(t,{end})':eof_action=repeat:repeatlast=1:shortest=0[out{id}]");
            v=$"out{id}";
        }
        if(directing&&!finished)v=Direct(p,w,h,v,"clean",feeds,steps);
        if(mix.Count>1){
            steps.Add(string.Concat(mix)+$"amix=inputs={mix.Count}:duration=first:normalize=0[mixed]");
            sound="mixed";
        }
        if(HasOutput(p,total)&&(mix.Count>1||NeedsMixer(p))){
            steps.Add($"[{sound}]volume={N(Finish(p))},alimiter=limit=0.97:level=0:latency=1[master]");
            sound="master";
        }
        return (v,sound);
    }
}
