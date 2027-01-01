using System.Windows;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using static System.Math;
namespace Studio;

public partial class Editor {
    void OpenMotion(object sender,RoutedEventArgs e){
        if(busy||Mouse.Captured!=null)return;
        Pause();ReturnToEdit();StopDemo();
        if(Current==null){Note("Lade ein Video oder die Testclips. Für eine Animation eine zusätzliche Spur auswählen.");return;}
        if(Item?.Kind=="Audio"){Note("Für Ton die Lautstärkekurve im Mixer bearbeiten.");return;}
        if(Item is {} lane&&(lane.Hidden||lane.At>=Duration)){Note("Spur zuerst einblenden und innerhalb des Projekts platzieren.");return;}
        var before=state;var n=selected;
        try{
            var dlg=new MotionDesk(this,state,index,n,ProjectTime);
            if(dlg.ShowDialog()!=true||before!=state)return;
            var changed=dlg.Result;
            if(changed==state)return;
            Remember();state=changed;lastControl=null;selected=-1;
            Refresh();Jump(dlg.ProjectTime);
            if(n>=0)ChooseLayer(n,false);
            Stage(true);Draw();UpdateTools();
            Note("Animation übernommen. Strg+Z macht den Schritt rückgängig. Den kompletten Film in der Projektvorschau prüfen.");
        }catch(Exception ex){Error(ex);}
    }
}

