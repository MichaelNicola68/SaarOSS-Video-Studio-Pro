using Studio;
using System.Diagnostics;
if(args.Contains("--direkt")){await DirectTests.Run(args[1],args[2],args.Contains("--lang"));return;}
// Exercise the process-wide routing used by the desktop application without requiring specific adapters.
if(args.Contains("--routing251")){
    var clip=new Clip(new Source("test.mp4",2,1920,1080,"h264",false),0,1);
    var baseline=Engine.Route251;
    try{
        foreach(var name in new[]{"h264_nvenc","h264_amf","h264_qsv","libx264","h264_mf"}){
            bool nv=name=="h264_nvenc";
            var route=new Routes251(name,"libx265",nv,false,true,true);
            Engine.Route251=new Probe251([name],["libx265"],route).Choose(1);
            var input=Engine.Input(clip);
            var output=Engine.Encode251([..input,"-c:v","h264_nvenc","-preset","p5","-cq","20","-b:v","0","test-out.mp4"]);
            if(!output.Contains(name)||output.Contains("h264_cuvid")!=nv||output.Contains("-cq")!=nv||(!nv&&output.Any(arg=>arg.Contains("nvenc"))))
                throw new Exception("Encoderwechsel "+name);
            Console.WriteLine(name+" OK");
        }
        Engine.Route251=new Routes251("","",false,false,true,true);
        try{Engine.Encode251(["-c:v","h264_nvenc"]);throw new Exception("Fehlender Encoder nicht gemeldet");}
        catch(IOException){Console.WriteLine("Fehlender Encoder erkannt");}
    }finally{Engine.Route251=baseline;}
    return;
}
var root=Path.GetFullPath(args.Length==0?".":args[0]);
if(args.Contains("--sheets")){await Engine.Sheets(Path.Combine(root,"Beispiele"));return;}
var token=Guid.NewGuid().ToString("N")[..6];
string Test(string s)=>Path.Combine(root,"Test-"+token,s);

var a=await Engine.Probe(Path.Combine(root,"Beispiele","Polarlicht.mp4"));
var b=await Engine.Probe(Path.Combine(root,"Beispiele","Morgenrot.mp4"));
Console.WriteLine(a);Console.WriteLine(b);
Directory.CreateDirectory(Path.GetDirectoryName(Test("test"))!);
var proc=Process.Start(new ProcessStartInfo(Path.Combine(Engine.Audials,"ffmpeg_x64.exe")){UseShellExecute=false,ArgumentList={"-v","error","-i",b.Path,"-f","lavfi","-i","anullsrc=r=48000:cl=stereo","-t","6","-c:v","copy","-c:a","aac",Test("stumm.mp4")}})!;
await proc.WaitForExitAsync();b=await Engine.Probe(Test("stumm.mp4"));
if(!b.Audio)throw new Exception("Testtonspur");
var c=new Clip(a,.25,2.25);var d=new Clip(b,1,3,Ramp:.5);
var legacy=JsonSerializer.Serialize(new{Clips=new[]{new{c.Media,c.Start,c.End,c.Look,c.Transition,c.Fade,c.Volume,c.Light}},Format=0,Fps=30,Version=1});
File.WriteAllText(Test("alt.svs"),legacy);
var old=await Engine.Load(Test("alt.svs"));
if(old.Clips.Single()!=c||old.Version!=1)throw new Exception("0.1.0 Import");
Engine.Save(old,Test("neu.svs"),false);
if((await Engine.Load(Test("neu.svs"))).Version!=4||File.ReadAllText(Test("alt.svs"))!=legacy)throw new Exception("Versionswechsel");
Console.WriteLine("0.1.0 zu 0.4.0 OK");
await Engine.Image(c,Test("preview.jpg"),400,default);
var extra=new Project([d with{Zoom=1.5,PanX=.2,Detached=true}],Mbit:12,Cq:16,
    Layers:[new Layer("Audio",b.Path,0,2,Offset:1,Gain:75,Input:await Engine.AudioSource(b.Path,default),Ramp:.25)],
    Captions:[new(.1,.76,"Grüße aus dem Saarland"),new(.8,2.1,"Zeile 1\nZeile 2")]);
