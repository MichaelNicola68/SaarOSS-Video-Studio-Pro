using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace Studio;

internal record SpeechPart(Clip Clip,int Number,double Offset,double End);
internal record SpeechReport(Subtitle[] Lines,int Conflicts,int Silent,int NoAudio);
public partial class Editor
{
    internal static readonly string SpeechFolder=Path.Combine(AppContext.BaseDirectory,"Werkzeuge");
    internal static readonly string Whisper=Path.Combine(SpeechFolder,"whisper-cli.exe");
    internal static readonly string BaseModel=Path.Combine(SpeechFolder,"ggml-base.bin");
    internal static bool HasWhisper=>File.Exists(Whisper)&&File.Exists(BaseModel);
    internal static readonly string[] Languages=["de","en","auto"];

    static async Task VerifySpeech(CancellationToken ct){
        using var manifest=new StreamReader(typeof(Editor).Assembly.GetManifestResourceStream("Studio.WhisperHashes")!);
        while(await manifest.ReadLineAsync(ct) is string line){
            string file=Path.Combine(SpeechFolder,line[66..]);
            if(!File.Exists(file))throw new IOException("Whisper-Datei fehlt. Bitte das vollständige ZIP neu entpacken. "+Path.GetFileName(file));
            await using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,131072,true);
            if(!Convert.ToHexString(await SHA256.HashDataAsync(input,ct)).Equals(line[..64],StringComparison.OrdinalIgnoreCase))
                throw new IOException("Die Whisper-Datei "+Path.GetFileName(file)+" stimmt nicht mit der gelieferten Version überein. Bitte in einen neuen Ordner entpacken.");
        }
    }

    // Beim Überblenden gehört die erste Hälfte zum ausgehenden Clip.
    internal static IEnumerable<SpeechPart> SpeechParts(Project p,int selectedClip){
        double start=0;
        for(int i=0;i<p.Clips.Length;i++){
            Clip c=p.Clips[i];
            double incoming=Engine.Fade(p.Clips,i,p.Fps),next=i+1<p.Clips.Length?Engine.Fade(p.Clips,i+1,p.Fps):0;
            double frameLength=Math.Round(c.Length*p.Fps)/p.Fps;
            if((selectedClip<0||selectedClip==i)&&c.Media.Audio){
                double a=selectedClip<0?incoming/2:0;
                double b=Math.Min(c.Length,frameLength-(selectedClip<0?next/2:0));
                while(a<b-.0005){
                    double end=b-a>601?a+600:b;
                    yield return new(c with{Start=c.Start+a,End=c.Start+end},i+1,start+a,start+end);
                    a=end;
                }
            }
            start+=frameLength-next;
        }
    }
    static bool IsSilent(string path,CancellationToken ct){
        using var file=new BinaryReader(File.OpenRead(path));
        file.BaseStream.Position=12;
        while(file.BaseStream.Position+8<=file.BaseStream.Length){
            var name=Encoding.ASCII.GetString(file.ReadBytes(4));
            long n=file.ReadUInt32();
            if(name=="data"){
                byte[] buffer=new byte[32768];
                while(n>1){
                    ct.ThrowIfCancellationRequested();
                    int bytes=file.Read(buffer,0,(int)Math.Min(n,buffer.Length));
                    if(bytes==0)break;
                    for(int i=0;i+1<bytes;i+=2)if(BitConverter.ToInt16(buffer,i) is >10 or < -10)return false;
                    n-=bytes;
                }
                return true;
            }
            file.BaseStream.Position+=n+n%2;
        }
        throw new IOException("Die temporäre Tondatei ist unvollständig.");
    }
    internal static SpeechReport Arrange(Project p,List<Subtitle> raw,int silent,int noAudio){
        int conflicts=0,old=0;
        List<Subtitle> kept=[];
        var saved=p.Subs.OrderBy(x=>x.From).ToArray();
        foreach(var cue in raw.OrderBy(x=>x.From)){
            double from=Math.Max(cue.From,kept.Count==0?0:kept[^1].To);
            while(old<saved.Length&&saved[old].To<=from)old++;
            if(cue.To<=from||old<saved.Length&&saved[old].From<cue.To){conflicts++;continue;}
            kept.Add(cue with{From=from});
        }
        return new(kept.ToArray(),conflicts,silent,noAudio);
    }
    internal async Task<SpeechReport> Listen(Project p,int selectedClip,int language,Action<double,string> progress,CancellationToken ct,bool translate=false){
        if(language<0||language>=Languages.Length)throw new IOException("Sprache prüfen.");
        bool local=HasWhisper;
        if(translate&&!local)throw new IOException("Whisper fehlt für die englische Übersetzung.");
        var desktop=Path.Combine(AppContext.BaseDirectory,"SaarOSS-Sprache.exe");
        if(local){
            progress(0,"Whisper wird geprüft …");
            await VerifySpeech(ct);
        }else{
            if(language!=0)throw new IOException("Bitte für diese Sprache das vollständige ZIP mit Whisper entpacken.");
            await SpeechProcess(desktop,[],ct);
        }
        List<Subtitle> lines=[];
        var parts=SpeechParts(p,selectedClip).ToArray();
        double total=parts.Sum(x=>x.Clip.Length),done=0;
        int silent=0;
        foreach(var part in parts){
            ct.ThrowIfCancellationRequested();
            string wav=Temp(".wav"),stem=Temp("-text");
            try{
                var at=$"Clip {part.Number}  ·  {Time(part.Offset)} bis {Time(part.End)}";
                progress(done/total,"Ton wird vorbereitet   ·   "+at);
                await Engine.ExtractSpeech(part.Clip,wav,ct);
                if(await Task.Run(()=>IsSilent(wav,ct),ct)){silent++;continue;}
                progress(done/total,"Sprache wird erkannt   ·   "+at);
                Subtitle[] input;
                if(local){
                    string threads=Math.Clamp(Environment.ProcessorCount/2,1,8).ToString();
                    await SpeechProcess(Whisper,[..(translate?new[]{"-tr"}:Array.Empty<string>()),"-m",BaseModel,"-l",Languages[language],"-f",wav,"-osrt","-of",stem,"-np","-ml","74","-sow","-sns","-t",threads],ct);
                    input=ReadSrt(stem+".srt");
                }else input=SpeechLines(await SpeechProcess(desktop,[wav],ct));
                foreach(var c in input){
                    var words=Regex.Replace(c.Text,@"\s+"," ").Trim();
                    double a=Math.Round(part.Offset+Math.Max(0,c.From),3),b=Math.Round(Math.Min(part.End,part.Offset+c.To),3);
                    if(b>a&&words.Length>0)lines.Add(new(a,b,words));
                }
                if(lines.Count>20000)throw new IOException("Sehr viele Vorschläge. Bitte einzelne Clips auswählen.");
            }finally{Engine.Clean(wav);Engine.Clean(stem+".srt");done+=part.Clip.Length;}
        }
        ct.ThrowIfCancellationRequested();
        return Arrange(p,lines,silent,selectedClip<0?p.Clips.Count(c=>!c.Media.Audio):0);
    }
}
