using Microsoft.Win32;
using NAudio.Wave;
using System.Runtime.InteropServices;
using System.Security;
using static System.Math;
namespace Studio;
internal record Speaker19(string Name,string Id){
    public override string ToString()=>Name;
    internal static Speaker19[] Installed(){
        List<Speaker19> list=[];
        foreach(string root in new[]{@"SOFTWARE\Microsoft\Speech_OneCore\Voices\Tokens",@"SOFTWARE\Microsoft\Speech\Voices\Tokens"}){
            using var k=Registry.LocalMachine.OpenSubKey(root);if(k==null)continue;
            foreach(string item in k.GetSubKeyNames()){
                using var token=k.OpenSubKey(item);if(token==null)continue;
                string name=token.GetValue(null)?.ToString()??item;
                if(!list.Any(v=>v.Name==name))list.Add(new(name,token.Name));
            }
        }
        return list.ToArray();
    }
    static dynamic Com(string cls)=>Activator.CreateInstance(Type.GetTypeFromProgID("SAPI."+cls,true)!)!;
    void Speak(string text,string path,int rate,int pitch,CancellationToken ct){
        if(!Installed().Contains(this)||text.Trim().Length is 0 or >5000)throw new IOException("Bitte eine installierte Stimme und 1 bis 5000 Zeichen wählen.");
        dynamic v=Com("SpVoice"),token=Com("SpObjectToken"),stream=Com("SpFileStream");
        try{
            token.SetId(Id);v.Voice=token;v.Rate=Clamp(rate,-8,8);
            stream.Open(path,3);
            try{
                v.AudioOutputStream=stream;
                string xml="<pitch absmiddle=\""+Clamp(pitch,-8,8)+"\">"+SecurityElement.Escape(text)+"</pitch>";
                v.Speak(xml,9);
                while(!v.WaitUntilDone(100)){
                    if(ct.IsCancellationRequested){v.Speak("",3);ct.ThrowIfCancellationRequested();}
                }
            }finally{stream.Close();}
        }finally{Marshal.FinalReleaseComObject(v);Marshal.FinalReleaseComObject(stream);Marshal.FinalReleaseComObject(token);}
    }
    internal async Task<Source> Synthesize(Subtitle[] lines,string root,int rate,int pitch,bool timed,Action<string> info,CancellationToken ct){
        if(lines.Length is 0 or >1000)throw new IOException("Bitte 1 bis 1000 Sprachsegmente wählen.");
        Directory.CreateDirectory(root);
        var dest=Path.Combine(root,$"Stimme-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.wav");
        var tmp=dest+".tmp";
        try{
            using(var output=new WaveFileWriter(tmp,new WaveFormat(24000,16,1))){
                byte[] zero=new byte[48000];
                void Pad(double until){
                    long target=(long)Round(until*24000)*2;
                    if(target>3600000000)throw new IOException("Bitte in kürzeren Abschnitten vertonen.");
                    while(output.Length<target){ct.ThrowIfCancellationRequested();output.Write(zero,0,(int)Min(zero.Length,target-output.Length));}
                }
                int i=0;
                foreach(var s in lines){
                    ct.ThrowIfCancellationRequested();info($"Lokale Stimme    ·    {++i} / {lines.Length}");
                    var raw=Path.Combine(Engine.Work25,Guid.NewGuid()+".wav");var converted=raw+".pcm";
                    try{
                        await Task.Run(()=>Speak(s.Text,raw,rate,pitch,ct),ct);
                        double len;using(var wav=new WaveFileReader(raw))len=wav.TotalTime.TotalSeconds;
                        if(len<.05)throw new IOException("Diese Stimme hat keinen Ton ausgegeben.");
                        double span=s.To-s.From;
                        if(timed&&(span<.1||len/span>3||output.Length/48000d>s.From+.001))throw new IOException("Text zu lang oder Zeitfenster überlappen sich. Bitte kürzen oder Tempo erhöhen. "+SoundRoom.Stamp(s.From));
                        var factor=timed?Max(1,len/span):1;
                        var filter="atempo="+Engine.N(Sqrt(factor))+",atempo="+Engine.N(Sqrt(factor));
                        await Engine.Run("ffmpeg",["-nostdin","-v","error","-n","-i",raw,"-af",filter,"-ar","24000","-ac","1","-f","s16le",converted],ct);
                        if(timed)Pad(s.From);
                        var bytes=await File.ReadAllBytesAsync(converted,ct);
                        output.Write(bytes,0,timed?(int)Min(bytes.Length,(long)Round(s.To*24000)*2-output.Length):bytes.Length);
                        if(timed)Pad(s.To);
                    }finally{Engine.Clean(raw);Engine.Clean(converted);}
                }
            }
            ct.ThrowIfCancellationRequested();File.Move(tmp,dest);
            return await Engine.AudioSource(dest,ct);
        }finally{Engine.Clean(tmp);}
    }
}
