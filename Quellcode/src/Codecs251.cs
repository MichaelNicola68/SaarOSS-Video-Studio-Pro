using System.Diagnostics;
namespace Studio;

// Each codec is selected independently. Probe actual frames rather than trusting -encoders.
internal sealed record Routes251(string H264,string Hevc,bool Cuvid264,bool Cuvid265,bool Soft264,bool Soft265,bool Qsv264=false,bool Qsv265=false){
    internal string Pick(bool hevc)=>hevc?Hevc:H264;
    internal bool Soft(string codec)=>codec=="h264"?Soft264:Soft265;
    internal string Decoder(string codec,bool preferGpu){
        bool hd=codec=="h264";
        if(!preferGpu&&Soft(codec))return "";
        if(hd?Cuvid264:Cuvid265)return codec+"_cuvid";
        if(hd?Qsv264:Qsv265)return codec+"_qsv";
        return "";
    }
}
public static partial class Engine {
    internal static volatile Routes251? Route251;
    internal static int QueueMB251=32;
    internal static string Label251(string codec)=>codec switch{
        ""=>"nicht verfügbar",_ when codec.EndsWith("_nvenc")=>"NVIDIA NVENC",_ when codec.EndsWith("_qsv")=>"Intel Quick Sync",
        _ when codec.EndsWith("_amf")=>"AMD AMF",_ when codec.EndsWith("_mf")=>"Windows MF",_=>"CPU · "+codec};
    internal static string Name251(bool hevc)=>Label251(Route251?.Pick(hevc)??"h264_nvenc");
    internal static string[] Encode251(IEnumerable<string> source,Routes251? selected=null){
        var route=selected??Route251;
        var a=source.ToArray();
        if(route==null)return a;
        var result=new List<string>();
        for(int i=0;i<a.Length;i++){
            if(a[i]!="-c:v"||i+1>=a.Length){result.Add(a[i]);continue;}
            string old=a[++i];
            if(old is "h264_cuvid" or "hevc_cuvid"){
                string decoder=route.Decoder(old[..4],true);
                if(decoder!="")result.AddRange(["-c:v",decoder]);
                continue;
            }
            if(old is not ("h264_nvenc" or "hevc_nvenc")){result.AddRange(["-c:v",old]);continue;}
            var enc=route.Pick(old=="hevc_nvenc");
            if(enc=="")throw new IOException("Kein einsatzbereiter "+(old=="hevc_nvenc"?"HEVC":"H.264")+"-Encoder. Bitte Studio + → Hardware-Manager prüfen.");
            result.AddRange(["-c:v",enc]);
            if(old==enc)continue;
            var options=new Dictionary<string,string>();
            while(i+2<a.Length&&a[i+1] is "-preset" or "-tune" or "-rc" or "-cq" or "-b:v" or "-bufsize" or "-maxrate"){
                options[a[i+1]]=a[i+2];i+=2;
            }
            bool speed=options.GetValueOrDefault("-preset") is "p2" or "p3";
            if(enc.StartsWith("libx")){
                result.AddRange(["-preset",speed?"ultrafast":"veryfast","-threads",Math.Clamp(Environment.ProcessorCount/2,1,16).ToString()]);
                if(enc=="libx265")result.AddRange(["-x265-params","pools=4:frame-threads=2:log-level=error"]);
            }
            if(options.TryGetValue("-cq",out var cq)){
                if(enc.EndsWith("_qsv"))result.AddRange(["-global_quality",cq]);
                else if(enc.EndsWith("_amf"))result.AddRange(["-rc","cqp","-qp_i",cq,"-qp_p",cq]);
                else if(enc.EndsWith("_mf"))result.AddRange(["-rate_control","quality","-quality",Math.Clamp(100-2*(int.Parse(cq)-10),1,100).ToString()]);
                else result.AddRange(["-crf",cq]);
            }
            foreach(string k in new[]{"-b:v","-maxrate","-bufsize"})
                if(options.TryGetValue(k,out var val)&&val!="0"&&(!options.ContainsKey("-cq")||enc.StartsWith("libx")))result.AddRange([k,val]);
        }
        return result.ToArray();
    }
}

