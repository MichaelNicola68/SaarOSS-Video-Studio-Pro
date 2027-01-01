using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.ComponentModel;

namespace Studio;
public partial class AudioDesk:Window
{
    readonly Editor editor;
    readonly Project original;
    readonly AudioTrack[] tracks;
    readonly double cursor;
    CancellationTokenSource? job;
    bool filling;
    int mode;
    internal Project? Result;
    internal double Position;
    readonly List<CheckBox> choices=[];
    List<Passage> speech=[];
    List<Gap> gaps=[];
    int blocked;
    AudioTrack? Target=>SourceList.SelectedItem as AudioTrack;
    AudioTrack? BackgroundTrack=>Bed.SelectedItem as AudioTrack;
    static readonly int[] aims=[0,-16,-18,-20,-14],goals=[-14,-16,-18],depths=[15,25,40,55],thresholds=[-55,-48,-42,-36];
    static readonly double[] minimums=[.5,.8,1.2,2,3];
    static Brush Ink(string s)=>(Brush)new BrushConverter().ConvertFromString(s)!;
    static string Stamp(double seconds){
        var t=TimeSpan.FromMilliseconds(Math.Round(seconds*1000));
        return $"{(int)t.TotalMinutes:00}:{t.Seconds:00}.{t.Milliseconds:000}";
    }
    static void Show(UIElement e,bool on)=>e.Visibility=on?Visibility.Visible:Visibility.Collapsed;
    internal AudioDesk(Editor owner,Project project,AudioTrack[] sources,double at){
        Owner=editor=owner;original=project;tracks=sources;cursor=at;
        InitializeComponent();
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-20);
        foreach(var type in new[]{typeof(Button),typeof(Slider),typeof(CheckBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})Resources[type]=owner.FindResource(type);
        Apply.Style=(Style)owner.FindResource("Accent");
        Analyze.Background=Ink("#23454D");Analyze.Foreground=Ink("#82F3DF");
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        void Set(ComboBox b,string[] entries,int index=0){b.ItemsSource=entries;b.SelectedIndex=index;}
        Set(Noise,["Aus","Sanft  ·  6 dB","Mittel  ·  10 dB","Stark  ·  16 dB"]);
        Set(Aim,["Pegel beibehalten","Sprache  ·  −16 LUFS","Ausgewogen  ·  −18 LUFS","Leise  ·  −20 LUFS","Kräftig  ·  −14 LUFS"],1);
        Set(Depth,depths.Select(v=>v+" %").ToArray(),1);
        Set(Threshold,thresholds.Select(v=>v+" dBFS").ToArray(),1);
        Set(Minimum,minimums.Select(v=>v.ToString("0.#")+" s").ToArray(),1);
        Set(Loud,["YouTube  ·  −14 LUFS","Sprache  ·  −16 LUFS","Mehr Dynamik  ·  −18 LUFS"]);
        Set(Ceiling,["−1 dBTP","−2 dBTP","−3 dBTP"],1);
        Set(Lang,Editor.HasWhisper?["Deutsch","Englisch","Automatisch"]:["Deutsch"]);
        foreach(var b in new[]{Noise,Aim,Depth,Threshold,Minimum,Loud,Ceiling,Lang,SourceList,Bed})b.SelectionChanged+=Edited;
        Voice.Click+=Edited;InitEq();Init26();
        editor.GuideTips(this);SelectMode(0);
    }
    void Page(object sender,RoutedEventArgs e)=>SelectMode(int.Parse((string)((Button)sender).Tag));
    internal void SelectMode(int m){
        if(job!=null)return;
        filling=true;mode=m;
        int n=0;
        foreach(Button b in Modes.Children){
            bool active=n++==mode;b.Background=Ink(active?"#1D4949":"#202939");b.Foreground=Ink(active?"#85F6E2":"#C9D8F0");
        }
        Show(Game26,m==4);Show(EqPanel,m==0);Show(Solo,m==0);Show(Clean,m==0);Show(Lower,m==1);Show(Cut,m==2);Show(Final,m==3);Show(SourceTitle,m!=3);Show(SourceList,m!=3);
        Heading.Text=m switch{0=>"Ton und Stimme",1=>"Kommentar und Hintergrund",2=>"Stille auf V1",4=>"Spielton und Kommentar",_=>"Master anpassen"};
        SourceTitle.Text=m switch{0=>"Clip oder Zusatzspur",1 or 4=>"Kommentarspur",_=>"Clip mit Originalton"};
        Analyze.Content=m switch{0=>"Spur analysieren",1=>"Sprache erkennen",2=>"Pausen suchen",4=>"Mix prüfen",_=>"Mischung messen"};
        Hint.Text=m switch{
            0=>"Der Assistent misst die einzelne Quelle vor den Gruppenreglern. Filter wirken nur auf diese Quelle. Für eine sofortige Hörprobe „Pegel beibehalten“ wählen. Sonst erst analysieren.",
            1=>"Lokale Spracherkennung. Bei einem Kommentar wird die zweite Spur sanft abgesenkt. Beide Signale müssen auf getrennten Spuren liegen.",
            2=>"Ein Schnitt entfernt auch das Bild. Bereiche mit Zusatzspuren oder Untertiteln bleiben geschützt. Spätere Inhalte rücken mit.",
            4=>"Die Analyse läuft lokal. Während deines Kommentars wird der Originalton auf V1 leiser, auch über Schnitte hinweg.",
            _=>"Wähle das Ziel nach dem Abmischen. Wenn Spitzen zu laut wären, hat die Reserve Vorrang. Der Master-Regler bleibt frei verstellbar."};
        SourceList.ItemsSource=m switch{4=>tracks.Where(t=>t.Id>=0).OrderByDescending(t=>original.Lanes[t.Id].Name.Contains("Mikro",StringComparison.OrdinalIgnoreCase)).ToArray(),1=>tracks.OrderBy(t=>t.Id>=0?0:1).ToArray(),2=>tracks.Where(t=>t.Id<0).ToArray(),_=>tracks};
        SourceList.SelectedIndex=SourceList.Items.Count==0?-1:0;LoadTrack();filling=false;
        Setup.ScrollToTop();ClearReview();
    }
    void LoadTrack(){
        if(Target is not {} t)return;
        LoadBands(t.Profile.Eq??new());Noise.SelectedIndex=t.Profile.Noise;Voice.IsChecked=t.Profile.Clarity;
        Bed.ItemsSource=tracks.Where(a=>a.Id!=t.Id).OrderBy(a=>a.At<t.End&&a.End>t.At?0:1).ToArray();
        Bed.SelectedIndex=Bed.Items.Count==0?-1:0;
        SourceList.ToolTip=t.Name;
    }
    void Edited(object sender,RoutedEventArgs e){
        if(filling||job!=null)return;
        if(sender==SourceList){filling=true;LoadTrack();filling=false;}
        ClearReview();
    }
    void InvalidateResult(){Result=null;Apply.IsEnabled=false;AB.IsEnabled=false;}
    void ClearReview(){
        InvalidateResult();Position=cursor;choices.Clear();Findings.Children.Clear();Show(Choose,false);
        speech=[];gaps=[];blocked=0;Review.ScrollToTop();Bar.Value=0;
        if(mode==4){Ready26();return;}
        bool valid=mode==3||Target!=null&&(mode!=1||BackgroundTrack!=null);
        Analyze.IsEnabled=valid;
        Reset.Content=mode==3?"Master-Korrektur entfernen":mode==1?"Absenkung entfernen":Target?.Profile.Dip!=null?"Alle Audioeffekte inkl. Absenkung entfernen":"Filter und Pegelkorrektur entfernen";
        Show(Reset,valid&&(mode switch{0=>Target!.Source.Level?.Fx!=null,1=>BackgroundTrack!.Profile.Dip!=null,3=>original.FinishDb!=0,_=>false}));
        Summary.Text=valid?"Bereit für die Analyse":mode==1?"Eine zweite Tonquelle fehlt":"Kein verbundener V1-Ton";
        Detail.Text=!valid?(mode==1?"Füge unter »Audio« einen separaten Kommentar oder Hintergrund hinzu.":"Wähle einen V1-Clip mit verbundenem Originalton.") : mode switch{
            0=>"Die Messung zeigt die durchschnittlich wahrgenommene Lautheit in LUFS und die höchste Spitze in dBTP. Beginne bei Rauschen mit »Sanft« und vergleiche die Stimme vor und nach der Bearbeitung.",
            1=>"Prüfe die erkannten Zeiten. Häkchen bestimmen, wann der Hintergrund leiser wird. Eine vorhandene automatische Absenkung auf dieser Quelle wird ersetzt. Manuelle Punkte bleiben erhalten.",
            2=>"Die Suche wertet den Originalton vor Filtern aus. Nur innere Pausen werden vorgeschlagen. An beiden Seiten bleiben mindestens 160 ms stehen. Wähle die zu entfernenden Stellen einzeln aus.",
            _=>"Gemessen wird die gesamte Mischung einschließlich aller hörbaren Clips, Übergänge, Einblendungen und Lautstärkekurven. −14 LUFS ist ein Arbeitswert für dein Video. Es wird nichts hochgeladen."};
        if(valid&&mode==0&&Target!.Profile.TrimDb!=0)Detail.Text+=$"\n\nAktuelle Pegelkorrektur   {Target.Profile.TrimDb:+0.0;-0.0} dB";
        if(valid&&mode==0&&Target!.Profile.Dip!=null)Detail.Text+="\n\nDiese Quelle hat eine automatische Absenkung. In der Zeitleiste ist sie als gestrichelte Linie sichtbar.";
        if(valid&&mode==3&&original.FinishDb!=0)Detail.Text+=$"\n\nAktuelle Master-Korrektur   {original.FinishDb:+0.0;-0.0} dB";
        Status.Text="Dein Projekt bleibt bis zur Übernahme unverändert.";ListenAt.Text="Hörvergleich   ·   bis zu 10 Sekunden";
        DirectProposal();
    }
    void Propose(Project p,double at){
        Position=Math.Clamp(at,0,Math.Max(0,Engine.Length(p)-.1));
        Result=p;Apply.IsEnabled=AB.IsEnabled=job==null;
        ListenAt.Text="Hörvergleich ab "+Stamp(Position)+"   ·   bis zu 10 Sekunden";
        Status.Text="Vorschlag prüfen und mit Übernehmen bestätigen.";
    }
    void ResetFx(object sender,RoutedEventArgs e){
        ClearReview();
        var t=mode==1?BackgroundTrack:Target;
        var p=mode==3?original with{FinishDb=0}:t!.Apply(original,mode==1?t.Profile with{Dip=null}:new SoundProfile());
        Summary.Text=(string)Reset.Content;Detail.Text="Deine manuellen Regler, Stummschaltungen und Lautstärkepunkte bleiben erhalten.";
        Propose(p,mode==3?cursor:t!.At);
    }
    void SetBusy(bool active){
        Setup.IsEnabled=Modes.IsEnabled=Review.IsEnabled=Choose.IsEnabled=!active;
        Analyze.IsEnabled=!active;Cancel.Content=active?"Stoppen":"Schließen";
        Apply.IsEnabled=AB.IsEnabled=!active&&Result!=null;
        Bar.IsIndeterminate=active;
    }
    async Task Execute(Func<CancellationToken,Task> run,string label){
        if(job!=null)return;
        job=new();SetBusy(true);Status.Text=label;
        try{await run(job.Token);}
        catch(Exception ex){
            Status.Text=job.IsCancellationRequested?"Abgebrochen. Dein Projekt ist unverändert.":ex.Message.Split('\n')[0][..Math.Min(135,ex.Message.Split('\n')[0].Length)];
            if(Result==null){Summary.Text="Keine Änderung";Detail.Text=Status.Text;}
        }
        finally{job.Dispose();job=null;SetBusy(false);}
    }
    async void RunScan(object sender,RoutedEventArgs e)=>await Scan();
    internal async Task Scan(){
        if(job!=null||!Analyze.IsEnabled)return;
        ClearReview();InvalidateResult();Summary.Text="Analyse läuft …";Detail.Text="Du kannst die Analyse jederzeit mit Esc stoppen.";
        await Execute(async ct=>{
            void Update(double fraction,string text){
                if(job?.Token!=ct)return;
                Bar.IsIndeterminate=fraction<=0;Bar.Value=Math.Clamp(fraction,0,1)*100;Status.Text=text;
            }
            var progress=new Progress<double>(v=>Update(v,"Ton wird gemessen …"));
            var t=Target!;
            if(mode==4){await Mix26(Update,ct);return;}
            if(mode==0||mode==3){
                int goal=mode==0?aims[Aim.SelectedIndex]:goals[Loud.SelectedIndex];
                double cap=mode==0?-2:-1-Ceiling.SelectedIndex;
                if(mode==0&&t.Silent)throw new IOException("Hebe die Stummschaltung auf und stelle den Regler über 0 %.");
                var fx=mode==0?Settings(t):null;
                var p=mode==0?t.Apply(original,fx!):original;
                var input=mode==0?t.Solo(p):p;
                var measured=await Task.Run(()=>Editor.ScanMix(input,progress,ct),ct);
                ct.ThrowIfCancellationRequested();
                double old=mode==0?fx!.TrimDb:original.FinishDb;
                double change=goal==0?0:Math.Clamp(measured.Adjust(goal,cap),-48-old,18-old);
                double gain=Math.Round(old+change,1);
                var next=mode==0?t.Apply(p,fx! with{TrimDb=gain}):p with{FinishDb=gain};
                Summary.Text=mode==0?"Messung der gewählten Quelle":"Messung des gesamten Projekts";
                MeterCard(mode==0?"NACH DEN GEWÄHLTEN FILTERN":"AKTUELLE MISCHUNG",measured,false);
                MeterCard("VORSCHLAG  ·  BERECHNET",new(measured.Integrated+change,measured.Peak+change),true);
                Detail.Text=$"Pegeländerung   {change:+0.0;-0.0;0.0} dB\nKorrektur gesamt   {gain:+0.0;-0.0;0.0} dB";
                if(goal!=0&&Math.Abs(measured.Integrated+change-goal)>.15)Detail.Text+="\n\nDie Spitzenreserve oder die Verstärkungsgrenze begrenzt die Anpassung.";
                if(mode==3)Detail.Text+="\n\nNach Änderungen am Mix erneut messen.";
                if(mode==0&&fx!.Noise>0)Detail.Text+="\n\nBei metallischem Klang den Filter schwächer einstellen.";
                Propose(next,mode==3?cursor:cursor>=t.At&&cursor<t.End-.5?cursor:t.At);
                if(mode==3?gain==old:(fx! with{TrimDb=gain})==t.Profile){InvalidateResult();Status.Text="Die Einstellungen entsprechen bereits dem Vorschlag.";}
            }else if(mode==1){
                if((t.Id<0||BackgroundTrack!.Id<0)&&(original.MainMuted||original.MainGain==0)||BackgroundTrack!.Silent)
                    throw new IOException("Schalte beide Quellen und ihre Gruppenregler hörbar.");
                speech=await editor.Speaking(t,BackgroundTrack!,Lang.SelectedIndex,Update,ct);
                ct.ThrowIfCancellationRequested();ListChoices();
            }else{
                var threshold=thresholds[Threshold.SelectedIndex];var min=minimums[Minimum.SelectedIndex];
                var raw=await Task.Run(()=>Editor.DetectPauses(t,threshold,min,progress,ct),ct);
                ct.ThrowIfCancellationRequested();
                (gaps,blocked)=Editor.SafePauses(original,t,raw);ListChoices();
            }
            Bar.Value=100;
        },"Ton wird lokal untersucht …");
    }
    void MeterCard(string label,Loudness value,bool next){
        var box=new StackPanel();
        box.Children.Add(new TextBlock{Text=label,FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=Ink(next?"#75EAD6":"#ADBEDA")});
        box.Children.Add(new TextBlock{Text=value.Label,FontSize=19,FontWeight=FontWeights.SemiBold,Foreground=Ink("#EFF6FF"),Margin=new Thickness(0,5,0,8)});
        var bar=new Grid{Height=5,Background=Ink("#0A111C")};
        var amount=Math.Clamp((value.Integrated+45)/45,.001,1);
        bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new(amount,GridUnitType.Star)});
        bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new(1-amount,GridUnitType.Star)});
        bar.Children.Add(new Border{Background=Ink(next?"#65DFCA":"#9AABF4")});box.Children.Add(bar);
        var card=new Border{Child=box,Padding=new Thickness(13),Background=Ink(next?"#163437":"#222D42"),CornerRadius=new CornerRadius(7),Margin=new Thickness(0,3,0,7)};
        editor.GuideTip(card,"Der Balken zeigt die Lautheit von −45 bis 0 LUFS. dBTP bezeichnet den geschätzten Spitzenpegel zwischen den Abtastwerten.");
        Findings.Children.Add(card);
    }
    void ListChoices(){
        int count=mode==1?speech.Count:gaps.Count;
        Show(Choose,count>0);
        for(int i=0;i<Math.Min(500,count);i++){
            double a=mode==1?speech[i].Start:gaps[i].At,b=mode==1?speech[i].End:a+gaps[i].End-gaps[i].Start;
            var box=new CheckBox{Content=$"{Stamp(a)}   –   {Stamp(b)}      ·      {b-a:0.00} s",IsChecked=mode==1&&i<64,Margin=new Thickness(4,8,2,8)};
            editor.GuideTip(box,mode==1?"Während dieses Abschnitts den Hintergrund absenken.":"Bild und Ton in diesem Abschnitt herausschneiden.");
            box.Click+=(_,_)=>ReviewSelection();choices.Add(box);Findings.Children.Add(box);
        }
        ReviewSelection();
    }
    void Pick(object sender,RoutedEventArgs e){foreach(var c in choices)c.IsChecked=(string)((Button)sender).Tag=="1";ReviewSelection();}
    internal void ReviewSelection(){
        InvalidateResult();
        var chosen=Enumerable.Range(0,choices.Count).Where(i=>choices[i].IsChecked==true).ToArray();
        int n=chosen.Length;
        Summary.Text=choices.Count==1?(n==1?"Ein Bereich ausgewählt":"Ein Bereich gefunden"):$"{n} von {choices.Count} Bereichen ausgewählt";
        Detail.Text=mode==1?"Die Hintergrundspur wird vor dem Kommentar in 180 ms leiser und danach in 450 ms wieder lauter.":$"{blocked} geschützte oder zu kurze Bereiche übersprungen. Der Schnitt entfernt Bild und Ton.";
        if(speech.Count+gaps.Count>500)Detail.Text+=" Nur die ersten 500 Vorschläge sind sichtbar.";
        if(n==0){Status.Text=choices.Count>0?"Wähle mindestens einen Bereich.":mode==1?"Keine überlappende Sprache erkannt.":"Keine geeignete Pause gefunden.";return;}
        try{
            if(mode==1){
                var bed=BackgroundTrack!;
                var dip=Editor.LowerAt(bed,chosen.Select(i=>speech[i]),depths[Depth.SelectedIndex]);
                Propose(bed.Apply(original,bed.Profile with{Dip=dip}),Math.Max(0,speech[chosen[0]].Start-1));
            }else{
                if(n>60)throw new IOException("Pro Durchgang höchstens 60 Schnitte wählen.");
                var plan=CutPlanner.Make(original,new Request(),chosen.Select(i=>gaps[i]),false);
                if(plan.Cuts!=n)throw new IOException("Ein Schnitt ist zu dicht am Rand. Wähle weniger Pausen.");
                Detail.Text+=$"\n\nDas Video wird um {Engine.Length(original)-Engine.Length(plan.Next):0.00} s kürzer.";
                Propose(plan.Next,Math.Max(0,gaps[chosen[0]].At-1));
            }
        }catch(Exception e){Status.Text=e.Message;}
    }
    async void Audition(object sender,RoutedEventArgs e){
        if(Result==null||job!=null)return;
        bool before=(string)((Button)sender).Tag=="0";
        var p=before?original:Result;
        double pos=Position;
        if(mode==0&&Solo.IsChecked==true&&Target is {} solo){p=solo.Solo(p);pos=Math.Max(0,pos-solo.At);}
        await Execute(async ct=>{await Task.Run(()=>Editor.ListenBack(p,pos,ct),ct);Status.Text="Hörvergleich beendet.";},before?"Wiedergabe vor der Änderung …":"Wiedergabe mit Vorschlag …");
    }
    void Accept(object s,RoutedEventArgs e){if(Result!=null&&job==null)DialogResult=true;}
    void CancelClick(object s,RoutedEventArgs e){if(job!=null)job.Cancel();else Close();}
    void ClosingDialog(object? s,CancelEventArgs e){if(job!=null){e.Cancel=true;job.Cancel();}}
    void Keyed(object s,KeyEventArgs e){if(e.Key==Key.Escape){e.Handled=true;CancelClick(s,e);}}
}