Engine.Save(extra,Test("extra.svs"),false);
var check=await Engine.Load(Test("extra.svs"));
if(!check.Clips.SequenceEqual(extra.Clips)||!check.Lanes.SequenceEqual(extra.Lanes)||check.Mbit!=12||check.Cq!=16||!check.Subs.SequenceEqual(extra.Subs))throw new Exception("Projekt 0.4.0");
await Engine.ExtractSpeech(d,Test("sprache.wav"),default);
if(new FileInfo(Test("sprache.wav")).Length is <63000 or >65000)throw new Exception("WAV");
foreach(var rate in new[]{12,1,200,0}){
    var mp=Test($"rate{rate}.mp4");
    await Engine.Render(check with{Mbit=rate},mp,false,default);
    var meta=new ProcessStartInfo(Engine.Tool("ffprobe")){UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true,ArgumentList={"-v","error","-show_entries","stream=codec_name,bit_rate","-of","csv=p=0",mp}};
    using var read=Process.Start(meta)!;string info=await read.StandardOutput.ReadToEndAsync();await read.WaitForExitAsync();
    Console.WriteLine($"Ziel {rate} (0=CQ16): "+info.Trim().Replace("\n"," "));
    if(read.ExitCode!=0||!info.Contains("mov_text")||!info.Contains("h264")||!info.Contains("aac"))throw new Exception("MP4-Spuren");
}
Console.WriteLine("VBR, CQ, WAV, Zoom, Ton und Untertitel OK");
for(int i=0;i<Engine.Transitions.Length;i++){
    var p=new Project([c with{Look=i%Engine.Looks.Length},d with{Transition=i,Volume=70,Light=-4}],i==1?3:1,i==2?60:30);
    var file=Test(i+".mp4");
    await Engine.Render(p,file,i>2,default);
    Console.WriteLine($"{Engine.Transitions[i]}  {await Engine.Probe(file)}");
    if(i==0){
        var m=await Engine.Probe(file);
        var marks=await Engine.Scenes(new Clip(m,0,m.Duration),default);Console.WriteLine("Szenen "+string.Join(",",marks));
        if(!marks.Contains(2))throw new Exception("Szenenerkennung");
        try{await Engine.Render(p,file,false,default);throw new Exception("Schreibschutz");}catch(IOException){}
    }
}
await Engine.Render(new Project([c with{End=.85}],5,30),Test("uhd.mp4"),false,default);
await Engine.Render(new Project([d with{End=1.6}],4,60),Test("quadrat.mp4"),false,default);
await Engine.Render(new Project([c with{End=.35}],1,30),Test("mini.mp4"),false,default);
Console.WriteLine("UHD, Quadrat und kurzer Ausschnitt OK");
var project=new Project([c,d with{Transition=1},c with{Transition=2},d]);
await Engine.Render(project,Test("mix.mp4"),false,default);
Engine.Save(project,Test("a.svs"),false);
Engine.Save(new Project([c]),Test("a.svs"),true);
if(!(await Engine.Load(Test("a.svs.bak"))).Clips.SequenceEqual(project.Clips))throw new Exception("Backup");
if((await Engine.Load(Test("a.svs"))).Clips.Length!=1)throw new Exception("Projekt");
using var ct=new CancellationTokenSource(100);
try{await Engine.Render(project,Test("abbruch.mp4"),false,ct.Token);throw new Exception("Abbruch");}catch(OperationCanceledException){}
if(File.Exists(Test("abbruch.mp4")))throw new Exception("Restdatei");
var snd=await Engine.AudioSource(b.Path,default);
var combo=project with{Layers=[new Layer("Video",a.Path,.4,1.3,Motion:2,Input:a),new Layer("Audio",b.Path,.85,1.8,Gain:75,Input:snd)]};
await Engine.Render(combo,Test("mehrspur.mp4"),false,default);
var p2=new Project([c],Layers:[new Layer("Audio",b.Path,.1,1.5,Input:snd)]);
await Engine.Render(p2,Test("tonspur.mp4"),false,default);
if(!(await Engine.Probe(Test("tonspur.mp4"))).Audio)throw new Exception("Zusatzton fehlt");
Console.WriteLine("V2 und A2 OK");
Console.WriteLine("OK");

