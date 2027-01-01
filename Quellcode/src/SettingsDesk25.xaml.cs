using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace Studio;
public partial class SettingsDesk25:Window {
    readonly Editor editor;
    internal bool Restart;
    readonly string[] paths,defaults;
    readonly string[] labels=["Aufnahmen","Instant Replay","Projekte","Exporte","Cache"];
    readonly int[] interval=[10,30,60,120,300,600,1800],warnings=[1,5,10,20];
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(5)};
    readonly TextBlock[] text=new TextBlock[5];
    static Brush Ink(string s)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));
    internal SettingsDesk25(Editor host){
        Owner=editor=host;InitializeComponent();
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);
        foreach(var type in new[]{typeof(Button),typeof(CheckBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})Resources[type]=host.FindResource(type);
        Apply.Style=(Style)host.FindResource("Accent");
        var o=editor.Setup25;paths=[o.Recording,o.Replay,o.Project,o.Export,o.Cache];
        defaults=["Windows · Videos","Wie Aufnahmen","Windows-Standard","Windows-Standard","Windows · Temporäre Dateien"];
        Decoder.ItemsSource=new[]{"Automatisch   ·   GPU bevorzugen","Standarddecoder   ·   ohne angeforderte GPU-Beschleunigung"};Decoder.SelectedIndex=o.Hardware?0:1;
        History.ItemsSource=interval.Select(n=>n<60?n+" Sekunden":n/60+" Min.");History.SelectedIndex=Array.IndexOf(interval,editor.History25);
        if(History.SelectedIndex<0)History.SelectedIndex=1;
        Warn.ItemsSource=warnings.Select(n=>"Unter "+n+" GB warnen");Warn.SelectedIndex=Array.IndexOf(warnings,o.WarnGB);
        foreach(var box in new[]{SaveKey,StopKey})box.ItemsSource=Enumerable.Range(1,12).Select(i=>"Strg + Umschalt + F"+i).ToArray();
        SaveKey.SelectedIndex=o.SaveKey-1;StopKey.SelectedIndex=o.StopKey-1;Beep.IsChecked=o.Ding;
        for(int i=0;i<paths.Length;i++)Add(i);
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        timer.Tick+=(_,_)=>Space();Loaded+=(_,_)=>timer.Start();Closed+=(_,_)=>timer.Stop();
        Page(Locations,new());host.GuideTips(this);Refresh();
    }
    void Add(int i){
        var line=new DockPanel{Margin=new(0,6,0,6)};
        var caption=new TextBlock{Text=labels[i],Foreground=Brushes.White,Width=122,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold};
        line.Children.Add(caption);
        var reset=new Button{Content="↺",Width=36,ToolTip=labels[i]+" auf Standard zurücksetzen."};
        reset.Click+=(_,_)=>{paths[i]="";Refresh();};DockPanel.SetDock(reset,Dock.Right);line.Children.Add(reset);
        var pick=new Button{Content="Wählen …",Padding=new(10,6,10,6),Margin=new(8,0,6,0),ToolTip="Ordner für "+labels[i]+" wählen."};
        pick.Click+=(_,_)=>{
            var dlg=new OpenFolderDialog{Title=labels[i]+"   ·   lokalen Ordner wählen",InitialDirectory=Options25.StartPath(paths[i])};
            if(dlg.ShowDialog(this)!=true)return;
            if(!Options25.Local(dlg.FolderName)){Info.Text="Bitte einen lokalen Ordner mit höchstens 178 Zeichen wählen.";return;}
            paths[i]=dlg.FolderName;Refresh();
        };
        DockPanel.SetDock(pick,Dock.Right);line.Children.Add(pick);
        text[i]=new TextBlock{VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
        line.Children.Add(text[i]);Rows.Children.Add(line);
    }
    void Refresh(){
        for(int i=0;i<paths.Length;i++){
            string label=paths[i]==""?defaults[i]:paths[i];
            text[i].Text=label;text[i].ToolTip=paths[i]==""?i switch{0=>Options25.Videos,1=>paths[0]==""?Options25.Videos:paths[0],4=>Path.GetTempPath(),_=>label}:label;
            text[i].Foreground=paths[i]==""?Ink("#ABBDD3"):Ink("#81ECD6");
        }
        Space();
    }
    void Space(){
        Drives.Children.Clear();
        var roots=paths.Concat(new[]{Path.GetTempPath(),Options25.Videos,@"G:\"}).Where(Options25.DriveLocal).Select(p=>p[..3]).Distinct(StringComparer.OrdinalIgnoreCase);
        foreach(var r in roots.OrderBy(s=>s)){
            long free=Options25.Free(r);
            if(free<0&&!paths.Any(s=>s.StartsWith(r,StringComparison.OrdinalIgnoreCase)))continue;
            var line=new DockPanel{Margin=new(0,3,0,3)};
            bool low=free<warnings[Math.Max(0,Warn.SelectedIndex)]*1e9;
            var caption=new TextBlock{Text=r+"    "+Options25.Display(free)+(free<0?"":low?" frei   ·   knapp":" frei"),Width=255,Foreground=Ink(low?"#FFB292":"#78E7D1")};
            line.Children.Add(caption);
            double fill=0;try{fill=100d*free/new DriveInfo(r).TotalSize;}catch{}
            line.Children.Add(new ProgressBar{Minimum=0,Maximum=100,Value=Math.Clamp(fill,0,100),Height=5,Foreground=caption.Foreground,Background=Ink("#34445C"),BorderThickness=new(0),ToolTip="Anteil freier Speicherplatz"});
            Drives.Children.Add(line);
        }
    }
    void Page(object sender,RoutedEventArgs e){
        foreach(var (button,view) in new[]{(Locations,Paths),(SystemPage,Performance),(Keys,ControlsPage)}){
            bool on=sender==button;view.Visibility=on?Visibility.Visible:Visibility.Collapsed;
            button.Background=Ink(on?"#1D4244":"#242D3E");button.Foreground=Ink(on?"#7CF2D7":"#E3EBF6");
        }
        Scroller.ScrollToTop();
    }
    void EditKeys(object s,RoutedEventArgs e)=>editor.Customize(this);
    void Accept(object s,RoutedEventArgs e){
        try{
            var o=editor.Setup25;
            var next=o with{Recording=paths[0],Replay=paths[1],Project=paths[2],Export=paths[3],Cache=paths[4],
                Hardware=Decoder.SelectedIndex==0,WarnGB=warnings[Warn.SelectedIndex],SaveKey=SaveKey.SelectedIndex+1,StopKey=StopKey.SelectedIndex+1,Ding=Beep.IsChecked==true};
            next.Validate();editor.CheckKeys25(next.SaveKey,next.StopKey);
            foreach(var path in paths.Where(p=>p!="").Distinct(StringComparer.OrdinalIgnoreCase))Options25.Writable(path);
            editor.Commit25(next);editor.UpdateHistory25(interval[History.SelectedIndex]);
            Restart=o.Cache!=next.Cache;DialogResult=true;
        }catch(Exception ex){Info.Foreground=Ink("#FFB899");Info.Text=ex.Message;}
    }
}
