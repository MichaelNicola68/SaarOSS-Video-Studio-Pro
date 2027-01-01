using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using System.Diagnostics;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.RegularExpressions;
namespace Studio;

public partial class Editor {
    readonly System.Runtime.CompilerServices.ConditionalWeakTable<Project,SmartDraft> smartDrafts=new();
    void SmartExport(object sender,RoutedEventArgs args)=>OpenSmart(false);
    void OpenSmart(bool guided){
        if(busy)return;
        if(Current==null){Note("Bitte zuerst einen Clip auf V1 legen.");return;}
        try{
            if(!Before19())return;
            Pause();ReturnToEdit();StopDemo();
            var source=state; copy30.TryGetValue(source,out var youtube);
            smartDrafts.TryGetValue(source,out var old);
            var view=new SmartWindow(this,source,Options25.StartPath(Setup25.Export),youtube,old,guided:guided);
            view.ShowDialog();
            smartDrafts.Remove(source);smartDrafts.Add(source,view.GetDraft());
            if(view.OutputFile!=null)Note("Smart Encoder   ·   "+view.OutputFile);
        }catch(Exception e){Error(e);}
    }
    internal static Task Direct(Project p,string file,SmartJob job,Action<double> report,CancellationToken ct)
        =>Engine.Render(p,file,false,ct,report,960,WriteTitle,WriteAsset,ArtStudio.Write,job);
}
internal record SmartDraft(string Title,string Body,string Chapters,string Topic,int Target,int Shape,int Codec,int Profile,int Budget,int Review,bool Auto,string Rate);
public partial class SmartWindow:Window{
    readonly bool guided;
    readonly Project project;
    readonly string folder;
    readonly double seconds;
    readonly Button[] tabs;
    readonly StackPanel[] pages;
    readonly (int w,int h)[] sizes;
    readonly int[] minutes=[5,10,15,30];
    readonly Dictionary<(int,int,int),string> routes=new();
    SmartTools? tools;
    SmartFilm? film;
    LocalPick? choice;
    CancellationTokenSource? op;
    double? estimate;
    bool filling;
    static bool Simple(Clip c)=>c.FocusX.HasValue&&Engine.Wide(c.Media)&&c.Area==null&&c.Camera is not {Length:>0}&&c.Game==null&&c.Zoom<=1;
    Project RenderProject=>FullWidth.IsChecked==true&&FullWidth.Visibility==Visibility.Visible
        ?project with {Clips=project.Clips.Select(c=>Simple(c)?c with{FocusX=null}:c).ToArray()}:project;
    internal static string ReadableSize(double n)=>n>=1073741824?$"{n/1073741824:F2} GB":n>=1048576?$"{n/1048576:F1} MB":$"{n/1024:F0} KB";
    internal string? OutputFile {get;private set;}
    FileStream? outputLock;
    bool uploaded;
    int Target=>Goal.SelectedIndex;
    (int w,int h) SizeChoice=>sizes[Shape.SelectedIndex];
    int K=>Codec.SelectedIndex>0?Codec.SelectedIndex-1:Target==1?0:1;
    int Mbit=>int.TryParse(Rate.Text,out var n)&&n>=1&&n<=240?n:0;
    internal SmartDraft GetDraft()=>new(VideoTitle.Text,Description.Text,Chapters.Text,Topic.Text,Target,Shape.SelectedIndex,Codec.SelectedIndex,Quality.SelectedIndex,Budget.SelectedIndex,Review.SelectedIndex,Auto.IsChecked==true,Rate.Text);
    internal SmartWindow(Editor owner,Project p,string folder,TubeDesk30.Draft? yt,SmartDraft? d,bool test=false,bool guided=false){
        project=p;this.folder=folder;seconds=Engine.Length(p);
        Owner=owner;InitializeComponent();this.guided=guided;
        if(guided){
            TabExport.Content="04   Ausgabe";TabAI.Content="LM Studio · optional";TabYT.Content="05   YouTube";
            BudgetLabel.Text="Wunschzeit fürs Rechnen";
            Budget.ToolTip="Die Dauer des Films bleibt gleich. Der Export läuft bei Überschreitung weiter.";
        }
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-18);Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);
        foreach(var type in new[]{typeof(Button),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar),typeof(CheckBox)})
            Resources[type]=owner.FindResource(type);
        Start.Style=(Style)owner.FindResource("Accent");
        Header.Text=$"{p.Clips.Length} Clips   ·   {Channel30.Stamp(seconds)}   ·   {p.Fps} Bilder/s";
        tabs=[TabExport,TabAI,TabYT];pages=[ExportView,AIView,YTView];
        for(int i=0;i<tabs.Length;i++){int n=i;tabs[i].Click+=(_,_)=>Page(n);}
        static void Set(ComboBox c,string[] names,int choice){c.ItemsSource=names;c.SelectedIndex=choice;}
        sizes=[Engine.Size(p),(p.Clips[0].Media.Width/2*2,p.Clips[0].Media.Height/2*2),(2560,1440),(3840,2160),(5120,1440),(3360,1440),(1920,1080)];
        Set(Goal,["YouTube Gaming","Archiv · platzsparend","Lokal · MP4"],d?.Target??0);
        Set(Shape,["Wie Projekt    ·    "+SizeName(0),"Wie erster Clip    ·    "+SizeName(1),"1440p    ·    2560 × 1440    ·    16:9","4K UHD    ·    3840 × 2160    ·    16:9","Ultrawide    ·    5120 × 1440    ·    32:9","Ultrawide    ·    3360 × 1440    ·    21:9","Full HD    ·    1920 × 1080    ·    16:9"],d?.Shape??0);
        Set(Codec,["Automatisch","AV1","HEVC  /  H.265","H.266  /  VVC · CPU","H.264  /  AVC"],d?.Codec??0);
        Set(Quality,SmartJob.Profiles,d?.Profile??1);
        Set(Budget,minutes.Select(n=>n+" Minuten").ToArray(),d?.Budget??3);
        Set(Review,["Technik · ohne Bildvergleich","Stichprobe · jedes 12. Bild","Vollprüfung · alle Bilder"],d?.Review??0);
        Set(Audience,["Bitte auswählen","Nein, kein spezielles Kindervideo","Ja, speziell für Kinder"],0);
        Auto.IsChecked=d?.Auto??true; Rate.Text=d?.Rate??"";
        VideoTitle.Text=d?.Title??yt?.Title??"Gaming-Highlights";Description.Text=d?.Body??yt?.Body??"";
        Chapters.Text=d?.Chapters??yt?.Chapters??Channel30.Chapters(p);
        Topic.Text=d?.Topic??yt?.Topic??"Gaming-Highlights";
        foreach(var control in new[]{Goal,Shape,Codec,Quality,Review,Budget})control.SelectionChanged+=(_,_)=>{if(!filling)Refresh(true);};
        FullWidth.Click+=(_,_)=>Refresh(true);
        Auto.Click+=(_,_)=>Refresh(true);
        Rate.TextChanged+=(_,_)=>{if(!filling&&Auto.IsChecked!=true)Refresh(false);};
        Topic.TextChanged+=(_,_)=>Forget();
        Models.SelectionChanged+=(_,_)=>Forget();
        MeasureTrial.Click+=async(_,_)=>await Export(true);
        Start.Click+=async(_,_)=>{if(op!=null){op.Cancel();StatusLine.Text="Vorgang wird beendet …";}else await Export(false);};
        Connect.Click+=async(_,_)=>await Busy("Geladene Modelle werden gesucht …",async ct=>{
            var ids=await LocalPick.Models(ct);Models.ItemsSource=ids;Models.SelectedIndex=0;
            StatusLine.Text="LM Studio verbunden. Die Messdaten bleiben bis zur Freigabe hier.";
        });
        Ask.Click+=async(_,_)=>await AskModel();
        ApplyAI.Click+=(_,_)=>Apply();
        SaveMeta.Click+=(_,_)=>SaveText();
        Web.Click+=(_,_)=>Launch("https://studio.youtube.com/");
        Upload.Click+=async(_,_)=>await Publish();
        ShowFile.Click+=(_,_)=>{if(OutputFile!=null)Launch("explorer.exe","/select,\""+OutputFile+"\"");};
        Closing+=(_,e)=>{if(op!=null){e.Cancel=true;op.Cancel();StatusLine.Text="Abbruch läuft …";}};
        Closed+=(_,_)=>outputLock?.Dispose();
        Page(0);Refresh(true);StatusLine.Text="Die Analyse beginnt beim Öffnen. Ohne KI verwendbar.";
        if(!test)Loaded+=async(_,_)=>await InitializeSmart();
    }
    void Launch(string file,string args=""){
        try{Process.Start(new ProcessStartInfo(file,args){UseShellExecute=true});}catch(Exception e){ShowError(e.Message);}
    }
    void Page(int i){
        for(int j=0;j<tabs.Length;j++){pages[j].Visibility=i==j?Visibility.Visible:Visibility.Collapsed;
            tabs[j].Background=BrushOf(i==j?"#184840":"#253349");tabs[j].Foreground=BrushOf(i==j?"#74EBD4":"#DBE7FA");}
        if(guided)StepHint.Text=i switch{
            2=>"Schritt 5 von 5   ·   Texte prüfen. Hochladen nur auf deinen Wunsch.",
            1=>"Schritt 4 von 5   ·   Lokale Beratung auf Wunsch. Weiter über „Ausgabe“.",
            _=>"Schritt 4 von 5   ·   Einstellungen prüfen, kurz testen und MP4 exportieren."};
        Scroll.ScrollToTop();
    }
    static Brush BrushOf(string s)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));
    string SizeName(int idx)=>$"{sizes[idx].w} × {sizes[idx].h}";
    void Forget(){choice=null;ApplyAI.IsEnabled=false;Answer.Text="Die Vorschläge sind optional. Du entscheidest über die Übernahme.";}
    void Refresh(bool adapt){
        estimate=null;Forget();filling=true;
        var (w,h)=SizeChoice;
        Rate.IsEnabled=Auto.IsChecked!=true;
        if(adapt&&!Rate.IsEnabled)Rate.Text=film?.Rate(w,h,project.Fps,K,Quality.SelectedIndex,Target).ToString()??"";
        filling=false;
        Resolution.Text=$"{w} × {h}";
        Specs.Text=$"{SmartJob.Codecs[K]}   ·   {project.Fps} fps   ·   MP4";
        FileSize.Text=Mbit==0?"—":"ca. "+ReadableSize((Mbit+(Engine.HasOutput(project,seconds) ? 0.32 : 0))*seconds*125000);
        FullWidth.Visibility=w*9==h*32&&project.Clips.Any(Simple)?Visibility.Visible:Visibility.Collapsed;
        CropInfo.Text=RenderProject.Clips.Any(c=>c.FocusX!=null||c.Camera?.Length>0||c.Game!=null||c.Zoom>1)
          ?"Bestehende Ausschnitte und Kamerafahrten bleiben erhalten. Für volle Breite den Bildausschnitt im Schnitt prüfen."
          :project.Clips.Any(c=>Math.Abs((double)c.Media.Width/c.Media.Height-(double)w/h)>.01)
           ?"Das Bild wird eingepasst. Abweichende Seitenverhältnisse können Balken ergeben.":"Seitenverhältnis der Clips bleibt erhalten.";
        ReviewInfo.Text=Review.SelectedIndex==0?"Prüft Format, Dauer, Bildzahl, Tonspuren und Untertitel. Kein zweiter Durchlauf.":"Vergleicht die MP4 mit der erneut berechneten Timeline. Das braucht zusätzliche Zeit.";
        Analysis.Text=film==null?"Messung ausstehend":$"Bewegung {film.Move:P0}    ·    Details {film.Detail:P0}\n{film.Count} {(film.Count==1?"Bildpaar":"Bildpaare")} vor Effekten";
        Route.Text=routes.TryGetValue((K,w,h),out var route)?Label(route):"Hardwaretest beim Messen oder Exportieren";
        Hint.Text=K==2?"Experimentell. VVenC läuft auf der CPU. Nicht für YouTube vorgesehen.":K==3&&w>4096?"Bitte HEVC oder AV1 für diese Breite wählen.":"Zeitziel ohne Abbruch. Originalmedien und Projekt bleiben erhalten.";
        Eta.Text="Noch keine Zeitprobe";
    }
    static string Label(string enc)=>enc=="libvvenc"?"VVenC · CPU":Engine.Label251(enc)+"   ·   "+enc;
    void ShowError(string text){StatusLine.Text=text.Length>125?text[..122]+" …":text;MessageBox.Show(this,text,"Smart Encoder",MessageBoxButton.OK,MessageBoxImage.Warning);}
    bool Yes(string text)=>MessageBox.Show(this,text,"Smart Encoder",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    async Task Busy(string title,Func<CancellationToken,Task> run){
        if(op!=null)return;
        using var cts=op=new CancellationTokenSource();Options.IsEnabled=false;Start.Content="Abbrechen";Progress.IsIndeterminate=true;Progress.Value=0;StatusLine.Text=title;
        try{await run(cts.Token);}
        catch(OperationCanceledException){StatusLine.Text=cts.IsCancellationRequested?"Abgebrochen. Bereits fertige Dateien bleiben erhalten.":"Zeitüberschreitung. Bitte Verbindung und lokale Werkzeuge prüfen.";}
        catch(Exception e){ShowError(e.Message);}
        finally{op=null;Options.IsEnabled=true;Start.Content="MP4 exportieren …";Progress.IsIndeterminate=false;}
    }
    async Task Prepare(CancellationToken ct){
        tools??=await SmartTools.Locate(ct);
        if(film==null){StatusLine.Text="Rust-Bildanalyse der ausgewählten Abschnitte …";film=await tools.Analyze(project,ct);Refresh(true);}
    }
    async Task InitializeSmart()=>await Busy("Videowerkzeuge werden geprüft …",async ct=>{
        await Prepare(ct);StatusLine.Text=guided?"Die Filmlänge steht fest. Die Wunschzeit gilt nur für die Berechnung.":"Bereit. Einstellungen prüfen oder die ersten drei Sekunden testen.";
    });
    async Task<string> Detect(CancellationToken ct){
        var (w,h)=SizeChoice;var key=(K,w,h);
        if(!routes.TryGetValue(key,out var r)){
            StatusLine.Text=$"{SmartJob.Codecs[K]} wird mit {w} × {h} getestet …";
            r=await tools!.Detect(K,w,h,project.Fps,ct);routes[key]=r;
        }
        Route.Text=Label(r);return r;
    }
    internal void BeginTiming(bool trial){
        Eta.Text=trial?"Zeitprobe läuft …":"Export wird vorbereitet …";
        Eta.Foreground=BrushOf("#88C6F8");
    }
    internal void RunningTime(double elapsed,double part,bool trial){
        if(trial||elapsed<3||part<.02||part>=1||!double.IsFinite(part)){
            Eta.Text=part>=1?"Abschluss läuft …":trial?"Zeitprobe läuft …":"Restzeit wird ermittelt …";
            return;
        }
        double remaining=Math.Ceiling(elapsed*(1.0-part)/part);
        Eta.Text="Noch ca. "+Channel30.Stamp(Math.Max(1,remaining));
    }
    internal void EndTiming(bool complete,double elapsed){
        Eta.Text=complete?"Dauer "+Channel30.Stamp(elapsed):"Kein neuer Abschluss";
        Eta.Foreground=BrushOf(complete?"#67E4C9":"#88C6F8");
    }
    async Task Export(bool trial){
        await Busy("Export vorbereiten …",async ct=>{
            BeginTiming(trial);
            bool finished=false;
            try{
            await Prepare(ct);
            if(Mbit==0)throw new IOException("Bitte eine Bitrate von 1 bis 240 Mbit/s eingeben.");
            string engine=await Detect(ct);
            if(!trial&&engine.StartsWith("lib")&&!Yes("Für diese Auswahl arbeitet der Encoder auf der CPU. Der Export kann sehr lange dauern. Trotzdem starten?")){StatusLine.Text="Auswahl beibehalten.";return;}
            string path;
            if(trial)path=Path.Combine(Engine.Work25,"SaarOSS-Test-"+Guid.NewGuid().ToString("N")+".mp4");
            else{
                var dlg=new SaveFileDialog{InitialDirectory=folder,Title="Neue MP4 aus der Timeline speichern",Filter="MP4-Video|*.mp4",DefaultExt=".mp4",FileName=$"Schnitt-{DateTime.Now:yyyyMMdd-HHmmss}-{SmartJob.Codecs[K]}.mp4",OverwritePrompt=false};
                if(dlg.ShowDialog(this)!=true){StatusLine.Text="Kein Export gestartet.";return;}path=dlg.FileName;
            }
            var job=new SmartJob(tools!,SizeChoice,K,Mbit,Review.SelectedIndex,engine,trial?3:0);
            var clock=Stopwatch.StartNew();Progress.IsIndeterminate=false;
            await Editor.Direct(RenderProject,path,job,f=>{
                RunningTime(clock.Elapsed.TotalSeconds,f,trial);Progress.Value=f;StatusLine.Text=$"{job.Phase}   ·   {f:P0}   ·   {Channel30.Stamp(clock.Elapsed.TotalSeconds)}";
            },ct);
            clock.Stop();
            var ss=job.Score is double v?$"SSIM {v:F4} · {job.Compared:N0} Bilder":"Technik geprüft";
            if(trial){
                File.Delete(path);
                estimate=clock.Elapsed.TotalSeconds*seconds/Math.Min(seconds,3)*1.10+3;
                bool ok=estimate<=minutes[Budget.SelectedIndex]*60;
                Eta.Text=$"ca. {Channel30.Stamp(estimate.Value)}   ·   {(ok?"im Ziel":"über Ziel")}";
                Eta.Foreground=BrushOf(ok?"#67E4C9":"#FFD296");
                StatusLine.Text=$"Anfangsprobe · {ss}. Hochrechnung mit 10 % Reserve und 3 s Zuschlag. Andere Szenen können abweichen.";
            }else{
                outputLock?.Dispose();outputLock=null;OutputFile=path;uploaded=false;Audience.SelectedIndex=0;ShowFile.Visibility=Visibility.Visible;
                Upload.IsEnabled=job.Codec!=2;Upload.Content=job.Codec==2?"H.266 · nur lokale Ausgabe":"Letzte MP4 privat hochladen …";
                EndTiming(true,clock.Elapsed.TotalSeconds);
                StatusLine.Text=$"MP4 fertig   ·   {ss}   ·   {job.Frames:N0} Bilder   ·   {ReadableSize(new FileInfo(path).Length)}";
                outputLock=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(Target==0)Page(2);
            }
            finished=true;
            }finally{if(!finished)EndTiming(false,0);}
        });
    }
    async Task AskModel(){
        if(Models.SelectedItem is not string id){ShowError("Bitte zuerst mit einem geladenen Modell verbinden.");return;}
        if(film==null){ShowError("Für die KI bitte zuerst die Timeline testen.");return;}
        var times=LocalPick.ChapterTimes(Chapters.Text,seconds);
        var prompt=LocalPick.Prompt(project,film,SizeChoice,minutes[Budget.SelectedIndex],estimate,Topic.Text,Target,K,Mbit,times);
        if(!Yes("Diese Angaben an LM Studio auf diesem PC übergeben?\n\n"+prompt))return;
        Forget();
        await Busy("Das lokale Modell erstellt einen Vorschlag …",async ct=>{
            choice=await LocalPick.Get(id,prompt,SizeChoice.w,ct,null,times);
            Answer.Text=choice.Display;ApplyAI.IsEnabled=true;StatusLine.Text="Vorschlag bereit. Prüfe Titel und Beschreibung vor dem Übernehmen.";
        });
    }
    void Apply(){
        if(choice is not {} pick||!Yes("Codec, Qualitätsprofil, Bitrate, Titel, Beschreibung und ggf. Kapitelnamen durch diese Vorschläge ersetzen?\n\n"+pick.Display))return;
        filling=true;
        Codec.SelectedIndex=pick.K+1;Quality.SelectedIndex=pick.Q;Auto.IsChecked=false;Rate.Text=pick.Rate.ToString();
        VideoTitle.Text=pick.Title;Description.Text=pick.Body;
        if(pick.Chapters.Length>0)Chapters.Text=pick.Chapters;
        filling=false;Refresh(false);Page(0);
        StatusLine.Text="Übernommen. Bitte die neuen Einstellungen testen. Es wurde kein Export gestartet.";
    }
    string BodyText=>(Description.Text.Trim()+"\n\n"+Chapters.Text.Trim()).Trim();
    void SaveText(){
        try{
            var save=new SaveFileDialog{Title="Titel, Beschreibung und Kapitel als neue Datei speichern",FileName="YouTube-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",Filter="Text|*.txt",OverwritePrompt=false};
            if(save.ShowDialog(this)!=true)return;
            if(!Engine.Local(save.FileName))throw new IOException("Bitte einen lokalen Zielordner wählen.");
            using var writer=new StreamWriter(new FileStream(save.FileName,FileMode.CreateNew,FileAccess.Write),new UTF8Encoding(false));
            writer.WriteLine(VideoTitle.Text.Trim()+"\r\n\r\n"+BodyText);StatusLine.Text="Texte gespeichert.";
        }catch(Exception e){ShowError(e.Message);}
    }
    async Task Publish(){
        if(OutputFile==null||outputLock==null||uploaded)return;
        if(Audience.SelectedIndex<1){ShowError("Bitte zuerst die Zielgruppe auswählen.");return;}
        var problem=Channel30.Check(Chapters.Text,seconds);
        if(problem!=""){ShowError(problem);return;}
        var title=VideoTitle.Text.Trim();var body=BodyText;
        if(!YouTubeClient.Valid(title,body)){ShowError("Bitte Titel und Beschreibung prüfen. Titel mit 1–100 Zeichen, Beschreibung bis 5.000 UTF-8-Bytes und keine spitzen Klammern.");return;}
        var load=new OpenFileDialog{Title="Google OAuth-Client für Desktop-Apps auswählen",Filter="Desktop-Client|*.json"};
        if(load.ShowDialog(this)!=true)return;
        bool kids=Audience.SelectedIndex==2;
        if(!Yes($"Über Google anmelden und diese MP4 privat auf YouTube hochladen?\n\n{OutputFile}\n{title}\nZielgruppe · {(kids?"Für Kinder":"Nicht speziell für Kinder")}\n\nDie MP4, der Titel, die Beschreibung und Kapitel werden an Google übertragen. Im Browser bitte den richtigen Kanal wählen. Das Video bleibt privat."))return;
        await Busy("Google-Anmeldung im Browser abschließen …",async ct=>{
            var key=await YouTubeClient.Login(load.FileName,ct);
            if(!Yes($"Beim ausgewählten Google-Konto privat hochladen?\n\n{title}\n{Path.GetFileName(OutputFile)}")){StatusLine.Text="Kein Upload gestartet.";return;}
            Progress.IsIndeterminate=false;
            var id=await YouTubeClient.Send(key,outputLock,title,body,kids,new Progress<double>(f=>{if(op!=null){Progress.Value=f;StatusLine.Text=$"Privater Upload   ·   {f:P0}";}}),ct);
            uploaded=true;Upload.IsEnabled=false;
            StatusLine.Text="Privat hochgeladen. Die Verarbeitung erfolgt bei YouTube.";
            if(Yes("Das Video wurde privat hochgeladen. In YouTube Studio prüfen?"))Launch("https://studio.youtube.com/video/"+id+"/edit");
        });
    }
}

