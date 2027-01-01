using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Studio;
public partial class Editor
{
    void TestGuide(){
        static void Verify(bool ok,string name){if(!ok)throw new IOException("Hilfe: "+name);}
        static void Capture(ExportGuide ui,string name){
            ui.UpdateLayout();
            var target=new RenderTargetBitmap((int)ui.ActualWidth,(int)ui.ActualHeight,96,96,PixelFormats.Pbgra32);
            target.Render(ui);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(target));using var fs=File.Create(name+".png");enc.Save(fs);
        }
        Verify(ExportGuide.Target(100,60,.192)==12&&ExportGuide.Target(1,120,.192)==0&&ExportGuide.Target(9999,1,0)==200,"Rechnen");
        Verify(ExportGuide.YoutubeRate(2560,1440,60)==24&&ExportGuide.YoutubeRate(2560,1440,30)==16,"1440p");
        var prior=state;
        var sample=new Project(Enumerable.Repeat(new Clip(Clips[0].Media,0,6),10).ToArray(),6,60);
        var ui=new ExportGuide(this,sample);
        ui.Show();
        try{
            ui.UpdateLayout();
            Verify(ui.Summary.Text.Contains("2560")&&ui.Presets.Children.Count==5,"Ausgabe");
            PressButton((Button)ui.Presets.Children[2]);Verify(ui.Use.IsEnabled&&ui.Choice.Text.Contains("16"),"CQ");
            Capture(ui,"Exporthilfe");
            ui.Sizes.IsChecked=true;ui.Goal.Text="100";Verify(ui.Estimate.Text.Contains("12 Mbit")&&ui.Use.IsEnabled,"MB");
            Capture(ui,"Rechner");
            foreach(string text in new[]{"","abc","-9","0","0,01"}){ui.Goal.Text=text;Verify(!ui.Use.IsEnabled,"Fehleingabe");}
            ui.Goal.Text="100,5";Verify(ui.Use.IsEnabled,"Komma");
            ui.Terms.IsChecked=true;Verify(!ui.Use.IsVisible,"Begriffe");
            ui.LocalAI.IsChecked=true;Capture(ui,"Lokal");Verify(ui.ModelInfo.Text.Length>10&&!ui.Use.IsVisible,"Lokale KI");
            ui.Width=600;ui.Height=480;ui.Modes.IsChecked=true;ui.UpdateLayout();Verify(ui.Scroll.ScrollableHeight>0,"Scroll");
        }finally{ui.Close();}
        Verify(prior==state,"Unverändert");
        var empty=new ExportGuide(this,new([]));empty.Sizes.IsChecked=true;Verify(!empty.Use.IsEnabled,"Ohne Clip");empty.Close();
        Dispatcher.BeginInvoke(new Action(()=>{
            var modal=OwnedWindows.OfType<ExportGuide>().Single(g=>g.IsVisible);
            PressButton((Button)modal.Presets.Children[2]);PressButton(modal.Use);
        }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        PressButton(GuideBtn);
        Verify(state.Cq==16&&state.Fps==prior.Fps&&state.Format==prior.Format,"Übernahme");Undo(this,new());Verify(state==prior,"Undo");
        ApplyQuality(0,12);Verify(state.Mbit==12&&RateMode.SelectedIndex==1,"VBR");Undo(this,new());Verify(state==prior,"Rückgängig");
        Inspector.ScrollToTop();
        File.WriteAllText("Hilfe.txt","CQ / VBR, Hilfe, Vorschläge, 1440p, Größenrechner, Eingabefehler, kleines Fenster, lokale KI und Undo OK");
    }
    async Task TestFour(){
        static void Test(bool ok,string msg){if(!ok)throw new IOException(msg);}
        var a=await Engine.Probe(SampleFiles[0]);var b=await Engine.Probe(SampleFiles[1]);
        Width=1660;Height=1120;LeftSide.Width=new GridLength(290);RightSide.Width=new GridLength(290);
        SetProject(new([new(a,0,6),new(b,0,6,Transition:4,Fade:1)]),null);
        await Thumbs(default);UpdateLayout();
        Test(state.Mbit==0&&state.Cq==18,"CQ18");
        QualityLevel.Value=16;Test(state.Cq==16,"CQ16");
        RateMode.SelectedIndex=1;Rate.Value=35;Test(state.Mbit==35&&RateInfo.Text.Contains("MB"),"VBR");
        var l=new Layer("Text","Test",1,1);
        Test(SnapDelta(l,-1,-1,4.04,100,false)==4&&SnapDelta(l,-1,-1,4.04,100,true)==4.04,"Magnet");
        PickJoin(1);Test(HasJoin&&page==3,"Blende markieren");
        PressButton(RemoveBtn);Test(Clips.Length==2&&Clips[1].Transition==0&&!HasJoin,"Entf Blende");
        Undo(this,new());Test(Clips[1].Transition==4&&state.Mbit==35,"Blende wiederherstellen");
        PickJoin(1);UpdateLayout();
        var tile=(Image)((StackPanel)((Button)Options.Children[4]).Content).Children[0];
        StartDemo(tile,4);await Task.Delay(235);Test(previewFrame>0,"Animation");StopDemo();
        CropZoom(Current!,1.5,.4,.6,VideoZoom);
        Test(Current!.Zoom==1.5&&Math.Abs(Current.PanX-.4)<.001&&Engine.Crop(Current).StartsWith("crop="),"Zoom");
        PressButton(BitrateBtn);await stripDone;await Task.Delay(700);UpdateLayout();
        Test(Inspector.VerticalOffset>0||Inspector.ScrollableHeight==0,"Bitrate sichtbar");
        Snap("Neu.png");
        SwitchPage(7);NewSub(this,new());SubWords.Text="Grüße aus dem Saarland";ApplySub(this,new());UpdateLayout();
        Test(SubDisplay.IsVisible&&state.Subs.Length==1&&SubDisplay.Text==SubWords.Text,"Untertitel anzeigen");
        string subtitle=Temp(".srt");File.WriteAllText(subtitle,Engine.SubRip(state));
        Test(ReadSrt(subtitle).SequenceEqual(state.Subs),"SRT");
        Test(SpeechLines("100|400|SGFsbG8=\r\n").Single()==new Subtitle(.1,.5,"Hallo"),"Windows-Zeitstempel");
        await Task.Delay(500);Snap("Untertitel.png");DropSub(this,new());Test(state.Subs.Length==0,"Untertitel entfernen");
        Undo(this,new());Test(state.Subs.Length==1,"Untertitel wiederherstellen");
        if(command.Length==2){
            var sound=await Engine.Probe(Path.GetFullPath(command[1]));
            SetProject(new([new(sound,.3,2.3,Volume:67,Ramp:.25)]),null);SwitchPage(1);
            PressButton(DetachBtn);for(int i=0;i<100&&busy;i++)await Task.Delay(50);
            Test(!busy&&Current!.Detached&&Lanes.Length==1&&Item is {Kind:"Audio",Offset:.3,At:0,Gain:67,Ramp:.25},"Trennen "+selected+" "+Lanes.Length+" "+Item);
            Play(this,new());await Task.Delay(1200);
            Test(ProjectTime>.15&&!Status.Text.Contains("nicht verfügbar"),"Tonvorschau nach Trennung "+Status.Text);
            Pause();Undo(this,new());Test(!Current!.Detached&&Lanes.Length==0,"Undo Trennen");
        }
        File.WriteAllText("Extras.txt","CQ, VBR, Blende, Magnet, Vorschau, Zoom, SRT, Untertitel und Undo OK"+(command.Length==2?", Tontrennung und stumme Wiedergabe OK":""));
    }
    void CheckHints(){
        var controls=Controls(this).Where(x=>x is Button or Slider or CheckBox or TextBox or ComboBox or GridSplitter or Expander).ToArray();
        var missing=controls.Where(x=>x.ToolTip==null||!ToolTipService.GetShowOnDisabled(x)).Select(x=>x.Name+"/"+x.GetType().Name).ToArray();
        if(missing.Length>0||controls.Length<90)throw new IOException("Fehlende Hilfe "+controls.Length+" "+string.Join(",",missing));
        File.AppendAllText("Hilfetest.txt",controls.Length+" Bedienelemente mit Hilfen, auch bei Sperre OK\n");
    }
    async Task TestGestures(){
        var before=state;var at=index;var prior=Seek.Value;
        try{
            var a=Clips[0].Media;var b=Clips[1].Media;
            SetProject(new([new(a,0,6),new(b,0,6)]),null);
            await Thumbs(default);UpdateLayout();CheckHints();
            if(!HintFor(Join,"").Contains("zweiten"))throw new IOException("Erklärung bei deaktiviertem Übergang");
            void Drag(double delta,bool commit){
                double unit=Track.Width/Duration,edge=spans[0].w;
                blending=new JoinDrag(1,edge-10,edge,unit,false);
                MoveJoin(edge-10+unit*delta);
                FinishJoin(commit?edge-10+unit*delta:null);UpdateLayout();
            }
            Drag(1,false);if(Duration!=12)throw new IOException("Abbruch Überlappung");
            Drag(1,true);
            if(Clips[1].Transition!=1||Duration!=11||page!=3||index!=1)throw new IOException("Übergang einfügen");
            PressButton((Button)Options.Children[4]);UpdateLayout();
            if(Clips[1].Transition!=4||Duration!=11)throw new IOException("Wischen auswählen");
            Drag(.5,true);if(Clips[1].Transition!=4||Duration!=10.5)throw new IOException("Dauer verlängern");
            await stripDone;await Task.Delay(650);CheckHints();Snap("Uebergang.png");
            Drag(-2,true);if(Clips[1].Transition!=0||Duration!=12)throw new IOException("Zurückziehen");
            Undo(this,new());if(Clips[1].Transition!=4||Duration!=10.5)throw new IOException("Rückgängig Blende");
            var tip=(ToolTip)SplitBtn.ToolTip;
            tip.PlacementTarget=SplitBtn;tip.IsOpen=true;await Task.Delay(80);
            if(!tip.IsOpen||tip.ActualWidth<50||tip.ActualWidth>370)throw new IOException("Kurzinfo");
            tip.IsOpen=false;
            File.AppendAllText("Hilfetest.txt","Übergänge per Ziehen erstellen, ändern, abbrechen und entfernen OK\n");
        }finally{SetProject(before,null);index=at;Refresh(prior);SwitchPage(0);await Thumbs(default);}
    }
    async Task TestFlow(){
        var saved=state;var pos=index;var seek=Seek.Value;
        try{
            var b=command.Length==2?await Engine.Probe(Path.GetFullPath(command[1])):Clips[1].Media;
            var a=Clips[0].Media;
            Clip[] clips=[new(a,0,.8),new(b,0,1.3,Transition:1,Fade:.4),new(b,1.3,2.5)];
            SetProject(new(clips),null);
            Play(this,new());
            for(int i=0;i<120&&playing&&index!=2;i++)await Task.Delay(50);
            if(index!=2||!playing||ProjectTime<1.6||Status.Text.Contains("nicht verfügbar"))throw new IOException("Durchlauf "+index+" "+ProjectTime+" "+Status.Text);
            Join.SelectedIndex=4;
            if(!playing)throw new IOException("Übergang pausiert");
            for(int i=0;i<120&&playing;i++)await Task.Delay(50);
            if(playing||index!=2||Math.Abs(ProjectTime-Duration)>.05)throw new IOException("Wischen "+Status.Text+" "+ProjectTime);
            SetProject(new(Enumerable.Range(0,7).Select(i=>new Clip(a,0,.4,Transition:i==5?1:0,Fade:.1)).ToArray()),null);
            Play(this,new());
            for(int i=0;i<180&&playing;i++)await Task.Delay(50);
            if(playing||index!=6||Math.Abs(ProjectTime-Duration)>.05)throw new IOException("Mehrere Schnittstellen "+index+" "+ProjectTime+" "+Status.Text);
            File.WriteAllText("Durchlauf.txt","Harter Schnitt, Überblendung, Wischen, sieben Clips und Projektende OK");
        }finally{Pause();SetProject(saved,null);index=pos;Refresh(seek);await Thumbs(default);}
    }
    void TestToolSelection(){
        var target=ProjectTime;var original=state;
        foreach(int n in new[]{6,2,1,3,4,5,7,0}){
            // Erster Durchgang aus der berechneten Vorschau, danach denselben Ansichtswechsel pro Reiter prüfen.
            if(!whole){
                whole=true;sync=true;Seek.Minimum=0;Seek.Maximum=Duration;Seek.Value=target;sync=false;
                Props.IsEnabled=Format.IsEnabled=Frames.IsEnabled=false;SwitchPage(page);
            }
            PressButton((System.Windows.Controls.Button)Tools.Children[n]);UpdateLayout();
            bool usable=n switch{
                7=>SubPane.IsVisible&&SubPane.IsEnabled,6=>FileButtons.IsVisible&&FileButtons.IsEnabled&&AddTitleButton.IsEnabled,
                2=>AddTitleButton.IsVisible&&AddTitleButton.IsEnabled,
                1=>AudioPane.IsVisible&&AudioPane.IsEnabled,
                3 or 4=>Options.Children.Count>1&&Options.Children[1].IsEnabled,
                5=>DetectBtn.IsEnabled&&DetectBtn.IsVisible,_=>MediaPane.IsVisible};
            if(whole||!usable||page!=n||Math.Abs(ProjectTime-target)>.001||state!=original||!Props.IsEnabled)
                throw new IOException("Werkzeug aus Projektvorschau "+n+" "+ProjectTime+" / "+target);
        }
        whole=true;sync=true;Seek.Minimum=0;Seek.Maximum=Duration;Seek.Value=2;sync=false;SwitchPage(page);Draw();UpdateLayout();
        PressButton(SplitBtn);UpdateLayout();
        if(whole||Clips.Length!=original.Clips.Length+1||Math.Abs(Clips[0].End-2)>.001)throw new IOException("Schnitt aus der Projektvorschau");
        Undo(this,new());Jump(target);
        File.AppendAllText("Bedientest.txt","\nAlle sieben Werkzeugreiter aus der Projektvorschau mit Position OK");
    }
    string? testLayerFile;
    static void PressButton(System.Windows.Controls.Button b){
        if(!b.IsEnabled||!b.IsVisible)throw new IOException("Schaltfläche nicht erreichbar "+b.Content);
        b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    }
    async Task TestChoice(string kind,string file){
        testLayerFile=file;
        var list=Lanes.Length==0?quickLanes:FileButtons;
        PressButton(list.Children.OfType<System.Windows.Controls.Button>().First(b=>b.Tag as string==kind));
        for(int i=0;i<200&&busy;i++)await Task.Delay(50);
        testLayerFile=null;
        if(busy||Item?.Kind!=kind||Item.Value!=file)throw new IOException("Neue Spur "+kind);
    }
    async Task TestInput(){
        void Verify(bool ok,string s){if(!ok)throw new IOException("Zeitleiste "+s);}
        var old=state;var at=ProjectTime;var oldIndex=index;var oldSeek=Seek.Value;var u=undo.Count;
        UpdateLayout();
        var ctrl=System.Windows.Input.ModifierKeys.Control;
        var x=Track.Width*.61;
        Verify(!ZoomAt(x,120,System.Windows.Input.ModifierKeys.None)&&Zoom.Value==1,"Mausrad ohne Strg");
        Verify(ZoomAt(x,120,ctrl)&&Zoom.Value>1,"Zoom +");
        await Task.Delay(55);
        Verify(Math.Abs((TrackScroll.HorizontalOffset+x)-Track.Width*.61)<2,"Zoomanker "+TrackScroll.HorizontalOffset);
        ZoomAt(x,120,ctrl);ZoomAt(x,-120,ctrl);await Task.Delay(45);
        Verify(Math.Abs((TrackScroll.HorizontalOffset+x)-Track.Width*.61)<2,"Anker nach Richtungswechsel");
        ZoomAt(x,8000,ctrl);Verify(Zoom.Value==10,"Maximum");
        ZoomAt(x,-8000,ctrl);Verify(Zoom.Value==1,"Minimum");
        Verify(state==old&&at==ProjectTime,"unveränderte Position");
        Jump(2);UpdateLayout();
        var line=System.Windows.Controls.Canvas.GetLeft(playhead)+GripHalf;
        var hit=Track.InputHitTest(new Point(line+4,53)) as DependencyObject;
        Verify(hit!=null&&playhead.IsAncestorOf(hit)||hit==playhead,"Trefferfläche");
        BeginScrub(4);ScrubTo(Track.Width*7/Duration+4);
        Verify(Math.Abs(ProjectTime-7)<.001&&index==1&&!playing,"Clipwechsel");
        await Task.Delay(600);Verify(Still.Source!=null,"Standbild");
        ScrubTo(Track.Width+500);Verify(Math.Abs(ProjectTime-Duration)<.001,"Ende");
        ScrubTo(-1);StopScrub();
        Verify(!scrubbing&&ProjectTime==0&&index==0&&state==old&&u==undo.Count,"Anfang");
        UpdateLayout();PressButton(openLanes);UpdateLayout();
        Verify(page==6&&FileButtons.IsVisible&&quickLanes.IsVisible,"+ Spuren");
        PressButton((System.Windows.Controls.Button)quickLanes.Children[0]);UpdateLayout();
        Verify(Item?.Kind=="Text"&&Lanes.Length==1,"Schnellwahl Text");
        var text=Lanes[0];var total=Duration;
        Jump(2);PressButton(mainLane);UpdateLayout();PressButton(SplitBtn);UpdateLayout();
        Verify(Clips.Length==3&&Lanes[0]==text&&Duration==total&&nodes.ContainsKey(0),"V1 schneiden bei sichtbarem Titel");
        Undo(this,new());UpdateLayout();
        Verify(Clips.Length==2&&Lanes[0]==text&&MoreText.IsVisible,"Schnitt rückgängig");
        PressButton(AddLaneButton);UpdateLayout();PressButton(AddTitleButton);UpdateLayout();
        Verify(Lanes.Length==2&&Item?.Kind=="Text","weitere Spur");
        Undo(this,new());Undo(this,new());SwitchPage(0);index=oldIndex;Refresh(oldSeek);
        await Task.Delay(850);Snap("Bedienung.png");
        File.WriteAllText("Bedientest.txt","Zoom, Mausposition, Richtungswechsel, gelbe Linie, Clipwechsel, Standbild, Spurauswahl, Videoschnitt bei sichtbarer Textspur und Rückgängig OK");
    }
    async Task TestLayers(){
        void Verify(bool check,string step){if(!check)throw new IOException("Spurtest fehlgeschlagen · "+step);}
        var old=new Project([new(Clips[0].Media,0,6),new(Clips[1].Media,0,6,Transition:1,Fade:1,Caption:"Altbestand")],Version:2);
        var legacy=Temp(".svs");
        var json=JsonSerializer.Serialize(new{old.Clips,old.Format,old.Fps,old.Version});
        File.WriteAllText(legacy,json);await LoadPath(legacy,false);
        Verify(Clips[1].Caption=="Altbestand"&&state.Lanes.Length==0&&projectPath==null,"Projekt 0.2");
        SetProject(new Project([old.Clips[0],old.Clips[1] with{Caption=""}]),null);await Thumbs(default);
        SwitchPage(6);var img=Path.Combine(cache,"SaarOSS-Logo.png");
        using(var stream=Application.GetResourceStream(new Uri("Symbol.png",UriKind.Relative)).Stream)
        using(var sink=File.Create(img))await stream.CopyToAsync(sink);
        UpdateLayout();await TestChoice("Bild",img);
        Verify(Item?.Kind=="Bild"&&nodes.Count==1,"Logo");
        UpdateLayout();CheckHints();
        Verify(ResizeOverlay.IsVisible&&corners.All(c=>c.IsVisible&&c.ToolTip!=null),"Eckgriffe");
        var saved=Item!;
        for(int i=0;i<4;i++){
            var r=StartSize(i,new(),nodes[selected].Picture);
            var (candidate,box)=ResizeAt(r,new((i&1)==0?35:-35,i<2?35:-35));
            Verify(candidate.Scale<saved.Scale&&Math.Abs(box.Width/box.Height-r.Aspect)<.01,"Proportionen");
            Verify(Math.Abs((i&1)==0?box.Right-r.Box.Right:box.Left-r.Box.Left)<1&&Math.Abs(i<2?box.Bottom-r.Box.Bottom:box.Top-r.Box.Top)<1,"Feste Ecke");
        }
        sizing=StartSize(3,new(),nodes[0].Picture);PreviewSize(sizing,new Point(70,80));FinishSize(null);
        Verify(Item==saved,"Abbruch Größenänderung");
        sizing=StartSize(3,new(),nodes[0].Picture);FinishSize(new Point(120,120));var large=Item!;
        Verify(large.Scale>saved.Scale&&ObjectScale.Value==large.Scale,"Größe übernehmen");
        await stripDone;await Task.Delay(700);Snap("Ecken.png");
        Undo(this,new());Verify(Lanes[0]==saved,"Größe zurück");Redo(this,new());Verify(Lanes[0]==large,"Größe wiederholen");
        Undo(this,new());ChooseLayer(0,true);
        File.AppendAllText("Hilfetest.txt","Alle vier Bildecken, Abbruch, Übernahme und Rückgängig OK\n");
        ObjectScale.Value=10;Alpha.Value=92;ToEnd(this,new());
        Jump(.75);NewTitle(this,new());
        Words.Text="Polarlicht";TypeSize.Value=114;Ink.Text="#79F5D7";
        Verify(Item?.Value=="Polarlicht"&&Item.Style?.Ink=="#79F5D7","Text bearbeiten");
        ToggleType(ItalicBtn,new());ToggleType(UnderBtn,new());
        Back.IsChecked=true;Outline.IsChecked=true;EditLane(Back,new());
        StyleName.Text="Nordlicht";SaveStyle(this,new());var savedStyle=Item!.Style!;
        Verify(savedStyle.Underline&&savedStyle.Italic&&savedStyle.Back&&savedStyle.Outline,"Schriftoptionen");
        TypeSize.Value=35;Words.Text="Zweiter Text";LoadStyle(this,new());
        Verify(Item!.Style==savedStyle&&Item.Value=="Zweiter Text","Vorlage ohne Wortlaut");
        Words.Text="Polarlicht";WithWords.IsChecked=true;StyleName.Text="Polarlicht";SaveStyle(this,new());
        Words.Text="Anderer Titel";Animate.SelectedIndex=4;Alpha.Value=55;PosY.Value=.42;
        presets.Clear();InitLanes();Styles.SelectedItem="Polarlicht";LoadStyle(this,new());
        Verify(Item!.Style==savedStyle&&Item.Value=="Polarlicht"&&Item.Motion==0&&Item.Alpha==100&&Item.Y==.76,"Vorlage von Festplatte");
        WithWords.IsChecked=false;
        ToggleType(UnderBtn,new());ToggleType(ItalicBtn,new());Back.IsChecked=false;Outline.IsChecked=false;EditLane(Back,new());
        Animate.SelectedIndex=1;PosY.Value=.65;
        LengthBox.Text="4,25";StartBox.Text="0,5";ApplyTime();
        Verify(Item!.At==.5&&Item.Duration==4.25&&Item.Motion==1,"Zeitsteuerung");
        Jump(2);
        original=Item;dragPic=nodes[selected].Picture;startDrag=new(0,0);
        var moved=Moved(new(-15,12));Verify(moved.X<original.X&&moved.Y>original.Y,"Verschieben");original=null;dragPic=null;
        Revise(moved);UpdateTools();
        Jump(1.7);NewTitle(this,new());Words.Text="S A A R O S S    /    N O R D L I C H T E R";
        TypeSize.Value=35;PosY.Value=.8;Animate.SelectedIndex=2;
        Jump(2.6);ChooseLayer(1,false);Styles.SelectedItem="Nordlicht";Note("Text im Bild verschieben oder die Dauer in der Zeitleiste anpassen.");
        await stripDone;await Task.Delay(650);Snap("Studio.png");
        Verify(Overlay.Source==null&&nodes.Count==3,"Drei Überlagerungen");
        HideLane(this,new());Verify(Item!.Hidden,"Ausblenden");
        Undo(this,new());Verify(!Lanes[1].Hidden,"Undo Spur");
        Redo(this,new());Verify(Lanes[1].Hidden,"Redo Spur");Undo(this,new());
        Jump(2);PressButton(AddLaneButton);UpdateLayout();await TestChoice("Video",SampleFiles[1]);ObjectScale.Value=22;Animate.SelectedIndex=3;
        Jump(1);NewTitle(this,new());Words.Text="Laufschrift · Große Bühne für kleine Ideen";TypeSize.Value=42;Animate.SelectedIndex=4;PosY.Value=.98;
        Jump(3);Split(this,new());Verify(Lanes.Length==6&&Lanes[5].At==3,"Teilung");
        Undo(this,new());Verify(Lanes.Length==5,"Teilung rückgängig");
        if(command.Length==2){Jump(.65);PressButton(AddLaneButton);UpdateLayout();await TestChoice("Audio",Path.GetFullPath(command[1]));Gain.Value=60;Verify(Item?.Gain==60,"Zusatzton");}
        var project=Temp(".svs");Engine.Save(state,project,false);Engine.Save(new([]),project,true);
        var restored=await Engine.Load(project+".bak");
        Verify(restored.Lanes.SequenceEqual(Lanes)&&restored.Clips.SequenceEqual(Clips),"Ebenen wiederhergestellt");
        Verify(File.ReadAllText(legacy)==json,"Altprojekt unverändert");
        var output=Temp(".mp4");
        await Engine.Render(restored,output,false,default,null,960,WriteTitle,WriteAsset);
        var info=await Engine.Probe(output);Verify(info.Width==1280&&Math.Abs(info.Duration-11)<.1&&info.Audio==(command.Length==2),"Komposition");
        foreach(double t in new[]{.2,2.7,4.9,8.5}){
            var file="Spur-"+(int)(t*10)+"-"+Guid.NewGuid().ToString("N")[..4]+".jpg";
            await Engine.Image(new(info,t,t+1),file,780,default);
        }
        var fade=restored.Lanes[1] with{Motion=1,At=.25,Duration=1.5};
        var fadeTest=Temp(".mp4");
        await Engine.Render(new([Clips[0] with{End=2.1}],Layers:[fade]),fadeTest,true,default,null,960,WriteTitle,WriteAsset);
        Verify((await Engine.Probe(fadeTest)).Width==960,"Vorschauformat");
        await TestUltrawide();
        File.WriteAllText("Spurtest.txt","Alte Projekte, Layout, Titel, Schrift, Vorlagen, Zeitsteuerung, Änderung und Wiederherstellung, animierte Ebenen, Export und 5120 x 1440 OK");
    }
    async Task TestUltrawide(){
        var pattern=Path.Combine(cache,"Monitor-32x9.mp4");
        var info=new System.Diagnostics.ProcessStartInfo(Engine.Tool("ffmpeg")){
            UseShellExecute=false,CreateNoWindow=true,ArgumentList={"-v","error","-nostdin","-n","-f","lavfi","-i",
            "color=red:s=5120x1440:d=1.6:r=30,drawbox=x=1280:y=0:w=2560:h=1440:color=lime:t=fill,drawbox=x=3840:y=0:w=1280:h=1440:color=blue:t=fill","-c:v","hevc_nvenc","-preset","p2",pattern}};
        using var proc=System.Diagnostics.Process.Start(info)!;
        await proc.WaitForExitAsync();if(proc.ExitCode!=0)throw new IOException("HEVC-Testbild fehlt.");
        var src=await Engine.Probe(pattern);SetProject(new([new(src,0,1.6)]),null);SwitchPage(0);await Thumbs(default);
        Reframe(WideCrop,new());
        if(state.Format!=6||Engine.LeftPixel(Current!)!=1280||Engine.ViewWidth(Current!)!=2560)throw new IOException("Mitte");
        Play(this,new());await Task.Delay(750);
        if(Seek.Value<.1||Still.Source?.Width!=1920)throw new IOException("16:9 Player "+Seek.Value+" "+Still.Source?.Width);
        Pause();
        Jump(.4);Split(this,new());WideSlider.Value=0;Jump(.8);Split(this,new());WideSlider.Value=1000;
        Jump(1.2);Split(this,new());Reframe(WideFit,new());
        if(Clips.Length!=4||Clips[0].FocusX!=500||Clips[1].FocusX!=0||Clips[2].FocusX!=1000||Clips[3].FocusX!=null)throw new IOException("Ausschnitt je Clip");
        var project=Temp(".svs");Engine.Save(state,project,false);var saved=await Engine.Load(project);
        if(!saved.Clips.SequenceEqual(Clips))throw new IOException("Bildwahl speichern");
        var path=Temp(".mp4");await Engine.Render(saved,path,false,default);var result=await Engine.Probe(path);
        if(result.Width!=2560||result.Height!=1440)throw new IOException("YouTube-Auflösung");
        foreach(var (time,left,right,bars) in new[]{(.2,1,1,false),(.6,2,1,false),(1.0,1,0,false),(1.4,2,0,true)}){
            var file=Temp(".jpg");await Engine.Image(new(result,time,time+.15),file,640,default);
            var shot=new FormatConvertedBitmap(Bitmap(file),PixelFormats.Bgra32,null,0);
            byte[] Pixel(int x,int y){var px=new byte[4];shot.CopyPixels(new Int32Rect(x,y,1,1),px,4,0);return px;}
            if(Pixel(50,180)[left]<180||Pixel(590,180)[right]<180||Pixel(50,30).Take(3).Max()<(bars?0:180)||bars&&Pixel(50,30).Take(3).Max()>12)throw new IOException("Bildinhalt bei "+time);
        }
        Jump(.2);await stripDone;await Task.Delay(550);Snap("Fokus.png");
    }
}
