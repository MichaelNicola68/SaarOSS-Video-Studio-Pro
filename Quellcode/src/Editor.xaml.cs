using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using System.ComponentModel;

namespace Studio;
public partial class Editor : Window
{
    static string[] command=[];
    static bool Testing=>command.Contains("--test");
    [STAThread] public static int Main(string[] args){
        command=args;
        using var guard=new Mutex(true,Testing?@"Local\SaarOSSStudioTest":@"Local\SaarOSSVideoStudioPrivate04",out var first);
        if(!first){if(!Testing)MessageBox.Show("Das Video Studio ist bereits geöffnet.");return 3;}
        var app=new Application();
        AppDomain.CurrentDomain.ProcessExit+=(_,_)=>Grade21.Cleanup();
        try{return app.Run(new Editor());}catch(Exception e){if(Testing)File.WriteAllText("Fehler.txt",e.ToString());else MessageBox.Show(e.Message,"Video Studio");return 2;}
    }
    
    Clip[] Clips=>state.Clips;
    int index=-1;
    Clip? Current=>index>=0&&index<Clips.Length?Clips[index]:null;
    readonly List<(Project project,int pos)> undo=[],redo=[];
    readonly List<Source> media=[];
    readonly Dictionary<string,BitmapSource> images=new(StringComparer.OrdinalIgnoreCase);
    
