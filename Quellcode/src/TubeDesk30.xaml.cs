using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static System.Math;
namespace Studio;
public partial class Editor {
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<Project,TubeDesk30.Draft> copy30=new();
    async void YouTube30(object s,RoutedEventArgs e){
        if(busy)return;
        if(Current==null){Note("Lade zuerst einen V1-Clip oder die Testclips.");return;}
        Pause();ReturnToEdit();StopDemo();
        try{
            var p=state;
            copy30.TryGetValue(p,out var saved);
            var desk=new TubeDesk30(this,p,ProjectTime,saved);
            bool next=desk.ShowDialog()==true;
            copy30.Remove(p);copy30.Add(p,desk.Capture30());
            if(next&&desk.Result is {} draft&&state==p)
                await Draft24(draft,desk.Short30?"YouTube Short":"YouTube-Entwurf");
        }catch(Exception ex){Error(ex);}
    }
}
public partial class TubeDesk30:Window {
    internal record Draft(string Channel,string Head,string Title,string Body,string Chapters,string Topic,int Theme,int Layout,int Color,double X,double Y,double Zoom,double Position,string Intro,string Outro,int In,int Out,int Profile,int Quality,bool Crop);
    internal Draft Capture30()=>new(Channel.Text,Headline.Text,VideoTitle.Text,BodyText.Text,Chapters.Text,Topic.Text,Theme.SelectedIndex,Layout.SelectedIndex,color,x,y,Zoom.Value,Position.Value,FirstText.Text,EndText.Text,Intro.SelectedIndex,Outro.SelectedIndex,Profile.SelectedIndex,Quality.SelectedIndex,CropWide.IsChecked==true);
    readonly Project p;
    readonly double total,at;
    readonly double[] times;
    readonly Button[] tabs;
    readonly StackPanel[] pages;
    readonly List<(Scene23 scene,CheckBox box)> hits=[];
    readonly DispatcherTimer drawTimer=new(){Interval=TimeSpan.FromMilliseconds(40)};
    CancellationTokenSource? imageOp,scanOp;
    BitmapSource? frame,view;
    double x=.5,y=.5;
    Point? drag;
    int page,color;
    bool phone,closed,filling;
    string originalTitle="",originalBody="",originalChapters="";
    internal Project? Result;
    internal bool Short30=>page==2;
    internal bool Ready30=>frame!=null&&imageOp==null;
    internal int Chosen30=>hits.Count(v=>v.box.IsChecked==true);
    static Brush Ink(string s)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));
    internal TubeDesk30(Editor host,Project source,double time,Draft? saved=null){
        p=source;total=Engine.Length(p);times=CutPlanner.Times(p);at=Clamp(time,0,Max(0,total-.04));
        Owner=host;InitializeComponent();
        Width=Min(Width,SystemParameters.WorkArea.Width-18);Height=Min(Height,SystemParameters.WorkArea.Height-20);
        foreach(var type in new[]{typeof(Button),typeof(Slider),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar),typeof(CheckBox)})
            Resources[type]=host.FindResource(type);
        Apply.Style=(Style)host.FindResource("Accent");
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        tabs=[A,B,C,D];pages=[Design,Words,Shorts,Output];
        for(int i=0;i<tabs.Length;i++){int n=i;tabs[i].Click+=(_,_)=>Select30(n);}
        Info.Text=$"V1   ·   {p.Clips.Length} {(p.Clips.Length==1?"Clip":"Clips")}   ·   {Channel30.Stamp(total)}   ·   {p.Fps} Bilder/s";
        static void Set(ComboBox box,string[] items,int selected=0){box.ItemsSource=items;box.SelectedIndex=selected;}
        Set(Layout,["Text links","Text rechts","Mittig unten","Nur Bild"]);
        Set(Theme,["Kanalvideo","Gaming-Highlights","Build-Vorstellung","Anleitung"]);
        Set(Profile,["Full HD   ·   1920 × 1080","1440p   ·   2560 × 1440","4K UHD   ·   3840 × 2160"],p.Format==5?2:p.Format==2?0:1);
        Set(Quality,["Projektwerte behalten","Hohe Qualität   ·   CQ 16","Ausgewogen   ·   CQ 18","Kompakt   ·   CQ 22"]);
        Set(Intro,["Ohne Intro","Arena","Neonportal","Signal"]);Set(Outro,["Ohne Outro","Schlusskarte","Signal","Horizont"]);
        Set(Game,Game27.Profiles.Select(g=>g.Name).ToArray(),Game27.Guess(p));
        Set(Span,["5 s","10 s","15 s","30 s","60 s"],1);
        Set(Limit,Channel30.Limits.Select(i=>i+" s").ToArray(),2);
        Set(Transition,["Harter Schnitt","Überblenden","Wischen","3D-Würfel"],1);
        Set(Reframe,["Ganzes Bild einpassen","Bildmitte füllen","Bewegung folgen","Bewegung und Spielanzeigen","Eigener Ausschnitt"],2);
        Position.Maximum=Start.Maximum=Max(0,total-.04);Position.Value=Start.Value=at;
        string subject=Game27.Guess(p) switch{1=>"Diablo IV",2=>"Battlefield 6",_=>Channel30.Line(Path.GetFileNameWithoutExtension(p.Clips[0].Media.Path))};
        if(subject.Length>64)subject=subject[..64];
        Headline.Text=Topic.Text=FirstText.Text=subject;
        originalChapters=Chapters.Text=Channel30.Chapters(p);
        UseTemplate30(false);
        if(saved!=null){
            Channel.Text=saved.Channel;Headline.Text=saved.Head;VideoTitle.Text=saved.Title;BodyText.Text=saved.Body;Chapters.Text=saved.Chapters;
            Topic.Text=saved.Topic;Theme.SelectedIndex=saved.Theme;Layout.SelectedIndex=saved.Layout;color=saved.Color;
            x=saved.X;y=saved.Y;Zoom.Value=saved.Zoom;Position.Value=saved.Position;
            FirstText.Text=saved.Intro;EndText.Text=saved.Outro;Intro.SelectedIndex=saved.In;Outro.SelectedIndex=saved.Out;
            Profile.SelectedIndex=saved.Profile;Quality.SelectedIndex=saved.Quality;CropWide.IsChecked=saved.Crop;
        }
        for(int i=0;i<Channel30.Colors.Length;i++){
            int n=i;var swatch=new Button{Background=Ink(Channel30.Colors[i]),Foreground=Ink("#071120"),ToolTip=new[]{"Mint","Gold","Lavendel","Koralle","Blau"}[i]+" als Akzentfarbe",Padding=new(0)};
            swatch.Click+=(_,_)=>{color=n;Refresh30();};Swatches.Children.Add(swatch);
        }
        foreach(var t in new[]{Channel,Headline,VideoTitle,BodyText,Chapters,FirstText,EndText})t.TextChanged+=(_,_)=>Refresh30();
        Layout.SelectionChanged+=(_,_)=>Refresh30();Zoom.ValueChanged+=(_,_)=>Refresh30();
        Position.ValueChanged+=(_,_)=>{if(page<2)Request30();};
        Start.ValueChanged+=(_,_)=>{if(page==2)Request30();};
        Here.Click+=(_,_)=>Position.Value=at;
        Center.Click+=(_,_)=>{x=y=.5;Zoom.Value=1;Refresh30();};
        Desktop.Click+=(_,_)=>Device30(false);Phone.Click+=(_,_)=>Device30(true);
        foreach(var combo in new[]{Intro,Outro,Quality,Limit,Transition})combo.SelectionChanged+=(_,_)=>Refresh30();
        Profile.SelectionChanged+=(_,_)=>{if(page==3)Request30();};
        CropWide.Click+=(_,_)=>Request30();
        Reframe.SelectionChanged+=(_,_)=>{OffsetRow.Visibility=Reframe.SelectedIndex==4?Visibility.Visible:Visibility.Collapsed;if(page==2)Request30();};
        Offset.ValueChanged+=(_,_)=>{if(page==2&&Reframe.SelectedIndex==4)Request30();};
        Game.SelectionChanged+=(_,_)=>{if(page==2)Request30();};
        UseText.Click+=(_,_)=>UseTemplate30(true);
        Suggest.Click+=(_,_)=>{
            if(Chapters.Text.Length>0&&Chapters.Text!=originalChapters&&!Confirm("Eigene Kapitelliste durch neue Vorschläge ersetzen?"))return;
            originalChapters=Chapters.Text=Channel30.Chapters(p);Refresh30();
        };
        Copy.Click+=(_,_)=>Try30(()=>{
            string error=CheckText();if(error!="")throw new IOException(error);
            Clipboard.SetText(Combined());Say("Beschreibung in die Zwischenablage kopiert.");
        });
        Scan.Click+=async(_,_)=>await Scan30();
        Add.Click+=(_,_)=>Add30();
        All.Click+=(_,_)=>Bulk(true);None.Click+=(_,_)=>Bulk(false);
        Save.Click+=(_,_)=>Try30(()=>{
            if(frame==null)return;
            string invalid=CheckText();if(invalid!="")throw new IOException(invalid);
            var dlg=new OpenFolderDialog{Title="Ziel für einen neuen YouTube-Unterordner auswählen"};
            if(dlg.ShowDialog(this)!=true)return;
            string folder=Save30(dlg.FolderName);Say("Gespeichert   ·   "+folder);
        });
        Apply.Click+=(_,_)=>Try30(()=>{Result=Build30();DialogResult=true;});
        Picture.MouseWheel+=(_,e)=>{if(page>1)return;Zoom.Value=Clamp(Zoom.Value+Sign(e.Delta)*.1,1,3);e.Handled=true;};
        Picture.MouseLeftButtonDown+=(_,e)=>{if(page<2&&frame!=null){drag=e.GetPosition(Picture);Picture.CaptureMouse();}};
        Picture.MouseLeftButtonUp+=(_,_)=>Picture.ReleaseMouseCapture();
        Picture.LostMouseCapture+=(_,_)=>drag=null;
        Picture.MouseMove+=(_,e)=>{
            if(drag is not {} start||frame==null||page>1)return;
            var pos=e.GetPosition(Picture);var delta=pos-start;drag=pos;
            double scale=Max(1280d/frame.PixelWidth,720d/frame.PixelHeight)*Zoom.Value,m=Min(Picture.ActualWidth/1280,Picture.ActualHeight/720);
            double dx=(frame.PixelWidth*scale-1280)*m,dy=(frame.PixelHeight*scale-720)*m;
            if(dx>1)x=Clamp(x-delta.X/dx,0,1);
            if(dy>1)y=Clamp(y-delta.Y/dy,0,1);
            Refresh30();
        };
        drawTimer.Tick+=(_,_)=>{drawTimer.Stop();Draw30();};
        Loaded+=(_,_)=>{
            foreach(var mark in (p.Notes??[]).Where(m=>m.Color==1).Take(100)){
                if(Channel30.At(p,mark.At,6) is {} scene)Hit(scene,"Marke",false);
            }
            Select30(0);Device30(false);
        };
        Closed+=(_,_)=>{closed=true;drawTimer.Stop();imageOp?.Cancel();scanOp?.Cancel();};
        host.GuideTips(this);
    }
    void Say(string s,bool warn=false){Status.Text=s;Status.ToolTip=s;Status.Foreground=Ink(warn?"#FFC183":"#99E6D9");}
    bool Confirm(string s)=>MessageBox.Show(this,s,"YouTube-Studio",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    void Try30(Action action){try{action();}catch(Exception ex){Say(ex.Message,true);}}
    void UseTemplate30(bool ask){
        string topic=Topic.Text.Trim();
        if(topic.Length==0){Say("Bitte zuerst ein Thema eingeben.",true);return;}
        if(ask&&(originalTitle!=VideoTitle.Text||originalBody!=BodyText.Text)&&!Confirm("Videotitel und Beschreibung durch die gewählte Vorlage ersetzen?"))return;
        var t=Channel30.Text(Theme.SelectedIndex,topic,Channel.Text.Trim());
        originalTitle=VideoTitle.Text=t.Title;originalBody=BodyText.Text=t.Body;
    }
    string Combined()=>(BodyText.Text.Trim()+"\r\n\r\n"+Chapters.Text.Trim()).Trim();
    string CheckText()=>Combined().Length>5000?"Beschreibung und Kapitel auf 5.000 Zeichen kürzen.":Channel30.Check(Chapters.Text,total);
    internal string Save30(string folder)=>Channel30.Save(folder,Cover30(),VideoTitle.Text,BodyText.Text,Chapters.Text,total);
    BitmapSource Cover30()=>Channel30.Cover(frame??throw new IOException("Bitte ein Bild von V1 wählen."),Headline.Text.Trim(),Channel.Text.Trim(),Layout.SelectedIndex,color,Zoom.Value,x,y);
    internal void Select30(int n){
        page=n;Device30(phone);
        for(int i=0;i<tabs.Length;i++){
            pages[i].Visibility=i==n?Visibility.Visible:Visibility.Collapsed;
            tabs[i].Background=Ink(i==n?"#21514F":"#262F41");tabs[i].Foreground=Ink(i==n?"#8CF5E2":"#EBF3FF");
        }
        Scroll.ScrollToTop();
        Caption.Text=n switch{2=>"Short   ·   9:16",3=>"Video   ·   16:9",_=>"Titelbild   ·   1280 × 720"};
        Apply.Content=n==2?"Short als Kopie öffnen":"Video als Kopie öffnen";
        Save.Visibility=n<2?Visibility.Visible:Visibility.Collapsed;
        Picture.Cursor=n<2?Cursors.SizeAll:Cursors.Arrow;
        Picture.ToolTip=n<2?"Ziehen verschiebt den Ausschnitt. Mausrad vergrößert oder verkleinert.":"Standbild von V1 ohne Zusatzspuren";
        Say(n==2?"Neuer Hochformat-Entwurf. Dein Schnitt bleibt erhalten.":"Titelbild und Texte separat speichern. Das Video öffnet sich als Kopie.");
        if(n<2&&frame!=null){CancelImage();Refresh30();Draw30();}else Request30();
    }
    void Device30(bool mobile){
        phone=mobile;Device.MaxWidth=mobile?318:double.PositiveInfinity;
        Device.MaxHeight=mobile&&page<2?298:double.PositiveInfinity;
        Device.CornerRadius=new(mobile?24:12);Refresh30();
        PreviewTitle.FontSize=mobile?14:18;
        Desktop.Background=Ink(mobile?"#252F40":"#22504F");Phone.Background=Ink(mobile?"#22504F":"#252F40");
    }

    void Refresh30(){
        if(closed)return;
        for(int i=0;i<Swatches.Children.Count;i++)((Button)Swatches.Children[i]).Content=i==color?"✓":"";
        ScaleInfo.Text=$"Bildzoom   ·   {Zoom.Value*100:0} %";
        TitleCount.Text=$"Videotitel   ·   {VideoTitle.Text.Length} / 100";
        BodyCount.Text=$"Beschreibung mit Kapiteln   ·   {Combined().Length} / 5000";
        string error=CheckText();
        Check.Foreground=Ink(error.Length>0?"#FFBF87":"#83DBCE");
        Check.Text=error.Length>0?error:total<30?"Unter 30 Sekunden bleibt die Kapitelliste leer.":Chapters.Text.Trim().Length==0?"Ohne Kapitelliste.":"Zeiten geprüft. Bitte die Kapitel nach Inhalt benennen.";
        PreviewTitle.Text=VideoTitle.Text;PreviewSub.Text=Channel.Text.Trim()+"    ·    "+(Short30?"Short":Channel30.Stamp(total));
        QualityInfo.Text=$"{p.Fps} Bilder/s bleiben erhalten. "+(Quality.SelectedIndex==0?(p.Mbit>0?p.Mbit+" Mbit/s":"CQ "+p.Cq)+" wie im Projekt.":"Kleinere CQ-Werte erhalten meist mehr Details und brauchen mehr Speicher.");
        Picked.Text=$"{Chosen30} von {hits.Count} ausgewählt";
        FirstText.IsEnabled=Intro.SelectedIndex>0;EndText.IsEnabled=Outro.SelectedIndex>0;
        Apply.IsEnabled=scanOp==null&&(!Short30||Chosen30>0&&p.Switches.Length==0);
        Save.IsEnabled=Ready30;
        if(page==2){
            Hint.Text=p.Switches.Length>0?"Mehrkamera-Projekt zuerst als MP4 exportieren.":Reframe.SelectedIndex==4?$"Ausschnitt bei {Offset.Value/10:0.#} % für alle geeigneten Szenen. Verpixelte Clips behalten ihren Ausschnitt.":"Standbild von V1 am gewählten Zeitpunkt. Die Bildanalyse schätzt den Schwerpunkt. Prüfe den Short vor dem Export.";
            if(p.Switches.Length>0)Say(Hint.Text,true);
        }else if(page==3)Hint.Text="Ausschnitt von V1 an der gelben Linie. Die Animationen siehst du im neuen Reiter. Mit „Exportieren“ erstellst du dort die MP4.";
        else Hint.Text=phone?"Ungefähre Smartphone-Ansicht. Prüfe, ob der Titel auch klein lesbar ist.":"Vorschau der Videokarte. Der Bildausschnitt gilt für das JPG. Das Video bleibt unverändert.";
        if(!drawTimer.IsEnabled)drawTimer.Start();
    }
    void Draw30(){
        if(page<2&&frame!=null)Picture.Source=Cover30();
        else if(page>=2&&view!=null)Picture.Source=view;
    }
    void CancelImage(){
        var old=imageOp;imageOp=null;old?.Cancel();Busy.Visibility=Visibility.Collapsed;
    }
    internal void Request30(){
        CancelImage();Device30(phone);
        double t=page switch{2=>Start.Value,3=>at,_=>Position.Value};
        int i=Max(0,Array.FindLastIndex(times,u=>u<=t));
        var clip=p.Clips[i];
        double local=clip.Start+Max(0,t-times[i]);
        Moment.Text=$"Clip {i+1}   ·   {Channel30.Stamp(t)}";
        if(page==2){
            if(scanOp==null)Report.Text=$"Beginn   ·   {Channel30.Stamp(t)}   ·   Clip {i+1}";
            var scene=hits.Select(v=>v.scene).FirstOrDefault(s=>s.Gap.Index==i&&s.Gap.Start<=local+.001&&s.Gap.End>local)
                ??new Scene23(GameKind23.Action,new(i,clip.Start,clip.End,t,false),1);
            clip=Offset30(Game27.Frame(clip,scene,3,Mode30,Game.SelectedIndex,p.Format));
        }
        if(page==3)clip=Wide30(clip);
        if(page<2)frame=null;else view=null;
        Picture.Source=null;Busy.Text="Standbild wird geladen …";Busy.Visibility=Visibility.Visible;
        var op=imageOp=new CancellationTokenSource();Refresh30();
        _=Load30(clip,local,op,page);
    }
    async Task Load30(Clip c,double time,CancellationTokenSource op,int target){
        using(op){
            try{
                await Task.Delay(170,op.Token);
                int edge=target<2?Min(4096,Max(1280,(int)Ceiling(720d*Engine.ViewWidth(c)/c.Media.Height))):960;
                var img=await Task.Run(async ()=>{
                    try{return await Tracking.Still(c,time,edge,false,op.Token,true);}
                    catch(IOException) when(!op.IsCancellationRequested){return await Tracking.Still(c,time,edge,false,op.Token);}
                },op.Token);
                if(imageOp!=op||closed)return;
                if(target<2)frame=img;else view=target==2?BlendPreview.Fit(img,540,960):BlendPreview.Fit(img,960,540);
                Busy.Visibility=Visibility.Collapsed;Draw30();
            }catch(OperationCanceledException){}
            catch(Exception){if(imageOp==op&&!closed)Busy.Text="Kein Bild verfügbar. Bitte eine andere Stelle wählen.";}
            finally{if(imageOp==op){imageOp=null;Refresh30();}}
        }
    }
    int Mode30=>Reframe.SelectedIndex==4?1:Reframe.SelectedIndex;
    Clip Offset30(Clip c)=>Reframe.SelectedIndex==4&&c.Area==null&&c.Game?.Vertical==true&&c.Camera==null?c with{FocusX=(int)Round(Offset.Value)}:c;
    Clip Wide30(Clip c)=>CropWide.IsChecked==true&&Engine.Wide(c.Media)&&c.FocusX==null&&c.Camera==null&&c.Game==null&&c.Area==null&&c.Zoom==1?c with{FocusX=500}:c;
    internal void Hit(Scene23 scene,string kind,bool choose){
        if(hits.Count>=150)return;
        var same=hits.FirstOrDefault(v=>v.scene.Gap==scene.Gap);
        if(same.box!=null){if(choose)same.box.IsChecked=true;return;}
        var g=scene.Gap;
        var row=new DockPanel{Margin=new(0,2,0,2)};
        var box=new CheckBox{IsChecked=choose,VerticalAlignment=VerticalAlignment.Center,ToolTip="Für den Short auswählen."};
        box.Checked+=(_,_)=>{if(!filling)Refresh30();};box.Unchecked+=(_,_)=>{if(!filling)Refresh30();};
        var go=new Button{Content=$"{Channel30.Stamp(g.At)}   ·   {kind}   ·   {g.End-g.Start:0.#} s",FontSize=12,Padding=new(4),ToolTip="Standbild dieser Szene zeigen."};
        go.Click+=(_,_)=>{Start.Value=g.At;Request30();};
        var del=new Button{Content="×",Padding=new(6,3,6,3),ToolTip="Nur aus dieser Liste entfernen."};
        del.Click+=(_,_)=>{hits.Remove((scene,box));Hits.Children.Remove(row);Refresh30();};
        DockPanel.SetDock(del,Dock.Right);row.Children.Add(del);row.Children.Add(box);row.Children.Add(go);
        hits.Add((scene,box));Hits.Children.Add(row);
    }
    internal void Add30(){
        var scene=Channel30.At(p,Start.Value,new[]{5,10,15,30,60}[Span.SelectedIndex]);
        if(scene==null){Say("Wähle mindestens eine halbe Sekunde vor dem Clipende.",true);return;}
        if(hits.Count>=150){Say("Maximal 150 Einträge. Entferne zuerst eine Szene.",true);return;}
        Hit(scene,"Eigene Szene",true);Refresh30();
    }
    void Bulk(bool on){
        filling=true;foreach(var entry in hits)entry.box.IsChecked=on;filling=false;Refresh30();
    }
    internal async Task Scan30(){
        if(scanOp!=null){scanOp.Cancel();return;}
        using var op=scanOp=new CancellationTokenSource();int profile=Game.SelectedIndex;
        Scan.Content="Abbrechen";Bar.Value=0;Game.IsEnabled=false;Add.IsEnabled=false;Start.IsEnabled=false;
        Refresh30();
        var report=new Progress<(int Clip,double Position,double Fraction)>(x=>{
            if(op!=scanOp||closed||op.IsCancellationRequested)return;
            Bar.Value=x.Fraction;Report.Text=$"{100*x.Fraction:0} %    ·    Clip {x.Clip+1} von {p.Clips.Length}    ·    {Channel30.Stamp(x.Position)}";
        });
        try{
            var result=await Task.Run(()=>GameScan23.Scan(p,3,report,op.Token,null,profile),op.Token);
            op.Token.ThrowIfCancellationRequested();if(closed)return;
            int before=hits.Count;
            foreach(var s in result.Scenes.Where(s=>s.Highlight&&!s.Blocked).OrderByDescending(s=>s.Score).Take(100))
                Hit(s,"Action "+s.Points27+"/100",false);
            Bar.Value=1;Report.Text=hits.Count==before?"Keine neuen Treffer. Füge bei Bedarf eigene Szenen hinzu.":$"{hits.Count-before} neue Vorschläge. Haken setzen und prüfen.";
        }catch(OperationCanceledException){Report.Text="Abgebrochen. Die Auswahl bleibt erhalten.";}
        catch(Exception ex){if(!closed)Report.Text="Analyse fehlgeschlagen. "+ex.Message;}
        finally{
            scanOp=null;
            if(!closed){Scan.Content="Highlights suchen";Game.IsEnabled=true;Add.IsEnabled=true;Start.IsEnabled=true;Refresh30();}
        }
    }
    internal Project Build30(){
        Project draft;
        if(Short30){
            var scenes=hits.Where(v=>v.box.IsChecked==true).Select(v=>v.scene).OrderBy(s=>s.Gap.At).ToArray();
            if(scenes.Length==0)throw new IOException("Wähle eine Szene für deinen Short.");
            for(int i=1;i<scenes.Length;i++){
                var a=scenes[i-1].Gap;var b=scenes[i].Gap;
                if(a.Index==b.Index&&a.End>b.Start+.001)throw new IOException("Auswahl überschneidet sich bei "+Channel30.Stamp(b.At)+". Entferne einen der beiden Haken.");
            }
            draft=Movie24.Build(p,scenes,Channel30.Limits[Limit.SelectedIndex],new[]{0,1,4,27}[Transition.SelectedIndex],3,Mode30,Game.SelectedIndex,true);
            if(Reframe.SelectedIndex==4)draft=draft with{Clips=draft.Clips.Select(Offset30).ToArray()};
        }else draft=p with{Clips=p.Clips.Select(Wide30).ToArray(),Format=Channel30.Formats[Profile.SelectedIndex]};
        if(Quality.SelectedIndex>0)draft=draft with{Mbit=0,Cq=new[]{0,16,18,22}[Quality.SelectedIndex]};
        if(Intro.SelectedIndex>0&&string.IsNullOrWhiteSpace(FirstText.Text)||Outro.SelectedIndex>0&&string.IsNullOrWhiteSpace(EndText.Text))
            throw new IOException("Gib unter Ausgabe einen Text für das gewählte Intro oder Outro ein.");
        return Channel30.Decorate(draft,Intro.SelectedIndex,Outro.SelectedIndex,FirstText.Text.Trim(),Channel.Text.Trim(),EndText.Text.Trim());
    }
}
