using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    async Task Test22(){
        File.WriteAllText("Gamingtest.txt","");
        void Pass(bool ok,string msg){if(!ok)throw new IOException(msg);File.AppendAllText("Gamingtest.txt",msg+" OK\n");}
        string parent=Path.Combine(cache,"NVIDIA"),dir=Path.Combine(parent,"Diablo IV");Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"Diablo IV - Highlight.mp4");
        try{
            await Engine.Run("ffmpeg",["-nostdin","-v","error","-n",..Engine.Input(new(await Engine.Probe(SampleFiles[0]),0,2)),"-f","lavfi","-i","anullsrc=r=48000:cl=stereo","-f","lavfi","-i","anoisesrc=color=pink:amplitude=0.16:sample_rate=48000","-map","0:v:0","-map","1:a:0","-map","2:a:0","-vf","scale=5120:2880,crop=5120:1440:0:480,setsar=1,fps=60","-t","2","-c:v","hevc_nvenc","-preset","p2","-c:a","aac","-metadata:s:a:0","handler_name=Spielton","-metadata:s:a:1","handler_name=Mikrofon",file],default);
            var first=Read22(parent,[]);
            Pass(first.snapshot.Length==1&&first.ready.Length==0,"Erste Sichtung ohne Übernahme");
            using(var lockFile=new FileStream(file,FileMode.Open,FileAccess.Write,FileShare.ReadWrite))Pass(Read22(parent,first.snapshot).ready.Length==0,"Offener Schreibzugriff");
            watch22=new(parent,true,true,true);previous22=first.snapshot;
            await Refresh22();await Refresh22();
            Pass(ready22.Length==1&&ready22[0].Game=="Diablo IV"&&Clips.Length==0,"Ordner, Spiel, keine Duplikate oder automatischer Schnitt");
            var m=await Engine.Probe(file);
            Pass(m.Width==5120&&m.Height==1440&&m.Tracks22==2&&m.Rate22>59,"HEVC 5120 × 1440 60 fps mit zwei Tonspuren");
            var tags=await Labels22(m,default);
            Pass(tags[1]=="Mikrofon"&&TrackName22("SoundHandler",1)=="Tonspur 2","Spurnamen und neutrale Bezeichnung");
            SetProject(new([]),null);Width=2090;Height=998;UpdateLayout();
            var plain=await Append22(state,[new(m,0,m.Duration)],false,false,default);
            Pass(plain.Lanes.Length==0&&plain.Format==0,"Einfacher Import ohne Zusatzton");
            await TakeAsync22(ready22);
            Pass(Lanes.Length==1&&Lanes[0].Input?.Stream22==1&&Lanes[0].Alias=="Mikrofon"&&state.Format==6&&state.Fps==60,"Mikrofon als eigene Spur, Gaming-Profil");
            var film=state;
            Toggle22();UpdateLayout();var layout=CaptureLayout20();Toggle22();RestoreLayout20(layout);UpdateLayout();
            Pass(wide22&&WideColumn22.ActualWidth>250&&Side22(1300)==0,"Ultrawide, gespeicherter Arbeitsbereich, schmale Fenster");
            Jump(.6);await stripDone;await Task.Delay(660);UpdateLayout();CheckHints();Note("Ultrawide   ·   Testaufnahme mit zwei getrennten Tonspuren");Snap("Gaming22.png");
            var dlg=Dialog22();dlg.Show();await Task.Delay(180);var find=Controls(dlg).OfType<TextBox>().First();
            var items=Controls(dlg).OfType<ListBox>().First();
            find.Text="KeinTreffer";Pass(items.Items.Count==0,"Suchfilter");
            find.Text="Diablo";Pass(items.Items.Count==1,"Spielefilter");dlg.Close();
            var popup=Pop16();Entry16(popup,"NVIDIA-Aufnahmen …",()=>{});Display16(popup,SourceFolder22,true);await Task.Delay(170);Pass(popup.ActualWidth>50&&popup.Template!=null&&((MenuItem)popup.Items[0]).Style!=null,"Dunkle Menüvorlagen");popup.IsOpen=false;
            Jump(1);Split(this,new());
            Pass(Clips.Length==2&&Lanes.Length==2&&Abs(Lanes[1].Offset-1)<.01&&Lanes[1].Follow22==Clips[1].AudioId22&&Lanes[1].Follow22!=Lanes[0].Follow22,"Gekoppelter Schnitt");
            Undo(this,new());Pass(Clips.Length==1&&Lanes.Length==1,"Rückgängig");Redo(this,new());Pass(Clips.Length==2&&Lanes.Length==2,"Wiederholen");
            var path=Temp(".svs");Engine.Save(plain,path,false);Engine.Save(state,path,true);
            var saved=await Engine.Load(path);
            Pass(saved.Version==17&&saved.Lanes[1].Input?.Stream22==1&&saved.Lanes[1].Follow22==saved.Clips[1].AudioId22&&(await Engine.Load(path+".bak")).Lanes.Length==0,"Projekt 17 und Wiederherstellung älterer Kopie");
            var moved=Follow22(film,film with{Layers=[film.Lanes[0] with{At=.2}]});
            Pass(moved.Lanes[0].Follow22==null,"Eigenständig verschobene Tonspur gelöst");
            var muted=film with{Layers=[film.Lanes[0] with{Hidden=true}]};
            async Task<float> Hear(Project p){
                using var sound=new LiveMix(p,0,1);var buf=new byte[3840];float peak=0;
                for(int j=0;j<20;j++){await sound.Read(p,buf,default);peak=Max(peak,MaxSample(buf,buf.Length));}return peak;
            }
            Pass(await Hear(film)>.005&&await Hear(muted)<.001,"Vorschau mit und ohne zweite Tonspur");
            foreach(var p in new[]{saved,muted}){
                var output=Temp(".mp4");await Engine.Render(p,output,false,default);
                var result=await Engine.Probe(output);var levels=await ReadPeaks(result,default);
                Pass(result.Width==2560&&result.Height==1440&&result.Rate22>59&&(p==saved?levels.Samples.Max()>.005:levels.Samples.Max()<.001),"Export 1440p60 "+(p==saved?"mit Mikrofon":"ohne Mikrofon"));
            }
            Switch22(watch22 with{Enabled=false});Pass(ready22.Length==0&&!clock22.IsEnabled,"Ordnerüberwachung abschalten");
        }finally{
            Stop22();SetProject(new([]),null);await Task.Delay(450);
            if(File.Exists(file))File.Delete(file);
            if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
            if(!Directory.EnumerateFileSystemEntries(parent).Any())Directory.Delete(parent);
        }
    }
}
