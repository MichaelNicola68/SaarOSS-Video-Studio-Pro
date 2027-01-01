using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Studio;
public partial class Editor{
    void OpenDirector(object sender,RoutedEventArgs e){
        if(busy||Mouse.Captured!=null)return;
        Pause();ReturnToEdit();StopDemo();
        if(Current==null){Note("Erst ein Hauptvideo importieren. Weitere Kameras unter „Spuren“ hinzufügen.");return;}
        if(!Lanes.Any(l=>l.Kind=="Video"&&!l.Hidden)){
            OpenTool(6);Note("Unter „Video im Bild“ eine Kamera hinzufügen oder eine vorhandene Videospur einblenden.");return;
        }
        // Bound simultaneous decoder processes even for projects with many takes.
        int concurrent=0;
        foreach(var edge in Lanes.Where(l=>l.Kind=="Video"&&!l.Hidden&&l.At<Duration)
            .SelectMany(l=>new[]{(t:l.At,n:1),(t:l.End,n:-1)}).OrderBy(a=>a.t).ThenBy(a=>a.n)){
            concurrent+=edge.n;
            if(concurrent>4){Note("Maximal vier gleichzeitige Zusatzkameras in der Regie. Weitere Videospuren vorher ausblenden.");return;}
        }
        var original=state;
        var ui=new DirectorDesk(this,state,ProjectTime,selected,Testing?Path.Combine(cache,"Kameravorlagen"):Path.Combine(Path.GetDirectoryName(recovery)!,"Kameravorlagen"));
        if(ui.ShowDialog()!=true)return;
        if(original!=state){Note("Projekt wurde geändert. Mehrkamera-Schnitt erneut öffnen.");return;}
        if(ui.Draft!=state){Remember();state=ui.Draft;}
        selected=-1;lastControl=null;Jump(ui.At);SwitchPage(6);Stage(true);Draw();UpdateTools();
        Note($"Mehrkamera-Schnitt   ·   {state.Switches.Length} Wechsel. Bewegung und Ton in der Projektvorschau prüfen.");

    }
    internal static string? NewTint(Window parent,string current){
        var c=(Color)ColorConverter.ConvertFromString(current);
        var custom=Marshal.AllocHGlobal(64);
        try{
            Marshal.Copy(new int[16],0,custom,16);
            var d=new ColorDialog{Size=Marshal.SizeOf<ColorDialog>(),Owner=new WindowInteropHelper(parent).Handle,Flags=3,Result=c.R|(c.G<<8)|(c.B<<16),Custom=custom};
            return Pick(ref d)?$"#{d.Result&255:X2}{(d.Result>>8)&255:X2}{(d.Result>>16)&255:X2}":null;
        }finally{Marshal.FreeHGlobal(custom);}
    }
    internal static async Task ReadCamera(Clip c,bool run,Action<BitmapSource> display,CancellationToken cancel){
        double ratio=Math.Min(1,640d/Math.Max(c.Media.Width,c.Media.Height));
        int w=Math.Max(2,2*(int)(ratio*c.Media.Width/2)),h=Math.Max(2,2*(int)(ratio*c.Media.Height/2));
        List<string> args=["-v","error","-nostdin",..Engine.Input(c),"-an","-vf",(run?"fps=12,":"")+$"scale={w}:{h}:flags=fast_bilinear,format=bgra"];
        if(!run)args.AddRange(["-frames:v","1"]);
        args.AddRange(["-threads","1","-f","rawvideo","pipe:1"]);
        var elapsed=Stopwatch.StartNew();
        using var pipe=new Pipe(args.ToArray(),cancel);
        byte[] raw=new byte[w*h*4];int index=0;
        while(await pipe.Stream.ReadAtLeastAsync(raw,raw.Length,false,cancel)==raw.Length){
            cancel.ThrowIfCancellationRequested();
            double due=index++/12d-elapsed.Elapsed.TotalSeconds;
            if(due>.004)await Task.Delay(TimeSpan.FromSeconds(due),cancel);
            if(run&&due<-.15&&index>1)continue;
            var frame=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,raw,w*4);
            frame.Freeze();display(frame);
            if(!run)break;
        }
        if(index==0&&!cancel.IsCancellationRequested)throw new IOException("Kein Kamerabild an dieser Position.");
    }
}