internal sealed record Probe251(string[] H264,string[] Hevc,Routes251 Initial){
    internal static string Pick(string[] valid,int pref){
        string suffix=pref switch{1=>"_nvenc",2=>"_amf",3=>"_qsv",4=>"cpu",_=>""};
        return valid.FirstOrDefault(x=>suffix=="cpu"?x.StartsWith("libx")||x.EndsWith("_mf"):x.EndsWith(suffix))??valid.FirstOrDefault()??"";
    }
    internal Routes251 Choose(int pref)=>Initial with{H264=Pick(H264,pref),Hevc=Pick(Hevc,pref)};
    internal static async Task<bool> Trial(IEnumerable<string> args,CancellationToken cancel,int ms=5000){
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(ms);
        try{
            var info=new ProcessStartInfo(Engine.Tool("ffmpeg")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
            foreach(var item in new[]{"-v","error","-nostdin","-n"}.Concat(args))info.ArgumentList.Add(item);
            timeout.Token.ThrowIfCancellationRequested();
            using var proc=Process.Start(info)!;
            using var reg=timeout.Token.Register(()=>{try{proc.Kill(true);}catch{}});
            var drain=Task.WhenAll(proc.StandardOutput.ReadToEndAsync(),proc.StandardError.ReadToEndAsync());
            await proc.WaitForExitAsync().ConfigureAwait(false);await drain.ConfigureAwait(false);
            return !timeout.IsCancellationRequested&&proc.ExitCode==0;
        }catch{return false;}
    }
    internal static async Task<Probe251> Scan(string directory,string[] vendors,CancellationToken ct){
        bool nvidia=vendors.Length==0||vendors.Contains("NVIDIA"),intel=vendors.Length==0||vendors.Contains("Intel"),amd=vendors.Length==0||vendors.Contains("AMD");
        async Task<(string[] supported,bool gpu,bool soft,bool qsv)> Check(string codec){
            string path=Path.Combine(directory,"svs-probe-"+Guid.NewGuid().ToString("N")+".mp4");
            var list=new List<string>();
            try{
                var options=new List<string>();
                if(nvidia)options.Add(codec+"_nvenc");
                if(amd)options.Add(codec+"_amf");
                if(intel)options.Add(codec+"_qsv");
                options.Add(codec=="h264"?"libx264":"libx265");options.Add(codec+"_mf");
                foreach(var test in options){
                    ct.ThrowIfCancellationRequested();
                    bool first=list.Count==0;
                    if(first&&File.Exists(path))Engine.Clean(path);
                    var settings=new Routes251(test,test,false,false,false,false);
                    string[] encode=["-f","lavfi","-i","testsrc2=s=640x360:r=30","-frames:v","5","-an","-c:v",codec+"_nvenc","-preset","p5","-cq","21","-b:v","0","-pix_fmt","yuv420p"];
                    if(await Trial(Engine.Encode251(first?[..encode,path]:[..encode,"-f","null","-"],settings),ct).ConfigureAwait(false))list.Add(test);
                }
                string sample=codec=="h264"?Path.Combine(AppContext.BaseDirectory,"Beispiele","Polarlicht.mp4"):path;
                if(!File.Exists(sample))sample=path;
                if(!File.Exists(sample))return (list.ToArray(),false,false,false);
                Task<bool> Decode(string decoder)=>Trial([..(decoder==""?Array.Empty<string>():new[]{"-c:v",decoder}),"-i",sample,"-an","-frames:v","2","-f","null","-"],ct,3500);
                bool soft=await Decode("").ConfigureAwait(false);
                bool gpu=nvidia&&await Decode(codec+"_cuvid").ConfigureAwait(false);
                bool qsv=intel&&!gpu&&!soft&&await Decode(codec+"_qsv").ConfigureAwait(false);
                return (list.ToArray(),gpu,soft,qsv);
            }finally{Engine.Clean(path);}
        }
        var a=Check("h264");var b=Check("hevc");
        await Task.WhenAll(a,b).ConfigureAwait(false);ct.ThrowIfCancellationRequested();
        var h=a.Result;var v=b.Result;
        return new(h.supported,v.supported,new(Pick(h.supported,0),Pick(v.supported,0),h.gpu,v.gpu,h.soft,v.soft,h.qsv,v.qsv));
    }
}