public partial class MotionDesk:Window {
    readonly Project original;
    readonly int main,lane,w,h;
    readonly double start;
    readonly double[] starts;
    readonly record struct Draft(Clip Clip,Layer? Layer,int Format);
    Draft edit,initial;
    readonly Stack<Draft> undo=[],redo=[];
    readonly Dictionary<string,(Slider slide,TextBlock tag)> fields=[];
    bool sync=true,closed;
    CancellationTokenSource? loading,scan;
    BitmapSource? source;
    MotionCanvas.Layout? box;
    readonly List<MaskPoint> mask=[];
    string mode="";
    Point press,center;
    PoseKey anchor=new(0,0,0,26,100);
    Draft beforeDrag;
    string drag="";
    int generation;
    bool Camera=>lane<0;
    Clip C=>edit.Clip;
    Layer L=>edit.Layer!;
    MotionPath PathData=>MotionPath.Init(L);
    double T=>Scrub.Value;
    double Epsilon=>.49/original.Fps;
    public double ProjectTime=>start+T;
    public Project Result{
        get{
            if(edit==initial)return original;
            if(Camera){var a=original.Clips.ToArray();a[main]=C;return original with{Clips=a,Format=edit.Format};}
            var b=original.Lanes.ToArray();b[lane]=L;return original with{Layers=b};
        }
    }
    static void Visible(UIElement b,bool show)=>b.Visibility=show?Visibility.Visible:Visibility.Collapsed;
    public MotionDesk(Editor owner,Project project,int clipIndex,int layerIndex,double time){
        original=project;Owner=owner;main=clipIndex;lane=layerIndex;
        starts=new double[project.Clips.Length];
        for(int i=1;i<starts.Length;i++)starts[i]=starts[i-1]+Round(project.Clips[i-1].Length*project.Fps)/project.Fps-Engine.Fade(project.Clips,i,project.Fps);
        edit=initial=new(project.Clips[main],Camera?null:project.Lanes[lane],project.Format);
        start=Camera?starts[main]:L.At;
        InitializeComponent();
        Height=Min(Height,SystemParameters.WorkArea.Height-20);Width=Min(Width,SystemParameters.WorkArea.Width-20);
        foreach(var type in new[]{typeof(Button),typeof(CheckBox),typeof(Slider),typeof(ScrollBar)})Resources[type]=owner.FindResource(type);
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        TitleLine.Text=Camera?"Kamerafahrt und Verfolgung":"Animationseditor";
        Heading.Text=Camera?$"V1    /    {C.Media.Width} × {C.Media.Height}    ·    Originalbild":L.Art>0?Titles28.Name(L.Art):L.Kind+"    /    "+L.Name;
        var size=Engine.Size(project);
        (w,h)=Camera?MotionCanvas.Size(C.Media.Width,C.Media.Height,1080):MotionCanvas.Size(size.w,size.h,1080);
        Frame.Width=w;Frame.Height=h;
        Scrub.Maximum=Max(0,Min(Camera?C.Length:L.Duration,Engine.Length(project)-start)-.001);
        Scrub.Value=Clamp(time-start,0,Scrub.Maximum);
        Scrub.SmallChange=1d/project.Fps;
        Visible(CameraPathTools,Camera);Visible(Effects,!Camera);Visible(Chroma,!Camera&&L.Kind=="Video");
        Visible(WideSettings,Camera&&Engine.Wide(C.Media));Visible(Auto,Camera);
        void Field(string name,double min,double max,string tip,bool key=false){
            var parent=key?KeySliders:Controls;
            var label=new TextBlock{Margin=new Thickness(0,4,0,1)};
            var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true,ToolTip=tip,Tag=name};
            fields[name]=(slider,label);parent.Children.Add(label);parent.Children.Add(slider);
            slider.ValueChanged+=Adjust;
        }
        if(Camera){
            Field("Zoom",100,500,"100 % zeigt den ganzen gewählten Ausschnitt, 200 % die halbe Breite.");
            if(Engine.Wide(C.Media))Field("16:9-Fokus",0,100,"Ausschnitt von ganz links nach ganz rechts verschieben.");
        }else{
            Field("Größe",1,100,"Größe der Ebene. Bei normalem Text entspricht 26 % der gewählten Schriftgröße.");
            Field("Drehung",-720,720,"Im Uhrzeigersinn in Grad drehen. Zwei volle Drehungen sind möglich.");
            Field("Deckkraft",0,100,"Sichtbarkeit an dieser Stelle bestimmen.");
            if(L.Kind=="Video"){
                Field("Toleranz",1,80,"Ähnliche Farben ebenfalls entfernen.",true);
                Field("Weiche Kante",0,50,"Farbgrenze weich auslaufen lassen.",true);
            }
        }
        Field("Horizontal",0,100,"Position innerhalb des freien Bereichs. Auf V1 erst hineinzoomen.");
        Field("Vertikal",0,100,"Höhe der Position im freien Bereich.");
        TrackHint.Text=Camera?"Vom Zeitzeiger bis zum Clipende. Die Suche ersetzt im Entwurf die Kamerapunkte dieses Clips. Bei Überbreite wechselt das Projekt auf 16:9 mit 1440p.":"Ein Motiv in V1 verfolgen. Die Ebene folgt ihm bis zum nächsten Schnitt oder Spurende. Ersetzt die bisherigen Punkte im Entwurf.";
        Guide.Text=Camera?"Rahmen ziehen oder mit dem Mausrad zoomen. Mit K Punkte setzen.":"Mitte ziehen zum Verschieben, Ecken für die Größe, runder Griff zum Drehen. Änderungen setzen automatisch einen Punkt.";
        Status.Text="Entwurf   ·   Nur Übernehmen ändert das Projekt. Die Vorschau läuft stumm bis zum Schnitt.";
        if(!Camera&&L.Kind=="Bild")source=Editor.DecodePicture(L.Value);
        Board.MouseWheel+=Wheel;
        Closed+=(_,_)=>{closed=true;Stop();scan?.Cancel();loading?.Cancel();};
        Loaded+=(_,_)=>{Sync();LoadStill();};
        owner.GuideTips(this);sync=false;
    }
    (Clip clip,double t) MainHere(){
        if(Camera)return(C,C.Start+T);
        int i=Array.FindLastIndex(starts,t=>t<=ProjectTime);
        var c=original.Clips[Max(0,i)];return(c,Clamp(c.Start+ProjectTime-starts[Max(0,i)],c.Start,c.End));
    }
    async void LoadStill(){
        if(closed)return;
        loading?.Cancel();var job=loading=new();int id=++generation;
        try{
            await Task.Delay(95,job.Token);
            var (clip,t)=MainHere();
            var back=await Tracking.Still(clip,t,1080,Camera||mode=="target",job.Token);
            BitmapSource? front=source;
            if(!Camera&&L.Kind=="Video")front=await Tracking.Still(new Clip(L.Input!,L.Offset,L.Offset+L.Duration),L.Offset+T,960,true,job.Token);
            if(id!=generation||closed)return;
            source=front;Back.Source=back;Paint();
        }catch(OperationCanceledException){}
        catch(Exception ex){if(!job.IsCancellationRequested)Status.Text="Standbild nicht verfügbar. "+ex.Message;}
        finally{if(loading==job)loading=null;job.Dispose();}
    }
    void SeekTo(object s,RoutedPropertyChangedEventArgs<double> e){
        if(sync)return;
        if(mode!="")ClearMode();
        if(!ticking)Stop();Sync();if(!ticking)LoadStill();
    }
    double[] Times()=>Camera?(C.Camera??[]).Select(k=>k.At-C.Start).ToArray():L.PathFx==null?[]:PathData.Keys.Select(k=>k.T-PathData.Origin).ToArray();
    void Previous(object s,RoutedEventArgs e){Stop();Scrub.Value=Max(0,Times().LastOrDefault(t=>t<T-Epsilon));}
    void Next(object s,RoutedEventArgs e){Stop();Scrub.Value=Min(Scrub.Maximum,Times().FirstOrDefault(t=>t>T+Epsilon,Scrub.Maximum));}
    void MarkSize(object s,SizeChangedEventArgs e){if(!sync)DrawMarks();}
    void DrawMarks(){
        Marks.Children.Clear();
        var times=Times().Where(t=>t>=0&&t<=Scrub.Maximum+.0011).ToArray();
        Count.Text=$"{times.Length} Punkte   ·   {Scrub.Maximum+.001:0.00} s";
        double X(double t)=>Clamp(t/Max(.001,Scrub.Maximum),0,1)*Max(0,Marks.ActualWidth-14);
        foreach(double t in times){
            var pt=new Polygon{Points=[new(7,1),new(14,8),new(7,15),new(0,8)],Fill=Abs(t-T)<Epsilon?Brushes.Gold:Brushes.Turquoise,Cursor=Cursors.Hand,ToolTip=$"Zum Punkt bei {t:0.000} s springen."};
            pt.MouseLeftButtonDown+=(_,_)=>{Stop();Scrub.Value=Min(t,Scrub.Maximum);};Marks.Children.Add(pt);Canvas.SetLeft(pt,X(t));Canvas.SetTop(pt,3);
        }
        double x=X(T)+7;Marks.Children.Add(new Line{X1=x,X2=x,Y2=22,Stroke=Brushes.Orange,StrokeThickness=2,IsHitTestVisible=false});
    }
    void Sync(){
        sync=true;
        try{
            UndoOne.IsEnabled=undo.Count>0&&scan==null;RedoOne.IsEnabled=redo.Count>0&&scan==null;
            Clock.Text=$"{TimeSpan.FromSeconds(ProjectTime):hh\\:mm\\:ss\\.fff}   /   +{T:0.000} s";
            void Set(string name,double value){
                if(!fields.TryGetValue(name,out var f))return;
                f.slide.Value=value;f.tag.Text=$"{name}     {value:0.#}"+(name=="Drehung"?"°":" %");
            }
            if(Camera){
                var p=Engine.Pose(C,C.Start+T);
                Set("Zoom",100*p.Zoom);Set("Horizontal",p.PanX*100);Set("Vertikal",p.PanY*100);
                Fit.IsChecked=C.FocusX.HasValue;Set("16:9-Fokus",p.Focus*.1);
                if(fields.TryGetValue("16:9-Fokus",out var focusField))focusField.slide.IsEnabled=C.FocusX.HasValue;
                Smooth.IsChecked=!C.LinearCamera;
                foreach(var name in new[]{"Horizontal","Vertikal"}){
                    var field=fields[name];field.slide.IsEnabled=p.Zoom>1.00001;
                    field.slide.Opacity=field.tag.Opacity=field.slide.IsEnabled?1:.56;
                }
                KeyInfo.Text=FullFrame?"Ganzes Bild   ·   100 %":C.FocusX.HasValue?"YouTube   /   16:9":"Originalformat";
            }else{
                var a=PathData;var k=a.At(T);
                Set("Größe",k.Scale);Set("Drehung",k.Turn);Set("Deckkraft",k.Alpha);Set("Horizontal",k.X*100);Set("Vertikal",k.Y*100);
                Depth.IsChecked=a.Shadow;Reflection.IsChecked=a.Mirror;Glow.IsChecked=a.Glow;Smooth.IsChecked=a.Smooth;
                Tint.Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(a.Ink));
                var style=L.Cam??new();
                KeyColor.IsChecked=style.Key;Set("Toleranz",style.Tolerance);Set("Weiche Kante",style.Soft);
                Dropper.Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(style.Color));
                KeyInfo.Text=a.Mask.Length>0?$"Maske   ·   {a.Mask.Length} Punkte":"Position und Größe";
            }
            Paint();DrawMarks();
        }finally{sync=false;}
    }

    static readonly Brush Mint=Brushes.Turquoise;
    void Dot(Point p,bool round=false){
        Shape handle=round?new Ellipse():new Rectangle();
        handle.Width=handle.Height=round?18:13;handle.Fill=round?Brushes.Gold:Mint;handle.Stroke=Brushes.Black;handle.StrokeThickness=2;
        Board.Children.Add(handle);Canvas.SetLeft(handle,p.X-handle.Width/2);Canvas.SetTop(handle,p.Y-handle.Height/2);
    }
    Point[] grips=[];
    Point rot;
    void Paint(){
        Board.Children.Clear();
        if(mode is "target" or "pick"){Front.Source=null;if(mode=="target")DrawGuide();return;}
        if(!Camera&&scan!=null){Front.Source=null;DrawGuide();return;}
        if(Camera){
            Rect r=Tracking.View(C,C.Start+T,w,h);
            var border=new System.Windows.Shapes.Path{
                Data=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(new(0,0,w,h)),new RectangleGeometry(r)),
                Fill=new SolidColorBrush(Color.FromArgb(158,1,7,18))};
            Board.Children.Add(border);
            var crop=new Rectangle{Width=r.Width,Height=r.Height,Stroke=Mint,StrokeThickness=3};
            Canvas.SetLeft(crop,r.X);Canvas.SetTop(crop,r.Y);Board.Children.Add(crop);
            foreach(double q in new[]{1/3d,2/3d}){
                Board.Children.Add(new Line{X1=r.X+r.Width*q,X2=r.X+r.Width*q,Y1=r.Y,Y2=r.Bottom,Stroke=Brushes.White,Opacity=.4});
                Board.Children.Add(new Line{Y1=r.Y+r.Height*q,Y2=r.Y+r.Height*q,X1=r.X,X2=r.Right,Stroke=Brushes.White,Opacity=.4});
            }
            DrawGuide();return;
        }
        if(L.Kind!="Text"&&source==null)return;
        var path=PathData;
        if(mode=="mask")path=path with{Mask=[]};
        box=MotionCanvas.Place(L,w,h,T,source);
        Front.Source=MotionCanvas.Render(box,path,w,h);
        grips=[box.Map(new(0,0)),box.Map(new(1,0)),box.Map(new(1,1)),box.Map(new(0,1))];
        if(run!=null)return;
        Board.Children.Add(new Polygon{Points=new(grips),Stroke=Mint,StrokeThickness=2,StrokeDashArray=[5,3]});
        if(mode=="mask"){
            Board.Children.Add(new Polyline{Points=new(mask.Select(box.Map)),Stroke=Brushes.Gold,StrokeThickness=3});
            foreach(var p in mask)Dot(box.Map(p));return;
        }
        foreach(var p in grips)Dot(p);
        var mid=box.Map(new(.5,0));rot=box.Rotate(new(box.Mid.X,box.Box.Top-34));
        if(rot.Y<10||rot.Y>h-10||rot.X<10||rot.X>w-10)rot=box.Rotate(new(box.Mid.X,box.Box.Top+25));
        Board.Children.Add(new Line{Stroke=Brushes.Gold,StrokeThickness=2,X1=mid.X,Y1=mid.Y,X2=rot.X,Y2=rot.Y});Dot(rot,true);
    }
    void Change(Draft d,bool remember=true){
        if(edit==d)return;
        if(remember){undo.Push(edit);redo.Clear();}
        edit=d;Sync();
    }
    void History(object sender,RoutedEventArgs e){
        if(scan!=null||mode!="")return;
        Stop();ClearMode();
        var (from,to)=sender==UndoOne?(undo,redo):(redo,undo);
        if(from.Count==0)return;
        to.Push(edit);edit=from.Pop();Sync();LoadStill();
    }
    void Put(PoseKey k,bool remember=true){
        try{Change(edit with{Layer=L with{PathFx=PathData.Put(k,Epsilon)}},remember);}
        catch(IOException ex){Status.Text=ex.Message;Sync();}
    }
    void CameraPoint(CameraKey k,bool remember=true){
        try{Change(edit with{Clip=Engine.PutKey(C,k,Epsilon)},remember);}
        catch(IOException ex){Status.Text=ex.Message;Sync();}
    }
    void PutNow(object s,RoutedEventArgs e){
        Stop();if(Camera)CameraPoint(Engine.Pose(C,C.Start+T));else Put(PathData.At(T));
    }
    void Remove(object s,RoutedEventArgs e){
        Stop();
        if(Camera){
            var rest=(C.Camera??[]).Where(k=>Abs(k.At-C.Start-T)>Epsilon).ToArray();
            if(rest.Length!=(C.Camera?.Length??0))Change(edit with{Clip=rest.Length==0?Engine.Freeze(C,C.Start+T):C with{Camera=rest}});
        }else if(L.PathFx!=null){
            var rest=PathData.Keys.Where(k=>Abs(k.T-PathData.Origin-T)>Epsilon).ToArray();
            if(rest.Length==0){Status.Text="Der letzte Punkt hält die Gestaltung fest. Zum Entfernen „Animation zurücksetzen“ wählen.";return;}
            if(rest.Length<PathData.Keys.Length)Change(edit with{Layer=L with{PathFx=PathData with{Keys=rest}}});
        }
    }
    DateTime last;object? lastInput;
    void Adjust(object s,RoutedPropertyChangedEventArgs<double> e){
        if(sync||scan!=null||mode!="")return;
        Stop();
        bool remember=lastInput!=s||(DateTime.Now-last).TotalMilliseconds>450||redo.Count>0;
        last=DateTime.Now;lastInput=s;
        var name=(string)((Slider)s).Tag;var v=e.NewValue;
        if(Camera){
            var k=Engine.Pose(C,C.Start+T);
            CameraPoint(name switch{"Zoom"=>k with{Zoom=v/100},"Horizontal"=>k with{PanX=v/100},"Vertikal"=>k with{PanY=v/100},_=>k with{Focus=(int)Round(v*10)}},remember);
        }else if(name is "Toleranz" or "Weiche Kante"){
            var c=L.Cam??new();
            Change(edit with{Layer=L with{Cam=name=="Toleranz"?c with{Tolerance=(int)v}:c with{Soft=(int)v}}},remember);
        }else{
            var k=PathData.At(T);
            Put(name switch{"Größe"=>k with{Scale=v},"Drehung"=>k with{Turn=v},"Deckkraft"=>k with{Alpha=(int)v},"Horizontal"=>k with{X=v*.01},_=>k with{Y=v*.01}},remember);
        }
    }
    void StyleChanged(object s,RoutedEventArgs e){
        if(sync)return;Stop();
        if(Camera)Change(edit with{Clip=C with{LinearCamera=Smooth.IsChecked!=true}});
        else if(s==KeyColor)Change(edit with{Layer=L with{Cam=(L.Cam??new CamStyle()) with{Key=KeyColor.IsChecked==true}}});
        else Change(edit with{Layer=L with{PathFx=PathData with{Shadow=Depth.IsChecked==true,Mirror=Reflection.IsChecked==true,Glow=Glow.IsChecked==true,Smooth=Smooth.IsChecked==true}}});
    }
    void Ink(object s,RoutedEventArgs e){
        if(Editor.NewTint(this,PathData.Ink) is string ink)Change(edit with{Layer=L with{PathFx=PathData with{Glow=true,Ink=ink}}});
    }
    void Aspect(object s,RoutedEventArgs e){
        bool wide=Fit.IsChecked==true;
        Change(edit with{Clip=C with{FocusX=wide?500:null},Format=wide?6:initial.Format});
    }
    void ResetMotion(object s,RoutedEventArgs e){
        ClearMode();Stop();
        Change(Camera?edit with{Clip=Engine.Freeze(C,C.Start+T)}:edit with{Layer=L with{PathFx=null}});
    }
    void ClearMode(){
        string old=mode;mode="";pointer=null;mask.Clear();
        if(old=="aim"||old=="target")Status.Text="Entwurf   ·   Nur Übernehmen ändert das Projekt.";
        if(!Camera)Guide.Text="Mitte ziehen zum Verschieben, Ecken für die Größe, runder Griff zum Drehen. Änderungen setzen automatisch einen Punkt.";Mask.Content="Maske zeichnen";
        Settings.IsEnabled=Transport.IsEnabled=Scrub.IsEnabled=ApplyButton.IsEnabled=Track.IsEnabled=Auto.IsEnabled=Reset.IsEnabled=true;
        if(old=="pick"){Back.Stretch=Stretch.Uniform;Back.Source=null;}
        if(old is "target" or "pick")LoadStill();
        if(old!="")Sync();
    }
    void DrawMask(object s,RoutedEventArgs e){
        Stop();
        if(mode=="mask"){
            if(mask.Count<3){Status.Text="Mindestens drei Punkte setzen. Esc verwirft die Zeichnung.";return;}
            var points=mask.ToArray();ClearMode();
            Change(edit with{Layer=L with{PathFx=PathData with{Mask=points}}});Status.Text="Maske geschlossen. Sie folgt der Ebene.";return;
        }
        if(box==null)return;
        mode="mask";mask.Clear();Mask.Content="Maske schließen";
        Status.Text="In der Ebene mit gedrückter Maustaste zeichnen oder Eckpunkte setzen. Enter schließt die Maske. Esc bricht ab.";
        Transport.IsEnabled=Scrub.IsEnabled=ApplyButton.IsEnabled=Track.IsEnabled=false;Paint();
    }
    void ClearMask(object s,RoutedEventArgs e){ClearMode();Change(edit with{Layer=L with{PathFx=PathData with{Mask=[]}}});}
    internal void AddPoint(Point pt){
        if(box==null||mask.Count>=128)return;var u=box.Local(pt);
        if(u.X<0||u.X>1||u.Y<0||u.Y>1)return;
        if(mask.Count==0||(box.Map(mask[^1])-pt).Length>6){mask.Add(u);Paint();}
    }
    internal void ReadColor(BitmapSource raw,Point p){
        var px=new byte[4];raw.CopyPixels(new Int32Rect((int)(p.X*raw.PixelWidth),(int)(p.Y*raw.PixelHeight),1,1),px,4,0);
        string color=$"#{px[2]:X2}{px[1]:X2}{px[0]:X2}";
        ClearMode();Change(edit with{Layer=L with{Cam=(L.Cam??new CamStyle()) with{Key=true,Color=color}}});Status.Text="Farbe gewählt   ·   "+color;
    }
    void Down(object s,MouseButtonEventArgs e){
        if(scan!=null)return;
        Stop();press=e.GetPosition(Board);
        if(mode=="aim"||QuickAim){AimHere(press);e.Handled=true;return;}
        if(mode=="mask"){AddPoint(press);Board.CaptureMouse();return;}
        if(mode is "pick" or "target"){
            if(loading!=null||Back.Source is not BitmapSource raw){Status.Text="Standbild wird geladen …";return;}
            double r=Min(w/(double)raw.PixelWidth,h/(double)raw.PixelHeight);
            var p=new Point(.5+(press.X-w*.5)/(raw.PixelWidth*r),.5+(press.Y-h*.5)/(raw.PixelHeight*r));
            if(p.X<0||p.X>=1||p.Y<0||p.Y>=1)return;
            if(mode=="target"){mode="";pointer=press;StartScan(p);return;}
            ReadColor(raw,p);return;
        }
        beforeDrag=edit;
        if(Camera)drag="view";
        else if(box!=null){
            center=box.Mid;anchor=box.Key;
            var p=box.Local(press);
            drag=(rot-press).Length<=16?"turn":grips.Any(g=>(g-press).Length<=17)?"size":p.X is >=0 and <=1&&p.Y is >=0 and <=1?"move":"";
        }
        if(drag!="")Board.CaptureMouse();
    }
    void MovePointer(object s,MouseEventArgs e){
        if(!Board.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed){PointerAt(e.GetPosition(Board));return;}
        var p=e.GetPosition(Board);
        if(mode=="mask"){AddPoint(p);return;}
        Vector d=p-press;
        if(d.Length<1)return;
        if(Camera){
            var previous=beforeDrag.Clip;var a=Engine.Pose(previous,previous.Start+T);
            var rect=Tracking.View(previous,a.At,w,h);
            double cw=w*Engine.ViewWidth(previous)/(double)previous.Media.Width;
            double left=Clamp(rect.Left+d.X,0,Max(0,w-rect.Width));
            double edge=Clamp(left-(cw-rect.Width)*a.PanX,0,Max(0,w-cw));
            CameraPoint(a with{Focus=cw>=w?500:(int)Round(1000*edge/(w-cw)),PanX=Clamp((left-edge)/Max(.001,cw-rect.Width),0,1),PanY=Clamp((rect.Y+d.Y)/Max(.001,h-rect.Height),0,1)},false);
        }else if(box!=null){
            if(drag=="move")Put(anchor with{X=Clamp(anchor.X+d.X/Max(1,w-box.Box.Width),0,1),Y=Clamp(anchor.Y+d.Y/Max(1,h-box.Box.Height),0,1)},false);
            if(drag=="size")Put(anchor with{Scale=Clamp(anchor.Scale*(p-center).Length/Max(1,(press-center).Length),1,100)},false);
            if(drag=="turn"&&(p-center).Length>1)Put(anchor with{Turn=Clamp(anchor.Turn+Vector.AngleBetween(press-center,p-center),-720,720)},false);
        }
    }
    void Up(object s,MouseButtonEventArgs e){
        Board.ReleaseMouseCapture();
        if(drag!=""&&beforeDrag!=edit){undo.Push(beforeDrag);redo.Clear();Sync();}
        drag="";if(Camera)Paint();
    }
    void Wheel(object s,MouseWheelEventArgs e){
        if(mode=="aim"){pointer=e.GetPosition(Board);goalZoom=Clamp(goalZoom+Sign(e.Delta)*.05,Engine.ViewWidth(C)==C.Media.Width?1.05:1,5);Paint();e.Handled=true;return;}
        if(mode!=""||scan!=null)return;
        var field=fields[Camera?"Zoom":"Größe"].slide;
        field.Value=Clamp(field.Value+Sign(e.Delta)*(Camera?5:2),field.Minimum,field.Maximum);e.Handled=true;
    }

    void SelectMode(string value){
        Stop();pointer=null;mode=value;UndoOne.IsEnabled=RedoOne.IsEnabled=Settings.IsEnabled=Transport.IsEnabled=Scrub.IsEnabled=ApplyButton.IsEnabled=Track.IsEnabled=Auto.IsEnabled=Reset.IsEnabled=false;
        if(value=="pick"){
            Back.Source=source;Status.Text="Die zu entfernende Farbe direkt im Kamerabild anklicken. Esc bricht ab.";
        }else{
            Back.Source=null;LoadStill();Status.Text="Kontrastreiches Motiv in der Originalaufnahme anklicken. Esc bricht ab.";
        }
        Paint();
    }
    void Pick(object s,RoutedEventArgs e){if(mode!="")return;Stop();if(source!=null&&loading==null)SelectMode("pick");else Status.Text="Bitte warten, bis das Kamerabild geladen ist.";}
    void Target(object s,RoutedEventArgs e)=>SelectMode("target");
    void AutoTrack(object s,RoutedEventArgs e)=>StartScan(null);
    void CancelScan(object s,RoutedEventArgs e)=>scan?.Cancel();
    async void StartScan(Point? p){
        if(scan!=null)return;
        Stop();
        var (clip,t)=MainHere();
        double len=Min(clip.End-t,Scrub.Maximum-T+.001);
        if(!Camera)len=Min(len,starts.FirstOrDefault(x=>x>ProjectTime+.001,double.MaxValue)-ProjectTime);
        if(len<.35){ClearMode();LoadStill();Sync();Status.Text="Zu nah am Clipende. Erst etwas zurückgehen.";return;}
        if(p==null)pointer=null;var job=scan=new();Progress.Value=0;
        Visible(Progress,true);Visible(StopScan,true);
        UndoOne.IsEnabled=RedoOne.IsEnabled=Settings.IsEnabled=Transport.IsEnabled=Scrub.IsEnabled=ApplyButton.IsEnabled=Track.IsEnabled=Auto.IsEnabled=Reset.IsEnabled=false;
        Status.Text="Bewegung wird auf diesem PC untersucht …";Paint();
        try{
            var result=await Tracking.Track(clip with{Start=t,End=t+len},p,new Progress<double>(v=>{if(scan==job)Progress.Value=v;}),job.Token);
            job.Token.ThrowIfCancellationRequested();
            Follow(result,clip,t);
            Status.Text=$"{result.Points.Length} Punkte aus {result.Frames} Bildern   ·   Position {result.Held}× gehalten. Bewegung prüfen. Erst Übernehmen ändert das Projekt.";
        }catch(OperationCanceledException){Status.Text="Suche abgebrochen. Der Entwurf bleibt erhalten.";}
        catch(Exception ex){Status.Text="Verfolgung angehalten. "+ex.Message;}
        finally{
            job.Dispose();scan=null;
            if(!closed){Visible(Progress,false);Visible(StopScan,false);ClearMode();Sync();LoadStill();}
        }
    }
    internal void Follow(Tracking.Result result,Clip clip,double t){
        if(Camera){
            bool wide=Engine.Wide(C.Media);
            double zoom=Max(wide?1:1.55,Engine.Pose(C,t).Zoom);
            Change(edit with{Clip=Tracking.Follow(C,result,t,zoom,wide),Format=wide?6:edit.Format});return;
        }
        if(box==null)return;
        var k=PathData.At(T);
        double aspect=Engine.ViewWidth(clip)/(double)clip.Media.Height;
        double cw=Min(w,h*aspect),ch=cw/aspect;
        double bw=box.Box.Width,bh=box.Box.Height;
        if(bw>=w*.98&&bh>=h*.98){
            double factor=.32;k=k with{Scale=Max(1,k.Scale*factor)};bw*=factor;bh*=factor;
        }
        var keys=result.Points.Select(item=>{
            Rect view=Tracking.View(clip,t+item.Time,1,1);
            double x=(item.X-view.Left)/view.Width,y=(item.Y-view.Top)/view.Height;
            if(clip.Look==7)x=1-x;if(clip.Look==14)y=1-y;
            return k with{T=k.T+item.Time,X=Clamp(.5+(x-.5)*cw/Max(1,w-bw),0,1),Y=Clamp(.5+(y-.5)*ch/Max(1,h-bh),0,1)};
        }).ToArray();
        Change(edit with{Layer=L with{PathFx=PathData with{Keys=keys,Smooth=false}}});
    }
    void Apply(object s,RoutedEventArgs e){
        if(scan!=null||mode!="")return;
        Stop();try{
            if(Camera)Engine.CheckCamera(C);else L.PathFx?.Validate();
            DialogResult=true;
        }catch(IOException ex){Status.Text=ex.Message;}
    }
    void Keyed(object s,KeyEventArgs e){
        if(e.Key==Key.Escape&&(scan!=null||mode!="")){e.Handled=true;if(scan!=null)scan.Cancel();else ClearMode();return;}
        if(mode=="mask"&&e.Key==Key.Enter){DrawMask(this,new());e.Handled=true;return;}
        if(scan!=null||mode!="")return;
        if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key is Key.Z or Key.Y)History(e.Key==Key.Z?UndoOne:RedoOne,new());
        else if(e.Key==Key.K)PutNow(this,new());
        else if(e.Key==Key.Delete)Remove(this,new());
        else if(e.Key==Key.Space)Run(this,new());
        else if(e.Key is Key.Left or Key.Right){Stop();Scrub.Value=Clamp(T+(e.Key==Key.Left?-1:1)/(double)original.Fps,0,Scrub.Maximum);}
        else return;
        e.Handled=true;
    }
}

