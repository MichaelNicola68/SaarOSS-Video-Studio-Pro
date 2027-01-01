using Studio;
using System.Diagnostics;
static class DirectTests {
 public static async Task Run(string path,string folder,bool full){
    var t=await SmartTools.Locate(default);
    Directory.CreateDirectory(folder);
    var file=await Engine.Probe(path);
    var fps=(int)Math.Round(file.Rate22);
    var cuts=full?new[]{new Clip(file,52,252),new Clip(file,465,665.4,Transition:1,Fade:.4),new Clip(file,893,1093.4,Transition:1,Fade:.4)}:
        new[]{new Clip(file,0,.5),new Clip(file,.5,.98,Transition:1,Fade:.1)};
    var p=new Project(cuts,Fps:fps,Captions:[new(.03,.38,"SaarOSS • Test")]);
    if(full&&Math.Abs(Engine.Length(p)-600)>.0001)throw new IOException("Schnittlänge");
    var film=await t.Analyze(p,default);
    Console.WriteLine($"{Engine.Size(p)} · {Engine.Length(p)}s · {fps} fps · {film}");
    foreach(var (k,review) in full?new[]{(1,0)}:new[]{(1,0),(0,1),(3,2),(2,0)}){
        var (w,h)=Engine.Size(p);
        if(k==3&&w>4096) (w,h)=(2560,1440);
        var enc=await t.Detect(k,w,h,fps,default);
        var job=new SmartJob(t,(w,h),k,film.Rate(w,h,fps,k,1,0),review,enc);
        Console.WriteLine($"Start {enc} mit {job.Rate} Mbit/s");
        var sw=Stopwatch.StartNew();
        var dest=Path.Combine(folder,$"Film-{k}.mp4");
        var last=-1;
        await Engine.Render(p,dest,false,default,x=>{int a=(int)(x*20);if(last!=a){Console.WriteLine($"{a*5}% {sw.Elapsed.TotalSeconds:F1} s");last=a;}},smart:job);
        if((job.Score==null)!=(review==0))throw new Exception("SSIM");
        Console.WriteLine($"{enc} OK {job.Frames} Bilder, {job.Compared} verglichen, SSIM {job.Score}, {new FileInfo(dest).Length} Bytes");
        try{await Engine.Render(p,dest,false,default,smart:job);throw new Exception("Schutz fehlt");}catch(IOException){}
    }
 }
}
