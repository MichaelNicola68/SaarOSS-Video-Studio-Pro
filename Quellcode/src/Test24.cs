using System.Windows;
using System.Windows.Controls;
namespace Studio;
public partial class Editor {
    async Task Test24(){
        File.WriteAllText("Test24.txt","");
        void Pass(bool ok,string label){
            if(!ok)throw new IOException("Fehler bei "+label);File.AppendAllText("Test24.txt",label+" OK\n");
        }
        var a=new CaptureSource("Test","Muster",new(0,0,640,360));
        var ring=new Replay24(a,cache,4,30);
        Source clip;
        try{
            ring.Start(new SoundDevice("Test","Test",true,true));
            for(int i=0;i<115&&ring.Available<4&&ring.Error==null;i++)await Task.Delay(100);
            Pass(ring.Available>=4&&ring.Error==null,"NVENC-Puffer "+ring.Available+" "+ring.Error);
            clip=await ring.Save();
            Pass(clip.Duration>=1.8&&clip.Duration<=4.2&&clip.Audio&&clip.Codec=="hevc","Replay HEVC und AAC "+clip.Duration);
            var b=await ring.Save();
            Pass(b.Path!=clip.Path&&File.Exists(clip.Path),"Zweites Replay mit eigenem Namen");
        }finally{await ring.Stop();}
        Pass(!Directory.Exists(ring.Cache)&&File.Exists(clip.Path),"Puffer entfernt, MP4 erhalten");
        var silent=new Replay24(a,cache,4,60);
        try{
            silent.Start(null);await Task.Delay(2600);
            var v=await silent.Save();Pass(!v.Audio&&v.Rate22>59,"60 Bilder ohne Ton");
        }finally{await silent.Stop();}
        var wide=new Replay24(new("Test","Ultrawide",new(0,0,5120,1440)),cache,30,30);
        try{
            wide.Start(null);
            for(int i=0;i<100&&wide.Available<2&&wide.Error==null;i++)await Task.Delay(100);
            Pass(wide.Available>=2,"Breitbild-Puffer "+wide.Error);
            var v=await wide.Save();
            Pass(v.Width==5120&&v.Height==1440&&v.Codec=="hevc"&&v.Rate22>29,"5120 × 1440 Testbild in HEVC, 30 fps");
            var log=await Engine.Run("ffmpeg",["-v","error","-nostdin",..Engine.Input(new(v,0,v.Duration)),"-f","null","-"],default);
        }finally{await wide.Stop();}
        var desk=new ReplayDesk24(this,true);
        desk.Show();desk.UpdateLayout();
        try{
            Pass(desk.Toggle.IsEnabled&&!desk.SaveButton.IsEnabled&&desk.Sound.SelectedIndex==0,"Start ohne Aufnahme und ohne Ton");
            Picture18(desk,"Replay24.png");
        }finally{desk.Close();}
        var sample=await Engine.Probe(SampleFiles[0]);
        var p=new Project(Enumerable.Range(0,8).Select(i=>new Clip(sample,0,6)).ToArray(),Format:1);
        var scenes=Enumerable.Range(0,8).Select(i=>new Scene23(GameKind23.Action,new(i,0,6,i*6,false),i+5)).ToArray();
        var result=Movie24.Build(p,scenes,30,4,1);
        Pass(Engine.Length(result)<=30.00001&&Engine.Length(result)>29&&result.Clips[0].Transition==0&&result.Clips[1].Transition==4&&result.Clips[0].Length<6&&p.Clips[0].Length==6,"Höchstlänge, Priorität und Wischen");
        var movie=Movie24.Build(p,scenes.Take(2),60,1,1);
        var path=Temp(".svs");Engine.Save(movie,path,false);
        var again=await Engine.Load(path);
        Pass(again.Clips.Length==2&&Math.Abs(Engine.Length(again)-11.6)<.01,"Entwurf speichern und öffnen");
        var dest=Temp(".mp4");await Engine.Render(again,dest,false,default);var encoded=await Engine.Probe(dest);
        Pass(Math.Abs(encoded.Duration-11.6)<.12&&encoded.Width==1280,"Highlight-Export mit Überblendung");
        var input=Temp(".mp4");
        await Engine.Run("ffmpeg",["-nostdin","-v","error","-n",..Engine.Input(new(sample,0,6)),
            "-filter_complex","[0:v]fps=30,scale=1920:1080,setsar=1,trim=end_frame=1,tpad=stop_mode=clone:stop_duration=6,setpts=PTS-STARTPTS[a];color=c=gray:s=1920x1080:r=30:d=10,eq=brightness='0.27*sin(t*4)':eval=frame[b];[a][b]concat=n=2:v=1:a=0[v]","-map","[v]","-c:v","h264_nvenc","-preset","p2",input],default);
        var src=await Engine.Probe(input);
        var data=new Project([new(src,0,src.Duration),new(src,0,src.Duration)]);
        var ui=new GameReview23(this,data);ui.Show();
        try{
            var check=ui.Analyze();
            Pass(((TextBlock)ui.Rows.Children[0]).Text.Contains("Analyse läuft"),"Keine leere Trefferliste während der Suche");
            bool live=false;
            while(!check.IsCompleted){live|=ui.Still.Source!=null;await Task.Delay(20);}
            await check;await Task.Delay(500);ui.UpdateLayout();
            Pass(ui.Progress.Value==100&&ui.AllHits.IsEnabled&&ui.AllPauses.IsEnabled,"Analyse mit GPU und Treffern "+ui.Status.Text);
            Pass(live,"Analysebild");
            PressButton(ui.AllHits);PressButton(ui.AllPauses);
            Pass(ui.Movie.IsEnabled&&ui.AcceptButton.IsEnabled&&ui.ClearPicks.IsEnabled,"Sammelauswahl");
            await Task.Delay(500);Picture18(ui,"Analyse24.png");
            PressButton(ui.ClearPicks);Pass(!ui.Movie.IsEnabled&&!ui.AcceptButton.IsEnabled,"Auswahl leeren");
            var full=ui.Full24();Pass(full.Content!=null,"Vollbild mit gebundener Vorschau");full.Close();
            PressButton(ui.AllHits);
            bool seen=false;
            _=Dispatcher.BeginInvoke(new Action(()=>{
                var w=ui.OwnedWindows.Cast<Window>().FirstOrDefault(w=>w.IsVisible);
                if(w!=null){seen=true;Picture18(w,"Movie24.png");w.Close();}
            }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            PressButton(ui.Movie);Pass(seen&&ui.Montage24==null,"Entwurfsdialog abbrechen");
        }finally{ui.Close();}
        var old=state;
        await Draft24(movie,"Test");Pass(state.Clips.Length==2&&tabs21.Count>1,"Neuer Reiter");
        await Swap21(0,null,true,default);Pass(state.Clips.Length==old.Clips.Length,"Ausgangsprojekt erhalten");
    }
}
