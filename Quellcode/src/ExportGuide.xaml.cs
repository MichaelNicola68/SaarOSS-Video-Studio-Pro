using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Studio;
public partial class ExportGuide : Window
{
    readonly double duration,audio;
    readonly int youtube;
    readonly bool hasVideo;
    readonly Dictionary<Button,(int cq,int rate,string description)> choices=[];
    internal (int cq,int rate)? Result;
    (int cq,int rate)? preset,calculated;
    internal static int YoutubeRate(int w,int h,int fps){
        return (Math.Max(w,h),Math.Min(w,h)) switch{
            (1280,720)=>fps==60?8:5,(1920,1080)=>fps==60?12:8,
            (2560,1440)=>fps==60?24:16,(3840,2160)=>fps==60?60:40,_=>0
        };
    }
    internal static int Target(double mb,double seconds,double sound){
        if(!double.IsFinite(mb)||mb<=0||seconds<=0)return 0;
        return (int)Math.Clamp(Math.Floor(mb*8*.97/seconds-sound),0,200);
    }
    readonly Dictionary<TextBlock,string> originals=[];
    void GuideLabels(){
        void Walk(DependencyObject root){
            foreach(var o in LogicalTreeHelper.GetChildren(root)){
                if(o is not FrameworkElement el||el==KeyRows)continue;
                if(el is TextBlock block&&block.Text.Length>0&&System.Text.RegularExpressions.Regex.IsMatch(block.Text,@"\b(K|F2|F3|Leertaste|Strg\+Z)\b")&&!originals.ContainsKey(block))originals[block]=block.Text;
                Walk(el);
            }
        }
        Walk(this);foreach(var (label,text) in originals)label.Text=((Editor)Owner).KeyText(text);
    }
    internal ExportGuide(Editor editor,Project project){
        Owner=editor;
        InitializeComponent();
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-20);
        Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=editor.FindResource(typeof(System.Windows.Controls.Primitives.ScrollBar));
        Resources[typeof(Button)]=editor.FindResource(typeof(Button));
        Resources[typeof(TextBox)]=editor.FindResource(typeof(TextBox));
        Use.Style=(Style)editor.FindResource("Accent");
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        duration=Engine.Length(project);
        hasVideo=project.Clips.Length>0&&duration>0;
        audio=Editor.OutputAudio(project,duration);
        var (w,h)=hasVideo||project.Format!=0?Engine.Size(project):(0,0);
        youtube=YoutubeRate(w,h,project.Fps);
        string now=project.Mbit>0?$"VBR {project.Mbit} Mbit/s":$"CQ {project.Cq}";
        Summary.Text=hasVideo?$"Aktueller Export    {w} × {h}    ·    {project.Fps} FPS    ·    {now}    ·    {duration:0.##} s    ·    H.264 / MP4":$"Kein Video geladen    ·    {now}    ·    H.264 / MP4";
        if(w>4096)Summary.Text+="    ·    Für diese Breite bitte eine kleinere Ausgabe wählen.";
        void Add(string name,int cq,int rate,string description){
            var b=new Button{Content=name,Margin=new Thickness(0,0,6,5),Padding=new Thickness(10,8,10,8),FontSize=13};
            b.Click+=Choose;choices.Add(b,(cq,rate,description));Presets.Children.Add(b);
        }
        Add("Klein  ·  CQ 23",23,0,"Für ruhige Präsentationen. Prüfe, ob kleine Schrift und feine Linien noch deutlich sind.");
        Add("Alltag  ·  CQ 18",18,0,"Der bisherige Standard. Ein guter Ausgangspunkt für Anleitungen und gemischte Szenen.");
        Add("Gaming  ·  CQ 16",16,0,"Für schnelle Kämpfe mit vielen Details. Meist größer als CQ 18. Die Bildrate bleibt unverändert.");
        Add("Sehr hoch  ·  CQ 14",14,0,"Für besonders detailreiche Quellen. Die Datei kann stark wachsen, auch wenn der Unterschied kaum auffällt.");
        if(youtube>0)Add("YouTube  ·  "+youtube+" Mbit/s",0,youtube,$"Startwert für {w} × {h} bei {project.Fps} FPS nach den YouTube-Empfehlungen für SDR. VBR ist ein Durchschnittsziel. Bei 720p60 wurde auf ganze Mbit/s aufgerundet.");
        Advice.Text=project.Mbit>0?"Du nutzt VBR. Unter „Dateigröße“ kannst du deine gewünschte Größe in MB ausprobieren.":"Du nutzt CQ. Wenn es auf eine bestimmte Dateigröße ankommt, probiere „Dateigröße“ aus.";
        CalcTitle.Text=hasVideo?$"Dein Projekt   ·   {duration:0.##} Sekunden   ·   "+(audio>0?"mit Ton":"ohne Ton"):"Rechenbeispiel   ·   60 Sekunden mit Ton";
        string tools=Path.Combine(AppContext.BaseDirectory,"Werkzeuge");
        var missing=new[]{"whisper-cli.exe","ggml-base.bin"}.Where(f=>!File.Exists(Path.Combine(tools,f))).ToArray();
        ModelStatus.Text=missing.Length==0?"Whisper-Dateien gefunden":"Whisper benötigt noch Dateien";
        ModelInfo.Text=missing.Length==0?"Whisper Base ist im Paket enthalten. Das Studio prüft die Dateien vor der Erkennung. Die Berechnung läuft auf deinem Prozessor. Es werden keine Aufnahmen verschickt.":"Bitte das Paket vollständig entpacken. Es fehlen "+string.Join(", ",missing)+". Als Ersatz ist unter Windows das deutsche Desktop-Sprachmodul verwendbar, falls installiert.";
        foreach(var pair in choices)editor.GuideTip(pair.Key,pair.Value.description);
        editor.GuideTips(this);
        BuildShortcuts();GuideLabels();Modes.IsChecked=true;Goal.Text="100";
    }
    void Choose(object sender,RoutedEventArgs e){
        var b=(Button)sender;var opt=choices[b];preset=(opt.cq,opt.rate);
        foreach(var other in choices.Keys){
            other.Background=other==b?Brushes.Teal:(Brush)new BrushConverter().ConvertFromString("#252C3B")!;
        }
        Advice.Text=opt.description;UpdateChoice();
    }
    void Calculate(object sender,TextChangedEventArgs e){
        if(Estimate==null)return;
        calculated=null;double seconds=hasVideo?duration:60,sound=hasVideo?audio:.192;
        Estimate.Text="";
        if(!double.TryParse(Goal.Text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double mb)||mb<=0){
            Calculation.Text="Bitte eine positive Zahl in MB eingeben, zum Beispiel 100.";UpdateChoice();return;
        }
        int target=Target(mb,seconds,sound);
        if(target==0){
            Calculation.Text="Selbst 1 Mbit/s wäre mit der eingeplanten Reserve zu viel. Kürze das Video oder wähle eine größere Datei.";
        }else{
            calculated=(0,target);
            Estimate.Text=$"VBR  ·  {target} Mbit/s";
            double total=(target+sound)*seconds/8;
            Calculation.Text=$"Geschätzt {total:0.##} MB bei diesem Zielwert. Der Rechner plant 3 % Reserve ein"+(sound>0?" und rechnet mit 192 kbit/s für Ton":"")+". Er rundet die Videobitrate auf ganze Mbit/s ab.";
            if(target==200)Calculation.Text+=" Der Regler endet bei 200 Mbit/s.";
            if(youtube>target)Calculation.Text+=$" Für deine Auflösung und Bildrate liegt der YouTube-Richtwert für SDR mit etwa {youtube} Mbit/s höher. Feine Details können verloren gehen.";
        }
        UpdateChoice();
    }
    internal bool DemoRequested;
    void DemoCamera(object s,RoutedEventArgs e){DemoRequested=true;DialogResult=true;}
    void TabChanged(object s,RoutedEventArgs e){
        int n=int.Parse((string)((RadioButton)s).Tag,CultureInfo.InvariantCulture);
        for(int i=0;i<Panels.Children.Count;i++)Panels.Children[i].Visibility=i==n?Visibility.Visible:Visibility.Collapsed;
        Heading.Text=n==5?"Kamerafahrt mit Keyframes":n==4?"Tastenbelegung":"Export und lokale KI";
        Summary.Visibility=n>=4?Visibility.Collapsed:Visibility.Visible;
        Scroll.ScrollToTop();UpdateChoice();
    }
    (int cq,int rate)? Active=>Modes.IsChecked==true?preset:Sizes.IsChecked==true?calculated:null;
    void UpdateChoice(){
        Use.Visibility=Modes.IsChecked==true||Sizes.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
        Use.IsEnabled=hasVideo&&Active.HasValue;
        Choice.Text=CameraHelp.IsChecked==true?"K speichert oder entfernt einen Punkt in der Clipvorschau.":KeyMap.IsChecked==true?"Nach einer Texteingabe die Zeitleiste anklicken, um die Schnittkürzel zu nutzen.":!hasVideo?"Zuerst ein Video laden, um Werte zu übernehmen.":Active is { } v?"Auswahl    "+(v.rate>0?$"VBR {v.rate} Mbit/s":$"CQ {v.cq}"):"Keine Änderung am Projekt";
    }
    void Accept(object s,RoutedEventArgs e){
        if(!Use.IsEnabled||Active==null)return;Result=Active;DialogResult=true;
    }
}
public partial class Editor
{
    internal static void DarkTitle(Window window){
        int dark=1;DwmSetWindowAttribute(new WindowInteropHelper(window).Handle,20,ref dark,4);
    }
    internal void GuideTip(FrameworkElement el,string text)=>Help(el,text);
    internal void GuideTips(Window host){
        foreach(var el in Controls(host))if(el.ToolTip is string text)Help(el,text);
    }
    internal static double OutputAudio(Project p,double duration)=>
        Engine.HasOutput(p,duration)?.192:0;
    async void ExplainExport(object sender,RoutedEventArgs e){
        if(busy||Mouse.Captured!=null)return;
        Pause();
        var guide=new ExportGuide(this,state);
        if(guide.ShowDialog()!=true)return;
        if(guide.DemoRequested){await AddCameraExample();return;}
        if(guide.Result is not { } choice)return;
        ApplyQuality(choice.cq,choice.rate);
    }
    void ApplyQuality(int quality,int bitrate){
        if(Current==null)return;
        var next=state with{Mbit=bitrate,Cq=bitrate==0?quality:state.Cq};
        if(next!=state){Remember();previousSlider=null;state=next;SyncRate();}
        GoRate(this,new());Note("Für den MP4-Export gewählt   ·   "+RateValue.Text+"   ·   Auflösung und Bildrate bleiben gleich.");
    }
}
