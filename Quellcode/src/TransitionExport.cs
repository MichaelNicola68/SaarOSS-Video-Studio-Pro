using System.Diagnostics;
using System.Text;
namespace Studio;

public static partial class Engine
{
    // Compute only the overlapping frames. Stage each short segment losslessly
    // so the normal graph can still handle mixing, captions and overlay tracks.
    static async Task Stage(Clip left,Clip right,double fade,int fps,int w,int h,bool preview,
                            string target,string? leftTitle,string? rightTitle,CancellationToken cancel,Action<double>? report){
        int frames=(int)Math.Round(fade*fps);
        string script=target+".txt";
        List<string> args=["-v","error","-nostdin","-filter_complex_threads","4"];
        List<string> overlay=[];
        List<string> graph=[];
        int nextTitle=2;
        void Side(Clip clip,int n,string? title){
            int end=(int)Math.Round(clip.Length*fps);
            int before=n==0?end-frames:0;
            // Keep the five-frame motion history. Shake uses the original frame counter.
            int start=Math.Max(0,before-5);
            var part=clip with{Start=clip.Start+start/(double)fps,End=Math.Min(clip.End,clip.Start+(before+frames+2)/(double)fps)};
            args.AddRange(Input(part));
            var filter=Filter(part);
            var area=PixelArea(part,n,Math.Min(w,(int)Math.Round(h*(double)ViewWidth(clip)/clip.Media.Height)));
            if(clip.Look==18&&start>0){
                filter=filter.Replace("in*",$"(in+{start})*");
                area=area.Replace("in*",$"(in+{start})*");
            }
            string tag=title==null?$"src{n}":$"raw{n}";
            graph.Add($"[{n}:v:0]setpts=PTS-STARTPTS,fps={fps},{Motion(part,fps,preview?h:0,n)}scale={w}:{h}:force_original_aspect_ratio=decrease:force_divisible_by=2,{area}pad={w}:{h}:(ow-iw)/2:(oh-ih)/2,setsar=1,format=yuv420p,"+(filter==""?"":filter+",")+$"tpad=stop_mode=clone:stop_duration=3,trim=start_frame={before-start}:end_frame={before-start+frames},setpts=PTS-STARTPTS[{tag}]");
            if(title!=null){
                overlay.AddRange(["-protocol_whitelist","file","-i",title]);
                graph.Add($"[raw{n}][{nextTitle++}:v:0]overlay=0:0:eof_action=repeat:repeatlast=1,format=yuv420p[src{n}]");
            }
        }
        Side(left,0,leftTitle);Side(right,1,rightTitle);
        graph.Add("[src1][src0]vstack=shortest=1,format=bgra[pair]");
        static void Stop(Process p){try{if(!p.HasExited)p.Kill(true);}catch{}}
        static Process StartProcess(string[] command,bool read){
            var info=new ProcessStartInfo(Tool("ffmpeg")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=!read,RedirectStandardOutput=read,RedirectStandardError=true};
            foreach(var item in command)info.ArgumentList.Add(FilterOption(item,info.FileName));
            return Process.Start(info)??throw new IOException("FFmpeg nicht verfügbar.");
        }
        try{
            await File.WriteAllTextAsync(script,string.Join(";\n",graph),new UTF8Encoding(false),cancel);
            using var decoder=StartProcess([..args,..overlay,"-filter_complex_script",script,"-map","[pair]","-frames:v",frames.ToString(),"-f","rawvideo","pipe:1"],true);
            using var stopDecode=cancel.Register(()=>Stop(decoder));
            var errors=decoder.StandardError.ReadToEndAsync();
            try{
                using var encoder=StartProcess(["-v","error","-nostdin","-n","-f","rawvideo","-pixel_format","bgra","-video_size",$"{w}x{h}","-framerate",fps.ToString(),"-i","pipe:0","-c:v","ffv1","-level","3","-threads","4","-pix_fmt","yuv420p",target],false);
                using var stopEncode=cancel.Register(()=>Stop(encoder));
                var failure=encoder.StandardError.ReadToEndAsync();
                try{
                    int size=checked(w*h*4);
                    var both=new byte[2*size];var dest=new byte[size];
                    Phase[] phase=[new(0,fade,right.Transition,right.Blend)];
                    for(int i=0;i<frames;i++){
                        if(await decoder.StandardOutput.BaseStream.ReadAtLeastAsync(both,both.Length,false,cancel)!=both.Length)
                            throw new IOException("Bild fehlt in der Überblendung. "+await errors);
                        var image=Frame(both,dest,w,h,(double)i/fps,phase);
                        await encoder.StandardInput.BaseStream.WriteAsync(image.AsMemory(0,size),cancel);
                        report?.Invoke((i+1d)/frames);
                    }
                    encoder.StandardInput.Close();
                    await Task.WhenAll(decoder.WaitForExitAsync(cancel),encoder.WaitForExitAsync(cancel));
                    if(decoder.ExitCode!=0||encoder.ExitCode!=0)throw new IOException("Übergang konnte nicht erstellt werden. "+await errors+await failure);
                }finally{Stop(encoder);if(!encoder.HasExited)encoder.WaitForExit(2000);}
            }finally{Stop(decoder);if(!decoder.HasExited)decoder.WaitForExit(2000);}
        }catch(Exception) when(cancel.IsCancellationRequested){throw new OperationCanceledException(cancel);}
        finally{Clean(script);}
    }
}