public partial class DirectorDesk:Window{
    internal Project Draft{get;private set;}
    internal double At=>Seek.Value;
    readonly Editor editor;
    readonly string dir;
    readonly double duration;
    readonly int[] cameras;
    readonly List<Project> back=[],forward=[];
    readonly Dictionary<string,CamPreset> saved=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int,BitmapSource> frames=[];
    readonly Dictionary<int,Image> thumbs=[];
    readonly Dictionary<int,Border> tiles=[];
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(50)};
    readonly Stopwatch clock=new();
    double reference;
    bool filling,drop,closing,placing;
    int[] visible=[];
    int clip=-1;
    int EditIndex=>EditCam.SelectedIndex<0?-1:cameras[EditCam.SelectedIndex];
    Layer? Selected=>EditIndex<0?null:Draft.Lanes[EditIndex];
    CamStyle StyleNow=>Selected?.Cam??new();
    CancellationTokenSource? read;
    object? control;long tick;
    Engine.ViewPoint[] plan=[];
    static readonly double[] blends=[0,.2,.4,.7,1];
    static Brush InkOf(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    static string TimeAt(double t)=>$"{(int)t/60:00}:{(int)t%60:00}.{(int)Math.Round(t*1000)%1000:000}";
    string Id(int i)=>i<0?"V1":"V"+(Array.IndexOf(cameras,i)+2);
    string FeedName(int i)=>i<0?"Hauptvideo":Draft.Lanes[i].Name;
    string Display(int rank)=>rank==0?"Bild im Bild":rank==1?"V1   ·   Hauptvideo":Id(rank-2)+"   ·   "+FeedName(rank-2);
    CamCut? Here=>Draft.Switches.FirstOrDefault(c=>Math.Abs(c.At-At)<.5/Draft.Fps);
    internal DirectorDesk(Editor owner,Project project,double at,int focus,string presets){
        editor=owner;Owner=owner;Draft=project;dir=presets;duration=Engine.Length(project);
        cameras=Enumerable.Range(0,project.Lanes.Length).Where(i=>project.Lanes[i].Kind=="Video").ToArray();
        filling=true;InitializeComponent();
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);Width=Math.Min(Width,SystemParameters.WorkArea.Width-20);
        foreach(var type in new[]{typeof(Button),typeof(CheckBox),typeof(Slider),typeof(TextBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(ScrollBar)})Resources[type]=owner.FindResource(type);
        editor.GuideTips(this);SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        var (w,h)=Engine.Size(project);double z=800d/Math.Max(w,h);
        CanvasView.Width=Math.Max(2,(int)(w*z));CanvasView.Height=Math.Max(2,(int)(h*z));
        Seek.Maximum=Engine.CamTime(project,duration);Seek.TickFrequency=1d/project.Fps;Seek.IsSnapToTickEnabled=true;Seek.Value=Engine.CamTime(project,at);
        Shape.ItemsSource=new[]{"Rechteck","Abgerundete Ecken","Kreis"};
        Blend.ItemsSource=new[]{"Harter Schnitt","Blende  ·  0,2 s","Blende  ·  0,4 s","Blende  ·  0,7 s","Blende  ·  1,0 s"};Blend.SelectedIndex=0;
        EditCam.ItemsSource=cameras.Select(i=>Id(i)+"   ·   "+FeedName(i)).ToArray();
        if(!cameras.Contains(focus))focus=cameras.FirstOrDefault(i=>Engine.Available(Draft.Lanes[i],At),cameras.FirstOrDefault(-1));
        EditCam.SelectedIndex=Array.IndexOf(cameras,focus);
        foreach(var slider in new[]{SizeBar,PosX,PosY,Zoom,OpacityBar,Edge,Tolerance,Soft}){
            slider.IsSnapToTickEnabled=true;slider.TickFrequency=1;
            slider.ValueChanged+=(s,_)=>Adjust(s);
        }
        Shape.SelectionChanged+=(s,_)=>Adjust(s);
        Shadow.Click+=(s,_)=>Adjust(s);UseKey.Click+=(s,_)=>Adjust(s);
        EditCam.SelectionChanged+=(_,_)=>{
            if(filling)return;
            LoadFields();
            if(Selected is {} l&&!Engine.Available(l,At)&&!l.Hidden&&l.At<duration)MoveTo(Math.Ceiling(l.At*Draft.Fps)/Draft.Fps);
            UpdateMarker();Paint();
            if(Engine.ViewAt(Draft,At)!=Engine.LayoutView)Info("Für die Gestaltung mit 0 zu „Bild im Bild“ wechseln.");
        };
        Blend.SelectionChanged+=(_,_)=>{
            if(filling||Here is not {} c||Blend.SelectedIndex<0)return;
            Push(Draft with{Cuts=Draft.Switches.Select(x=>x==c?x with{Fade=blends[Blend.SelectedIndex]}:x).ToArray()});
        };
        Seek.ValueChanged+=(_,_)=>{if(placing||filling)return;Stop();UpdateTime(true);};
        timer.Tick+=(_,_)=>{
            SetValueAt(reference+clock.Elapsed.TotalSeconds);
            if(At>=Seek.Maximum-.00001){Stop();UpdateTime(true);}else UpdateTime(false);
        };
        Closed+=(_,_)=>{closing=true;Stop();read?.Cancel();};
        Loaded+=(_,_)=>{
            filling=false;LoadPresets();LoadFields();RefreshDraft();
            Info("1–4   Kamera wählen     ·     0   Bild im Bild     ·     Leertaste   Abspielen     ·     ← / →   Einzelbild");
            UpdateTime(true);
        };
    }
    void Info(string text){Status.Text=text;Status.ToolTip=text;}
    void Stop(){clock.Stop();timer.Stop();Play.Content="▶";}
    void SetValueAt(double t){placing=true;Seek.Value=Engine.CamTime(Draft,t);placing=false;}
    internal void MoveTo(double t){Stop();SetValueAt(t);UpdateTime(true);}
    void StepBack(object s,RoutedEventArgs e)=>MoveTo(At-1d/Draft.Fps);
    void StepNext(object s,RoutedEventArgs e)=>MoveTo(At+1d/Draft.Fps);
    void Toggle(object s,RoutedEventArgs e){
        if(clock.IsRunning){MoveTo(At);return;}
        if(At>=Seek.Maximum-.00001)SetValueAt(0);
        reference=At;clock.Restart();Play.Content="Ⅱ";timer.Start();UpdateTime(true);
    }
    void UpdateTime(bool reload){
        Stamp.Text=TimeAt(At)+"  /  "+TimeAt(duration);
        var active=cameras.Where(i=>Engine.Available(Draft.Lanes[i],At)).ToArray();
        int main=0;double start=0;
        while(main+1<Draft.Clips.Length){
            var next=start+Math.Round(Draft.Clips[main].Length*Draft.Fps)/Draft.Fps-Engine.Fade(Draft.Clips,main+1,Draft.Fps);
            if(At<next)break;main++;start=next;
        }
        if(main!=clip||!active.SequenceEqual(visible)){clip=main;visible=active;MakeTiles();reload=true;drop=false;}
        if(reload)Decode(main,start);
        UpdateMarker();Paint();
    }
    internal Task Pictures=Task.CompletedTask;
    void Decode(int index,double at){
        read?.Cancel();read=new();var ct=read.Token;
        var main=Draft.Clips[index];bool run=clock.IsRunning;
        var sources=visible.Prepend(-1).Select(i=>{
            var c=i<0?main:new Clip(Draft.Lanes[i].Input!,Draft.Lanes[i].Offset,Draft.Lanes[i].Offset+Draft.Lanes[i].Duration);
            double start=Math.Clamp(c.Start+At-(i<0?at:Draft.Lanes[i].At),c.Start,Math.Max(c.Start,c.End-.05));
            return (i,c with{Start=start});
        }).ToArray();
        async Task DecodeAll(){
            try{
                if(!run)await Task.Delay(75,ct);
                ct.ThrowIfCancellationRequested();
                await Task.WhenAll(sources.Select(async pair=>{
                    var (i,c)=pair;
                    await Task.Run(()=>Editor.ReadCamera(c,run,image=>{
                        if(ct.IsCancellationRequested)return;
                        Dispatcher.InvokeAsync(()=>{
                            if(closing||ct.IsCancellationRequested||!thumbs.TryGetValue(i,out var tile))return;
                            tile.Source=frames[i]=image;if(!run)Paint();
                        },DispatcherPriority.Background);
                    },ct),ct);
                }));
            }catch(OperationCanceledException){}
            catch(Exception e){if(!ct.IsCancellationRequested)Info("Vorschau nicht verfügbar. "+e.Message);}
        }
        Pictures=DecodeAll();
    }
    void MakeTiles(){
        Tiles.Children.Clear();thumbs.Clear();tiles.Clear();frames.Clear();
        foreach(var i in visible.Prepend(-1)){
            int key=thumbs.Count+1;
            var grid=new Grid{Background=InkOf("#090F16"),ClipToBounds=true};
            var img=new Image{Stretch=Stretch.Uniform};
            var badge=new TextBlock{Text=(key<=4?key+"    ":"")+Id(i)+(i==-1?"  Hauptvideo":""),FontWeight=FontWeights.SemiBold,Foreground=InkOf("#EDF8FF"),Padding=new Thickness(7,3,7,3),Background=InkOf("#D9151F2D"),VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left};
            grid.Children.Add(img);grid.Children.Add(badge);
            var border=new Border{Child=grid,BorderBrush=InkOf("#394457"),BorderThickness=new(2),CornerRadius=new(4),Margin=new(3,0,3,0),Cursor=Cursors.Hand};
            editor.GuideTip(border,FeedName(i)+"   ·   Als Einzelansicht ab aktueller Zeit wählen."+(key<=4?" Taste "+key+".":""));
            border.MouseLeftButtonDown+=(_,e)=>{
                Seek.Focus();if(drop){TakePixel(i,img,e.GetPosition(img));return;}
                Switch(i);
            };
            thumbs[i]=img;tiles[i]=border;Tiles.Children.Add(border);
        }
    }
    internal int PictureCount=>frames.Count;
    void Paint(){
        if(closing)return;
        var (old,current,mix)=Engine.MixView(plan,At);
        Active.Text=Display(current)+(mix<1?"   ·   Überblendung":"");
        foreach(var (i,border) in tiles)border.BorderBrush=InkOf(current==i+2?"#63E6D1":current==0&&i==EditIndex?"#B59BFF":"#344157");
        int w=(int)CanvasView.Width,h=(int)CanvasView.Height;
        CanvasView.Children.Clear();
        void Draw(int rank,double opacity){
            int src=rank<2?-1:rank-2;
            var sheet=new Canvas{Background=Brushes.Black,Width=w,Height=h,Opacity=opacity,ClipToBounds=true};
            CanvasView.Children.Add(sheet);
            if(frames.TryGetValue(src,out var full))sheet.Children.Add(new Image{Width=w,Height=h,Source=full,Stretch=Stretch.Uniform});
            if(rank!=0)return;
            foreach(int i in visible){
                if(!frames.TryGetValue(i,out var pic))continue;
                var l=Draft.Lanes[i];var (width,height)=Engine.CamSize(l,w,h);
                var zoom=Engine.ZoomRatio(l,At-l.At);
                var image=new Image{Width=width*zoom,Height=height*zoom,Stretch=Stretch.Fill,Opacity=l.Alpha/100d,Source=l.Cam==null?pic:CamArt.Paint(l,w,h,pic)};
                Canvas.SetLeft(image,(w-image.Width)*l.X);Canvas.SetTop(image,(h-image.Height)*l.Y);
                sheet.Children.Add(image);
            }
        }
        if(mix<1)Draw(old,1);
        Draw(current,mix);
    }

    void RefreshDraft(){
        plan=Engine.Program(Draft);UndoEdit.IsEnabled=back.Count>0;RedoEdit.IsEnabled=forward.Count>0;
        UpdateMarker();Paint();
    }
    void Push(Project p,object? sender=null){
        if(p==Draft)return;
        long now=Environment.TickCount64;
        if(sender==null||sender!=control||now-tick>600||forward.Count>0||back.Count==0){
            back.Add(Draft);if(back.Count>100)back.RemoveAt(0);
        }
        control=sender;tick=now;forward.Clear();Draft=p;RefreshDraft();
    }
    void History(object sender,RoutedEventArgs e){
        bool undo=sender==UndoEdit;
        var source=undo?back:forward;
        if(source.Count==0)return;
        (undo?forward:back).Add(Draft);Draft=source[^1];source.RemoveAt(source.Count-1);control=null;
        LoadFields();RefreshDraft();
    }
    internal void Switch(int index){
        try{
            Push(Engine.ChangeCamera(Draft,At,index,blends[Math.Max(0,Blend.SelectedIndex)]));
            Info("Wechsel gesetzt   ·   "+TimeAt(At)+"   ·   "+(index==-2?"Bild im Bild":Id(index))+"   ·   Mit Strg+Z zurücknehmen.");
        }catch(Exception e){Info(e.Message);}
    }
    void UseLayout(object s,RoutedEventArgs e)=>Switch(-2);
    void Previous(object s,RoutedEventArgs e)=>MoveTo(Draft.Switches.LastOrDefault(c=>c.At<At-.5/Draft.Fps)?.At??0);
    void Following(object s,RoutedEventArgs e)=>MoveTo(Draft.Switches.FirstOrDefault(c=>c.At>At+.5/Draft.Fps)?.At??Seek.Maximum);
    void Remove(object s,RoutedEventArgs e){
        if(Here is not {} mark){Info("Zuerst eine Marke anklicken.");return;}
        Push(Draft with{Cuts=Draft.Switches.Where(c=>c!=mark).ToArray()});
    }
    void SeekBar(object s,MouseButtonEventArgs e)=>MoveTo(e.GetPosition(Bar).X/Math.Max(1,Bar.ActualWidth)*duration);
    void BarSize(object s,SizeChangedEventArgs e){if(!filling&&IsLoaded)UpdateMarker();}
    readonly Border head=new(){Background=InkOf("#FFCB73"),Width=2,Height=29,IsHitTestVisible=false};
    CamCut[]? marked;
    double barWidth;
    void UpdateMarker(){
        var mark=Here;
        Erase.IsEnabled=mark!=null;
        filling=true;
        if(mark!=null)Blend.SelectedIndex=Math.Max(0,Array.IndexOf(blends,mark.Fade));
        filling=false;
        var total=Draft.Switches.Length;
        Summary.Text=total==0?"Noch keine Wechsel   ·   Perspektive anklicken":total+" Wechsel"+(mark==null?"":"   ·   Marke bei "+TimeAt(mark.At));
        if(Selected is {} l){
            EditHint.Text=l.Hidden?"Spur ausgeblendet":!Engine.Available(l,At)?"Spur beginnt bei "+TimeAt(l.At)+" und endet bei "+TimeAt(l.End):Engine.ViewAt(Draft,At)==Engine.LayoutView?"":"Für die Gestaltung Taste 0 drücken.";
            EditHint.Visibility=EditHint.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
        }
        double width=Bar.ActualWidth;
        if(marked!=Draft.Cuts||barWidth!=width||Bar.Children.Count==0){
            marked=Draft.Cuts;barWidth=width;Bar.Children.Clear();
            foreach(var m in Draft.Switches.Where(x=>x.At<duration)){
                int track=Array.FindIndex(Draft.Lanes,l=>l.CameraId==m.Target&&Engine.Available(l,m.At));
                var text=m.Target==Engine.LayoutView?"PiP":Id(track);
                var b=new Border{Child=new TextBlock{Text=text,Foreground=InkOf("#101620"),FontWeight=FontWeights.Bold,FontSize=11},Background=InkOf(track<0?"#81DDCE":"#B7A1FF"),CornerRadius=new(3),Padding=new(4,3,4,3)};
                b.MouseLeftButtonDown+=(_,ev)=>{ev.Handled=true;MoveTo(m.At);};
                editor.GuideTip(b,TimeAt(m.At)+"   ·   "+text+"   ·   "+(m.Fade==0?"Harter Schnitt":"Blende "+m.Fade+" s")+". Anklicken und mit Entf entfernen.");
                Canvas.SetLeft(b,Math.Min(m.At/duration*width,Math.Max(0,width-26)));Canvas.SetTop(b,4);Bar.Children.Add(b);
            }
            Bar.Children.Add(head);
        }
        Canvas.SetLeft(head,Math.Min(width-2,At/duration*width));
    }
    internal void ChooseNumber(int key){
        if(key==0)Switch(-2);
        else if(key==1)Switch(-1);
        else if(key-2<visible.Length)Switch(visible[key-2]);
        else Info("An dieser Stelle ist keine Kamera für Taste "+key+" verfügbar.");
    }
    void Keyed(object sender,KeyEventArgs e){
        if(Keyboard.FocusedElement is TextBoxBase && e.Key==Key.Enter){
            e.Handled=true;SaveStyle(this,new());Seek.Focus();return;
        }
        if(Keyboard.FocusedElement is TextBoxBase||EditCam.IsDropDownOpen||Shape.IsDropDownOpen||Presets.IsDropDownOpen||Blend.IsDropDownOpen)return;
        if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key is Key.Z or Key.Y){History(e.Key==Key.Z?UndoEdit:RedoEdit,new());e.Handled=true;return;}
        if(Keyboard.Modifiers!=ModifierKeys.None)return;
        if(e.Key==Key.Escape&&drop){drop=false;Info("Pipette beendet.");}
        else if(e.Key==Key.Space){if(!e.IsRepeat)Toggle(this,new());}
        else if(e.Key==Key.Left)StepBack(this,new());
        else if(e.Key==Key.Right)StepNext(this,new());
        else if(e.Key==Key.Delete)Remove(this,new());
        else if(e.Key is >=Key.D0 and <=Key.D4){if(!e.IsRepeat)ChooseNumber(e.Key-Key.D0);}
        else if(e.Key is >=Key.NumPad0 and <=Key.NumPad4){if(!e.IsRepeat)ChooseNumber(e.Key-Key.NumPad0);}
        else return;
        e.Handled=true;
    }
    void Apply(object s,RoutedEventArgs e){DialogResult=true;}
    void LoadFields(){
        filling=true;drop=false;
        try{
            if(Selected is not {} l){Settings.IsEnabled=false;return;}
            var skin=StyleNow;
            Shape.SelectedIndex=skin.Shape;SizeBar.Value=l.Scale;PosX.Value=l.X*100;PosY.Value=l.Y*100;
            Edge.Value=skin.Border;Shadow.IsChecked=skin.Shadow;UseKey.IsChecked=skin.Key;
            Tolerance.Value=skin.Tolerance;Soft.Value=skin.Soft;OpacityBar.Value=l.Alpha;Zoom.Value=skin.Zoom;
            Ink.Background=InkOf(skin.Ink);Green.Background=InkOf(skin.Color);Labels();
        }finally{filling=false;}
    }
    void Labels(){
        SizeLabel.Text=$"Breite   {SizeBar.Value:0.#} %";ZoomLabel.Text=$"Zoom am Anfang   +{Zoom.Value:0} %";
        EdgeLabel.Text=$"Breite   {Edge.Value:0} %";OpacityLabel.Text=$"Deckkraft   {OpacityBar.Value:0} %";
        TolLabel.Text=$"Toleranz   {Tolerance.Value:0} %";SoftLabel.Text=$"Weiche Kante   {Soft.Value:0} %";
        KeyBox.Visibility=UseKey.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
    }
    void UpdateLayer(Layer edit,object? sender=null){
        var a=Draft.Lanes.ToArray();a[EditIndex]=edit;Push(Draft with{Layers=a},sender);
    }
    void Adjust(object sender){
        if(filling||Selected is not {} layer)return;
        var skin=StyleNow with{Shape=Shape.SelectedIndex,Border=(int)Edge.Value,Shadow=Shadow.IsChecked==true,Key=UseKey.IsChecked==true,
            Tolerance=(int)Tolerance.Value,Soft=(int)Soft.Value,Zoom=(int)Zoom.Value};
        var l=layer with{Cam=skin,Scale=sender==SizeBar?SizeBar.Value:layer.Scale,X=sender==PosX?PosX.Value/100:layer.X,
            Y=sender==PosY?PosY.Value/100:layer.Y,Alpha=(int)OpacityBar.Value};
        Labels();UpdateLayer(l,sender is Slider?sender:null);
    }
    void PickColor(object s,RoutedEventArgs e){
        if(Selected is not {} l)return;
        if(clock.IsRunning)MoveTo(At);
        string? c=Editor.NewTint(this,s==Ink?StyleNow.Ink:StyleNow.Color);
        if(c==null)return;
        UpdateLayer(l with{Cam=s==Ink?StyleNow with{Ink=c}:StyleNow with{Color=c,Key=true}});LoadFields();
    }
    void PickPixel(object s,RoutedEventArgs e){
        if(clock.IsRunning)MoveTo(At);
        if(!visible.Contains(EditIndex)){Info("Zuerst eine sichtbare Kamera wählen.");return;}
        drop=true;Info("Im kleinen Bild von "+Id(EditIndex)+" auf den Hintergrund klicken. Esc bricht ab.");
    }
    internal void TakePixel(int index,Image image,Point point){
        if(index!=EditIndex||!frames.TryGetValue(index,out var bmp)||Selected is not {} l){Info("Das kleine Kamerabild der ausgewählten Spur anklicken.");return;}
        double scale=Math.Min(image.ActualWidth/bmp.PixelWidth,image.ActualHeight/bmp.PixelHeight);
        int x=(int)Math.Floor((point.X-(image.ActualWidth-scale*bmp.PixelWidth)/2)/scale);
        int y=(int)Math.Floor((point.Y-(image.ActualHeight-scale*bmp.PixelHeight)/2)/scale);
        if(x<0||y<0||x>=bmp.PixelWidth||y>=bmp.PixelHeight){Info("Bitte direkt ins Bild klicken.");return;}
        byte[] rgb=new byte[4];bmp.CopyPixels(new Int32Rect(x,y,1,1),rgb,4,0);
        var hex=$"#{rgb[2]:X2}{rgb[1]:X2}{rgb[0]:X2}";
        UpdateLayer(l with{Cam=StyleNow with{Color=hex,Key=true}});LoadFields();Info("Hintergrundfarbe "+hex+" gewählt.");
    }
    void ResetStyle(object s,RoutedEventArgs e){
        if(Selected is {} l){UpdateLayer(l with{Cam=null,Alpha=100});LoadFields();}
    }
    void LoadPresets(){
        try{
            if(Directory.Exists(dir))foreach(var path in Directory.EnumerateFiles(dir,"*.json").Take(500)){
                try{
                    if(new FileInfo(path).Length>4096)continue;
                    var preset=JsonSerializer.Deserialize<CamPreset>(File.ReadAllText(path));
                    if(Engine.ValidCamPreset(preset))saved[Path.GetFileNameWithoutExtension(path)]=preset!;
                }catch{}
            }
            Presets.ItemsSource=saved.Keys.Order().ToArray();if(saved.Count>0)Presets.SelectedIndex=0;
        }catch(Exception e){Info(e.Message);}
    }
    internal void SaveStyle(object s,RoutedEventArgs e){
        if(Selected is not {} l)return;
        string name=PresetName.Text.Trim().TrimEnd('.');
        if(name.Length==0||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0){Info("Bitte einen gültigen Namen für die Vorlage eingeben.");return;}
        try{
            var preset=new CamPreset(StyleNow,l.X,l.Y,l.Scale,l.Alpha);
            Directory.CreateDirectory(dir);string path=Path.Combine(dir,name+".json");
            if(saved.ContainsKey(name)||File.Exists(path)){Info("Name bereits vergeben. Bitte einen anderen Namen eingeben.");return;}
            using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write))JsonSerializer.Serialize(file,preset);
            saved[name]=preset;Presets.ItemsSource=saved.Keys.Order().ToArray();Presets.SelectedItem=name;
            Info("Kameravorlage lokal gespeichert   ·   "+name);
        }catch(Exception ex){Info(ex.Message);}
    }
    internal void RestoreStyle(object s,RoutedEventArgs e){
        if(Selected is not {} l||Presets.SelectedItem is not string key){Info("Zuerst eine Vorlage wählen.");return;}
        var p=saved[key];UpdateLayer(l with{Cam=p.Style,X=p.X,Y=p.Y,Scale=p.Scale,Alpha=p.Alpha});LoadFields();
        Info("Vorlage angewendet. Strg+Z macht die Änderung rückgängig.");
    }
}

