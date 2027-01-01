using System.Windows;
namespace Studio;
public partial class Editor {
    async Task TestGuided(){
        File.WriteAllText("GuidedTest.txt","");
        void Pass(bool ok,string s){if(!ok)throw new IOException(s);File.AppendAllText("GuidedTest.txt",s+" OK\n");}
        var m=await Engine.Probe(SampleFiles[0]);
        var old=state;
        var sim=new Source("Beispiel – Battlefield 6.mp4",1423,5120,1440,"hevc",true){Rate22=60,Tracks22=1};
        var raw=GuideCut.Original(sim);
        var hits=Enumerable.Range(0,143).Select(i=>new Scene23(GameKind23.Action,new Gap(0,i*9.85,i*9.85+6,i*9.85,true),20+(i*37)%57)).ToArray();
        Pass(raw.Fps==60&&Engine.Size(raw)==(5120,1440)&&raw.Clips[0].Media.Audio,"32:9, 60 Bilder/s und Ton");
        Pass(GuideCut.Original(sim with{Rate22=29.97}).Fps==30,"Wahl 30 Bilder/s");
        Pass(GuideCut.Select(raw,[],600,0,true)==null&&GuideCut.Select(raw,[hits[0] with{Blocked=true}],60,0,false)==null,"Leere und geschützte Auswahl");
        var plan=GuideCut.Select(raw,hits,600,0,true)!;
        Pass(Math.Abs(Engine.Length(plan)-600)<.01&&plan.Clips.Length<=20,"Zehn Minuten mit Spielverlauf");
        foreach(var mode in new[]{true,false})
        foreach(int limit in new[]{60,180,300,600}){
            var p=GuideCut.Select(raw,hits,limit,60,mode)!;
            var clips=p.Clips;
            Pass(clips.All(c=>c.Start>=60&&c.End<=sim.Duration&&c.Length>=.5&&c.Transition==0)&&
                clips.Zip(clips.Skip(1)).All(x=>x.First.End<=x.Second.Start+.000001)&&Engine.Length(p)<=limit+.00001,
                (mode?"Kontext":"Nur Highlights")+" · "+limit+" s, ohne Intro, chronologisch");
        }
        var ui=new Guided(this,sim,plan){ShowActivated=false};
        ui.Show();
        try{
            ui.Choose(sim);Picture18(ui,"Guide1.png");
            Pass(ui.Profile.SelectedIndex==2&&ui.LengthChoice.SelectedIndex==3,"Spielprofil und Zeitvorgabe");
            ui.ShowStep(1);Picture18(ui,"Guide2.png");ui.ShowResult(hits);Picture18(ui,"Guide3.png");
            Pass(ui.Go.IsEnabled&&ui.Draft!=null&&ui.Strip.Children.Count==plan.Clips.Length,"Schnittübersicht");
            ui.Intro.SelectedIndex=3;ui.StyleChoice.SelectedIndex=1;ui.LengthChoice.SelectedIndex=0;
            Pass(ui.Draft!.Clips.All(c=>c.Start>=60)&&Engine.Length(ui.Draft)<=60.001,"Neuberechnung im Dialog");
            ui.ShowStep(0);ui.Choose(m);ui.ShowStep(1);ui.ShowResult([]);
            Pass(ui.Draft==null&&ui.Skip.IsEnabled&&ui.ScanText.Text.StartsWith("Keine"),"Quellenwechsel und leere Analyse");
            var pending=ui.Scan();
            ui.Go.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            await pending;
            Pass(ui.Notice.Text.StartsWith("Abgebrochen")&&ui.Draft==null&&ui.Go.IsEnabled,"Analyse abgebrochen, keine Übernahme");
            await ui.Scan();
            Pass(ui.Meter.Value==1||ui.Draft!=null,"Lokale Bildanalyse am mitgelieferten Clip");
        }finally{ui.Close();}
        Pass(ReferenceEquals(old,state)&&raw.Clips.Length==1&&raw.Clips[0].Length==1423,"Ursprungsprojekt unverändert");
        var mini=GuideCut.Select(GuideCut.Original(m),[new(GameKind23.Action,new(0,0,1.5,0,false),30),new(GameKind23.Action,new(0,2,4,2,false),35)],60,0,false)!;
        var tools=await SmartTools.Locate(default);
        var film=await tools.Analyze(mini,default);
        var smart=new SmartWindow(this,mini,cache,null,null,test:true,guided:true){ShowActivated=false};
        smart.Show();
        try{
            await smart.PaintTest(tools,film);
            Pass(smart.StepHint.Text.Contains("4 von 5")&&smart.Review.SelectedIndex==0&&smart.Auto.IsChecked==true,"Smart Encoder · Automatik und Technikprüfung");
            Picture18(smart,"Guide4.png");smart.PageTest(2);
            Pass(smart.StepHint.Text.Contains("5 von 5")&&!smart.Upload.IsEnabled&&smart.Audience.SelectedIndex==0,"YouTube · keine automatische Freigabe");
            Picture18(smart,"Guide5.png");
        }finally{smart.Close();}
        var route=await tools.Detect(1,1280,720,mini.Fps,default);
        var task=new SmartJob(tools,(1280,720),1,8,0,route,0);
        string file=Temp(".mp4");
        await Direct(mini,file,task,_=>{},default);
        var output=await Engine.Probe(file);
        Pass(output.Audio==m.Audio&&output.Width==1280&&Math.Abs(output.Duration-Engine.Length(mini))<.1&&task.Compared==0,"MP4 aus zwei geführten Szenen ohne SSIM-Durchgang");
        var wide=Temp(".mp4");
        var encoder=await tools.Detect(1,5120,1440,60,default);
        await SmartTools.Run(tools.FF,["-v","error","-nostdin","-n","-f","lavfi","-i","testsrc2=size=5120x1440:rate=60:duration=3",
            "-f","lavfi","-i","anullsrc=r=48000:cl=stereo:d=3","-t","3",..SmartJob.Params(encoder,1,18),"-c:a","aac",wide],default);
        var original=GuideCut.Original(await Engine.Probe(wide));
        var edit=GuideCut.Select(original,[new(GameKind23.Action,new(0,0,1,0,true),26),new(GameKind23.Action,new(0,1.5,2.5,1.5,true),31)],60,0,false)!;
        SetProject(original,null);Refresh();
        await Draft24(edit,"Geführter Test");
        Pass(current21==1&&state.Clips.Length==2&&tabs21[0]?.Data==original&&state.Fps==60&&Engine.Size(state)==(5120,1440),"Entwurf im zweiten Reiter · 5120 × 1440");
        var result=Temp(".mp4");
        var wideJob=new SmartJob(tools,Engine.Size(state),1,18,0,encoder,0);
        await Direct(state,result,wideJob,_=>{},default);
        var info=await Engine.Probe(result);
        Pass(info.Width==5120&&info.Height==1440&&info.Rate22>59.9&&info.Audio&&wideJob.Frames==120&&wideJob.Compared==0&&Math.Abs(info.Duration-2)<.1,
            "Ultrawide-MP4 · 120 Bilder mit Tonspur · "+encoder);
        var saved=Temp(".svs");Engine.Save(original,saved,false);Engine.Save(state,saved,true);
        var restored=await Engine.Load(saved+".bak");
        Pass(restored.Clips.Length==1&&(await Engine.Load(saved)).Clips.Length==2,"Sicherung des Originalprojekts wieder geladen");
        await Swap21(0,null,false,default);Pass(state==original,"Rückkehr in den ursprünglichen Reiter");
    }
}
