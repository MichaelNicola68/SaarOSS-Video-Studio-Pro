using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using static System.Math;
namespace Studio;
public partial class Editor {
    static readonly string[] rowInks20=["#BAC8DB","#6BE5D0","#7DB9FF","#C5A2FF","#FF8DAC","#FFAD6C","#FBE176","#B7E978","#A4DBFF"];
    static readonly string[] rowDarks20=["#273146","#114B44","#143961","#452E66","#602B43","#603721","#564721","#314922","#234459"];
    static readonly string[] rowNames20=["Automatisch","Mint","Blau","Violett","Rosa","Orange","Gelb","Grün","Eisblau"];
    RowStyle20? Style20(int id)=>id switch{-2=>state.Rows?.VStyle,-1=>state.Rows?.AStyle,_=>Lanes[id].Row};
    string RowInk(int id,string fallback)=>Style20(id)?.Color is >0 and var n?rowInks20[n]:fallback;
    string RowDark(int id,string fallback)=>Style20(id)?.Color is >0 and var n?rowDarks20[n]:fallback;

    Window Modal20(string title,Panel content,int width=490){
        var w=new Window{Owner=this,Icon=Icon,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="SaarOSS   ·   "+title,
            Width=width,SizeToContent=SizeToContent.Height,MaxHeight=SystemParameters.WorkArea.Height-20,ResizeMode=ResizeMode.NoResize,
            Content=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Background=ColorOf("#101622"),Foreground=ColorOf("#E6F1FB"),FontFamily=FontFamily,FontSize=14,ShowInTaskbar=false};
        foreach(var t in new[]{typeof(Button),typeof(CheckBox),typeof(Slider),typeof(TextBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})w.Resources[t]=FindResource(t);
        w.SourceInitialized+=(_,_)=>DarkTitle(w);return w;
    }
    static TextBlock Text20(string value,int size=14,string ink="#B7C7DA")=>new(){Text=value,FontSize=size,Foreground=ColorOf(ink),TextWrapping=TextWrapping.Wrap,Margin=new(0,5,0,9),FontWeight=size>=17?FontWeights.SemiBold:FontWeights.Normal};
    static StackPanel Sheet20(string heading){
        var root=new StackPanel{Margin=new(23,18,23,20)};
        root.Children.Add(Text20("SAAROSS     /     VIDEO STUDIO PRO",11,"#74EBD4"));root.Children.Add(Text20(heading,23,"#F5F9FF"));return root;
    }
    static Button Action20(string label,string help,bool primary=false){
        var b=new Button{Content=label,ToolTip=help,Padding=new(14,8,14,8),Margin=new(0,8,7,0),MinWidth=95};
        if(primary){b.Background=ColorOf("#6DE1CA");b.Foreground=ColorOf("#071C25");b.IsDefault=true;}return b;
    }
    void SetRow20(int id,string name,int h,int color){
        var r=state.Rows??new();var a=Lanes.ToArray();
        if(id<0?MainLocked():a[id].Locked){LockedNote();return;}
        var style=new RowStyle20(h,color);
        if(!style.Valid(id==-2?54:id==-1?30:48)||name.Length>40||string.IsNullOrWhiteSpace(name)&&id<0)throw new IOException("Bitte Spurname, Farbe und Höhe prüfen.");
        RowStyle20? value=color==0&&h==(id==-2?59:id==-1?43:54)?null:style;
        if(id==-2)r=r with{Video=name,VStyle=value};
        else if(id==-1)r=r with{Audio=name,AStyle=value};
        else a[id]=a[id] with{Alias=name,Row=value};
        double pos=ProjectTime;Pause();ReturnToEdit();Remember();state=state with{Rows=id<0?r:state.Rows,Layers=a};
        Refresh(Seek.Value);Jump(pos);Draw();Note("Spur angepasst. Die Darstellung gilt nur für die Zeitleiste.");
    }
    internal Window EditRow20(int id){
        var opt=state.Rows??new();var cfg=Style20(id);int standard=id==-2?59:id==-1?43:54;
        string original=id==-2?opt.Video:id==-1?opt.Audio:Lanes[id].Alias;
        string key=id==-2?"V1":id==-1?"A1":LaneId(id);
        var root=Sheet20(key+"   ·   Spur gestalten");var w=Modal20("Spur gestalten",root,510);
        var name=new TextBox{Text=original,MaxLength=40,ToolTip=id<0?"Spurname, maximal 40 Zeichen.":"Ohne eigenen Namen wird wieder der Medienname verwendet.",Padding=new(8),Margin=new(0,0,0,11)};
        root.Children.Add(Text20(id<0?"Spurname":"Spurname   ·   leer für automatischen Namen"));root.Children.Add(name);
        var label=Text20("Höhe");
        var slider=new Slider{Minimum=id==-2?54:id==-1?30:48,Maximum=180,Value=cfg?.Height??standard,IsSnapToTickEnabled=true,TickFrequency=1,ToolTip="Höhe in Bildschirmpunkten. Mit Pfeiltasten fein einstellen.",Margin=new(1,2,1,13)};
        var caption=Text20("",14,"#FFFFFF");caption.VerticalAlignment=VerticalAlignment.Center;caption.TextWrapping=TextWrapping.NoWrap;caption.TextTrimming=TextTrimming.CharacterEllipsis;caption.Margin=new(10,0,10,0);
        var sample=new Border{Child=caption,BorderThickness=new(2),CornerRadius=new(5),Margin=new(0,7,0,10)};
        var colors=new WrapPanel();var choices=new List<Button>();int chosen=cfg?.Color??0;
        void Paint(){
            label.Text=$"Höhe    ·    {slider.Value:0} px      /      {rowNames20[chosen]}";
            sample.Height=slider.Value;sample.Background=ColorOf(rowDarks20[chosen]);sample.BorderBrush=ColorOf(rowInks20[chosen]);
            caption.Text=key+"   "+(name.Text.Trim()==""&&id>=0?Lanes[id].Name:name.Text);
            for(int j=0;j<choices.Count;j++)choices[j].Content=chosen==j?"✓":j==0?"A":"";
        }
        for(int i=0;i<rowInks20.Length;i++){
            int n=i;var b=new Button{Background=ColorOf(rowInks20[i]),Foreground=ColorOf("#111827"),Width=42,Height=33,Padding=new(0),Margin=new(0,0,7,8),ToolTip=rowNames20[i]};
            b.Click+=(_,_)=>{chosen=n;Paint();};choices.Add(b);colors.Children.Add(b);
        }
        root.Children.Add(Text20("Farbe"));root.Children.Add(colors);root.Children.Add(label);root.Children.Add(slider);root.Children.Add(sample);
        name.TextChanged+=(_,_)=>Paint();slider.ValueChanged+=(_,_)=>Paint();Paint();
        var reset=Action20("Standard","Automatische Farbe und ursprüngliche Höhe. Der Name bleibt erhalten.");
        reset.Click+=(_,_)=>{chosen=0;slider.Value=standard;Paint();};
        var cancel=Action20("Abbrechen","Änderungen verwerfen.");cancel.IsCancel=true;
        var apply=Action20("Übernehmen","Ändert nur diese Spur im Projekt.",true);
        apply.Click+=(_,_)=>{if(id<0&&name.Text.Trim()==""){name.Focus();return;}SetRow20(id,name.Text.Trim(),(int)slider.Value,chosen);w.Close();};
        root.Children.Add(new WrapPanel{Children={reset,cancel,apply}});return w;
    }
    void RowDialog20(int id){Pause();EditRow20(id).ShowDialog();}
    record Profile20(Desk16 Layout,double Zoom,bool Magnet,bool Hover,int Tool);
    string DeskFolder20=>Path.Combine(Home16,"Arbeitsbereiche");
    static string SafeDesk20(string n){
        if(!System.Text.RegularExpressions.Regex.IsMatch(n,@"\A[\p{L}\d _-]{1,42}\z")||n.Trim().Length==0)throw new IOException("Bitte 1 bis 42 Buchstaben, Ziffern, Leerzeichen oder Bindestriche eingeben.");
        return n.Trim();
    }
    string DeskFile20(string n)=>Path.Combine(DeskFolder20,"Platz-"+SafeDesk20(n)+".json");
    void SaveDesk20(string name){
        var target=DeskFile20(name);Directory.CreateDirectory(DeskFolder20);
        var tmp=target+"."+Guid.NewGuid()+".tmp";
        try{
            var value=new Profile20(CaptureLayout20(),Zoom.Value,Magnet.IsChecked==true,hoverEnabled20,page);
            File.WriteAllBytes(tmp,JsonSerializer.SerializeToUtf8Bytes(value));
            if(File.Exists(target))File.Replace(tmp,target,target+".bak");else File.Move(tmp,target);
        }finally{Engine.Clean(tmp);}
    }
    void LoadDesk20(string name,bool backup=false){
        string path=DeskFile20(name)+(backup?".bak":"");
        if(new FileInfo(path).Length>32768)throw new IOException("Arbeitsbereich zu groß.");
        var data=JsonSerializer.Deserialize<Profile20>(File.ReadAllBytes(path));
        if(data?.Layout is not {} d||data.Zoom is <1 or >10||d.LeftPanel is <0 or >10000||d.RightPanel is <0 or >10000||data.Tool<0||data.Tool>=Tools.Children.Count||d.Quality is <0 or >2)throw new IOException("Ungültige Einstellungen im Arbeitsbereich.");
        RestoreLayout20(d);Zoom.Value=data.Zoom;Magnet.IsChecked=data.Magnet;SetHover20(data.Hover);SwitchPage(data.Tool);Note("Arbeitsbereich geladen   ·   "+name);
    }
    internal Window DeskDialog20(){
        var root=Sheet20("Arbeitsbereiche");var w=Modal20("Arbeitsbereiche",root,550);
        root.Children.Add(Text20("Speichere die Position deiner Fenster, die Seitenbreiten, das Werkzeug, die Vorschauqualität und die Einstellungen für Zoom, Magnet und Mausvorschau."));
        var name=new TextBox{Padding=new(8),MaxLength=42,ToolTip="Name für die aktuelle Anordnung",Text="Mein Schnittplatz"};
        var status=Text20("",13,"#FFCA86");
        var list=new ComboBox{ToolTip="Wähle eine gespeicherte Anordnung aus.",MinHeight=36};
        var load=Action20("Laden","Gespeicherte Anordnung wiederherstellen.");
        var undo=Action20("Vorherige laden","Stand vor dem letzten Überschreiben laden.");
        var save=Action20("Speichern","Aktuelle Fenster unter diesem Namen sichern.");
        var done=Action20("Schließen","Zum Schnitt zurückkehren.");done.IsCancel=true;
        void Reload(string? select=null){
            var files=Directory.Exists(DeskFolder20)?Directory.GetFiles(DeskFolder20,"Platz-*.json").Select(f=>Path.GetFileNameWithoutExtension(f)[6..]).Where(s=>System.Text.RegularExpressions.Regex.IsMatch(s,@"\A[\p{L}\d _-]{1,42}\z")&&s.Trim()!="").Order().ToArray():[];
            list.ItemsSource=files;list.SelectedIndex=Max(0,Array.IndexOf(files,select));load.IsEnabled=files.Length>0;undo.IsEnabled=list.SelectedItem is string n&&File.Exists(DeskFile20(n)+".bak");
        }
        list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is string n){name.Text=n;undo.IsEnabled=File.Exists(DeskFile20(n)+".bak");}};
        Reload();
        save.Click+=(_,_)=>{try{
            var n=SafeDesk20(name.Text);
            if(File.Exists(DeskFile20(n))&&MessageBox.Show(w,"„"+n+"“ ersetzen? Der bisherige Stand bleibt als Sicherung erhalten.","Arbeitsbereich",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            SaveDesk20(n);Reload(n);status.Text="Gespeichert   ·   "+n;
        }catch(Exception e){status.Text=e.Message;}};
        void Use(bool previous){try{if(list.SelectedItem is string n){LoadDesk20(n,previous);w.Close();}}catch(Exception e){status.Text=e.Message;}}
        load.Click+=(_,_)=>Use(false);undo.Click+=(_,_)=>Use(true);
        root.Children.Add(Text20("Gespeicherte Anordnungen"));root.Children.Add(list);root.Children.Add(new WrapPanel{Margin=new(0,0,0,18),Children={load,undo}});
        root.Children.Add(Text20("Aktuelle Anordnung speichern als"));root.Children.Add(name);root.Children.Add(new WrapPanel{Children={save,done}});root.Children.Add(status);return w;
    }
    void Desks20(){Pause();DeskDialog20().ShowDialog();}
}
