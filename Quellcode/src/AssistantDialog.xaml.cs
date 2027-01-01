using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.ComponentModel;

namespace Studio;
public partial class AssistantDialog:Window
{
    internal static readonly string[] Examples=[
        "Schneide die langweiligen Stellen heraus, füge weiche Übergänge ein und erstelle eine YouTube-Version in 1440p.",
        "Verbinde die Clips mit Wischen und bereite das Video in 1440p mit CQ 16 vor.",
        "Verwende den Kinoeffekt, blende durch Schwarz und wähle Full HD."
    ];
    readonly Editor editor;
    readonly Project original;
    readonly string folder;
    readonly List<(Gap gap,CheckBox choice)> candidates=[];
    CheckBox? transition,format,look,quality,focus;
    int protectedCount;
    Request intent=new();
    Plan? plan;
    internal Plan? Result;
    CancellationTokenSource? job;
    internal AssistantDialog(Editor editor,Project original,string cache){
        this.editor=editor;this.original=original;folder=cache;Owner=editor;
        InitializeComponent();
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-22);Width=Math.Min(Width,SystemParameters.WorkArea.Width-22);
        foreach(var type in new[]{typeof(Button),typeof(TextBox),typeof(CheckBox),typeof(System.Windows.Controls.Primitives.ScrollBar)})Resources[type]=editor.FindResource(type);
        AnalyzeBtn.Style=Apply.Style=(Style)editor.FindResource("Accent");
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        PreferApp23.IsChecked=editor.AppPreferred23();
        editor.GuideTips(this);

