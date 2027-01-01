using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Diagnostics;
namespace Studio;
public partial class Editor {
    async Task Test23(){
        File.WriteAllText("Test23.txt","");
        void Pass(bool good,string message){
            if(!good)throw new IOException(message);File.AppendAllText("Test23.txt",message+" OK\n");
        }
        async Task Until(Func<bool> done,int ms=7500){
            var clock=Stopwatch.StartNew();
            while(!done()&&clock.ElapsedMilliseconds<ms)await Task.Delay(50);
            if(!done())throw new IOException("Zeitlimit beim Laden der Vorschau. "+Status.Text);
        }
        if(command.Length>2){
            var src=await Engine.Probe(command[2]);var original=new Project([new(src,0,src.Duration)],MasterMuted:true);
            SetProject(original,null);Quality.SelectedIndex=1;Seek.Value=Math.Min(68.433,src.Duration/2);ShowStill();
            await Until(()=>Still.Source is BitmapSource b&&b.PixelWidth==src.Width);
            Pass(true,"Standbild "+src.Width+" × "+src.Height);
            foreach(int q in new[]{3,4}){
                Quality.SelectedIndex=q;
                int expected=Math.Min(q==3?3840:5120,src.Width);
                Play(this,new());
                await Until(()=>playing&&Still.Source is WriteableBitmap b&&b.PixelWidth==expected);
                await Task.Delay(600);Play(this,new());
                await Until(()=>Still.Source is BitmapSource b&&b is not WriteableBitmap&&b.PixelWidth==src.Width);
                Pass(!playing&&state.Format==0,"Clip "+expected+" und Pause in Originalgröße");
            }
            List<double> samples=[];
            var progress=new Progress<(int Clip,double Position,double Fraction)>(s=>samples.Add(s.Fraction));
            var scan=await Task.Run(()=>GameScan23.Scan(original,3,progress,default));await Task.Delay(200);
            Pass(samples.Count>=2&&samples.Last()==1&&samples.Zip(samples.Skip(1)).All(x=>x.First<=x.Second)&&original==state,"Analyse mit Originaldatei ohne Übernahme");
            File.AppendAllText("Test23.txt",string.Join(", ",scan.Scenes.GroupBy(x=>x.Kind).Select(g=>g.Key+" "+g.Count()))+"\n");
            return;
        }
        var apps=AppStart23.Installed();
        foreach(bool copilot in new[]{true,false}){
            var target=AppStart23.Select(copilot,apps);
            File.AppendAllText("Test23.txt",(copilot?"Copilot":"ChatGPT")+" · "+(target??"Browser")+"\n");
            Pass(target==null||!target.Contains("github",StringComparison.OrdinalIgnoreCase),"Kein GitHub Copilot");
            if(target!=null){
                string? found=null;
                Pass(AppStart23.WithRegisteredApp(copilot,item=>found=((dynamic)item).Path)&&found==target,"Windows-App eindeutig aufgelöst, ohne Start");
            }
            string? url=null;int launches=0;
            AppStart23.Open(true,copilot,c=>{launches++;return true;},s=>url=s);
            Pass(launches==1&&url==null,"App-Pfad ohne Textübergabe");
            AppStart23.Open(true,copilot,c=>false,s=>url=s);
            Pass(url==AssistantDialog.ChatAddress(copilot),"Browser-Rückfall");
            url=null;AppStart23.Open(false,copilot,c=>throw new IOException(),s=>url=s);
            Pass(url==AssistantDialog.ChatAddress(copilot),"Browserwahl");
        }
        RememberApp23(false);Pass(!AppPreferred23(),"Browserwahl gespeichert");RememberApp23(true);
        var test=Temp(".mp4");
        await Engine.Run("ffmpeg",["-nostdin","-v","error","-n",..Engine.Input(new(await Engine.Probe(SampleFiles[0]),0,6)),
            "-f","lavfi","-i","testsrc2=size=1280x720:rate=30:duration=5","-filter_complex",
            "[0:v]fps=30,scale=1280:720,setsar=1,trim=end_frame=1,tpad=stop_mode=clone:stop_duration=6,setpts=PTS-STARTPTS[a];[1:v]setsar=1,split=2[b][c];color=c=black:s=1280x720:r=30:d=5[d];[a][b][d][c]concat=n=4:v=1:a=0[v]","-map","[v]","-c:v","h264_nvenc","-preset","p2",test],default);
        var media=await Engine.Probe(test);
        var p=new Project([new(media,0,media.Duration)],Notes:[new(19,"Ende",1)]);
        SetProject(p,null);Quality.SelectedIndex=4;UpdateLayout();
        var layout=CaptureLayout20();Quality.SelectedIndex=1;RestoreLayout20(layout);
        Pass(PreviewEdge==5120,"Original im Arbeitsbereich");Quality.SelectedIndex=3;Pass(PreviewEdge==3840,"Ultra");
        var data=new List<Sample23>();
        Sample23 Moving(int i)=>new(28,85,.2,.05,.01,.1,(ulong)i*92354763171);
        void Run(Sample23 frame){for(int i=0;i<12;i++)data.Add(frame);}
        Run(new(0,12,1,0,0,.98,0));data.Add(Moving(1));Run(new(0,100,.1,.24,0,.2,0));
        data.Add(Moving(2));Run(new(0,80,.11,.08,.45,.12,0));data.Add(Moving(3));Run(new(0,92,.2,.01,.01,.3,0));
        for(int i=0;i<32;i++)data.Add(Moving(i+10));
        for(int i=0;i<15;i++)data.Add(Moving(i+10));
        for(int i=0;i<24;i++)data.Add(Moving(100+i) with{Motion=7});
        var fake=p with{Clips=[p.Clips[0] with{End=65}]};
        var detected=GameScan23.Detect(fake,0,0,data,3,default);
        foreach(var type in Enum.GetValues<GameKind23>())Pass(detected.Any(x=>x.Kind==type),"Muster "+type);
        var ui=new GameReview23(this,p);ui.Show();
        try{
            await ui.Analyze();ui.UpdateLayout();
            Pass(ui.Progress.Value==100&&!ui.AcceptButton.IsEnabled&&ui.Rows.Children.Count>=2,"Keine automatische Auswahl "+ui.Status.Text);
            await Until(()=>ui.Still.Source!=null);
            ui.Decision.IsChecked=true;ui.Decision.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Pass(ui.AcceptButton.IsEnabled&&state==p,"Auswahl ohne Änderung");
            Picture18(ui,"Gaming23.png");
            PressButton(ui.Watch);await Until(()=>ui.Still.Source is WriteableBitmap);
            PressButton(ui.Watch);ui.Filter.SelectedIndex=3;ui.UpdateLayout();
            Pass(ui.Rows.Children.Count==1,"Auswahlfilter und Videovorschau");
            ui.Width=830;ui.Height=615;ui.UpdateLayout();
            Pass(ui.AcceptButton.IsVisible&&ui.Watch.IsVisible,"Kleines Fenster");
        }finally{ui.Close();}
        var report=await GameScan23.Scan(p,3,null,default);
        var cut=report.Scenes.First(s=>!s.Highlight);
        var action=new Scene23(GameKind23.Action,new(0,18,19,18,false),20);
        var plan=GameScan23.Apply(p,[cut,action]);
        Pass(plan.Cuts==1&&plan.Marks==1&&plan.Next.Clips.Length==2&&plan.Next.Notes!.Last().At<19,"Kürzen, Markieren und Verschieben");
        var guard=p with{Captions=[new(2,3,"Test")]};
        var safe=await GameScan23.Scan(guard,3,null,default);
        Pass(safe.Scenes.Any(x=>x.Blocked)&&GameScan23.Apply(guard,safe.Scenes.Where(s=>s.Blocked)).Cuts==0,"Untertitelschutz");
        using var cts=new CancellationTokenSource();cts.Cancel();
        try{await GameScan23.Scan(p,3,null,cts.Token);throw new IOException("Abbruch");}catch(OperationCanceledException){Pass(true,"Abbruch");}
        Remember();state=plan.Next;Refresh();Undo(this,new());Pass(state==p,"Rückgängig");Redo(this,new());
        var path=Temp(".svs");Engine.Save(p,path,false);Engine.Save(state,path,true);
        Pass((await Engine.Load(path)).Notes?.Length==2&&(await Engine.Load(path+".bak")).Clips.Length==1,"Speichern und Sicherung");
        var assistant=new AssistantDialog(this,state,cache);assistant.Show();assistant.UpdateLayout();await Task.Delay(180);Picture18(assistant,"Assistent23.png");assistant.Close();
    }
}
