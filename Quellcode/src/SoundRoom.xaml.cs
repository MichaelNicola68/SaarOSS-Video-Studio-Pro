using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using Microsoft.Win32;
using System.ComponentModel;
using static System.Math;
namespace Studio;
public partial class Editor {
    void VoiceOver(object s,RoutedEventArgs e)=>SoundTools(true);
    void SoundShelf(object s,RoutedEventArgs e)=>SoundTools(false);
    void SoundTools(bool mic){
        if(busy||Current==null){Note("Lade zuerst einen V1-Clip.");return;}
        if(Lanes.Length>=500){Note("Maximal 500 Zusatzspuren.");return;}
        Pause();ReturnToEdit();StopDemo();
        if(Duration-ProjectTime<.1){Note("Die gelbe Linie mindestens 0,1 Sekunden vor das Projektende ziehen.");return;}
        try{
            var at=ProjectTime;var p=state;
            var dlg=new SoundRoom(this,OfflineView(p),at,mic,Home16);
            if(dlg.ShowDialog()!=true||dlg.Selected==null||state!=p)return;
            InsertSound(dlg.Selected,dlg.SoundName,at,(int)dlg.Gain.Value);
        }catch(Exception ex){Error(ex);}
    }
    void InsertSound(Source source,string name,double at,int volume){
        if(!source.Audio||Duration-at<.099||!File.Exists(source.Path)||Lanes.Length>=500)return;
        ClearGroup();var len=Min(Duration-at,source.Duration);
        Insert(new Layer("Audio",source.Path,at,len,Gain:volume,Input:source,Alias:name[..Min(name.Length,40)]));
        SwitchPage(1);Note("Tonspur eingefügt   ·   "+name+"   ab "+Time(at)+(len+.01<source.Duration?"   ·   Am Projektende gekürzt.":"   ·   Strg+Z macht den Schritt rückgängig."));
    }
}
public partial class SoundRoom:Window {
    readonly bool mic;
    readonly Project project;
    readonly double at,available;
    readonly string home,listFile;
    readonly List<string> own=[];
    bool protectedFile,loading,closeAfter;
    CancellationTokenSource? op,selection;
    Cue? cue;
    internal Source? Selected{get;private set;}
    internal string SoundName{get;private set;}="";
    internal Task Ready=Task.CompletedTask;
    internal static string Stamp(double time)=>TimeSpan.FromSeconds(Max(time,0)).ToString(time>=3600?@"hh\:mm\:ss\.fff":@"mm\:ss\.fff");
    static Brush Ink(string color)=>(Brush)new BrushConverter().ConvertFromString(color)!;
    internal SoundRoom(Editor owner,Project p,double position,bool record,string root,bool simulated=false){
        Owner=owner;project=p;at=position;mic=record;home=root;listFile=Path.Combine(root,"Soundbibliothek.json");
        available=Engine.Length(p)-position;
        InitializeComponent();
        Height=Min(Height,SystemParameters.WorkArea.Height-20);Width=Min(Width,SystemParameters.WorkArea.Width-20);
        foreach(var type in new[]{typeof(Button),typeof(CheckBox),typeof(Slider),typeof(TextBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})Resources[type]=owner.FindResource(type);
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        Heading.Text=record?"Kommentar aufnehmen":"Soundbibliothek";
        Recorder.Visibility=Picture.Visibility=Action.Visibility=InputMeter.Visibility=record?Visibility.Visible:Visibility.Collapsed;
        Library.Visibility=SoundView.Visibility=record?Visibility.Collapsed:Visibility.Visible;
        if(!record)((System.Windows.Controls.Primitives.UniformGrid)Listen.Parent).Columns=1;
        Gain.Value=record?100:75;
        StartLabel.Text="Einfügen ab   "+Stamp(at);
        if(mic){
            Label.Text="V1    /    Stumme Vorschau";
            Folder.Text=Path.Combine(root,"Kommentare");
            Delay.ItemsSource=new[]{"Kein Vorlauf","3 Sekunden","5 Sekunden"};Delay.SelectedIndex=1;
            if(simulated){Devices.ItemsSource=new[]{new SoundDevice("Test","Stummer Testeingang",false,true)};Devices.SelectedIndex=0;Delay.SelectedIndex=0;}
            else RefreshDevices(this,new());
            Loaded+=(_,_)=>Ready=InitialFrame();
        }else{
            LoadList();
            Groups.ItemsSource=new[]{"Alle Geräusche","Bewegung","Geräte","Gaming","Natur","Eigene Dateien"};
            Groups.SelectedIndex=0;
        }
        owner.GuideTips(this);Sync();
        Closed+=(_,_)=>selection?.Cancel();
    }
    void Sync(){
        bool idle=op==null;
        Library.IsEnabled=Recorder.IsEnabled=Gain.IsEnabled=idle;
        Accept.IsEnabled=idle&&Selected!=null;
        Listen.IsEnabled=idle&&Selected!=null;
        Action.IsEnabled=mic&&(idle&&Devices.SelectedIndex>=0||running);
        Action.Content=running?"■   Stoppen":"●   Aufnahme starten";
        ExitBtn.Content=idle?"Schließen":"Stoppen";
    }
    void Volume(object s,RoutedPropertyChangedEventArgs<double> e){if(Percent!=null)Percent.Text=$"{e.NewValue:0} %";}
    void Key(object sender,KeyEventArgs e){if(e.Key==System.Windows.Input.Key.Escape){Exit(this,new());e.Handled=true;}}
    void Exit(object s,RoutedEventArgs e){if(op!=null){Stop();return;}Close();}
    void Leaving(object? s,CancelEventArgs e){
        if(op==null)return;
        e.Cancel=true;closeAfter=true;Stop();
    }
    void Use(object s,RoutedEventArgs e){if(op==null&&Selected!=null)DialogResult=true;}
    void LoadList(){
        if(!File.Exists(listFile))return;
        try{
            if(new FileInfo(listFile).Length>1048576)throw new IOException();
            var data=JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(listFile));
            if(data is not {Length:<=500}||data.Any(f=>string.IsNullOrWhiteSpace(f)||f.Length>4096||!Path.IsPathFullyQualified(f)||f.StartsWith('\\')))throw new IOException();
            own.AddRange(data);
        }catch{protectedFile=true;}
    }
    void SaveList(List<string> paths){
        if(protectedFile)throw new IOException("Die Bibliotheksdatei ist unlesbar. Sie bleibt unverändert.");
        if(paths.Count>500)throw new IOException("Es sind bis zu 500 eigene Dateien möglich.");
        Directory.CreateDirectory(home);
        string temp=listFile+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            var bytes=JsonSerializer.SerializeToUtf8Bytes(paths);
            if(bytes.Length>1048576)throw new IOException("Die Liste ist zu groß.");
            File.WriteAllBytes(temp,bytes);
            if(File.Exists(listFile))File.Replace(temp,listFile,listFile+".bak");else File.Move(temp,listFile);
            own.Clear();own.AddRange(paths);
        }finally{Engine.Clean(temp);}
    }
    internal async Task AddFiles(string[] files,CancellationToken ct){
        var next=new List<string>(own);
        foreach(var path in files){
            ct.ThrowIfCancellationRequested();
            await Engine.AudioSource(path,ct);
            if(!next.Contains(path,StringComparer.OrdinalIgnoreCase))next.Insert(0,path);
        }
        ct.ThrowIfCancellationRequested();SaveList(next);
        loading=true;Search.Clear();Groups.SelectedIndex=5;loading=false;Filter(this,new());
    }
    async void Import(object s,RoutedEventArgs e){
        if(op!=null)return;
        var dialog=new OpenFileDialog{Title="Lokale Sounds verknüpfen",Multiselect=true,Filter="Audiodateien|*.wav;*.mp3;*.m4a;*.ogg;*.flac;*.aac"};
        if(dialog.ShowDialog(this)!=true)return;
        using var c=op=new CancellationTokenSource();Sync();
        try{await AddFiles(dialog.FileNames,c.Token);}
        catch(Exception ex){Status.Text=c.IsCancellationRequested?"Import abgebrochen.":ex.Message;}
        finally{op=null;Sync();if(closeAfter)Close();}
    }
    void Remove(object s,RoutedEventArgs e){
        if(cue?.Path is not {} path)return;
        if(MessageBox.Show(this,"„"+cue.Name+"“ aus der Liste entfernen? Die Datei bleibt erhalten.","Soundbibliothek",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        try{SaveList(own.Where(f=>f!=path).ToList());Filter(this,new());}catch(Exception ex){Status.Text=ex.Message;}
    }
    void Filter(object sender,RoutedEventArgs args){
        if(loading||Groups?.SelectedItem is not string group||Items==null)return;
        var query=Search.Text.Trim();
        Items.Children.Clear();var entries=SoundBank.Stock.Concat(own.Select(f=>new Cue(Path.GetFileNameWithoutExtension(f),"Eigene Dateien",-1,f)));
        Cue? first=null;
        foreach(var item in entries){
            if((Groups.SelectedIndex>0&&group!=item.Category)||!(item.Name+" "+item.Category).Contains(query,StringComparison.CurrentCultureIgnoreCase))continue;
            first??=item;
            var label=new TextBlock{Text=item.Name,FontWeight=FontWeights.SemiBold,Foreground=Ink("#EBF1FC"),TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,Width=207};
            var panel=new StackPanel();panel.Children.Add(label);
            panel.Children.Add(new TextBlock{Text=item.Category,FontSize=11,Foreground=Ink("#9CB6CA")});
            var btn=new Button{Content=panel,Tag=item,HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(9,6,6,6),Margin=new Thickness(0,1,5,3),ToolTip=item.Path??item.Name+" zur Vorschau auswählen."};
            btn.Click+=(_,_)=>Ready=SelectSound(item);
            Items.Children.Add(btn);
        }
        Ready=SelectSound(first);
    }
    internal async Task SelectSound(Cue? item){
        selection?.Cancel();cue=item;Selected=null;Wave.Children.Clear();Forget.IsEnabled=item?.Path!=null;
        Sync();Label.Text=item?.Name??"Keine Treffer";DurationLabel.Text="";FileLabel.Text="";Category.Text=item?.Category??"";
        foreach(var b in Items.Children.OfType<Button>())b.Background=Ink(b.Tag as Cue==item?"#225050":"#242D3F");
        if(item==null){Status.Text="Suchbegriff ändern oder eigene Dateien hinzufügen.";return;}
        Status.Text="Wellenform laden …";
        using var c=selection=new CancellationTokenSource();
        try{
            var path=item.Path??await Task.Run(()=>SoundBank.Render(item.Id,Path.Combine(home,"Geräusche")),c.Token);
            var media=await Engine.AudioSource(path,c.Token);
            var peaks=await Task.Run(()=>Envelope(media,c.Token),c.Token);c.Token.ThrowIfCancellationRequested();
            Paint(peaks);SoundName=item.Name;Selected=media;
            Category.Text=item.Category.ToUpperInvariant()+"     /     "+(media.Duration>10?"ERSTE 10 SEKUNDEN":media.Codec.ToUpperInvariant());
            FileLabel.Text=item.Path??"SaarOSS   ·   Lokal erzeugtes Geräusch";
            DurationLabel.Text=Stamp(media.Duration);
            Status.Text=protectedFile?"Bibliotheksliste unlesbar. Eigene Einträge sind geschützt.":media.Duration>available?"Die neue Spur wird am Projektende gekürzt. Die Originaldatei bleibt unverändert.":"Vorhören oder als eigene Tonspur einfügen. Der Pegel lässt sich später im Mixer ändern.";
        }catch(Exception ex){if(!c.IsCancellationRequested)Status.Text=ex.Message;}
        finally{if(selection==c)selection=null;Sync();}
    }
    internal static async Task<float[]> Envelope(Source m,CancellationToken ct){
        double seconds=Min(m.Duration,10);
        using var pipe=new Editor.Pipe(Engine.MonitorInput(m.Path,0,seconds),ct);
        var data=new byte[(int)Ceiling(seconds*48000)*8];
        int n=await pipe.Stream.ReadAtLeastAsync(data,data.Length,false,ct);
        if(n<8)throw new IOException("Diese Datei liefert keine Audiodaten.");
        float[] result=new float[208];
        for(int i=0;i+3<n;i+=4){
            int slot=(int)((long)i*result.Length/n);float v=BitConverter.ToSingle(data,i);
            if(float.IsFinite(v))result[slot]=Max(result[slot],Min(1,Abs(v)));
        }
        return result;
    }
    void Paint(float[] values){
        Wave.Children.Clear();float peak=Max(.001f,values.Max());
        for(int i=0;i<values.Length;i++){
            double h=Max(1,values[i]/peak*162);
            var bar=new Border{Width=2,Height=h,CornerRadius=new CornerRadius(1),Background=Ink(values[i]>.99?"#FFAC78":"#62E6CF")};
            Canvas.SetLeft(bar,i*3);Canvas.SetTop(bar,(175-h)/2);Wave.Children.Add(bar);
        }
    }
    async void PreviewSound(object s,RoutedEventArgs e){
        if(op!=null||Selected is not {} m)return;
        using var c=op=new CancellationTokenSource();Sync();
        try{
            var preview=new Project([new(m,0,Min(available,m.Duration),Volume:(int)Gain.Value)]);
            Status.Text="Hörprobe läuft …";await Task.Run(()=>Editor.ListenBack(preview,0,c.Token),c.Token);
            Status.Text="Hörprobe beendet. "+(mic?m.Path:"");
        }catch(Exception ex){Status.Text=c.IsCancellationRequested?"Hörprobe gestoppt.":ex.Message;}
        finally{op=null;Sync();if(closeAfter)Close();}
    }
}
