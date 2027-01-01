using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
using static System.Math;
namespace Studio;

public partial class Editor {
    internal bool Star29(int id)=>prefs.Stars.Contains("T"+id);
    internal bool Toggle29(int id){
        string key="T"+id;
        if(!Star29(id)&&prefs.Stars.Length>=100)return false;
        return SavePrefs(prefs with{Stars=Star29(id)?prefs.Stars.Where(x=>x!=key).ToArray():[..prefs.Stars,key]});
    }
    internal static string Info29(int id)=>transitionTips[id];
    internal BitmapSource? Thumb29(int id,int frame){
        try{return Sample(id,frame);}
        catch(Exception ex) when(ex is IOException or ArgumentException or NotSupportedException or InvalidOperationException or UnauthorizedAccessException){return null;}
    }
    void OpenJoin29(object sender,RoutedEventArgs e){
        if(busy)return;
        Pause();ReturnToEdit();StopDemo();
        int right=HasJoin?markedJoin:Max(1,index);
        var original=state;
        try{
            var desk=new JoinDesk29(this,original,right);
            if(desk.ShowDialog()==true&&state==original&&desk.Result is {} next)
                Accept29(desk.Right,next);
        }catch(Exception ex){Error(ex);}
        finally{if(fxPage==3)Tiles();}
    }
    internal static bool Protected29(Project p)=>p.Lanes.Any(l=>l.Locked&&l.Follow22.HasValue)||p.Rows is {LockAudio:true} or {LockVideo:true};
    void Accept29(int i,Clip next){
        if(i<=0||i>=Clips.Length||MainLocked()||Clips[i]==next)return;
        var list=Clips.ToArray();list[i]=next;
        ClearJoin();Replace(list,i);if(Clips[i]!=next)return;SwitchPage(3);
        if(next.Transition!=0){markedJoin=i;RemoveBtn.Content="Blende löschen";Draw();}
        Note(Engine.Transitions[next.Transition]+"   ·   Clip "+i+" → "+(i+1)+"   ·   "+KeyName("Strg+Z")+" für Rückgängig");
    }
    // Render only the selected V1 boundary. Frozen frames loop without keeping a decoder open.
    internal Task<List<BitmapSource>> Frames29(Project p,int right,Clip draft,CancellationToken ct,int limit=640){
        var pair=new Project([OfflineView(p.Clips[right-1]),OfflineView(draft)],p.Format,p.Fps);
        var canvas=Engine.Size(p);
        return Task.Run(async ()=>{
            ct.ThrowIfCancellationRequested();
            double len=Round(pair.Clips[0].Length*p.Fps)/p.Fps;
            double fade=Engine.Fade(pair.Clips,1,p.Fps);
            double from=Max(0,len-fade-.5),until=Min(Engine.Length(pair),len+.5);
            int count=Clamp((int)Round((until-from)*30),1,90);
            int edge=Min(limit,(int)Sqrt(48d*1024*1024/4/count*Max(canvas.w,canvas.h)/Min(canvas.w,canvas.h)));
            var flow=Engine.StreamPreview(pair,from,edge,true,canvas);
            var args=flow.Video.ToList();
            args.InsertRange(args.Count-3,["-frames:v",count.ToString(CultureInfo.InvariantCulture)]);
            int w=flow.Width,h=flow.Height,size=w*h*4;
            var tmp=new byte[size];var frames=new List<BitmapSource>(count);
            await using var decoder=new PreviewBuffer222(args.ToArray(),flow.Phases.Length>0?size*2:size,ct);
            while(await decoder.Next(ct) is {} raw){
                ct.ThrowIfCancellationRequested();
                if(frames.Count>=count)break;
                byte[] pixels=flow.Phases.Length>0?Engine.Frame(raw,tmp,w,h,frames.Count/30d,flow.Phases):raw;
                var img=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
                img.Freeze();frames.Add(img);
            }
            if(frames.Count<Max(1,count-2))throw new IOException("Vorschau unvollständig.");
            return frames;
        },ct);
    }
}

