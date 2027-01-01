using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Rectangle=System.Windows.Shapes.Rectangle;
using Microsoft.Win32;
using static System.Math;
namespace Studio;

internal static class GuideCut {
    internal static Project Original(Source m){
        if(!double.IsFinite(m.Duration)||m.Duration<.5||m.Width<2||m.Height<2)
            throw new IOException("Bitte ein Video mit mindestens einer halben Sekunde Länge wählen.");
        return new([new(m,0,m.Duration)],Fps:m.Rate22>45?60:30);
    }
    // Only operate on a fresh single recording. Never replace the open timeline.
    internal static Project? Select(Project raw,Scene23[] scenes,int limit,int intro,bool context){
        if(raw.Clips.Length!=1||limit<=0||intro<0)throw new ArgumentException("Einzelaufnahme und Filmlänge prüfen.");
        var c=raw.Clips[0];int fps=raw.Fps;
        var hits=scenes.Where(x=>x.Highlight&&!x.Blocked&&x.Gap.Index==0&&x.Gap.End-Max(c.Start+intro,x.Gap.Start)>=.5)
            .Select(x=>x with{Gap=x.Gap with{Start=Max(c.Start+intro,x.Gap.Start)}}).OrderByDescending(x=>x.Score).ToArray();
        if(hits.Length==0)return null;
        if(!context)return Movie24.Build(raw,hits,limit,0,0);
        // Keep neighbouring action around the strongest hits. Subtract occupied
        // ranges before choosing the next interval. All bounds are frame numbers.
        int last=(int)Floor(c.Length*fps),left=limit*fps;
        int span=(limit>=300?40:20)*fps;
        var free=new List<(int A,int B)>{(intro*fps,last)};
        var parts=new List<(int A,int B)>();
        void Reserve(int a,int b){
            var old=free.ToArray();free.Clear();
            foreach(var r in old){
                if(b<=r.A||a>=r.B){free.Add(r);continue;}
                if(a>r.A)free.Add((r.A,a));
                if(b<r.B)free.Add((b,r.B));
            }
        }
        foreach(var x in scenes.Where(x=>x.Blocked&&x.Gap.Index==0))
            Reserve((int)Floor((x.Gap.Start-c.Start)*fps),(int)Ceiling((x.Gap.End-c.Start)*fps));
        foreach(var hit in hits){
            if(left<fps||parts.Count>=20)break;
            int center=(int)Round(((hit.Gap.Start+hit.Gap.End)/2-c.Start)*fps);
            var (lo,hi)=free.FirstOrDefault(r=>center>=r.A&&center<r.B);
            int take=Min(left,Min(span,hi-lo));if(take<fps)continue;
            int start=Clamp(center-take/2,lo,hi-take);
            Reserve(start,start+take);parts.Add((start,start+take));left-=take;
        }
        if(parts.Count==0)return null;
        List<Clip> cuts=[];
        foreach(var (a,b) in parts.OrderBy(x=>x.A)){
            double start=c.Start+(double)a/fps,end=c.Start+(double)b/fps;
            if(cuts.Count>0&&Abs(cuts[^1].End-start)<.00001)cuts[^1]=cuts[^1] with{End=end};
            else cuts.Add(c with{Start=start,End=end});
        }
        return raw with{Clips=cuts.ToArray()};
    }
}

public partial class Editor {
    async void GuideClick(object sender,RoutedEventArgs e){
        if(busy)return;
        try{
            Pause();ReturnToEdit();StopDemo();
            var dialog=new Guided(this,Current?.Media,Current==null?null:state);
            if(dialog.ShowDialog()!=true)return;
            if(dialog.DirectExport){OpenSmart(true);return;}
            if(dialog.Draft is not {} p)return;
            var old=state;
            await Draft24(p,"Highlight-Entwurf");
            if(!ReferenceEquals(old,state))
                Note("Entwurf prüfen und speichern. Dann „Geführter Einstieg“ → „Zum Smart Encoder“ für Schritt 4.");
        }catch(Exception err){Error(err);}
    }
}