        Source.Text=$"V1    ·    {original.Clips.Length} {(original.Clips.Length==1?"Clip":"Clips")}    ·    {Stamp(Engine.Length(original))}";
        Prompt.Text=Examples[0];Reset();
        Loaded+=(_,_)=>{Prompt.Focus();Prompt.SelectAll();};
    }
    static string Stamp(double seconds){
        var ts=TimeSpan.FromMilliseconds(Math.Round(seconds*10)*100);
        return $"{(int)ts.TotalMinutes:00}:{ts.Seconds:00},{ts.Milliseconds/100}";
    }
    static void ShowIf(UIElement el,bool visible)=>el.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
    void Reset(){
        if(!IsInitialized||Totals==null)return;
        plan=null;Apply.IsEnabled=false;ShowIf(ResultPanel,false);ShowIf(Review,false);ShowIf(Intro,true);
        Status.Text=original.Clips.Length==0?"Zuerst ein Video importieren oder die beiden Testclips öffnen.":"„Lokal prüfen“ erkennt feste Begriffe und funktioniert ohne Internet.";
        Totals.Text="Noch keine Änderung";AnalyzeBtn.IsEnabled=original.Clips.Length>0&&!string.IsNullOrWhiteSpace(Prompt.Text);
        Scroll.ScrollToTop();
    }
    void PromptChanged(object s,TextChangedEventArgs e)=>Reset();
    void CopyRequest(object s,RoutedEventArgs e){
        if(string.IsNullOrWhiteSpace(Prompt.Text)){Status.Text="Gib zuerst deinen Wunsch ein.";return;}
        try{
            Clipboard.SetText(Request.ForChat(Prompt.Text),TextDataFormat.UnicodeText);
            Status.Text="Auftrag mit Anleitung kopiert. Öffne Copilot oder ChatGPT und füge ihn dort mit Strg+V ein.";
        }catch(Exception){Status.Text="Zwischenablage belegt. Bitte noch einmal kopieren.";}
    }
    internal static string ChatAddress(bool copilot)=>copilot?"https://copilot.microsoft.com/":"https://chatgpt.com/";
    void OpenCopilot(object s,RoutedEventArgs e)=>OpenSite(true);
    void OpenChat(object s,RoutedEventArgs e)=>OpenSite(false);
    async void PasteResponse(object s,RoutedEventArgs e){
        string answer;
        try{answer=Clipboard.GetText(TextDataFormat.UnicodeText);}
        catch(Exception){Status.Text="Zwischenablage belegt. Bitte erneut versuchen.";return;}
        await ImportAnswer(answer);
    }
    internal async Task ImportAnswer(string text){
        Reset();
        if(original.Clips.Length==0)return;
        try{await RunAnalysis(Request.Parse(text));}catch(InvalidDataException ex){Status.Text=ex.Message;}
    }

    void Fill(object s,RoutedEventArgs e){
        Prompt.Text=Examples[int.Parse((string)((Button)s).Tag,CultureInfo.InvariantCulture)];
        Prompt.Focus();Prompt.SelectAll();
    }
    void Cancel(object s,RoutedEventArgs e){if(job!=null)job.Cancel();else Close();}
    void ClosingDialog(object? s,CancelEventArgs e){if(job!=null){e.Cancel=true;job.Cancel();}}
    void Keyed(object s,KeyEventArgs e){
        if(e.Key==Key.Escape){Cancel(s,e);e.Handled=true;}
        if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control&&AnalyzeBtn.IsEnabled){Analyze(s,e);e.Handled=true;}
    }
    void Accept(object s,RoutedEventArgs e){
        if(job!=null||plan==null||!Apply.IsEnabled)return;
        Result=plan;DialogResult=true;
    }
    async void Analyze(object s,RoutedEventArgs e)=>await RunAnalysis();
    internal async Task RunAnalysis(Request? imported=null){
        if(job!=null||original.Clips.Length==0||imported==null&&string.IsNullOrWhiteSpace(Prompt.Text))return;
        Reset();string text=Prompt.Text.Trim();
        using var cts=new CancellationTokenSource();job=cts;var ct=cts.Token;
        CancelBtn.Content="Abbrechen";Prompt.IsReadOnly=true;ChatPanel.IsEnabled=Templates.IsEnabled=AnalyzeBtn.IsEnabled=false;
        ShowIf(Intro,false);
        var elapsed=System.Diagnostics.Stopwatch.StartNew();
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
        void Tick()=>Elapsed.Text="Laufzeit   "+Stamp(Math.Floor(elapsed.Elapsed.TotalSeconds)).Split(',')[0];
        timer.Tick+=(_,_)=>Tick();
        bool scanning=false;
        void SetPercent(double value){
            BusyBar.Value=Math.Clamp(value,0,100);
            Percent.Text=$"{Math.Floor(BusyBar.Value):0} %";
        }
        try{
            string mode=imported==null?"Lokal geprüft":"Eingefügte Antwort lokal geprüft";
            intent=imported??Request.Basic(text);
            if(intent==new Request()){
                Status.Text=mode+"   ·   Kein eindeutiger Auftrag. Formuliere den Wunsch positiv und nutze eines der Beispiele.";
                ShowIf(Intro,true);return;
            }
            List<Gap> gaps=[];int blocked=0;bool limited=false;
            if(intent.Pauses){
                scanning=true;Tick();timer.Start();ShowIf(ScanPanel,true);
                Phase.Text="Pausen suchen";PositionText.Text="Analyse wird vorbereitet …";
                ScanHint.Text="Bild und Ton werden nacheinander geprüft.";
                Status.Text="";SetPercent(0);
                var progress=new Progress<Editor.ScanProgress>(s=>{
                    if(!scanning||job!=cts||ct.IsCancellationRequested)return;
                    Phase.Text=(s.Audio?"Originalton prüfen":"Bewegung prüfen")+$"    ·    Clip {s.Clip+1} von {original.Clips.Length}";
                    PositionText.Text=$"{Stamp(s.Position)} von {Stamp(s.Length)}    ·    {(s.Audio?"Ton":"Bild")} im aktuellen Clip";
                    SetPercent(Math.Min(99.99,s.Fraction*100));
                });
                (gaps,blocked,limited)=await Task.Run(()=>Editor.FindGaps(original,progress,ct),ct);
                scanning=false;ct.ThrowIfCancellationRequested();
                if(!limited)SetPercent(100);
                else {Percent.Text="60 Treffer";BusyBar.Visibility=Visibility.Collapsed;}
                Phase.Text=limited?"Vorschlagsgrenze erreicht":"Analyse abgeschlossen";
                ScanHint.Text="Die Vorschläge ändern dein Projekt erst nach dem Übernehmen.";
            }
            ct.ThrowIfCancellationRequested();
            protectedCount=blocked;Cuts.Children.Clear();Options.Children.Clear();candidates.Clear();
            if(gaps.Count==0){
                Explanation.Text=intent.Pauses?"Das Studio sucht mindestens drei Sekunden mit kaum Bewegung und bei Clips mit Ton zugleich sehr leisem Originalton. Spielgeräusche können daher eine Pause ausschließen.":"Dein Auftrag enthält keine Suche nach Pausen. Die verwendeten Quellausschnitte bleiben vollständig.";
            }else{
                Explanation.Text="Haken setzen, um die Stelle zu kürzen. Das Bild zeigt die Mitte des vorgeschlagenen Ausschnitts.";
                for(int n=0;n<gaps.Count;n++){
                    var g=gaps[n];var clip=original.Clips[g.Index];
                    PositionText.Text=$"Vorschaubild laden   ·   {n+1} von {gaps.Count}";
                    var tile=new Image{Width=92,Height=54,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,10,0)};
                    string file=Path.Combine(folder,Guid.NewGuid().ToString("N")+".jpg");
                    try{
                        await Engine.Image(clip with{Start=(g.Start+g.End)/2,End=g.End},file,220,ct);
                        tile.Source=Editor.AssistImage(file);
                    }catch(IOException){}finally{Engine.Clean(file);}
                    ct.ThrowIfCancellationRequested();
                    var row=new DockPanel{Margin=new Thickness(0,5,0,7)};
                    DockPanel.SetDock(tile,Dock.Left);row.Children.Add(tile);
                    var info=new StackPanel();
                    var box=Choice(info,$"{Stamp(g.At)} – {Stamp(g.At+g.End-g.Start)}",false,
                        $"Clip {g.Index+1} kürzen. In der Originaldatei von {Stamp(g.Start)} bis {Stamp(g.End)}. Die Zeiten im Fenster beziehen sich auf das bisherige Projekt.");
                    candidates.Add((g,box));
                    info.Children.Add(new TextBlock{Text=$"Clip {g.Index+1}   ·   {g.End-g.Start:0.##} s   ·   "+(g.HasSound?"ruhig und leise":"ruhig, ohne Ton"),FontSize=12,Margin=new Thickness(1,0,0,0)});
                    row.Children.Add(info);Cuts.Children.Add(row);
                }
            }
            if(blocked>0)Explanation.Text+=$" {blocked} Bereiche sind durch Zusatzspuren oder Untertitel geschützt.";
            if(limited)Explanation.Text+=" Die ersten 60 Vorschläge werden angezeigt.";
            transition=intent.Blend>0?Choice(Options,Engine.Transitions[intent.Blend]+"   ·   bis 0,5 s",true,"Nur an harten Schnitten, einschließlich neu entstandener Schnittstellen. Bestehende Blenden bleiben erhalten."):null;
            look=intent.Look>0?Choice(Options,Engine.Looks[intent.Look]+" auf Clips ohne Effekt",true,"Vorhandene Farbeffekte bleiben unverändert."):null;
            format=intent.Height>0?Choice(Options,intent.Height switch{720=>"HD   ·   1280 × 720",1080=>"Full HD   ·   1920 × 1080",1440=>"YouTube   ·   2560 × 1440",_=>"UHD   ·   3840 × 2160"},true,"Auflösung der MP4 festlegen. Bildrate und Original bleiben unverändert."):null;
            focus=format!=null&&original.Clips.Any(c=>Engine.Wide(c.Media)&&c.FocusX==null)?Choice(Options,"Breite Clips mittig auf 16:9 zuschneiden",false,"Die Seitenränder entfallen. Ohne Haken bleibt die bisherige Bildwahl mit möglichen Balken. Bereits eingestellte Ausschnitte bleiben erhalten."):null;
            quality=intent.Cq>0?Choice(Options,$"Qualitätsziel   ·   CQ {intent.Cq}",true,"Ersetzt die bisherige Zielbitrate oder den CQ-Wert."):null;
            Status.Text=mode+(intent.Pauses?(limited?"   ·   60 Vorschläge erreicht":$"   ·   Analyse 100 %   ·   Vorschläge {gaps.Count}"):"")+"   ·   Nur die angezeigten Punkte können übernommen werden.";
            ShowIf(Review,true);Recalculate();Scroll.ScrollToTop();
        }catch(Exception) when(ct.IsCancellationRequested){Status.Text="Abgebrochen. Dein Projekt ist unverändert.";ShowIf(Intro,true);}
        catch(Exception ex){Status.Text="Keine Änderung. "+ex.Message;ShowIf(Intro,true);}
        finally{
            timer.Stop();job=null;ShowIf(ScanPanel,false);ShowIf(BusyBar,true);CancelBtn.Content="Schließen";
            Prompt.IsReadOnly=false;ChatPanel.IsEnabled=Templates.IsEnabled=true;AnalyzeBtn.IsEnabled=!string.IsNullOrWhiteSpace(Prompt.Text);
        }
    }
    CheckBox Choice(StackPanel panel,string title,bool check,string tip){
        var box=new CheckBox{IsChecked=check,Content=new TextBlock{Text=title,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap},HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(1,6,0,6)};
        editor.GuideTip(box,tip);box.Checked+=(_,_)=>Recalculate();box.Unchecked+=(_,_)=>Recalculate();panel.Children.Add(box);return box;
    }
    internal void Recalculate(){
        static bool Yes(CheckBox? b)=>b?.IsChecked==true;
        if(focus!=null)focus.IsEnabled=Yes(format);
        var req=intent with{Blend=Yes(transition)?intent.Blend:0,Height=Yes(format)?intent.Height:0,Cq=Yes(quality)?intent.Cq:0,Look=Yes(look)?intent.Look:0};
        Apply.IsEnabled=false;plan=null;
        try{
            var p=CutPlanner.Make(original,req,candidates.Where(g=>Yes(g.choice)).Select(g=>g.gap),Yes(focus)&&Yes(format));
            var (w,h)=Engine.Size(p.Next);
            Output.Text=$"{w} × {h}   ·   {p.Next.Fps} FPS   ·   "+(p.Next.Mbit>0?$"{p.Next.Mbit} Mbit/s":$"CQ {p.Next.Cq}");
            List<string> lines=[$"Kürzungen: {p.Cuts}   ·   Neue Blenden: {p.NewFades}"];
            if(p.Stylized>0)lines.Add($"Clips mit neuem Farbeffekt: {p.Stylized}");
            if(p.Reframed>0)lines.Add($"Seitlich beschnittene Clips: {p.Reframed}");
            if(p.Shifted>0)lines.Add($"{p.Shifted} spätere Spuren oder Untertitel rücken mit dem Schnitt nach vorn.");
            if(p.Skipped>0)lines.Add($"{p.Skipped} Übergänge entfallen wegen kurzer Clips oder geschützter Bereiche.");
            if(req.Blend>0&&p.NewFades==0&&p.Skipped==0)lines.Add(p.Next.Clips.Length==1?"Ein einzelner Clip hat keine Schnittstelle für einen Übergang.":"Bestehende Blenden bleiben erhalten. Neue Blenden benötigen einen harten Schnitt.");
            if(w>4096)lines.Add("Für den H.264-Export bitte eine kleinere Ausgabe wählen.");
            if(p.Protected>0)lines.Add($"Geschützte Stellen übersprungen: {p.Protected}");
            if(!p.Changed(original)&&req.Height>0&&p.Next.Format==original.Format)
                lines.Add("Die gewählte Auflösung ist bereits eingestellt.");
            bool changed=p.Changed(original);
            string unchanged="Keine Änderung am Projekt";
            string count=candidates.Count==1?"1 Vorschlag":$"{candidates.Count} Vorschläge";
            if(intent.Pauses&&candidates.Count==0){
                Outcome.Text=(protectedCount>0?"Pausen durch Spuren oder Untertitel geschützt":"Keine kürzbare Pause gefunden")+"   ·   "+(changed?"Keine Pause wird entfernt":unchanged);
                NextStep.Text=changed?(p.NewFades>0?"„Übernehmen“ wendet die Übergänge und gewählten Einstellungen an.":"„Übernehmen“ ändert nur die gewählten Bild- oder Ausgabeeinstellungen."):
                    $"Klicke auf „Schließen“. Zum manuellen Kürzen auf V1 am Anfang und Ende der Stelle mit {editor.KeyName("S")} teilen, das Mittelstück auswählen und „Entfernen“ klicken.";
            }else if(candidates.Count>0){
                Outcome.Text=$"{count}   ·   {p.Cuts} zum Kürzen ausgewählt";
                NextStep.Text=p.Cuts>0?"Prüfe die markierten Zeitbereiche. Mit „Übernehmen“ änderst du die Zeitleiste. Kontrolliere danach die Projektvorschau.":
                    (changed?"Markiere links die Pausen, die wegfallen sollen. Ohne Haken übernimmt das Studio nur die anderen Änderungen.":"Setze links einen Haken bei jeder gewünschten Kürzung und klicke dann auf „Übernehmen“.");
            }else{
                Outcome.Text=changed?"Änderungen bereit   ·   Keine Pausensuche":unchanged;
                NextStep.Text=changed?"Prüfe die Einstellungen und klicke auf „Übernehmen“. Für automatische Kürzungen wähle „Pausen + YouTube“ und prüfe erneut.":"Für Kürzungen wähle „Pausen + YouTube“ und anschließend „Lokal prüfen“. Mit „Schließen“ kehrst du zur Zeitleiste zurück.";
            }
            ShowIf(ResultPanel,true);
            Notes.Text=string.Join("\n",lines);
            Totals.Text=$"{Stamp(Engine.Length(original))}   →   {Stamp(Engine.Length(p.Next))}      ·      {p.Next.Clips.Length} {(p.Next.Clips.Length==1?"Clip":"Clips")}";
            plan=p;Apply.IsEnabled=p.Changed(original);
        }catch(IOException ex){ShowIf(ResultPanel,false);Totals.Text="Bitte Auswahl prüfen";Notes.Text=ex.Message;}
    }
}
public partial class Editor
{
    internal static BitmapSource AssistImage(string path)=>Bitmap(path);
    void OpenAssistant(object s,RoutedEventArgs e){
        if(busy||Mouse.Captured!=null)return;
        Pause();
        var dialog=new AssistantDialog(this,state,cache);
        var accepted=dialog.ShowDialog();
        if(dialog.GameRequested23){Review23();return;}
        if(accepted!=true||dialog.Result is not Plan plan)return;
        CommitPlan(plan);
    }
    void CommitPlan(Plan plan){
        if(!plan.Changed(state))return;
        var t=ProjectTime;
        Remember();selected=-1;state=plan.Next;index=0;
        Refresh();Jump(Math.Min(t,Duration));SwitchPage(0);
        Note($"Schnittassistent   ·   {plan.Cuts} Kürzungen   ·   {plan.NewFades} neue Blenden   ·   Strg+Z macht alles rückgängig. Prüfe den Schnitt vor dem Export.");
    }
}