public partial class JoinDesk29:Window {
    readonly Editor host;
    readonly Project project;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(33)};
    readonly Stopwatch clock=new();
    readonly Dictionary<int,(Button btn,Image image,TextBlock name,Button star)> cells=[];
    int page,id,maxFrames,thumbFrame=-1,viewFrame=-1;
    double thumbTime,elapsed;
    bool sync=true,playing=true;
    CancellationTokenSource? active;
    List<BitmapSource>? film;
    int sheetId=-1;
    BitmapSource? sheet;
    BitmapSource? Example(int n){
        if(sheetId!=id){
            sheetId=id;sheet=null;
            try{
                var image=Editor.AssistImage(Path.Combine(AppContext.BaseDirectory,"Beispiele",$"Detail29-{id:00}.jpg"));
                if(image.PixelWidth==3072&&image.PixelHeight==1152)sheet=image;
            }catch(Exception ex) when(ex is IOException or ArgumentException or NotSupportedException or InvalidOperationException or UnauthorizedAccessException){}
        }
        if(sheet==null)return host.Thumb29(id,n);
        var view=new CroppedBitmap(sheet,new Int32Rect(n%6*512,n/6*288,512,288));
        view.Freeze();return view;
    }
    internal int Right=>Target.SelectedIndex+1;
    bool Pair=>Right>0&&Right<project.Clips.Length;
    int Fps=>project.Fps;
    internal Clip? Result{get;private set;}
    internal int Total29=>cells.Count;
    internal int Film29=>film?.Count??0;
    internal int Id29=>id;
    internal Clip? Draft29(){
        if(!Pair||id!=0&&maxFrames<Fps/10)return null;
        var c=project.Clips[Right];
        if(id==0)return c.Transition==0?c:c with{Transition=0,Blend=null};
        if(c.Transition==id&&Round(Engine.Fade(project.Clips,Right,Fps)*Fps)==Duration.Value)return c;
        return c with{Transition=id,Fade=Duration.Value/Fps,Blend=c.Transition==id?c.Blend:null};
    }
    static Brush Ink(string code)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(code));
    static int Family(int i)=>i switch{
        0 or 1 or 2 or 3 or 7 or 8 or 18 or 35 or 49=>1,
        4 or 5 or 10 or 14 or 15 or 16 or 17 or 20 or 31 or 32 or 36 or 37=>2,
        6 or 9 or 11 or 13 or 33 or 34 or (>=38 and <=48)=>3,
        12 or 19 or (>=27 and <=30) or 50=>4,
        >=51=>6,_=>5
    };
    public JoinDesk29(Editor owner,Project p,int right){
        host=owner;Owner=owner;project=p;InitializeComponent();
        Width=Min(Width,SystemParameters.WorkArea.Width-18);Height=Min(Height,SystemParameters.WorkArea.Height-20);
        foreach(var type in new[]{typeof(Button),typeof(Slider),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar),typeof(CheckBox)})
            Resources[type]=owner.FindResource(type);
        Apply.Style=(Style)owner.FindResource("Accent");
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        Category.ItemsSource=new[]{"Alle Gruppen","Grundformen","Wischen & Schieben","Formen & Muster","Zoom & 3D","Licht & Effekte","Effektstudio"};
        Category.SelectedIndex=0;
        Speed.ItemsSource=new[]{"0,5×","1×","2×"};Speed.SelectedIndex=1;
        if(p.Clips.Length>1){
            Target.ItemsSource=Enumerable.Range(1,p.Clips.Length-1).Select(i=>$"Clip {i}  →  {i+1}   ·   {Engine.Transitions[p.Clips[i].Transition]}").ToArray();
            Target.SelectedIndex=Clamp(right,1,p.Clips.Length-1)-1;
        }else{Target.IsEnabled=false;Target.Text="Kein Schnitt auf V1";}
        Target.SelectionChanged+=(_,_)=>Boundary();
        Category.SelectionChanged+=(_,_)=>Filter();
        Stars.Click+=(_,_)=>Filter();
        Query.TextChanged+=(_,_)=>Filter();
        Reset.Click+=(_,_)=>{sync=true;Stars.IsChecked=false;Category.SelectedIndex=0;Query.Clear();sync=false;Filter(true);};
        Prev.Click+=(_,_)=>{page--;Filter(false,false);};
        Next.Click+=(_,_)=>{page++;Filter(false,false);};
        Duration.ValueChanged+=(_,_)=>{if(!sync){InvalidateFilm();UpdateDraft();}};
        Minus.Click+=(_,_)=>Duration.Value--;
        Plus.Click+=(_,_)=>Duration.Value++;
        Play.Click+=(_,_)=>Run(!playing);
        Restart.Click+=(_,_)=>{elapsed=thumbTime=0;Run(true);Draw();};
        Progress.ValueChanged+=(_,_)=>{if(!sync){Run(false);elapsed=Progress.Value*Period;thumbTime=Progress.Value*1.6;Draw();}};
        Try.Click+=async(_,_)=>await Preview29();
        Apply.Click+=(_,_)=>{if(Apply.IsEnabled&&Draft29() is {} clip){Result=clip;DialogResult=true;}};
        Loaded+=(_,_)=>{Boundary();clock.Restart();timer.Start();};
        Closed+=(_,_)=>{timer.Stop();InvalidateFilm();};
        timer.Tick+=(_,_)=>{
            double dt=clock.Elapsed.TotalSeconds;clock.Restart();
            if(!playing)return;
            dt*=Speed.SelectedIndex switch{0=>.5,2=>2,_=>1};
            elapsed=(elapsed+dt)%Period;thumbTime=(thumbTime+dt)%1.6;Draw();
        };
        owner.GuideTips(this);
    }
    void Boundary(){
        sync=true;
        var c=Pair?project.Clips[Right]:null;
        id=c?.Transition is >0?c.Transition:1;
        maxFrames=Pair?Engine.MaxFadeFrames(project.Clips,Right,Fps):2*Fps;
        Duration.Minimum=Fps/10;Duration.Maximum=Max(Fps/10,maxFrames);
        Duration.Value=Clamp(c is {Transition:>0}?Round(Engine.Fade(project.Clips,Right,Fps)*Fps):Round((c?.Fade??.6)*Fps),Duration.Minimum,Duration.Maximum);
        sync=false;
        Filter(true);Pick29(id);
    }

    void Filter(bool reveal=false,bool reset=true){
        if(sync)return;
        var q=Query.Text.Trim();
        Hint.Visibility=q.Length==0?Visibility.Visible:Visibility.Hidden;
        var found=Enumerable.Range(0,Engine.Transitions.Length).Where(i=>
            (Category.SelectedIndex<=0||Category.SelectedIndex==Family(i))&&
            (Stars.IsChecked!=true||host.Star29(i))&&
            (Engine.Transitions[i].Contains(q,StringComparison.CurrentCultureIgnoreCase)||Editor.Info29(i).Contains(q,StringComparison.CurrentCultureIgnoreCase))).ToList();
        if(reset)page=reveal?Max(0,found.IndexOf(id))/9:0;
        var pages=Max(1,(found.Count+8)/9);
        page=Clamp(page,0,pages-1);
        Prev.IsEnabled=page>0;Next.IsEnabled=page+1<pages;
        Pages.Text=$"{page+1}  /  {pages}";
        Count.Text=$"{found.Count} von {Engine.Transitions.Length}";
        Empty.Text=found.Count>0?"":Stars.IsChecked==true?"Keine passenden Favoriten. Mit ☆ speicherst du einen Übergang.":"Kein Treffer. Mit × setzt du die Filter zurück.";
        Tiles.Children.Clear();cells.Clear();
        foreach(int i in found.Skip(page*9).Take(9)){
            var img=new Image{Stretch=Stretch.Uniform,MinHeight=1};
            var label=new TextBlock{FontSize=13,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.NoWrap};
            var star=new Button{FontSize=18,Background=Brushes.Transparent,Padding=new(4,0,4,0),Margin=new(0)};
            var line=new DockPanel{Margin=new(4,4,0,0)};
            DockPanel.SetDock(star,Dock.Right);line.Children.Add(star);
            line.Children.Add(new Viewbox{StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Child=label});
            var inner=new DockPanel();DockPanel.SetDock(line,Dock.Bottom);inner.Children.Add(line);
            inner.Children.Add(new Border{Background=Ink("#080E17"),Child=img,CornerRadius=new(4)});
            var btn=new Button{Content=inner,Padding=new(6),Margin=new(4),ToolTip=Editor.Info29(i)+" Klicken zum Ansehen."};
            System.Windows.Automation.AutomationProperties.SetName(btn,Engine.Transitions[i]);
            btn.SizeChanged+=(_,_)=>{inner.Width=Max(1,btn.ActualWidth-14);inner.Height=Max(1,btn.ActualHeight-14);};
            star.Click+=(_,e)=>{
                e.Handled=true;
                if(!host.Toggle29(i)){Status.Text="Favorit konnte nicht gespeichert werden. Prüfe den Speicherort und die Anzahl der Favoriten.";return;}
                if(Stars.IsChecked==true)Filter(false,false);else Mark();
            };
            btn.Click+=(_,e)=>{if(e.OriginalSource==btn)Pick29(i);};
            cells[i]=(btn,img,label,star);Tiles.Children.Add(btn);
        }
        thumbFrame=-1;Mark();Draw();
    }
    void Mark(){
        foreach(var (i,cell) in cells){
            bool star=host.Star29(i);
            cell.star.Content=star?"★":"☆";
            cell.star.ToolTip=star?"Aus den Favoriten entfernen.":"In den lokalen Favoriten speichern.";
            cell.star.Foreground=Ink(star?"#FFD277":"#B4C1D8");
            cell.btn.Background=Ink(i==id?"#1D514F":"#273244");
            cell.name.Text=(i==id?"✓  ":"")+Engine.Transitions[i];
            cell.name.Foreground=Ink(i==id?"#82FDE1":"#EAF1FC");
        }
    }
    internal void Pick29(int n){
        id=n;InvalidateFilm();elapsed=playing?0:Period*.5;
        Heading.Text=Engine.Transitions[id];Description.Text=Editor.Info29(id);
        Mark();UpdateDraft();Draw();
    }
    void UpdateDraft(){
        var draft=Draft29();
        bool change=Pair&&draft!=null&&draft!=project.Clips[Right];
        bool valid=maxFrames>=Fps/10;
        bool locked=Editor.Protected29(project);
        Apply.IsEnabled=change&&!locked;
        Try.IsEnabled=draft!=null;
        Duration.IsEnabled=id!=0&&valid;
        Minus.IsEnabled=Duration.IsEnabled&&Duration.Value>Duration.Minimum;
        Plus.IsEnabled=Duration.IsEnabled&&Duration.Value<Duration.Maximum;
        Value.Text=id==0?"Ohne Überlappung":!valid?"Zu kurz":$"{Duration.Value/Fps:0.###} s   ·   {Duration.Value:0} Bilder";
        Detail.Text=Pair?$"V1   ·   Clip {Right} → {Right+1}   ·   {Fps} Bilder/s   ·   maximal {maxFrames/(double)Fps:0.###} s":"Beispielansicht   ·   Zwei Clips für einen eigenen Übergang erforderlich.";
        Status.Text=!Pair?"Lege zwei Clips auf V1 oder teile deinen Clip mit "+host.KeyName("S")+".":locked?"Spur gesperrt. Zum Übernehmen bitte zuerst entsperren.":draft==null?"Zu wenig Platz für eine Blende. Wähle einen längeren Clip oder „Harter Schnitt“.":!change?"Dieser Übergang ist am gewählten Schnitt bereits eingestellt.":$"Entwurf   ·   Nur der Schnitt zwischen Clip {Right} und {Right+1} wird beim Übernehmen geändert.";
        if(film==null&&active==null)Draw();
    }
    double Period=>film!=null?film.Count/30d:id==0?1:Duration.Value/Fps+1;
    void Run(bool on){playing=on;Play.Content=on?"Ⅱ":"▶";clock.Restart();}
    void Draw(){
        if(sync)return;
        int tile=Clamp((int)(thumbTime*15),0,23);
        if(thumbFrame!=tile){
            thumbFrame=tile;
            foreach(var (i,c) in cells)c.image.Source=host.Thumb29(i,tile);
        }
        double duration=Period;
        elapsed=Min(elapsed,duration);
        int frame=film!=null?Min(film.Count-1,(int)(elapsed*30)):
            id==0?(elapsed<.5?0:23):Clamp((int)((elapsed-.5)/(duration-1)*24),0,23);
        if(frame!=viewFrame){
            Screen.Source=film!=null?film[frame]:Example(frame);
            viewFrame=frame;
            if(Screen.Source==null)Description.Text="Beispielbild fehlt. Prüfe bei zwei Clips mit „Mit V1 testen“.";
        }
        sync=true;Progress.Value=elapsed/duration;sync=false;
        Stamp.Text=$"{elapsed:0.00} / {duration:0.00} s";
    }
    void InvalidateFilm(){
        var old=active;active=null;old?.Cancel();film=null;viewFrame=-1;
        Screen.Source=null;
        Try.Content="Mit V1 testen";Mode.Text="Beispiel";Description.Text=Editor.Info29(id);
    }
    internal async Task Preview29(){
        if(active!=null||film!=null){InvalidateFilm();UpdateDraft();return;}
        if(Draft29() is not {} draft)return;
        using var op=active=new CancellationTokenSource();
        op.CancelAfter(TimeSpan.FromSeconds(45));
        Try.Content="Abbrechen";Mode.Text="V1 wird geladen …";
        Description.Text="Lokale Vorschau wird berechnet. Bis dahin läuft das Beispiel.";
        try{
            var frames=await host.Frames29(project,Right,draft,op.Token);
            if(active!=op)return;
            op.Token.ThrowIfCancellationRequested();
            film=frames;viewFrame=-1;elapsed=0;
            Mode.Text="V1   ·   Clip "+Right+" → "+(Right+1);
            Description.Text="Stumme Vorschau der beiden V1-Clips. Titel und zusätzliche Spuren siehst du in der Projektvorschau.";
            Try.Content="Zum Beispiel";Run(true);Draw();
        }catch(Exception){
            if(active==op){
                InvalidateFilm();Draw();
                Description.Text="V1 konnte nicht geladen werden. Prüfe die Quelldateien oder erstelle Vorschaukopien. Das Beispiel bleibt verfügbar.";
            }
        }finally{if(active==op)active=null;}
    }
}


