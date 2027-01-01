using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using static System.Math;

namespace Studio;
public partial class GameReview23:Window {
    readonly Editor editor;
    readonly Project original;
    readonly HashSet<Scene23> chosen=[];
    readonly Dictionary<Scene23,(Border box,CheckBox choice)> cards=[];
    CancellationTokenSource? job,preview;
    Scene23[] scenes=[];
    Scene23? current;
    bool closed,watching;
    internal (Project Next,int Cuts,int Marks)? Result;
    static SolidColorBrush Ink(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
    static string Time(double t){
        var s=TimeSpan.FromSeconds(Max(0,t));
        return $"{(int)s.TotalMinutes:00}:{s.Seconds:00},{s.Milliseconds/100}";
    }
    static string Span(Scene23 x)=>Time(x.Gap.At)+" – "+Time(x.Gap.At+x.Gap.End-x.Gap.Start);
    internal GameReview23(Editor host,Project p){
        editor=host;original=p;Owner=host;InitializeComponent();
        Height=Min(Height,SystemParameters.WorkArea.Height-20);Width=Min(Width,SystemParameters.WorkArea.Width-20);
        foreach(var type in new[]{typeof(Button),typeof(CheckBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})Resources[type]=host.FindResource(type);
        ScanButton.Style=AcceptButton.Style=(Style)host.FindResource("Accent");
        Filter.ItemsSource=new[]{"Alle Treffer","Kürzungen","Highlights","Auswahl","Geschützt","Laufwege","Laden / Menü"};Filter.SelectedIndex=0;
        Filter.SelectionChanged+=(_,_)=>Fill();
        SourceInfo.Text=$"V1    ·    {p.Clips.Length} {(p.Clips.Length==1?"Clip":"Clips")}    ·    {Time(Engine.Length(p))}";
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        Closing+=(_,e)=>{if(job!=null){e.Cancel=true;job.Cancel();}};
        Closed+=(_,_)=>{closed=true;Stop();};
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Leave(this,new());}};
        Setup27();host.GuideTips(this);Buttons24();
    }
    void Stop(){
        preview?.Cancel();preview=null;watching=false;Watch.Content="▶   Ansehen";
    }
    void Leave(object s,RoutedEventArgs e){if(job!=null)job.Cancel();else Close();}
    async void Start(object s,RoutedEventArgs e)=>await Analyze();
    internal async Task Analyze(){
        if(job!=null||closed)return;
        if((chosen.Count>0||manual27.Count>0)&&MessageBox.Show(this,"Für eine neue Analyse die bisherigen Haken und manuellen Sperren verwerfen?","Gaming-Analyse",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        Stop();profile27=Profile27.SelectedIndex;manual27.Clear();scenes=[];chosen.Clear();Filter.SelectedIndex=0;Fill();
        using var cts=new CancellationTokenSource();job=cts;
        Profile27.IsEnabled=Minimum.IsEnabled=Filter.IsEnabled=ScanButton.IsEnabled=false;ExitButton.Content="Abbrechen";
        int seconds=new[]{2,3,5,8}[Clamp(Minimum.SelectedIndex,0,3)];Progress.Value=0;
        Rows.Children.Clear();
        Rows.Children.Add(new TextBlock{Text="Analyse läuft … Die Fundstellen erscheinen nach Abschluss der Suche.",Margin=new(6,10,6,6)});
        SceneTitle.Text="Live-Vorschau   ·   Analysebild";
        Instruction.Text="Du kannst die Suche jederzeit abbrechen.";
        var live=new Progress<(int Clip,byte[] Rgb)>(x=>{
            if(job!=cts||cts.IsCancellationRequested||scenes.Length>0)return;
            var m=original.Clips[x.Clip].Media;
            int w=GameScan23.W,h=GameScan23.H;
            var b=BitmapSource.Create(w,h,96,96.0*m.Width*h/(m.Height*w),PixelFormats.Rgb24,null,x.Rgb,w*3);
            b.Freeze();Still.Source=b;Hint.Visibility=Visibility.Collapsed;
        });
        Hint.Text="Bildfolge wird geprüft …";Status.Text="Analyse startet …";Summary.Text="Analyse läuft   ·   Projekt bleibt unverändert";
        var sw=Stopwatch.StartNew();
        var report=new Progress<(int Clip,double Position,double Fraction)>(x=>{
            if(job!=cts||cts.IsCancellationRequested)return;
            Progress.Value=x.Fraction*100;
            Status.Text=$"{Min(99,(int)Progress.Value)} %    ·    Clip {x.Clip+1} von {original.Clips.Length}    ·    {Time(x.Position)} von {Time(original.Clips[x.Clip].Length)}    ·    Laufzeit {Time(sw.Elapsed.TotalSeconds)}";
            if(sw.Elapsed.TotalSeconds>=2&&x.Fraction>.01&&x.Fraction<1)
                Status.Text+="    ·    Rest ca. "+Time(sw.Elapsed.TotalSeconds*(1-x.Fraction)/x.Fraction);
            else Status.Text+=x.Fraction>=1?"    ·    Auswertung …":"    ·    Restzeit wird berechnet …";
        });
        try{
            var result=await Task.Run(()=>GameScan23.Scan(original,seconds,report,cts.Token,live,profile27),cts.Token);cts.Token.ThrowIfCancellationRequested();
            scenes=result.Scenes;Progress.Value=100;
            int hits=scenes.Count(x=>x.Highlight);
            Status.Text=$"100 %    ·    {scenes.Count(x=>!x.Highlight&&!x.Blocked)} mögliche Kürzungen    ·    {hits} Highlights    ·    {result.Protected} geschützt"+
                (result.Skipped>0?$"    ·    {result.Skipped} Clips übersprungen":"")+(result.Hidden>0?$"    ·    {result.Hidden} weitere Treffer ausgeblendet":"");
            Fill();ScanButton.Content="Erneut prüfen";
        }catch(Exception) when(cts.IsCancellationRequested){Status.Text="Analyse abgebrochen. Keine Änderung.";Progress.Value=0;Fill();Rows.Children.Clear();Hint.Text="Abgebrochen";}
        catch(Exception ex){Status.Text="Analyse gestoppt. "+ex.Message;Fill();Rows.Children.Clear();Hint.Text="Analyse gestoppt";}
        finally{job=null;Profile27.IsEnabled=Minimum.IsEnabled=Filter.IsEnabled=ScanButton.IsEnabled=true;ExitButton.Content="Schließen";}
    }
    void Fill(){
        Stop();cards.Clear();Rows.Children.Clear();Scroller.ScrollToTop();current=null;
        Hint.Visibility=Visibility.Visible;Hint.Text="Keine passende Stelle";Still.Source=null;
        SceneTitle.Text="Clipvorschau";Stamp.Text="";Decision.IsChecked=false;Decision.Content="Diesen Abschnitt auswählen";
        Watch.IsEnabled=Decision.IsEnabled=false;Reason.Text="Die Zuordnung ist eine Schätzung. Prüfe den Abschnitt vor dem Übernehmen.";
        var found=scenes.Where(x=>Filter.SelectedIndex switch{1=>!x.Highlight&&!x.Blocked,2=>x.Highlight,3=>chosen.Contains(x),4=>x.Blocked,5=>x.Kind==GameKind23.Travel,6=>x.Kind is GameKind23.Load or GameKind23.Menu,_=>true}).ToArray();
        if(found.Length==0)Rows.Children.Add(new TextBlock{Text=scenes.Length==0?"Keine passenden Stellen. Wähle eine kürzere Mindestdauer oder schneide manuell mit "+editor.KeyName("S")+".":"Keine Treffer in diesem Filter. Wähle „Alle Treffer“. ",Margin=new(6,10,6,6)});
        foreach(var x in found){
            var box=new Border{Margin=new(0,0,3,6),Padding=new(8,7,8,7),CornerRadius=new(6),BorderThickness=new(1)};
            var panel=new DockPanel();box.Child=panel;
            var check=new CheckBox{IsChecked=chosen.Contains(x),IsEnabled=!x.Blocked,VerticalAlignment=VerticalAlignment.Center,Margin=new(2,0,7,0),Content=""};
            editor.GuideTip(check,x.Blocked?manual27.Contains(x)?"Diese Stelle ist manuell geschützt.":"Zusatzspur oder Untertitel schützen diese Stelle.":x.Highlight?"Beim Übernehmen eine Markierung setzen.":"Beim Übernehmen diesen Abschnitt entfernen.");
            System.Windows.Automation.AutomationProperties.SetName(check,x.Name+" "+Span(x));
            check.Click+=(_,_)=>{Set(x,check.IsChecked==true);if(cards.ContainsKey(x)&&current!=x)Pick(x);};
            DockPanel.SetDock(check,Dock.Left);panel.Children.Add(check);
            var lines=new StackPanel();
            lines.Children.Add(new TextBlock{Text=x.Name+(x.Highlight?$"  ·  {x.Points27}/100":x.Blocked?"  ·  geschützt":""),FontWeight=FontWeights.SemiBold,Foreground=Ink(Game27.Colors[x.Color27])});
            lines.Children.Add(new TextBlock{Text=Span(x)+"   ·   V1 / "+(x.Gap.Index+1),FontFamily=new("Consolas"),FontSize=12,Margin=new(0,4,0,0)});
            var b=new Button{Content=lines,Padding=new(3),HorizontalContentAlignment=HorizontalAlignment.Left,Background=Brushes.Transparent};
            editor.GuideTip(b,x.Reason+". Klicken, um die Stelle zu prüfen.");
            b.Click+=(_,_)=>Pick(x);panel.Children.Add(b);cards.Add(x,(box,check));Rows.Children.Add(box);
        }
        Draw27();if(found.Length>0)Pick(found[0]);UpdatePlan();
    }
    void Set(Scene23 x,bool on){
        if(x.Blocked)return;
        if(on)chosen.Add(x);else chosen.Remove(x);
        if(Filter.SelectedIndex==3&&!on){Fill();return;}
        if(cards.TryGetValue(x,out var tag))tag.choice.IsChecked=on;
        if(current==x)Decision.IsChecked=on;
        UpdatePlan();
    }
    void Pick(Scene23 x){
        current=x;Buttons24();
        foreach(var (scene,row) in cards){
            row.box.Background=Ink(scene==x?"#203C45":"#121B29");row.box.BorderBrush=Ink(scene==x?"#66D9CC":"#293649");
        }
        Decision.IsChecked=chosen.Contains(x);Decision.IsEnabled=!x.Blocked;
        Decision.Content=x.Blocked?manual27.Contains(x)?"Manuell geschützt":"Durch Zusatzspur oder Untertitel geschützt":x.Highlight?"Highlight auf V1 markieren":"Diesen Zeitbereich entfernen";
        SceneTitle.Text=x.Name+"   ·   "+(x.Gap.End-x.Gap.Start).ToString("0.#")+" s";
        Reason.Text=x.Reason+(x.Highlight?$" · Bewegung {x.Points27}/100":"")+". Bitte das Originalbild prüfen."+(x.Gap.End-x.Gap.Start>12?" Die Wiedergabe zeigt die ersten 12 Sekunden.":"");
        Stamp.Text=Span(x);Watch.IsEnabled=true;_=Preview(x,false);
    }
    void Choose(object s,RoutedEventArgs e){if(current!=null)Set(current,Decision.IsChecked==true);}
    void WatchClick(object s,RoutedEventArgs e){
        if(watching){Stop();Hint.Visibility=Visibility.Collapsed;return;}
        if(current!=null)_=Preview(current,true);
    }
    async Task Preview(Scene23 x,bool play){
        Stop();using var op=new CancellationTokenSource();preview=op;var ct=op.Token;
        watching=play;Watch.Content=play?"■   Stopp":"▶   Ansehen";
        Hint.Visibility=Visibility.Visible;Hint.Text="Vorschau laden …";Still.Source=null;
        var g=x.Gap;var m=original.Clips[g.Index].Media;
        var c=new Clip(m,g.Start,Min(g.End,g.Start+12));
        try{
            if(!play){
                await Task.Delay(130,ct);
                var frame=await Task.Run(async ()=>{
                    var mid=(g.Start+g.End)/2;var sample=c with{End=g.End};
                    try{return await Tracking.Still(sample,mid,1100,true,ct,true);}
                    catch(IOException) when(m.Codec=="av1"&&!ct.IsCancellationRequested){return await Tracking.Still(sample,mid,1100,true,ct);}
                },ct);
                if(preview==op){Still.Source=frame;Hint.Visibility=Visibility.Collapsed;}
            }else{
                var (w,h)=MotionCanvas.Size(m.Width,m.Height,880);
                var bitmap=new WriteableBitmap(w,h,96,96,PixelFormats.Bgra32,null);
                await Task.Run(async ()=>{
                    async Task Draw(bool gpu){
                        using var pipe=new Editor.Pipe(["-v","error","-nostdin",..Engine.PreviewInput222(c,gpu),"-an","-map","0:v:0","-vf",$"fps=12,scale={w}:{h},format=bgra","-f","rawvideo","pipe:1"],ct);
                        byte[] raw=new byte[w*h*4];int i=0;var sw=new Stopwatch();
                        while(await pipe.Stream.ReadAtLeastAsync(raw,raw.Length,false,ct)==raw.Length){
                            if(i==0)sw.Start();
                            double t=i++/12d,delay=t-sw.Elapsed.TotalSeconds;
                            if(delay>.001)await Task.Delay(TimeSpan.FromSeconds(delay),ct);
                            await Dispatcher.InvokeAsync(()=>{
                                if(preview!=op||ct.IsCancellationRequested)return;
                                bitmap.WritePixels(new(0,0,w,h),raw,w*4,0);Still.Source=bitmap;Hint.Visibility=Visibility.Collapsed;
                                Stamp.Text=Time(g.At+t)+"    ·    Stumm";
                            });
                        }
                        ct.ThrowIfCancellationRequested();if(i==0)throw new IOException("Keine Vorschau verfügbar.");
                    }
                    try{await Draw(true);}catch(IOException) when(m.Codec=="av1"&&!ct.IsCancellationRequested){await Draw(false);}
                },ct);
            }
        }catch(Exception) when(ct.IsCancellationRequested){}
        catch(Exception){if(preview==op){Hint.Text="Vorschau nicht verfügbar. Prüfe die Originaldatei.";Hint.Visibility=Visibility.Visible;}}
        finally{if(preview==op){preview=null;watching=false;Watch.Content="▶   Ansehen";Stamp.Text=Span(x);}}
    }
    void UpdatePlan(){
        Buttons24();AcceptButton.IsEnabled=false;Result=null;
        Summary.Text="Keine Änderung am Projekt";
        Instruction.Text=scenes.Any(x=>x.Highlight)?"„Beste Szenen“ erstellt einen Entwurf. „Übernehmen“ ändert dieses Projekt.":scenes.Length>0?"Keine Highlights. Prüfe die Fundstellen oder wähle ein anderes Profil.":"Wähle ein Spielprofil und starte die Analyse.";
        if(chosen.Count==0)return;
        try{
            var plan=GameScan23.Apply(original,chosen);
            Summary.Text=$"{plan.Cuts} {(plan.Cuts==1?"Kürzung":"Kürzungen")}   ·   {plan.Marks} {(plan.Marks==1?"Markierung":"Markierungen")}   ·   {Time(Engine.Length(original))} → {Time(Engine.Length(plan.Next))}";
            Instruction.Text="Alle Haken zählen, auch bei aktivem Filter. Strg+Z macht die Übernahme rückgängig.";
            AcceptButton.IsEnabled=plan.Cuts+plan.Marks>0;
        }catch(IOException ex){Instruction.Text=ex.Message;}
    }
    void Accept(object s,RoutedEventArgs e){
        if(!AcceptButton.IsEnabled||job!=null)return;
        try{Result=GameScan23.Apply(original,chosen);DialogResult=true;}
        catch(IOException ex){Instruction.Text=ex.Message;}
    }
}
public partial class AssistantDialog {
    internal bool GameRequested23;
    void OpenGameScan23(object s,RoutedEventArgs e){if(job==null){GameRequested23=true;Close();}}
}
public partial class Editor {
    async void Review23(){
        if(Current==null||busy)return;
        Pause();ReturnToEdit();var before=state;
        var dialog=new GameReview23(this,before);
        if(dialog.ShowDialog()!=true||state!=before)return;
        if(dialog.Montage24 is {} draft){await Draft24(draft,dialog.MarkersOnly27?"Gaming-Marken":"Highlight-Video");return;}
        if(dialog.Result is not {} result)return;
        if(result.Cuts>0&&MainLocked())return;
        Remember();ClearGroup();selected=-1;state=result.Next;index=0;Refresh();Jump(0);SwitchPage(0);
        Note($"Gaming   ·   {result.Cuts} {(result.Cuts==1?"Kürzung":"Kürzungen")}   ·   {result.Marks} {(result.Marks==1?"Markierung":"Markierungen")}   ·   Strg+Z für Rückgängig");
    }
}
