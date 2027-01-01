using Microsoft.Win32;
using System.Windows;
namespace Studio;

public static partial class Engine
{
    // Keep the reverse filter's decoded frame history bounded, even for ultrawide captures.
    public static async Task<Source> TimeCopy(Clip clip,double speed,bool backward,int fps,string path,CancellationToken ct,Action<double>? update=null,Timing? timing=null){
        if(!Local(path)||File.Exists(path)||!path.EndsWith(".mp4",StringComparison.OrdinalIgnoreCase))throw new IOException("Bitte einen neuen lokalen MP4-Dateinamen wählen. Vorhandene Dateien bleiben erhalten.");
        if(speed is not (.25 or .5 or 1 or 1.5 or 2 or 4)||fps is not (30 or 60)||backward&&speed!=1)throw new IOException("Ungültiges Tempo.");
        if(timing!=null&&(backward||speed!=1||timing.A is <.25 or >4||timing.B is <.25 or >4||timing.C is <.25 or >4||timing.Hold is <0 or >600))throw new IOException("Ungültige Kurve.");
        double length=timing?.Length(clip.Length)??clip.Length/speed;
        if(!double.IsFinite(length)||length<.1||length>86400)throw new IOException("Der neue Clip muss zwischen 0,1 Sekunden und 24 Stunden lang sein.");
        string folder=Path.Combine(Path.GetDirectoryName(path)!,".svs-tempo-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string temp=Path.Combine(folder,"video.mp4"),list=Path.Combine(folder,"parts.txt");
        List<string> parts=[];
        bool sound=timing is not {Hold:>0}&&clip.Media.Audio&&!clip.Detached;
        string codec=Math.Max(clip.Media.Width,clip.Media.Height)>4096?"hevc_nvenc":"h264_nvenc";
        string[] encoder=["-c:v",codec,"-preset","p4","-cq","16","-b:v","0","-pix_fmt","yuv420p"];
        string[] audio=sound?["-map","0:a:0","-c:a","aac","-b:a","192k"]:["-an"];
        try{
            if(!backward){
                string rate=speed==4?"atempo=2,atempo=2":speed==.25?"atempo=.5,atempo=.5":"atempo="+N(speed);
                string vf=timing?.Filter(clip.Length,fps)??$"setpts=(PTS-STARTPTS)/{N(speed)},fps={fps},tpad=stop_mode=clone:stop_duration=1";
                if(timing!=null&&sound)rate=timing.Sound(list,clip.Length,ct);
                string[] soundFilter=sound?["-af",rate+",apad"]:[]; 
                await Run("ffmpeg",["-nostdin","-v","error","-n","-progress","pipe:1",..Input(clip),"-map","0:v:0","-vf",$"scale=trunc(iw/2)*2:trunc(ih/2)*2,{vf}",..encoder,..audio,..soundFilter,"-t",N(length),"-movflags","+faststart",temp],ct,x=>update?.Invoke(Math.Clamp(x/length,0,.98)),workingDirectory:folder);
            }else{
                int total=(int)Math.Round(length*fps);
                int maxFrames=Math.Clamp((int)(128L*1024*1024/(2L*clip.Media.Width*clip.Media.Height)),3,4*fps);
                int count=(total+maxFrames-1)/maxFrames;
                using(var manifest=new StreamWriter(list,false,new System.Text.UTF8Encoding(false))){
                    for(int i=0;i<count;i++){
                        ct.ThrowIfCancellationRequested();
                        int end=(int)((long)total*(count-i)/count),start=(int)((long)total*(count-i-1)/count);
                        double len=(end-start)/(double)fps;
                        var cut=clip with{Start=clip.Start+start/(double)fps,End=Math.Min(clip.End,clip.Start+end/(double)fps)};
                        string name=$"teil{i:D6}.mkv",part=Path.Combine(folder,name);
                        parts.Add(part);
                        string[] pcm=sound?["-map","0:a:0","-af",$"aresample=48000,apad,atrim=duration={N(len)},areverse,asetpts=PTS-STARTPTS","-ac","2","-c:a","pcm_s16le"]:["-an"];
                        await Run("ffmpeg",["-nostdin","-v","error","-n",..Input(cut),"-map","0:v:0","-vf",$"scale=trunc(iw/2)*2:trunc(ih/2)*2,fps={fps},tpad=stop_mode=clone:stop_duration=1,trim=end_frame={end-start},reverse,setpts=N/({fps}*TB)",..encoder,"-bf","0",..pcm,part],ct);
                        manifest.WriteLine($"file {name}\nduration {N(len)}");
                        update?.Invoke(.92*(i+1)/count);
                    }
                }
                await Run("ffmpeg",["-nostdin","-v","error","-n","-protocol_whitelist","file","-f","concat","-safe","1","-i","parts.txt","-map","0:v:0","-c:v","copy",..audio,"-movflags","+faststart","video.mp4"],ct,workingDirectory:folder);
            }
            var saved=await Probe(temp,ct);
            if(Math.Abs(saved.Duration-length)>.13||saved.Audio!=sound||saved.Width!=clip.Media.Width/2*2||saved.Height!=clip.Media.Height/2*2)throw new IOException("Die Prüfung der Zeitkopie ist fehlgeschlagen.");
            ct.ThrowIfCancellationRequested();File.Move(temp,path);return saved with{Path=path};
        }finally{
            foreach(var part in parts)Clean(part);
            Clean(list);Clean(temp);try{Directory.Delete(folder);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}

public partial class Editor
{
    static readonly double[] Speeds=[.25,.5,1.5,2,4,1];
    async void MakeCopy(object s,RoutedEventArgs e){
        if(Current is not Clip c||whole||busy||Speed.SelectedIndex<0)return;
        double rate=Speeds[Speed.SelectedIndex];bool back=rate==1;
        string suffix=back?"Rückwärts":Engine.N(rate)+"x";
        var dlg=new SaveFileDialog{InitialDirectory=Options25.StartPath(Setup25.Export),Title="Zeitkopie speichern und an V1 anhängen",FileName=NameOf(c.Media)+"-"+suffix+".mp4",Filter="Neues Video|*.mp4",OverwritePrompt=false};
        if(dlg.ShowDialog(this)!=true)return;
        await Work("Zeitkopie wird berechnet …",async ct=>{
            Progress.IsIndeterminate=false;
            var copy=await Engine.TimeCopy(c,rate,back,state.Fps,dlg.FileName,ct,x=>Progress.Value=x);
            media.Add(copy);Replace([..Clips,new Clip(copy,0,copy.Duration,Volume:c.Volume)],Clips.Length);
            await Thumbs(ct);Note("Zeitkopie angehängt. Die neue MP4 bitte zusammen mit dem Projekt behalten.");
        });
    }
}