    readonly DispatcherTimer saver=new(){Interval=TimeSpan.FromMilliseconds(900)};
    readonly string recovery=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SaarOSS","VideoStudio-0.4","Wiederherstellung.svs");
    readonly string cache;
    string? projectPath,rendered;
    bool sync=true,busy,playing,whole,dirty,quitting;
    double[] suggestions=[];
    CancellationTokenSource? job,stillJob;
    string Temp(string ext)=>Path.Combine(cache,Guid.NewGuid().ToString("N")+ext);
    static string Time(double t)=>TimeSpan.FromSeconds(Math.Max(0,t)).ToString(t>=3600?@"hh\:mm\:ss\.fff":@"mm\:ss\.fff");
    static string NameOf(Source s)=>Path.GetFileNameWithoutExtension(s.Path);
    void Note(string message){Status.Text=message;Status.ToolTip=message;}
    public Editor(){
        cache=Prepare25();InitializeComponent();Init21();
        void Size20(){ProductionTab19.Visibility=ActualWidth>=1340?Visibility.Visible:Visibility.Collapsed;EditTab20.Visibility=ActualWidth>=1460?Visibility.Visible:Visibility.Collapsed;}
        SizeChanged+=(_,_)=>Size20();Loaded+=(_,_)=>Size20();Deactivated+=(_,_)=>HidePeek20();InitHints();InitWorkspace();InitLaneButtons();InitResize();InitControls();InitMixer();playhead.PreviewMouseRightButtonUp+=LineDuration;
        Directory.CreateDirectory(cache);InitCatalog();
        Look.ItemsSource=Engine.Looks;Join.ItemsSource=Engine.Transitions;Format.ItemsSource=Engine.Formats;Frames.ItemsSource=new[]{"30 Bilder/s","60 Bilder/s"};
        saver.Tick+=async (_,_)=>await BackupRC();
        replayDelay.Tick+=(_,_)=>{
            if(Fade.IsMouseCaptureWithin)return;
            replayDelay.Stop();
            if(!busy&&!quitting&&!whole&&Current!=null&&!playing&&index>0)ReplayJoin();
        };
        if(Testing){Width=1510;Height=992;WindowState=WindowState.Normal;}
        else if(SystemParameters.WorkArea.Width<1480||SystemParameters.WorkArea.Height<940)WindowState=WindowState.Maximized;
        Loaded+=async (_,_)=>{
            Refresh();
            if(Testing){await Smoke();return;}
            await Init251();if(quitting)return;Start22();StorageWarning25();
            if(File.Exists(recovery)||File.Exists(recovery+".bak")){
                var answer=MessageBox.Show("Eine ungesicherte Sitzung wurde gefunden. Wiederherstellen? Bei Nein bleibt sie als separate Sicherung erhalten.","SaarOSS Video Studio",MessageBoxButton.YesNo,MessageBoxImage.Question);
                string copy=Path.Combine(Path.GetDirectoryName(recovery)!,"Sitzung-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..4]+".svs");
                try{
                    var prior=PreserveRC(recovery,copy);
                    if(answer==MessageBoxResult.Yes)await RecoverRC(prior);
                    else Note("Sitzung unter Sicherungen aufbewahrt.");
                }
                catch(Exception e){Error(e);}
            }
        };
    }
    void Error(Exception e){
        Note(e.Message);
        if(Testing)throw new Exception("Testfehler",e);
        MessageBox.Show(this,e.Message,"SaarOSS Video Studio",MessageBoxButton.OK,MessageBoxImage.Warning);
    }
    async Task Work(string label,Func<CancellationToken,Task> run){
        if(busy)return;
        Pause();busy=true;ShieldRC.IsEnabled=false;Body.IsEnabled=false;foreach(var w in floats)if(w!=null)w.IsEnabled=false;Abort.Visibility=Progress.Visibility=Visibility.Visible;Progress.Value=0;Progress.IsIndeterminate=true;
        Note(label);job=new();
        try{await run(job.Token);}
        catch(OperationCanceledException){Note("Vorgang abgebrochen oder Zeitlimit erreicht.");}
        catch(Exception ex){Error(ex);}
        finally{job.Dispose();job=null;busy=false;ShieldRC.IsEnabled=true;Body.IsEnabled=true;foreach(var w in floats)if(w!=null)w.IsEnabled=true;Abort.Visibility=Progress.Visibility=Visibility.Collapsed;}
    }
    void Cancel(object s,RoutedEventArgs e)=>job?.Cancel();
    void Changed(){
        bool first=!dirty;
        dirty=true;
        if(first){
            ShowTabs21();
            ProjectName.Text=(projectPath==null?"Unbenannt":Path.GetFileNameWithoutExtension(projectPath))+"  •";
        }
        ScheduleRC();
    }
    bool CanLeave(){
        if(!dirty||Testing)return true;
        var answer=MessageBox.Show(this,"Änderungen vor dem Verlassen speichern?","Aktuelles Projekt",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
        return answer==MessageBoxResult.No||answer==MessageBoxResult.Yes&&Save();
    }
    void ClosingApp(object? sender,CancelEventArgs e){
        if(busy){e.Cancel=true;Note("Zuerst den laufenden Vorgang abschließen oder abbrechen.");return;}
        if(!Leave21()||!CanLeave()){e.Cancel=true;return;}
        Stop22();StoreHeight21();quitting=true;DockAll16();stripJob?.Cancel();waveJob?.Cancel();Pause();saver.Stop();stillJob?.Cancel();
        if(!Testing){Engine.Clean(recovery);Engine.Clean(recovery+".bak");}
        try{foreach(var f in Directory.EnumerateFiles(cache))Engine.Clean(f);Directory.Delete(cache);}catch{}
    }
    bool Save(){
        var dlg=new SaveFileDialog{Title="Schnittprojekt speichern",Filter="SaarOSS Videoprojekt|*.svs",DefaultExt=".svs",FileName=projectPath==null?"Mein Schnitt.svs":Path.GetFileName(projectPath),OverwritePrompt=true};
        if(projectPath!=null)dlg.InitialDirectory=Path.GetDirectoryName(projectPath);else dlg.InitialDirectory=Options25.StartPath(Setup25.Project);
        if(dlg.ShowDialog(this)!=true)return false;
        try{
            Engine.Save(state,dlg.FileName,true);projectPath=dlg.FileName;dirty=false;ResetRC("Gespeichert");
            Engine.Clean(recovery);Engine.Clean(recovery+".bak");
            ShowTabs21();ProjectName.Text=Path.GetFileNameWithoutExtension(projectPath);Note("Gespeichert   ·   "+projectPath);try{Archive16(true);}catch(Exception err){Note("Gespeichert. Zusätzliche Verlaufskopie fehlgeschlagen · "+err.Message);}return true;
        }catch(Exception e){Error(e);return false;}
    }
    void SaveProject(object s,RoutedEventArgs e)=>Save();
    void SetProject(Project p,string? path){
        armed20=false;Track.ForceCursor=false;Track.Cursor=null;HidePeek20();lastCopy16=default;session16=Guid.NewGuid().ToString("N")[..10];shownSubs=null;selected=-1;ClearGroup();stored=p;index=Clips.Length==0?-1:0;waveJob?.Cancel();waveData.Clear();tiles.Clear();media.Clear();images.Clear();undo.Clear();redo.Clear();dirty=false;projectPath=path;ResetRC("Sicherungen");
        if(!Testing){Engine.Clean(recovery);Engine.Clean(recovery+".bak");}
        foreach(var c in Clips)if(!media.Contains(c.Media))media.Add(c.Media);
        Refresh();
    }
    void NewProject(object s,RoutedEventArgs e){if(CanLeave()){SetProject(new([]),null);Note("Neues Projekt geöffnet.");}}
    async void OpenProject(object s,RoutedEventArgs e){
        var dlg=new OpenFileDialog{InitialDirectory=Options25.StartPath(Setup25.Project),Filter="Videoprojekt und Sicherung|*.svs;*.svs.bak"};
        if(dlg.ShowDialog(this)==true&&CanLeave())await LoadPath(dlg.FileName,false);
    }
    async Task LoadPath(string path,bool restore){
        await Work("Projekt wird geprüft …",async ct=>{
            var p=await Engine.Load(path,ct);
            foreach(var l in p.Lanes)await CacheVisual(l,ct);
            SetProject(p,restore||p.Version<4||path.EndsWith(".bak",StringComparison.OrdinalIgnoreCase)?null:path);
            if(projectPath==null)Changed();
            await Thumbs(ct);Note(p.Version<4?"Älteres Projekt als Kopie geladen. Bitte unter neuem Namen speichern.":restore?"Sitzung wiederhergestellt. Bitte Projekt speichern.":"Projekt geladen   ·   "+path);
        });
    }
    void Remember(){
        undo.Add((state,index));if(undo.Count>100)undo.RemoveAt(0);redo.Clear();Changed();UndoBtn.IsEnabled=true;RedoBtn.IsEnabled=false;
    }
    void Travel(List<(Project,int)> from,List<(Project,int)> to){
        if(from.Count==0)return;
        selected=-1;to.Add((state,index));ClearGroup();(stored,index)=from[^1];from.RemoveAt(from.Count-1);Changed();Refresh();
    }
    void Undo(object s,RoutedEventArgs e)=>Travel(undo,redo);
    void Redo(object s,RoutedEventArgs e)=>Travel(redo,undo);
    void Replace(Clip[] array,int at){
        if(MainLocked())return; ClearGroup();selected=-1;Remember();state=state with{Clips=array};index=Math.Min(Clips.Length-1,Math.Max(0,at));Refresh();
    }
    void Modify(Clip clip){var a=Clips.ToArray();a[index]=clip;Replace(a,index);}
    async void Import(object s,RoutedEventArgs e){
        var dlg=new OpenFileDialog{Multiselect=true,Filter="Lokale Videos|*.mp4;*.mov;*.m4v;*.mkv;*.webm;*.avi"};
        if(dlg.ShowDialog(this)==true)await AddFiles(dlg.FileNames);
    }
    async void Dropped(object s,DragEventArgs e){
        if(!busy&&e.Data.GetData(DataFormats.FileDrop) is string[] files&&files.Length>0)await AddFiles(files);
    }
    string[] SampleFiles=>new[]{"Polarlicht","Morgenrot"}.Select(x=>Path.Combine(AppContext.BaseDirectory,"Beispiele",x+".mp4")).ToArray();
    async void Examples(object s,RoutedEventArgs e)=>await AddFiles(SampleFiles,true);
    async Task AddFiles(string[] paths,bool example=false){
        await Work("Videos werden eingelesen …",async ct=>{
            List<Clip> newItems=[];
            foreach(var path in paths){
                var m=await Engine.Probe(path,ct);
                newItems.Add(new(m,0,m.Duration,Transition:example&&newItems.Count==1?1:0,Fade:example?1:.6));
            }
            await Import22(newItems,allTracks22,false,example,ct);
        });
    }
    void Move(int delta){
        if(group16.Count>1&&Item==null){MoveGroup(delta<0?group16.Min()-1:group16.Max()+2);return;}
        if(Item!=null&&!whole){Order(delta);return;}
        int target=index+delta;if(Current==null||target<0||target>=Clips.Length)return;
        var a=Clips.ToArray();(a[index],a[target])=(a[target],a[index]);Replace(a,target);
    }
    void LeftClip(object s,RoutedEventArgs e)=>Move(-1);
    void RightClip(object s,RoutedEventArgs e)=>Move(1);
    void Duplicate(object s,RoutedEventArgs e){if(!whole&&(group16.Count>1||groupLanes20.Count>1)){Dupe20();return;}if(Item is Layer l&&!whole){Insert(l with{CameraId=null});return;}if(Current is Clip c)Replace([..Clips.Take(index+1),c,..Clips.Skip(index+1)],index+1);}
    void Remove(object s,RoutedEventArgs e){if(!whole&&Item!=null&&groupLanes20.Count>1){var keep=Lanes.Where((_,i)=>!groupLanes20.Contains(i)).ToArray();if(groupLanes20.Any(i=>Lanes[i].Locked)){LockedNote();return;}ClearGroup();Commit(keep,-1);return;}if(HasJoin){EraseJoin();return;}if(Item!=null&&!whole){DeleteLane(s,e);return;}if(group16.Count>1){DeleteGroup();return;}if(Current!=null)Replace(Clips.Where((_,i)=>i!=index).ToArray(),index);}
    void ResetTrim(object s,RoutedEventArgs e){if(Current is Clip c)Modify(c with{Start=0,End=c.Media.Duration});}
    double CursorTime=>Math.Round(Seek.Value*state.Fps)/state.Fps;
    void TrimIn(object s,RoutedEventArgs e){
        if(whole||Current is not Clip c)return;
        if(CursorTime<=c.Start||CursorTime>c.End-.1){Note("Setze den Abspielkopf innerhalb des Clips. Mindestens 0,1 s behalten.");return;}
        Modify(c with{Start=CursorTime});
    }
    void TrimOut(object s,RoutedEventArgs e){
        if(whole||Current is not Clip c)return;
        if(CursorTime>=c.End||CursorTime<c.Start+.1){Note("Setze den Abspielkopf innerhalb des Clips. Mindestens 0,1 s behalten.");return;}
        Modify(c with{End=CursorTime});
    }
    void Split(object s,RoutedEventArgs e){
        if(whole){selected=-1;ReturnToEdit();}
        if(Current is not Clip c)return;
        if(Item is Layer l){
            double dt=ProjectTime-l.At;
            if(dt<.1||dt>l.Duration-.1){Note("Abspielkopf innerhalb der gewählten Spur platzieren.");return;}
            var pieces=Lanes.ToList();pieces[selected]=l with{Duration=dt};
            pieces.Insert(selected+1,l with{PathFx=l.PathFx?.Shift(dt),At=ProjectTime,Duration=l.Duration-dt,Offset=l.Moving?l.Offset+dt:0});
            Commit(pieces.ToArray(),selected+1);return;
        }
        var t=CursorTime;
        if(t<c.Start+.1||t>c.End-.1){Note("Zum Teilen mindestens 0,1 s Abstand zu beiden Clipenden lassen.");return;}
        Replace([..Clips.Take(index),c with{End=t},c with{Start=t,Transition=0,Blend=null},..Clips.Skip(index+1)],index+1);
    }
    void Refresh(double? seek=null,bool flowing=false){
        ClearJoin();sync=true;if(!flowing)Pause();whole=false;Format.IsEnabled=Frames.IsEnabled=true;stillJob?.Cancel();if(!flowing)Still.Source=null;
        if(rendered!=null){Engine.Clean(rendered);rendered=null;}
        previousSlider=null;
        bool has=Current!=null;
        StepLeftBtn.IsEnabled=StepRightBtn.IsEnabled=DuplicateBtn.IsEnabled=RemoveBtn.IsEnabled=has;
        MoveLeftBtn.IsEnabled=group16.Count>1?group16.Min()>0:index>0;MoveRightBtn.IsEnabled=group16.Count>1?group16.Max()<Clips.Length-1:has&&index<Clips.Length-1;Welcome.Visibility=has?Visibility.Collapsed:Visibility.Visible;
        ExportBtn.IsEnabled=PreviewBtn.IsEnabled=PlayBtn.IsEnabled=Seek.IsEnabled=DetectBtn.IsEnabled=Props.IsEnabled=SplitBtn.IsEnabled=has;
        UndoBtn.IsEnabled=undo.Count>0;RedoBtn.IsEnabled=redo.Count>0;
        ProjectName.Text=(projectPath==null?"Unbenannt":Path.GetFileNameWithoutExtension(projectPath))+(dirty?"  •":"");
        ShowTabs21();PlayerMode.Text="Clipvorschau";PreviewBtn.Content="Projektvorschau";
        SyncRate();UpdateWide();Format.SelectedIndex=state.Format;Frames.SelectedIndex=state.Fps==30?0:1;
        Marks.Visibility=Visibility.Collapsed;Marks.ItemsSource=null;suggestions=[];
        if(Current is Clip c){
            SourceInfo.Text=$"{NameOf(c.Media)}  ·  {c.Media.Width} × {c.Media.Height}  ·  {c.Media.Codec.ToUpperInvariant()}";
            Look.SelectedIndex=c.Look;Join.SelectedIndex=index==0?0:c.Transition;Join.IsEnabled=index>0;
            Light.Value=c.Light;Fade.Value=c.Fade;Vol.Value=c.Volume;Vol.IsEnabled=c.Media.Audio&&!c.Detached;
            Bounds.Text=Time(c.Start)+" – "+Time(c.End);
            Seek.Minimum=0;Seek.Maximum=c.End;Seek.Minimum=c.Start;Seek.Value=Math.Clamp(seek??c.Start,c.Start,c.End);
            TimeEnd.Text=Time(c.End);
            Labels();if(!flowing)ShowStill();
        }else{
            SourceInfo.Text="Kein Clip ausgewählt";Bounds.Text="";Brightness.Text=VolText.Text=FadeText.Text="";Light.Value=0;Vol.Value=100;TimeEnd.Text=Time(0);Seek.Minimum=0;Seek.Value=0;Look.SelectedIndex=Join.SelectedIndex=0;
        }
        if(selected>=Lanes.Length)selected=-1;Quality.IsEnabled=true;FullBtn.IsEnabled=has;ResetTitle();sync=false;SwitchPage(page);ShowLibrary();Draw();Position();
    }
    void Labels(){
        if(Current is not Clip c)return;
        Brightness.Text=c.Light.ToString("+0;-0;0");VolText.Text=c.Detached?"Getrennt":c.Media.Audio?c.Level?.Muted==true?"Stumm":c.Volume+" %":"Ohne Ton";
        FadeText.IsEnabled=Fade.IsEnabled=index>0&&c.Transition>0;
        FadeText.Text=index>0&&c.Transition>0?DurationLabel(Engine.Fade(Clips,index,state.Fps))+" s":"–";
    }
    DateTime lastAdjust=DateTime.MinValue;
    object? previousSlider;
    void Setting(object s,SelectionChangedEventArgs e){
        if(sync||whole)return;
        if(s==Format||s==Frames){
            if(Format.SelectedIndex<0||Frames.SelectedIndex<0)return;
            Remember();state=state with{Format=Format.SelectedIndex,Fps=Frames.SelectedIndex==0?30:60};Labels();UpdateWide();ShowTitle(Current);Draw();return;
        }
        if(Current is not Clip c)return;
        if(s==Look&&Look.SelectedIndex>=0)ModifyAt(c with{Look=Look.SelectedIndex});
        if(s==Join&&Join.SelectedIndex>=0){
            bool resume=playing;
            ModifyAt(c with{Transition=Join.SelectedIndex,Blend=null});
            if(resume)ReplayJoin();
        }
    }
    void ModifyAt(Clip c){if(MainLocked()){Refresh(Seek.Value);return;}var t=Seek.Value;Remember();var a=Clips.ToArray();a[index]=c;state=state with{Clips=a};Refresh(t);}
    void UpdateWide(){
        bool wasSync=sync;sync=true;
        try{
            if(Current is not Clip c||!Engine.Wide(c.Media)||c.Game!=null){Visible(WidePanel,false);return;}
            c=Engine.AtTime(c,Seek.Value);Visible(WidePanel,true);bool crop=c.FocusX.HasValue;
            Visible(PanPanel,crop);WideSlider.Value=c.FocusX??500;
            WideMap.Source=images.GetValueOrDefault(c.Media.Path);
            WideMap.Height=192d*c.Media.Height/c.Media.Width;WideMap.Width=192;((Grid)WideMap.Parent).Height=WideMap.Height;
            var scale=192d/c.Media.Width;
            WideFrame.Width=scale*Engine.ViewWidth(c)/c.Zoom;
            WideFrame.Height=scale*c.Media.Height/c.Zoom;
            WideFrame.VerticalAlignment=VerticalAlignment.Top;
            WideFrame.Margin=new Thickness(scale*(Engine.LeftPixel(c)+Engine.ViewWidth(c)*(1-1/c.Zoom)*c.PanX),scale*c.Media.Height*(1-1/c.Zoom)*c.PanY,0,0);
            var (w,h)=Engine.Size(state);
            WideCrop.Background=ColorOf(crop?"#20645D":"#252F40");
            WideFit.Background=ColorOf(!crop&&w*9==16*h?"#20645D":"#252F40");
            WideHint.Text=crop?$"{Math.Round(Engine.ViewWidth(c)/c.Zoom)} × {Math.Round(c.Media.Height/c.Zoom)} · Rechts ziehen zum Verschieben.":w*9==16*h?"Beide Seiten bleiben sichtbar. Oben und unten entstehen Balken.":"Beide Tasten setzen die Ausgabe des Projekts auf 2560 × 1440.";
            if(w>4096)WideHint.Text+=" Für H.264 bitte eine kleinere Ausgabe wählen.";
        }finally{sync=wasSync;}
    }
    void PanAt(object s,RoutedEventArgs e)=>WideSlider.Value=int.Parse((string)((Button)s).Tag,CultureInfo.InvariantCulture);
    void Reframe(object s,RoutedEventArgs e){
        if(whole||Current is not Clip c||!Engine.Wide(c.Media))return;
        var t=Seek.Value;var a=Clips.ToArray();
        a[index]=c with{FocusX=s==WideCrop?c.FocusX??500:null};
        if(a[index]==c&&state.Format==6)return;
        Remember();state=state with{Format=6,Clips=a};Refresh(t);
        Note("Ausgabe für das Projekt auf 2560 × 1440 gesetzt. Die Bildwahl gilt für den markierten Clip.");
    }
    readonly DispatcherTimer replayDelay=new(){Interval=TimeSpan.FromMilliseconds(280)};
    void Adjust(object s,RoutedPropertyChangedEventArgs<double> e){
        if(sync||whole||Current is not Clip c)return;
        if(MainLocked()){Refresh(Seek.Value);return;}if(s==Vol){SetLevel(ClipBus(index),LevelOf(state,ClipBus(index)) with{Percent=(int)Vol.Value},Vol);return;}
        if(s==WideSlider){SetView(Engine.AtTime(c,Seek.Value) with{FocusX=(int)WideSlider.Value},WideSlider);return;}
        if(s!=previousSlider||(DateTime.Now-lastAdjust).TotalMilliseconds>450||redo.Count>0||undo.Count==0)Remember();else Changed();
        previousSlider=s;lastAdjust=DateTime.Now;var a=Clips.ToArray();
        a[index]=c with{Light=(int)Light.Value,Fade=s==Fade?Fade.Value:c.Fade,Volume=(int)Vol.Value};state=state with{Clips=a};

        Labels();
        if(s==Light){Pause();ShowStill();}if(s==Fade){
            bool resume=playing||replayDelay.IsEnabled;
            if(resume)Pause();
            Draw();if(resume)replayDelay.Start();
        }if(s==Vol){PaintAudio();AudioStatus();}
    }
    async void Detect(object s,RoutedEventArgs e){
        if(Current is not Clip c||whole)return;
        await Work("Lokale Bildanalyse läuft …",async ct=>{
            suggestions=await Engine.Scenes(c,ct);
            Marks.ItemsSource=new[]{"Schnittpunkt auswählen"}.Concat(suggestions.Select(t=>"Wechsel bei "+Time(t))).ToArray();
            Marks.SelectedIndex=0;Marks.Visibility=suggestions.Length>0?Visibility.Visible:Visibility.Collapsed;
            Draw();Note(suggestions.Length>0?$"{suggestions.Length} mögliche Bildwechsel. Punkt auswählen, prüfen und mit S teilen.":"Kein deutlicher Bildwechsel im gewählten Clip.");
        });
    }
    void GoMark(object s,SelectionChangedEventArgs e){UseMark.Visibility=Marks.SelectedIndex>0?Visibility.Visible:Visibility.Collapsed;if(!sync&&Marks.SelectedIndex>0){Pause();Seek.Value=suggestions[Marks.SelectedIndex-1];}}
    void Keyed(object s,KeyEventArgs e){
        if(busy){if(e.Key==Key.Escape)job?.Cancel();return;}
        if(rect20!=null||gesture!=null||multiMove20!=null){
            if(e.Key==Key.Escape){FinishBox20(null);End16(null);FinishMulti20(null);}e.Handled=true;return;
        }
        if(armed20&&e.Key==Key.Escape){Arm20();e.Handled=true;return;}
        if(levelDrag!=null){if(e.Key==Key.Escape)FinishLevel(false);e.Handled=true;return;}
        if(blending!=null){if(e.Key==Key.Escape)FinishJoin(null);e.Handled=true;return;}
        if(sizing!=null){if(e.Key==Key.Escape)FinishSize(null);e.Handled=true;return;}
        if(scrubbing){e.Handled=true;return;}
        int action=Bound(e);
        if(e.OriginalSource is TextBox&&!(e.Key is >=Key.F1 and <=Key.F12)&&!(Keyboard.Modifiers==ModifierKeys.Control&&action is 12 or 13))return;
        if(e.Key==Key.Escape&&Item!=null){Deselect(s,e);e.Handled=true;return;}
        if(e.OriginalSource is ComboBox cb&&cb.IsDropDownOpen)return;
        if(e.IsRepeat&&action>=0){e.Handled=true;return;}
        switch(action){
            case 0:ExplainExport(s,e);break;case 1:OpenAssistant(s,e);break;case 2:AutoSubs(s,e);break;
            case 3:Full(s,e);break;case 4:ToggleKey(s,e);break;case 5:Play(s,e);break;
            case 6:TrimIn(s,e);break;case 7:TrimOut(s,e);break;case 8:Split(s,e);break;case 9:Remove(s,e);break;
            case 10:Undo(s,e);break;case 11:Redo(s,e);break;case 12:Save();break;case 13:OpenProject(s,e);break;
            case 14:Copy20();break;case 15:Paste20();break;case 16:Transfer20();break;
            case 17:All20();break;case 18:Duplicate(s,e);break;case 19:Arm20();break;
            case 20:SetHover20(!hoverEnabled20);break;case 21:Desks20();break;case 22:Produce19(s,e);break;
            default:return;
        }
        e.Handled=true;
    }
}

