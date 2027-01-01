using System.Windows;
using System.Windows.Controls;
using static System.Math;
namespace Studio;
public partial class Editor {
    async Task Test27(){
        File.WriteAllText("Test27.txt","");
        void Pass(bool ok,string msg){File.AppendAllText("Test27.txt",msg+(ok?" OK":" FEHLER")+"\n");if(!ok)throw new IOException(msg);}
        string file=Temp(".mp4");
        await Engine.Run("ffmpeg",["-nostdin","-v","error","-n","-stream_loop","-1",..Engine.Input(new(await Engine.Probe(SampleFiles[0]),0,26)),"-f","lavfi","-i","anullsrc=r=48000:cl=stereo","-f","lavfi","-i","anoisesrc=color=pink:amplitude=0.07:sample_rate=48000",
            "-map","0:v:0","-map","1:a:0","-map","2:a:0","-vf","fps=10,scale=2560:1440,crop=2560:720:0:300,eq=brightness='if(between(t,5,12)+between(t,17,25),0.23*sin(t*4),0)':eval=frame,scale=5120:1440,setsar=1","-t","26","-c:v","hevc_nvenc","-preset","p2","-c:a","aac",file],default);
        var media=await Engine.Probe(file);
        var p=new Project([new(media,0,media.Duration)],Notes:[new(3,"Mein Favorit",4)]);
        Pass(media.Width==5120&&media.Height==1440&&media.Tracks22==2,"5120 × 1440 mit zwei Tonspuren");
        var data=Enumerable.Range(1,48).Select(i=>new Sample23(i<=23?6:14,65,.2,.08,.08,.3,(ulong)i*52678911393,.23+i*.011)).ToList();
        var find=GameScan23.Detect(p,0,0,data,3,default,1);
        Pass(find.Any(x=>x.Kind==GameKind23.Travel)&&find.Any(x=>x.Highlight)&&!GameScan23.Detect(p,0,0,data,3,default,2).Any(x=>x.Highlight),"Diablo IV und Battlefield gewichten unterschiedlich");
        var rgb=new byte[GameScan23.W*GameScan23.H*3];
        for(int i=0;i<rgb.Length;i++)if(i/3%GameScan23.W>68)rgb[i]=200;
        Pass(GameScan23.Inspect(rgb,new byte[rgb.Length/3],new byte[rgb.Length/3],false).Center>.7,"Bewegung im rechten Bilddrittel");
        var copied=Game27.Mark(p,find);
        Pass(copied.Notes!.Any(m=>m.Color==1)&&copied.Notes!.Any(m=>m.Color==2)&&copied.Notes!.Any(m=>m.Color==4)&&p.Notes!.Length==1,"Markierungskopie ohne Änderung am Original");
        var large=p with{Clips=Enumerable.Repeat(p.Clips[0],130).ToArray()};
        var all=Enumerable.Range(0,130).Select(i=>new Scene23(GameKind23.Action,new(i,0,6,i*26,false),i+5)).ToArray();
        foreach(int limit in new[]{60,180,300,600,137}){
            double t=Engine.Length(Movie24.Build(large,all,limit,1,6));
            Pass(t<=limit+.001&&t>limit-1,"Ziel "+limit+" s mit Blenden");
        }
        var audio=await ReplayProject25(media);
        var hits=new[]{0,1}.Select(i=>new Scene23(GameKind23.Action,new(0,5+i*12,7+i*12,5+i*12,false),32){Focus27=[.28,.38,.55,.72]}).ToArray();
        var shortFilm=Movie24.Build(audio,hits,60,1,3,3,1,true);
        var first=shortFilm.Clips[0];
        Pass(shortFilm.Lanes.Length==2&&shortFilm.Lanes[1].Follow22==shortFilm.Clips[1].AudioId22&&shortFilm.Lanes[1].Offset==17&&shortFilm.Lanes[0].Follow22!=shortFilm.Lanes[1].Follow22,"Gekoppelte Tonspuren und Quellzeiten");
        Pass(first.Game?.Parts.Length==2&&first.Camera?.Length==4&&first.Camera[0].Focus<first.Camera[3].Focus&&Engine.ViewWidth(first)==810,"9:16 Kamera und HUD");
        var wide=Movie24.Build(audio,hits,180,0,6,2,1);
        Pass(Engine.ViewWidth(wide.Clips[0])==2560&&Engine.Length(wide)==4&&wide.Lanes.Length==0,"16:9 mit Originalhöhe, kein Auffüllen");
        var path=Temp(".svs");Engine.Save(p,path,false);Engine.Save(shortFilm,path,true);
        var back=await Engine.Load(path);
        Pass(back.Lanes.Length==2&&(await Engine.Load(path+".bak")).Notes?.Length==1,"Speichern, Laden und Wiederherstellung");
        var dest=Temp(".mp4");await Engine.Render(back,dest,false,default);var encoded=await Engine.Probe(dest);
        Pass(encoded.Width==1080&&encoded.Height==1920&&encoded.Audio&&Abs(encoded.Duration-3.6)<.15,"MP4 mit HUD, Kamerafahrt, Überblendung und Ton");
        SetProject(p,null);
        var ui=new GameReview23(this,p);ui.Show();
        try{
            ui.Profile27.SelectedIndex=1;await ui.Analyze();await Task.Delay(600);ui.UpdateLayout();
            Pass(ui.Auto27.IsEnabled&&ui.Ribbon27.Children.Count>2&&ui.Progress.Value==100&&!ui.AcceptButton.IsEnabled,"Interaktive Zeitleiste "+ui.Status.Text);
            ui.Filter.SelectedIndex=1;
            Pass(ui.Guard27.IsEnabled,"Schutz verfügbar");
            PressButton(ui.Guard27);Pass(!ui.Decision.IsEnabled&&ui.Guard27.IsEnabled,"Schutz aktiv");
            PressButton(ui.Guard27);Pass(ui.Decision.IsEnabled,"Manuelle Sperre aufgehoben");
            ui.Filter.SelectedIndex=0;
            for(int i=0;i<80&&ui.Still.Source==null;i++)await Task.Delay(100);
            Pass(ui.Still.Source!=null,"Originalvorschau bereit");
            ui.UpdateLayout();Picture18(ui,"Gaming27.png");
            bool ok=false;
            _=Dispatcher.BeginInvoke(new Action(()=>{
                var w=ui.OwnedWindows.Cast<Window>().FirstOrDefault(w=>w.IsVisible);
                if(w==null)return;
                try{
                    var box=(StackPanel)((ScrollViewer)w.Content).Content;
                    var menus=box.Children.OfType<ComboBox>().ToArray();
                    var input=box.Children.OfType<TextBox>().Single();
                    var button=((StackPanel)box.Children[box.Children.Count-1]).Children.OfType<Button>().Last();
                    menus[0].SelectedIndex=8;input.Text="0";bool blocked=!button.IsEnabled;
                    input.Text="123";bool enabled=button.IsEnabled;
                    menus[0].SelectedIndex=4;w.UpdateLayout();
                    ok=blocked&&enabled&&menus[2].SelectedIndex==3&&menus[3].SelectedIndex==2&&button.IsEnabled;
                    Picture18(w,"Highlight27.png");
                }finally{w.Close();}
            }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            PressButton(ui.Auto27);Pass(ok&&ui.Montage24==null&&state==p,"Short, freie Eingabe, Abbrechen ohne Änderung");
        }finally{ui.Close();}
        await Draft24(back,"Highlight-Video");Pass(state.Clips.Length==2&&tabs21.Count>1,"Neuer Reiter");
        await Swap21(0,null,true,default);Pass(state.Clips.Length==1&&state.Notes?.Length==1,"Originalprojekt erhalten");
    }
}
