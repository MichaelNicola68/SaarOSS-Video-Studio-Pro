using Microsoft.Win32;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Studio;

public partial class CaptureDesk:Window
{
    [DllImport("user32.dll")]static extern bool RegisterHotKey(nint h,int id,uint mods,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(nint h,int id);
    const int PauseCode=0x5D1,StopCode=0x5D2;
    readonly Editor editor;
    readonly bool existing;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(120)};
    readonly List<WriteableBitmap> images=[];
    readonly List<ProgressBar> meters=[];
    readonly List<CheckBox> cams=[];
    CaptureSource[] monitors=[],windows=[];
    FrameBox? region;
    bool updating,testing,shortcut;
    DateTime nextSpace;
    string parent=Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
    RecordingPart? active;
    CaptureSetup? locked;
    internal RecordingSession? Completed;
    CancellationTokenSource? starting;
    internal void Simulate(string path,CaptureSetup scene){
        if(!testing)throw new InvalidOperationException();
        parent=path;updating=true;
        monitors=[scene.Videos[0]];FillCameras(scene.Videos.Skip(1).ToArray());
        foreach(var c in cams)c.IsChecked=true;
        Mic.ItemsSource=new[]{scene.Sound[0]};Mic.SelectedIndex=0;
        Loop.ItemsSource=new[]{scene.Sound[1]};Loop.SelectedIndex=0;
        Delay.SelectedIndex=0;
        SelectSource();updating=false;SetPhase(Phase.Ready);
    }
    internal bool IsTaking=>phase==Phase.Taking;
    internal bool IsReady=>phase==Phase.Ready;
    enum Phase{Ready,Preview,Taking,Paused,Working}
    Phase phase;
    internal CaptureDesk(Editor owner,bool existing,bool test=false){
        Owner=editor=owner;this.existing=existing;testing=test;
        InitializeComponent();CaptureBackend251.Text="H.264 · "+Engine.Name251(false)+"     HEVC · "+Engine.Name251(true);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);Width=Math.Min(Width,SystemParameters.WorkArea.Width-20);
        foreach(var type in new[]{typeof(Button),typeof(CheckBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(ScrollBar)})Resources[type]=owner.FindResource(type);
        editor.GuideTips(this);
        if(!test&&owner.Setup25.Recording!="")parent=owner.Setup25.Recording;
        else if(string.IsNullOrWhiteSpace(parent)||!Directory.Exists(parent))parent=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        Kind.ItemsSource=new[]{"Ganzer Monitor","Einzelnes Fenster","Bildschirmbereich","Nur Kameras"};Kind.SelectedIndex=0;
        Rate.ItemsSource=new[]{"30 Bilder/s","60 Bilder/s"};Rate.SelectedIndex=0;
        Delay.ItemsSource=new[]{"Sofort","3 Sekunden","5 Sekunden","10 Sekunden"};Delay.SelectedIndex=1;
        CamSize.ItemsSource=new[]{"Gerätevorgabe","1280 × 720","1920 × 1080"};CamSize.SelectedIndex=0;
        Kind.SelectionChanged+=(_,_)=>{if(!updating)SelectSource();};
        Screen.SelectionChanged+=(_,_)=>{region=null;if(!updating)RefreshSettings();};
        foreach(var b in new[]{Mic,Loop,Rate})b.SelectionChanged+=(_,_)=>{if(!updating)RefreshSettings();};
        Loaded+=async (_,_)=>{if(!testing)await Detect();};
        SourceInitialized+=(_,_)=>{
            Editor.DarkTitle(this);
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(Message);
        };
        timer.Tick+=Tick;
        Closed+=(_,_)=>{timer.Stop();ReleaseKeys();foreach(var phone in phones)phone.Dispose();phones.Clear();};
        SetPhase(Phase.Ready);
    }
    static void ShowIf(UIElement el,bool visible)=>el.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
    static Brush Ink(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    void Info(string text,bool issue=false){Status.Text=text;Status.ToolTip=text;Status.Foreground=Ink(issue?"#FFB08E":"#B4C3D9");}
    void EnableKeys(){
        if(shortcut||testing)return;
        var h=new WindowInteropHelper(this).Handle;
        if(RegisterHotKey(h,PauseCode,0x4006,0x78)){
            if(RegisterHotKey(h,StopCode,0x4006,0x79))shortcut=true;
            else UnregisterHotKey(h,PauseCode);
        }
    }
    void ReleaseKeys(){
        if(!shortcut)return;
        var h=new WindowInteropHelper(this).Handle;
        UnregisterHotKey(h,PauseCode);UnregisterHotKey(h,StopCode);shortcut=false;
    }
    nint Message(nint hwnd,int msg,nint wp,nint lp,ref bool handled){
        if(msg==0x312&&shortcut){
            handled=true;
            if(phase is Phase.Taking or Phase.Paused){
                if(wp==PauseCode)HoldClick(this,new());
                else if(wp==StopCode)RecordClick(this,new());
            }else if(wp==StopCode)starting?.Cancel();
        }
        return 0;
    }
    async void RefreshClick(object sender,RoutedEventArgs args)=>await Detect();
    async Task Detect(){
        SetPhase(Phase.Working);Info("Bild- und Tonquellen werden gesucht …");updating=true;
        var problems=new List<string>();
        try{
            monitors=CaptureDevices.Monitors();windows=CaptureDevices.Windows();
            CaptureSource[] cameras=[];
            try{cameras=await CaptureDevices.Cameras();}catch(Exception e){problems.Add(e.Message);}
            FillCameras(cameras);
            foreach(var b in new[]{Mic,Loop}){
                SoundDevice[] devices=[];
                try{devices=await Task.Run(()=>CaptureDevices.Audio(b==Loop));}catch{problems.Add(b==Loop?"Wiedergabegeräte nicht verfügbar.":"Mikrofone nicht verfügbar.");}
                b.ItemsSource=new object[]{devices.Length>0?"Aus":"Aus   ·   kein Gerät erkannt"}.Concat(devices).ToArray();b.SelectedIndex=0;
            }
            SelectSource();Info(problems.Count==0?"Bildquellen auswählen. Mikrofon und Systemton sind zunächst aus.":string.Join(" ",problems),problems.Count>0);
        }catch(Exception e){Info(e.Message,true);}
        finally{updating=false;SetPhase(Phase.Ready);}
    }
    internal void FillCameras(CaptureSource[] cameras){
        cams.Clear();Cameras.Children.Clear();
        foreach(var cam in cameras){
            var box=new CheckBox{Tag=cam,Content=new TextBlock{Text=cam.ToString(),TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=235}};
            editor.GuideTip(box,cam+" – als eigene Videospur aufnehmen. Ton bitte separat auswählen.");
            box.Click+=(_,_)=>RefreshSettings();cams.Add(box);Cameras.Children.Add(box);
        }
        CameraHint.Text=cams.Count==0?"Keine USB-Webcam erkannt.":"Bis zu vier Kameras. Die erste Bildquelle liegt auf V1.";
        ShowIf(CamSize,cams.Count>0);
    }
    void SelectSource(){
        bool was=updating;updating=true;
        region=null;Screen.ItemsSource=Kind.SelectedIndex==1?windows:monitors;
        Screen.SelectedIndex=Screen.Items.Count>0?0:-1;
        ShowIf(Screen,Kind.SelectedIndex!=3);ShowIf(DrawArea,Kind.SelectedIndex==2);ShowIf(CenterArea,Kind.SelectedIndex==2);ShowIf(Pointer,Kind.SelectedIndex!=3);
        updating=was;RefreshSettings();
    }
    CaptureSetup Setup(){
        var sources=new List<CaptureSource>();
        var monitor=Screen.SelectedItem as CaptureSource;
        if(Kind.SelectedIndex!=3){
            if(monitor==null)throw new IOException(Kind.SelectedIndex==1?"Ein sichtbares Fenster wählen oder die Quellen aktualisieren.":"Einen Monitor wählen.");
            if(Kind.SelectedIndex==2){
                if(region==null)throw new IOException("Zuerst einen Bereich mit der Maus aufziehen.");
                sources.Add(monitor with{Kind="Bereich",Name="Bereich",Box=region});
            }else sources.Add(monitor);
        }
        var selected=cams.Where(x=>x.IsChecked==true).Select(x=>(CaptureSource)x.Tag).Concat(SelectedPhones()).ToArray();
        if(selected.Length>4)throw new IOException("Höchstens vier Kameras auswählen.");
        sources.AddRange(selected);
        if(sources.Count==0)throw new IOException("Mindestens eine Kamera auswählen.");
        var sound=new[]{Mic.SelectedItem,Loop.SelectedItem}.OfType<SoundDevice>().ToArray();
        return new(sources.ToArray(),sound,Rate.SelectedIndex==1?60:30,Pointer.IsChecked==true,CamSize.SelectedIndex switch{1=>"1280x720",2=>"1920x1080",_=>""});
    }
    void RefreshSettings(){
        var box=Kind.SelectedIndex==2?region:(Screen.SelectedItem as CaptureSource)?.Box;
        Resolution.Text=Kind.SelectedIndex==3?"Hauptbild von der ersten Kamera":box==null?"":$"{box.Size} px   ·   HEVC";
        CenterArea.IsEnabled=DrawArea.IsEnabled=Screen.SelectedItem!=null;
        ShowSpace();
        try{
            var setup=Setup();
            Route.Text=$"{setup.Videos.Length} × Video   /   {setup.Sound.Length} × Ton   ·   {setup.Fps} Bilder/s";
            IdleTitle.Text=Kind.SelectedIndex==3?"Kameravorschau":Kind.SelectedIndex==1?"Fenstervorschau":Kind.SelectedIndex==2?"Bereichsvorschau":"Bildschirmvorschau";
            IdleText.Text=Kind.SelectedIndex switch{
                1=>"Lass das gewählte Fenster sichtbar. Verkleinern oder Minimieren kann die Aufnahme beeinträchtigen.",
                3=>"Prüfe die Kameras vor dem Start. Die Vorschau speichert keine Dateien.",
                _=>"Alles im Aufnahmebereich wird sichtbar. Schiebe das Studio aus dem Bild oder minimiere es während des Countdowns."};
            if(phase==Phase.Ready)Record.IsEnabled=Watch.IsEnabled=true;
        }catch(Exception ex){
            Route.Text="Keine vollständige Auswahl";IdleTitle.Text="Bildquelle wählen";IdleText.Text=ex.Message;
            if(phase==Phase.Ready)Record.IsEnabled=Watch.IsEnabled=false;
        }
    }
    long ShowSpace(){
        Destination.Text=parent;Destination.ToolTip=parent;
        try{
            if(!Engine.Local(parent)||!Directory.Exists(parent))throw new IOException();
            long free=new DriveInfo(Path.GetPathRoot(parent)!).AvailableFreeSpace;
            Space.Text=$"{free/1073741824d:0.0} GB frei   ·   eigener Ordner je Aufnahme";return free;
        }catch{Space.Text="Lokalen Aufnahmeordner wählen";return -1;}
    }
    void CenterClick(object sender,RoutedEventArgs e){
        if(Screen.SelectedItem is not CaptureSource {Box:{} box})return;
        region=box.Center16x9();RefreshSettings();
        Info($"Mittiger 16:9-Ausschnitt   ·   {region.Size} Pixel. Die Außenbereiche werden nicht mitgeschnitten.");
    }
    void PickArea(object sender,RoutedEventArgs args){
        if(Screen.SelectedItem is not CaptureSource {Box:{} box})return;
        var picker=new CaptureArea(this,box);
        if(picker.ShowDialog()==true){region=picker.Selection;RefreshSettings();}
    }
    void ChooseFolder(object sender,RoutedEventArgs args){
        var dlg=new OpenFolderDialog{Title="Lokalen Aufnahmeordner wählen",InitialDirectory=Options25.StartPath(parent),Multiselect=false};
        if(dlg.ShowDialog(this)!=true)return;
        if(!Engine.Local(dlg.FolderName)){Info("Bitte einen lokalen Aufnahmeordner wählen.",true);return;}
        parent=dlg.FolderName;ShowSpace();
    }
    void SetPhase(Phase next){
        phase=next;
        bool free=next==Phase.Ready,live=next==Phase.Preview,rec=next==Phase.Taking,pause=next==Phase.Paused,work=next==Phase.Working;
        Sources.IsEnabled=Settings.IsEnabled=RefreshDevices.IsEnabled=free;
        AutoImport.IsEnabled=!work;
        Done.IsEnabled=free||live;Hold.IsEnabled=rec||pause;Hold.Content=pause?"▶   Fortsetzen":"Ⅱ   Pause";
        Watch.IsEnabled=free||live;Watch.Content=live?"Vorschau beenden":"▷   Vorschau starten";
        Record.IsEnabled=!work||starting!=null;
        Record.Content=work&&starting!=null?"Abbrechen":rec||pause?"■   Stoppen und speichern":"●   Aufnahme starten";
        StateLabel.Text=next switch{Phase.Preview=>"Bildvorschau   ·   ohne Aufnahme",Phase.Taking=>"●   Aufnahme läuft",Phase.Paused=>"Ⅱ   Aufnahme pausiert",Phase.Working=>"Vorbereitung",_=>"Vorschau"};
        StateLabel.Foreground=Ink(rec?"#FF827E":pause?"#F9C680":"#EEF5FF");
        Title=rec?"● Aufnahme läuft   ·   SaarOSS Video Studio":pause?"Ⅱ Aufnahme pausiert   ·   SaarOSS Video Studio":"SaarOSS Video Studio Pro   ·   Aufnahme";
        ShowIf(Idle,free||pause||work&&active==null);
        if(free||pause){
            Views.Children.Clear();Meters.Children.Clear();images.Clear();meters.Clear();
            if(free){Timer.Text="00:00:00";RefreshSettings();}
            else{IdleTitle.Text="Abschnitt gespeichert";IdleText.Text="Mit Fortsetzen beginnt der nächste Abschnitt. Beim Stoppen werden die Teile zusammen eingefügt.";}
        }
        Keys.Text=testing?"Testaufnahme   ·   simulierte Quellen":shortcut?"Strg + Umschalt + F9   Pause / Weiter      ·      Strg + Umschalt + F10   Stopp":rec||pause?"Tasten belegt. Zum Stoppen das Aufnahmefenster verwenden.":"Vorschau ohne Ton   ·   Beim Start werden nur ausgewählte Quellen aufgenommen.";
        if(next is Phase.Taking or Phase.Preview)timer.Start();else timer.Stop();
    }
    void Tiles(){
        Views.Children.Clear();Meters.Children.Clear();images.Clear();meters.Clear();
        var stream=active!;
        Views.RowDefinitions.Clear();Views.ColumnDefinitions.Clear();
        int n=stream.Video.Length;
        int columns=n<=2?n:n==4?2:n-1;
        for(int i=0;i<columns;i++)Views.ColumnDefinitions.Add(new ColumnDefinition());
        Views.RowDefinitions.Add(new RowDefinition());
        if(n>2)Views.RowDefinitions.Add(new RowDefinition());
        bool span=n is 3 or 5;
        for(int i=0;i<stream.Video.Length;i++){
            var tile=new Grid{Margin=new Thickness(3),Background=Ink("#080E17")};
            var bmp=new WriteableBitmap(RecordingVideo.Width,RecordingVideo.Height,96,96,PixelFormats.Bgr24,null);
            images.Add(bmp);tile.Children.Add(new Image{Source=bmp,Stretch=Stretch.Uniform});
            tile.Children.Add(new TextBlock{Text=$"V{i+1}   ·   "+stream.Video[i].Name,Background=Ink("#DC151E2E"),Foreground=Ink("#91FAE1"),FontWeight=FontWeights.SemiBold,Padding=new Thickness(8,5,8,5),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis});
            if(span&&i==0)Grid.SetColumnSpan(tile,columns);
            else{Grid.SetColumn(tile,span?i-1:i%columns);Grid.SetRow(tile,span?1:i/columns);}
            Views.Children.Add(tile);
        }
        foreach(var a in stream.Audio){
            var row=new DockPanel{Margin=new Thickness(0,6,0,0)};
            row.Children.Add(new TextBlock{Text=a.FileName.EndsWith("Mikrofon.wav")?"Mikrofon":"Systemton",Width=95});
            var bar=new ProgressBar{Maximum=1,Height=5,Foreground=Ink("#68E7C4"),Background=Ink("#293346"),BorderThickness=new(0)};
            meters.Add(bar);row.Children.Add(bar);Meters.Children.Add(row);
        }
    }
    void Tick(object? sender,EventArgs args){
        if(active is not {} stream||phase is not (Phase.Preview or Phase.Taking))return;
        for(int i=0;i<images.Count;i++){
            var bmp=images[i];if(stream.Video[i].Preview is {} pixels)
                bmp.WritePixels(new Int32Rect(0,0,bmp.PixelWidth,bmp.PixelHeight),pixels,bmp.PixelWidth*3,0);
        }
        for(int i=0;i<meters.Count;i++)meters[i].Value=stream.Audio[i].Peak;
        if(phase==Phase.Taking){
            var span=TimeSpan.FromSeconds(stream.Elapsed+(Completed?.Saved is {} p?Engine.Length(p):0));
            Timer.Text=$"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
            Title="● "+Timer.Text+"   ·   SaarOSS Aufnahme";
            if(DateTime.UtcNow>=nextSpace){
                nextSpace=DateTime.UtcNow.AddSeconds(2);
                foreach(var a in stream.Audio)a.Heartbeat();
                if(ShowSpace()<300_000_000){_=Finish(false,"Aufnahme beendet. Wenig freier Speicher oder Ziel nicht erreichbar.");return;}
            }
        }
        if(stream.Error is {} problem)_=Finish(false,problem);
    }
    async void WatchClick(object sender,RoutedEventArgs e){
        if(phase==Phase.Preview)await Finish(false);
        else if(phase==Phase.Ready)await Begin(true);
    }
    async void RecordClick(object sender,RoutedEventArgs e){
        if(phase==Phase.Working){starting?.Cancel();return;}
        if(phase==Phase.Taking||phase==Phase.Paused){await Finish(false);return;}
        if(phase==Phase.Preview)await Finish(false);
        if(phase==Phase.Ready)await Begin(false);
    }
    async void HoldClick(object sender,RoutedEventArgs e){
        if(phase==Phase.Taking)await Finish(true);
        else if(phase==Phase.Paused)await Begin(false);
    }
    internal async Task Begin(bool preview,CaptureSetup? simulated=null){
        if(phase!=Phase.Ready&&phase!=Phase.Paused)return;
        bool resume=phase==Phase.Paused;
        if(!resume){locked=null;Completed=null;nextSpace=DateTime.MinValue;}
        starting=new();var token=starting.Token;SetPhase(Phase.Working);
        try{
            var setup=locked??simulated??Setup();
            if(!preview){
                if(ShowSpace()<500_000_000)throw new IOException("Bitte ein lokales Ziel mit mindestens 500 MB freiem Speicher wählen.");
                EnableKeys();
                int count=new[]{0,3,5,10}[Delay.SelectedIndex];
                ShowIf(CountPanel,count>0);
                Info(shortcut?"Countdown …   Strg + Umschalt + F10 stoppt auch bei minimiertem Fenster.":"Zum Stoppen das Aufnahmefenster geöffnet lassen.");
                for(int n=count;n>0;n--){Count.Text=n.ToString();await Task.Delay(1000,token);}
                ShowIf(CountPanel,false);
                token.ThrowIfCancellationRequested();
                Completed??=new RecordingSession(parent);locked=setup;
            }
            Info(preview?"Bildvorschau startet …":"Aufnahme startet. Geräte werden geöffnet …");
            StateLabel.Text=preview?"Vorschau startet …":"●   Aufnahme startet …";
            active=preview?new RecordingPart(setup,null,0):Completed!.Create(setup);
            await active.Start(token);token.ThrowIfCancellationRequested();
            Tiles();SetPhase(preview?Phase.Preview:Phase.Taking);
            Info(preview?"Bildvorschau mit 4 Bildern/s. Es wird nichts gespeichert.":"Aufnahme läuft. Zum Speichern stoppen.");
        }catch(Exception ex){
            if(active!=null){try{await active.Stop();}catch{}active=null;}
            if(!resume)ReleaseKeys();
            SetPhase(resume?Phase.Paused:Phase.Ready);
            Info((token.IsCancellationRequested?"Start abgebrochen.":ex.Message)+(Completed==null?"":"   ·   Dateien unter "+Completed.Folder),true);
        }finally{starting.Dispose();starting=null;ShowIf(CountPanel,false);}
    }
    internal async Task Finish(bool pause,string? issue=null){
        if(phase is Phase.Ready or Phase.Working)return;
        var previous=phase;var part=active;SetPhase(Phase.Working);
        StateLabel.Text=previous==Phase.Preview?"Vorschau wird beendet …":"Aufnahme wird gespeichert …";
        Info(StateLabel.Text);bool ok=true;
        try{
            if(part!=null){
                try{await part.Stop();}catch(Exception e){issue??=e.Message;}
                if(previous==Phase.Taking)Completed!.Add(await part.ReadFiles());
            }
        }catch(Exception e){ok=false;issue??=e.Message;}
        finally{active=null;}
        if(previous==Phase.Preview){
            SetPhase(Phase.Ready);Info(issue??"Vorschau beendet.",issue!=null);return;
        }
        if(ok&&issue==null&&pause){
            SetPhase(Phase.Paused);Info("Aufnahme pausiert. Gekoppelte Handys bleiben in Bereitschaft.");return;
        }
        ReleaseKeys();SetPhase(Phase.Ready);
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        if(issue!=null||!ok){
            Info((issue??"Aufnahme prüfen.")+"   ·   "+Completed?.Folder,true);
            IdleTitle.Text="Aufnahme prüfen";IdleText.Text="Vorhandene Dateien bleiben erhalten. "+Completed?.Folder;
            return;
        }
        if(Completed?.Saved==null)return;
        if(AutoImport.IsChecked==true){DialogResult=true;return;}
        Info("Projekt gespeichert   ·   "+Completed.ProjectFile);
        IdleTitle.Text="Aufnahme gespeichert";IdleText.Text=Completed.ProjectFile;
    }
    void Keyed(object sender,KeyEventArgs e){
        if(e.Key!=Key.Escape)return;e.Handled=true;
        if(starting!=null)starting.Cancel();else if(phase==Phase.Preview)_=Finish(false);else if(phase==Phase.Ready)Close();
    }
    void CloseClick(object sender,RoutedEventArgs e)=>Close();
    async Task ClosePreview(){
        await Finish(false);
        await Dispatcher.Yield();
        if(phase==Phase.Ready)Close();
    }
    void ClosingDialog(object? sender,CancelEventArgs e){
        if(phase==Phase.Ready)return;
        e.Cancel=true;
        if(phase==Phase.Working){starting?.Cancel();return;}
        if(phase==Phase.Preview){_=ClosePreview();return;}
        Info("Bitte zuerst „Stoppen und speichern“ wählen. Deine Aufnahme bleibt geöffnet.",true);
    }
}