public partial class Guided:Window{
    readonly StackPanel[] pages;
    readonly int[] limits=[60,180,300,600];
    readonly int[] starts=[0,15,30,60,90];
    internal Project? Draft {get;private set;}
    internal bool DirectExport {get;private set;}
    readonly Source? selectedMedia;
    Project? raw;
    Scene23[] hits=[];
    int page;
    CancellationTokenSource? op;
    static Brush Ink(string x)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(x));
    internal Guided(Editor owner,Source? media,Project? current){
        Owner=owner;InitializeComponent();selectedMedia=media;
        Width=Min(Width,SystemParameters.WorkArea.Width-18);Height=Min(Height,SystemParameters.WorkArea.Height-20);
        foreach(var type in new[]{typeof(Button),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})
            Resources[type]=owner.FindResource(type);
        Go.Style=(Style)owner.FindResource("Accent");
        pages=[PickPage,ScanPage,CutPage];
        foreach(var label in new[]{"01   Aufnahme","02   Highlights","03   Schnitt","04   Smart Encoder","05   YouTube"})
            Steps.Children.Add(new Border{CornerRadius=new(7),Margin=new(3,0,3,0),Padding=new(4,9,4,9),
                Child=new TextBlock{Text=label,TextAlignment=TextAlignment.Center,FontWeight=FontWeights.SemiBold,FontSize=13}});
        void Setup(ComboBox box,string[] values,int index){box.ItemsSource=values;box.SelectedIndex=index;}
        Setup(Profile,Game27.Profiles.Select(x=>x.Name).ToArray(),0);
        Setup(LengthChoice,["1 Minute","3 Minuten","5 Minuten","10 Minuten"],3);
        Setup(StyleChoice,["Mit Spielverlauf","Nur Highlights"],0);
        Setup(Intro,["Nichts","15 Sekunden","30 Sekunden","60 Sekunden","90 Sekunden"],0);
        BattleInit();
        foreach(var box in new[]{LengthChoice,StyleChoice,Intro,Before,After})box.SelectionChanged+=(_,_)=>{if(page==2)Plan();};
        Strip.SizeChanged+=(_,_)=>Draw();
        UseClip.Visibility=media==null?Visibility.Collapsed:Visibility.Visible;
        UseClip.Click+=async(_,_)=>{if(media!=null)await ReadOriginal(media.Path);};
        Browse.Click+=async(_,_)=>{
            var ask=new OpenFileDialog{Title="Eine Originalaufnahme auswählen",Filter="Video|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.m4v|Alle Dateien|*.*",CheckFileExists=true};
            if(ask.ShowDialog(this)==true)await ReadOriginal(ask.FileName);
        };
        if(current==null)ShortcutPanel.Visibility=Visibility.Collapsed;
        else Existing.Text=$"Aktuelle Timeline mit allen Spuren verwenden   ·   {Channel30.Stamp(Engine.Length(current))}   ·   {current.Fps} Bilder/s";
        DirectBtn.Style=(Style)owner.FindResource("Accent");
        DirectBtn.Click+=(_,_)=>{DirectExport=true;DialogResult=true;};
        Skip.Click+=(_,_)=>{if(raw!=null){Draft=raw;DialogResult=true;}};
        Back.Click+=(_,_)=>{if(page==0)Close();else ShowStep(page-1);};
        Go.Click+=async(_,_)=>{
            if(op!=null){op.Cancel();Notice.Text="Vorgang wird beendet …";return;}
            if(page==0&&raw==null)Browse.RaiseEvent(new(Button.ClickEvent));
            else if(page==0)ShowStep(1);
            else if(page==1)await Scan();
            else if(Draft!=null)DialogResult=true;
        };
        Closing+=(_,e)=>{if(op!=null){op.Cancel();e.Cancel=true;Notice.Text="Vorgang wird beendet …";}};
        PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape&&!new[]{Profile,LengthChoice,StyleChoice,Intro,Before,After}.Any(b=>b.IsDropDownOpen)){e.Handled=true;Close();}};
        FileTitle.Text="Noch keine Datei gewählt";
        FileInfo.Text="MP4, MKV, MOV, AVI, WebM und M4V";
        ShowStep(0);
    }
    internal void Choose(Source m){
        ShowStep(0);raw=GuideCut.Original(m);hits=[];Draft=null;BattleReset();
        FileTitle.Text=Path.GetFileName(m.Path);FileTitle.ToolTip=m.Path;
        FileInfo.Text=$"{Channel30.Stamp(m.Duration)}   ·   {m.Width} × {m.Height}   ·   Entwurf mit {raw.Fps} Bildern/s   ·   "+(m.Audio?"erste Tonspur":"ohne Ton");
        Profile.SelectedIndex=Max(0,Game27.Guess(raw));
        Intro.SelectedIndex=0;
        ShowStep(0);
    }
    async Task Run(string label,Func<CancellationToken,Task> action){
        if(op!=null)return;
        using var cts=op=new CancellationTokenSource();Panels.IsEnabled=false;Back.IsEnabled=false;
        Go.Content="Abbrechen";Go.IsDefault=false;Notice.Text=label;
        try{await action(cts.Token);}
        catch(OperationCanceledException){ShowStep(page);Notice.Text="Abgebrochen. Das offene Projekt bleibt erhalten.";}
        catch(Exception ex){ShowStep(page);Notice.Text=ex.Message;Notice.Foreground=Ink("#FFCD86");}
        finally{op=null;Panels.IsEnabled=true;Go.IsDefault=true;Back.IsEnabled=true;Buttons();}
    }
    async Task ReadOriginal(string path)=>await Run("Aufnahme wird gelesen …",async ct=>{
        var m=await Engine.Probe(path,ct);ct.ThrowIfCancellationRequested();Choose(m);
    });
    void Buttons(){
        Back.Content=page==0?"Schließen":"Zurück";
        Go.IsEnabled=page!=2||Draft!=null;
        Go.Content=page switch{0=>raw==null?"Aufnahme wählen …":"Weiter zu den Highlights  →",1=>"Analyse starten",_=>"Als Projekt öffnen"};
        Browse.Visibility=raw==null?Visibility.Collapsed:Visibility.Visible;
        Browse.Content="Andere Datei …";
        UseClip.Visibility=selectedMedia==null||string.Equals(selectedMedia.Path,raw?.Clips[0].Media.Path,StringComparison.OrdinalIgnoreCase)?Visibility.Collapsed:Visibility.Visible;
        UseClip.Content=raw==null?"Original des gewählten Clips verwenden":"Zum gewählten Clip zurück";
    }
    internal void ShowStep(int next){
        page=next;Scroll.ScrollToTop();Notice.Foreground=Ink("#C2D0E4");
        for(int i=0;i<pages.Length;i++)pages[i].Visibility=i==page?Visibility.Visible:Visibility.Collapsed;
        for(int i=0;i<Steps.Children.Count;i++){
            var b=(Border)Steps.Children[i];b.Background=Ink(i==page?"#1D504A":"#1A273C");
            ((TextBlock)b.Child).Foreground=Ink(i<=page?"#77EDD6":"#B4C4DD");
        }
        Notice.Text=page==0?"Ein neues Video beginnt mit der ganzen Datei. Bestehende Schnitte und zusätzliche Spuren bleiben im bisherigen Projekt.":"Die Bildanalyse läuft lokal. Es wird keine MP4 erstellt.";
        if(page==1&&raw!=null){
            BattleOptions();Meter.Value=0;ScanText.Text="Aufnahmedauer   ·   "+Channel30.Stamp(raw.Clips[0].Length);Percent.Text="0 %";
        }
        if(page==2)Plan();
        Buttons();
    }
    internal async Task Scan()=>await Run("Die lokale Suche läuft. Du kannst sie jederzeit abbrechen.",async ct=>{
        var source=raw!;hits=[];Draft=null;int profile=Profile.SelectedIndex;BattleReset();
        var progress=new Progress<(int Clip,double Position,double Fraction)>(p=>{
            if(op==null||op.Token!=ct||page!=1)return;
            Meter.Value=Clamp(p.Fraction,0,1);Percent.Text=Meter.Value.ToString("P0");
            ScanText.Text=Channel30.Stamp(p.Position)+" von "+Channel30.Stamp(source.Clips[0].Length)+" analysiert";
        });
        if(profile==2&&BattleMode.IsChecked==true){
            var result=await BattlePipe4.Scan(source,UseSound.IsChecked==true&&source.Clips[0].Media.Audio,progress,ct);
            ct.ThrowIfCancellationRequested();
            BattleResult(result.battle,result.scenes);return;
        }
        var report=await GameScan23.Scan(source,3,progress,ct,profile:profile);
        ct.ThrowIfCancellationRequested();
        ShowResult(report.Scenes);
    });
    internal void ShowResult(Scene23[] scenes){
        hits=scenes;
        if(battle==null&&!hits.Any(x=>x.Highlight&&!x.Blocked)){
            Meter.Value=1;Percent.Text="100 %";ScanText.Text="Keine eindeutigen Highlights gefunden.";
            Notice.Text="Anderes Spielprofil testen oder die ganze Aufnahme ohne Schnitt öffnen.";return;
        }
        ShowStep(2);
    }
    void Plan(){
        Draft=null;
        try{
            var input=raw!;var m=input.Clips[0].Media;
            Found.Text=hits.Count(x=>x.Highlight&&!x.Blocked)+" Highlights gefunden";
            EndLabel.Text=Channel30.Stamp(m.Duration);
            bool more=StyleChoice.SelectedIndex==0;
            bool fight=StyleChoice.SelectedIndex==2&&battle!=null;
            BattleTools.Visibility=BattleSummary.Visibility=fight?Visibility.Visible:Visibility.Collapsed;
            Draft=fight?FightPlan(input):GuideCut.Select(input,hits,limits[LengthChoice.SelectedIndex],starts[Intro.SelectedIndex],more);
            Stats.Text=Draft==null?"Keine passende Szene":$"{Channel30.Stamp(Engine.Length(Draft))}   ·   {Draft.Clips.Length} "+(Draft.Clips.Length==1?"Abschnitt":"Abschnitte")+$"   ·   {m.Width} × {m.Height}   ·   {input.Fps} Bilder/s";
            Hint.Text=Draft==null?"Lass am Anfang weniger aus oder wähle „Nur Highlights“.":more?
                "Die stärksten Treffer bekommen Vor- und Nachlauf. Auch ruhige Stellen können enthalten sein.":"Nur erkannte Action-Szenen in zeitlicher Reihenfolge. Die besten Treffer haben Vorrang.";
            Notice.Text=Draft?.Clips.Length>25?"Viele kurze Clips erhöhen den Speicherbedarf. Bei Problemen „Mit Spielverlauf“ wählen.":"Die Filmlänge ist eine Obergrenze. Das Video kann kürzer ausfallen.";
            if(fight)FightText();
        }catch(Exception ex){Notice.Text=ex.Message;Stats.Text="Bitte Auswahl prüfen.";Hint.Text="";}
        Draw();Buttons();
    }
    void Draw(){
        Strip.Children.Clear();if(Draft==null||raw==null||Strip.ActualWidth<=0)return;
        double scale=Strip.ActualWidth/raw.Clips[0].Length;
        foreach(var c in Draft.Clips){
            var rect=new Rectangle{Fill=Ink("#68E2C7"),RadiusX=2,RadiusY=2,Height=20,Width=Max(1,c.Length*scale-1),ToolTip=FightTip(c)};
            Canvas.SetLeft(rect,scale*c.Start);Canvas.SetTop(rect,2);Strip.Children.Add(rect);
        }
    }
}


