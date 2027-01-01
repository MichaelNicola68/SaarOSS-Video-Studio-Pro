using System.Windows;
using System.Windows.Controls;
using System.ComponentModel;
using System.Windows.Input;
namespace Studio;

internal sealed class ReviewLine(Subtitle line,Action change):INotifyPropertyChanged {
    public event PropertyChangedEventHandler? PropertyChanged;
    public string From=>Stamp(line.From);
    public string To=>Stamp(line.To);
    static string Stamp(double sec){
        var t=TimeSpan.FromMilliseconds(Math.Round(sec*1000));
        return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds:000}";
    }
    bool keep=true;
    string words=line.Text;
    public bool Keep{get=>keep;set{if(keep==value)return;keep=value;PropertyChanged?.Invoke(this,new(nameof(Keep)));change();}}
    public string Words{get=>words;set{if(value==words)return;words=value;PropertyChanged?.Invoke(this,new(nameof(Words)));change();}}
    public Subtitle Result=>line with{Text=words.Trim().ReplaceLineEndings(" ")};
}
public partial class SpeechDialog:Window {
    readonly Editor editor;
    readonly Project project;
    readonly int selected;
    CancellationTokenSource? run;
    bool batching;
    internal ReviewLine[] Results=[];
    internal Subtitle[] Chosen=[];
    internal string TrackLanguage="deu";
    internal SpeechDialog(Editor owner,Project p,int index){
        Owner=editor=owner;project=p;selected=index;
        InitializeComponent();
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-20);
        foreach(var type in new[]{typeof(Button),typeof(TextBox),typeof(CheckBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})Resources[type]=owner.FindResource(type);
        Start.Style=Apply.Style=(Style)owner.FindResource("Accent");
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        owner.GuideTips(this);
        Model.Text=Editor.HasWhisper?"Whisper Base   /   CPU":"Windows   /   Deutsch";
        int n=p.Clips.Count(c=>c.Media.Audio);
        bool has=p.Clips[index].Media.Audio;
        Scope.ItemsSource=new[]{has?$"Ausgewählter Clip  ·  Nr. {index+1}":$"Clip {index+1}  ·  ohne Ton",$"Gesamte Hauptspur  ·  {n} mit Ton"};
        Scope.SelectedIndex=has?0:1;
        Lang.ItemsSource=Editor.HasWhisper?new[]{"Deutsch","Englisch","Automatisch"}:new[]{"Deutsch"};
        Lang.SelectedIndex=0;
        UpdateCount();
    }
    void Changed(object sender,SelectionChangedEventArgs e){
        if(!IsInitialized||run!=null)return;
        Start.IsEnabled=Scope.SelectedIndex==1||project.Clips[selected].Media.Audio;
        if(!Start.IsEnabled)Status.Text="Dieser Clip hat keine Tonspur. Wähle die gesamte Hauptspur.";
        else Status.Text=Results.Length>0?"Die Einstellungen gelten erst nach einer neuen Erkennung.":$"{project.Subs.Length} vorhandene Untertitel   ·   Zeitliche Überschneidungen werden übersprungen.";
    }
    void UpdateCount(){
        if(batching)return;
        int n=Results.Count(r=>r.Keep);
        bool empty=Results.Any(r=>r.Keep&&string.IsNullOrWhiteSpace(r.Words));
        bool many=n+project.Subs.Length>10000;
        Count.Text=empty?"Leere Texte korrigieren oder abwählen":many?"Maximal 10.000 Untertitel im Projekt":$"{n} von {Results.Length} ausgewählt";
        Selection.IsEnabled=Results.Length>0&&run==null;
        Apply.IsEnabled=n>0&&!empty&&!many&&run==null;
        Empty.Visibility=Results.Length==0?Visibility.Visible:Visibility.Collapsed;
    }
    void Pick(object sender,RoutedEventArgs e){
        batching=true;
        foreach(var row in Results)row.Keep=((Button)sender).Tag as string=="1";
        batching=false;UpdateCount();
    }
    async void Analyze(object sender,RoutedEventArgs e){
        if(Results.Length>0&&MessageBox.Show(this,"Die neue Erkennung ersetzt deine bisherigen Vorschläge und Korrekturen in dieser Vorschau. Fortfahren?","Erneut erkennen",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        await Scan();
    }
    internal async Task Scan(){
        if(run!=null||!Start.IsEnabled)return;
        Status.ToolTip=null;run=new();Setup.IsEnabled=false;CancelBtn.Content="Abbrechen";
        var token=run.Token;
        var previous=Results;
        Results=[];Rows.ItemsSource=null;UpdateCount();
        Bar.Visibility=Visibility.Visible;Bar.IsIndeterminate=true;
        Message.Text="Aufnahme wird analysiert";
        Status.Text="Die Erkennung läuft lokal. Mit Esc kannst du sie abbrechen.";
        try{
            var report=await editor.Listen(project,Scope.SelectedIndex==0?selected:-1,Lang.SelectedIndex,(val,label)=>{
                Hint.Text=label;Bar.IsIndeterminate=val==0;Bar.Value=val*100;
            },token);
            token.ThrowIfCancellationRequested();
            TrackLanguage=Lang.SelectedIndex switch{1=>"eng",2=>"und",_=>"deu"};
            Results=report.Lines.Select(x=>new ReviewLine(x,UpdateCount)).ToArray();
            Message.Text="Keine neuen Untertitel";
            Hint.Text=report.Conflicts>0?"Vorhandene Untertitel decken die erkannten Stellen bereits ab.":"Prüfe, ob die erste Tonspur Sprache enthält und die passende Sprache ausgewählt ist.";
            Status.Text=$"Vorschläge  {report.Lines.Length}    ·    Überschneidungen  {report.Conflicts}    ·    Clips ohne Tonspur  {report.NoAudio}    ·    Stille Abschnitte  {report.Silent}";
        }catch(OperationCanceledException){
            Results=previous;Message.Text="Erkennung abgebrochen";Hint.Text="Du kannst die Erkennung erneut starten.";Status.Text="Das Projekt bleibt unverändert.";
        }catch(Exception ex){
            Results=previous;Message.Text="Erkennung nicht möglich";Hint.Text="Prüfe die Quelldatei und den Ordner Werkzeuge.";
            Status.Text=ex.Message[..Math.Min(270,ex.Message.Length)];
            Status.ToolTip=ex.Message;
        }finally{
            run.Dispose();run=null;CancelBtn.Content="Schließen";Setup.IsEnabled=true;Bar.Visibility=Visibility.Collapsed;
            Rows.ItemsSource=Results;UpdateCount();
        }
    }
    void Accept(object sender,RoutedEventArgs e){
        if(!Apply.IsEnabled)return;
        Chosen=Results.Where(r=>r.Keep).Select(r=>r.Result).ToArray();
        DialogResult=true;
    }
    void Keyed(object sender,KeyEventArgs e){
        if(e.Key==Key.Escape){e.Handled=true;Cancel(sender,e);}
    }
    void Cancel(object sender,RoutedEventArgs e){if(run==null)Close();else run.Cancel();}
    void ClosingDialog(object? sender,CancelEventArgs e){if(run!=null){e.Cancel=true;run.Cancel();}}
}
