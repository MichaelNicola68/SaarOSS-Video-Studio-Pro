using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Media;
namespace Studio;

public partial class ReplayDesk24:Window {
    [DllImport("user32.dll")]static extern bool RegisterHotKey(nint h,int id,uint mods,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(nint h,int id);
    const int saveId=0x5D8,stopId=0x5DA;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(300)};
    readonly List<Source> files=[];
    bool saving,stopping,registered;
    Replay24? active;
    internal Source? Selected;
    nint handle;
    readonly Editor editor;
    readonly bool testing;
    readonly string saveName,stopName;
    internal ReplayDesk24(Editor host,bool test=false){
        editor=host;testing=test;
        Owner=host;InitializeComponent();ReplayBackend251.Text="Lokaler Puffer    ·    HEVC / "+Engine.Name251(true);
        var o=host.Setup25;
        saveName="Strg + Umschalt + F"+o.SaveKey;stopName="Strg + Umschalt + F"+o.StopKey;
        Hotkeys.Text=saveName+"   Sichern          "+stopName+"   Stopp";
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);
        foreach(var type in new[]{typeof(Button),typeof(CheckBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})Resources[type]=host.FindResource(type);
        Toggle.Style=SaveButton.Style=(Style)host.FindResource("Accent");
        host.GuideTips(this);
        Screen.ItemsSource=test?[new CaptureSource("Test","Testbild   ·   1920 × 1080",new(0,0,1920,1080))]:CaptureDevices.Monitors();
        Screen.SelectedIndex=o.Monitor<Screen.Items.Count?o.Monitor:-1;
        Sound.Items.Add("Ohne Ton");
        if(!test)try{foreach(var d in CaptureDevices.Audio(true))Sound.Items.Add(d);}catch{Info.Text="Kein Ausgabegerät verfügbar. Replay ist ohne Ton möglich.";}
        Sound.SelectedItem=Sound.Items.OfType<SoundDevice>().FirstOrDefault(d=>d.Id==o.LoopId);
        if(Sound.SelectedIndex<0){Sound.SelectedIndex=0;if(o.LoopId!="")Info.Text="Gespeichertes Ausgabegerät fehlt. Systemton ist aus.";}
        if(!test)try{foreach(var d in CaptureDevices.Audio(false))Mic.Items.Add(d);}catch{}
        Mic.SelectedItem=Mic.Items.OfType<SoundDevice>().FirstOrDefault(d=>d.Id==o.MicId);
        if(Mic.SelectedIndex<0&&Mic.Items.Count>0)Mic.SelectedIndex=0;
        Listen.IsEnabled=Mic.Items.Count>0;Mic.IsEnabled=false;
        if(!Listen.IsEnabled){Mic.Items.Add("Kein Mikrofon verfügbar");Mic.SelectedIndex=0;}
        Listen.Click+=(_,_)=>{Mic.IsEnabled=Listen.IsChecked==true;UpdateSpace();};
        Duration.ItemsSource=Options25.Lengths.Select(n=>n+" Sekunden");Duration.SelectedIndex=Array.IndexOf(Options25.Lengths,o.Seconds);
        Rate.ItemsSource=new[]{"30 Bilder/s","60 Bilder/s"};Rate.SelectedIndex=o.Rate==60?1:0;
        Edge.ItemsSource=Options25.Widths.Select(n=>n==0?"Original":n+" Pixel");Edge.SelectedIndex=Array.IndexOf(Options25.Widths,o.Width);
        Bitrate.ItemsSource=Options25.Rates.Select(n=>n==0?"Qualitätsziel (CQ)":n+" Mbit/s");Bitrate.SelectedIndex=Array.IndexOf(Options25.Rates,o.Mbit);
        Quality.ItemsSource=Options25.Cqs.Select(n=>"CQ "+n);Quality.SelectedIndex=Array.IndexOf(Options25.Cqs,o.Cq);
        Folder.Text=test?@"Videos\Meine Replays":o.ReplayFolder;Folder.ToolTip=Folder.Text;
        foreach(var combo in new[]{Duration,Bitrate,Sound})combo.SelectionChanged+=(_,_)=>UpdateSpace();
        UpdateSpace();
        SourceInitialized+=(_,_)=>{
            Editor.DarkTitle(this);handle=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)?.AddHook(Keys);
        };
        Closing+=async (_,e)=>{
            if(stopping){e.Cancel=true;return;}
            if(active!=null){e.Cancel=true;await Stop();await Dispatcher.InvokeAsync(Close);}
        };
        Closed+=(_,_)=>{timer.Stop();Release();};
        timer.Tick+=async (_,_)=>{
            if(active is not {} a||stopping)return;
            if(a.Error is {} problem){await Stop(problem);return;}
            Stats.Text=a.Metrics;
            Fill.Value=a.Available;Seconds.Text=$"{Fill.Value:0} / {Fill.Maximum:0} s";
            SaveButton.IsEnabled=!saving&&Fill.Value>=2;
        };
        Reset();
    }
    void Reset(){
        Settings.IsEnabled=Toggle.IsEnabled=true;Toggle.Content="Puffer starten";
        SaveButton.IsEnabled=false;Use.IsEnabled=files.Count>0;
        Title="SaarOSS Instant Replay";Badge.Text="●   Aus";Badge.Foreground=new SolidColorBrush(Color.FromRgb(118,229,207));
        Fill.Value=0;Seconds.Text="0 s";
    }
    nint Keys(nint h,int msg,nint id,nint param,ref bool handled){
        if(msg==0x312&&registered&&!stopping){
            if(id==saveId){handled=true;_=Save();}
            else if(id==stopId){handled=true;_=Stop();}
        }
        return 0;
    }
    void Release(){
        if(!registered)return;
        UnregisterHotKey(handle,saveId);UnregisterHotKey(handle,stopId);registered=false;
    }
    void Choose(object sender,RoutedEventArgs e){
        var picker=new OpenFolderDialog{Title="Lokalen Replay-Ordner wählen",InitialDirectory=Options25.StartPath(Folder.Text)};
        if(picker.ShowDialog(this)==true){Folder.Text=picker.FolderName;Folder.ToolTip=Folder.Text;UpdateSpace();}
    }
    void UpdateSpace(){
        Quality.IsEnabled=Bitrate.SelectedIndex==0;
        if(Duration.SelectedIndex<0||Bitrate.SelectedIndex<0)return;
        long need=Replay24.Recommended(Options25.Lengths[Duration.SelectedIndex],Options25.Rates[Bitrate.SelectedIndex],(Sound.SelectedIndex>0?1:0)+(Listen.IsChecked==true?1:0));
        long available=Options25.Free(Folder.Text);
        bool warn=available<Math.Max(need,editor.Setup25.WarnGB*1_000_000_000L);
        Space.Foreground=new SolidColorBrush(warn&&!testing?Color.FromRgb(255,191,149):Color.FromRgb(132,226,207));
        Space.Text="Platzbedarf mit Reserve   "+Options25.Display(need)+(testing?"":available<0?"    ·    Zielordner prüfen":"    ·    Frei   "+Options25.Display(available)+(available<need?"    ·    Zu wenig Platz":warn?"    ·    Speicher knapp":""));
    }
    Options25 Values(){
        var o=editor.Setup25;
        return o with{Replay=Folder.Text==o.ReplayFolder?o.Replay:Folder.Text,Seconds=Options25.Lengths[Duration.SelectedIndex],
            Monitor=Math.Max(Screen.SelectedIndex,0),Rate=Rate.SelectedIndex==1?60:30,Width=Options25.Widths[Edge.SelectedIndex],
            LoopId=(Sound.SelectedItem as SoundDevice)?.Id??"",MicId=(Mic.SelectedItem as SoundDevice)?.Id??"",
            Mbit=Options25.Rates[Bitrate.SelectedIndex],Cq=Options25.Cqs[Quality.SelectedIndex]};
    }
    void RememberClick(object sender,RoutedEventArgs e){
        try{
            Options25.Writable(Folder.Text);editor.Commit25(Values());
            Info.Text="Gespeichert. Das Mikrofon bleibt beim nächsten Öffnen aus.";
        }catch(Exception ex){Info.Text="Speichern fehlgeschlagen. "+ex.Message;}
    }
    async void ToggleClick(object sender,RoutedEventArgs e){
        if(active!=null){await Stop();return;}
        if(Screen.SelectedItem is not CaptureSource monitor){Info.Text="Bitte einen Monitor auswählen.";return;}
        try{
            var o=Values();o.Validate();editor.CheckKeys25(o.SaveKey,o.StopKey);
            if(!RegisterHotKey(handle,saveId,0x4006,(uint)(0x6F+o.SaveKey)))throw new IOException(saveName+" ist belegt. Puffer bleibt aus.");
            registered=true;
            if(!RegisterHotKey(handle,stopId,0x4006,(uint)(0x6F+o.StopKey)))throw new IOException(stopName+" ist belegt. Puffer bleibt aus.");
            Fill.Maximum=o.Seconds;
            active=new Replay24(monitor,Folder.Text,o.Seconds,o.Rate,o);
            active.Start(Sound.SelectedItem as SoundDevice,Listen.IsChecked==true?Mic.SelectedItem as SoundDevice:null);
            editor.Commit25(o);
            Toggle.Content="Puffer stoppen";Badge.Text="●   Puffer aktiv";Badge.Foreground=new SolidColorBrush(Color.FromRgb(255,157,150));
            Title="●  Instant Replay läuft";Settings.IsEnabled=Use.IsEnabled=false;
            Info.Text="Aufnahme läuft. Nach dem ersten Abschnitt kannst du ein Replay sichern.";timer.Start();
        }catch(Exception ex){await Stop(ex.Message);}
    }
    async Task Stop(string? problem=null){
        if(stopping)return;stopping=true;timer.Stop();Release();
        if(saving)problem??="Puffer gestoppt. Eine laufende Sicherung wurde möglicherweise abgebrochen. Prüfe den Zielordner.";
        Toggle.IsEnabled=SaveButton.IsEnabled=false;
        try{if(active!=null)await active.Stop();}
        catch{problem="Bitte temporären Ordner prüfen. "+active?.Cache;}
        finally{
            active=null;stopping=false;Reset();UpdateSpace();Stats.Text="Aufnahme beendet.";
            Info.Text=problem??"Puffer gestoppt. Deine gesicherten MP4-Dateien bleiben erhalten.";
        }
    }
    async void SaveClick(object sender,RoutedEventArgs e)=>await Save();
    async Task Save(){
        if(active is not {} a||saving||stopping||a.Error!=null)return;
        if(a.Available<2){Info.Text="Puffer wird noch gefüllt.";return;}
        SaveButton.IsEnabled=false;saving=true;Info.Text="Replay wird gesichert …";
        try{
            var clip=await a.Save();if(editor.Setup25.Ding&&!testing)try{System.Media.SystemSounds.Asterisk.Play();}catch{}files.Add(clip);Saved.Items.Add(Path.GetFileName(clip.Path)+$"   ·   {clip.Duration:0.0} s");
            Saved.SelectedIndex=files.Count-1;Use.IsEnabled=active==null;
            Info.Text="Gesichert   ·   "+Path.GetFileName(clip.Path);Title="●  Replay gesichert   ·   "+files.Count;
        }catch(Exception ex){if(!stopping&&active==a)Info.Text="Speichern fehlgeschlagen. "+ex.Message;}
        finally{saving=false;}
    }
    void UseClick(object sender,RoutedEventArgs e){
        if(active!=null||Saved.SelectedIndex<0)return;
        Selected=files[Saved.SelectedIndex];DialogResult=true;
    }
}
public partial class Editor {
    async Task Draft24(Project p,string name){
        await Work(name+" wird geöffnet …",async ct=>{
            var checkedProject=await Vault19.Validate(p,ct);
            await Swap21(-1,new(checkedProject,null,true,0,[],[],[],Guid.NewGuid().ToString("N")[..10]),false,ct);
            Note(name+"   ·   "+Time(Duration)+"   ·   Neues Projekt. Bitte speichern.");
        });
    }
    internal static Task<Project> ReplayProject25(Source m)=>Append22(new Project([],Fps:m.Rate22>45?60:30,Format:m.Width>4096?6:0),[new(m,0,m.Duration)],true,false,default);
    async void Instant24(){
        if(busy)return;
        Pause();StopDemo();
        try{
            var desk=new ReplayDesk24(this);
            if(desk.ShowDialog()==true&&desk.Selected is Source m)
                await Draft24(await ReplayProject25(m),"Instant Replay");
        }catch(Exception ex){Note("Replay   ·   "+ex.Message);}
    }
}
