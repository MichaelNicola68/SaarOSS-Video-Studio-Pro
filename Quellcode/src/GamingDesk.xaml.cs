using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Shapes;
using static System.Math;
namespace Studio;
public partial class Editor {
    async void OpenGame(object s,RoutedEventArgs e){
        if(busy||Current==null||MainLocked())return;
        Pause();ReturnToEdit();StopDemo();
        if(Current is not Clip c)return;
        if(!Engine.Wide(c.Media)&&c.Media.Width*9!=c.Media.Height*16){Note("Gaming ist für Breitbildaufnahmen ab 16:9 vorgesehen.");return;}
        var p=state;double time=Seek.Value;
        BitmapSource? image=null;
        await Work("Originalbild laden …",async ct=>image=await Tracking.Still(c,time,1920,true,ct));
        if(image==null||state!=p)return;
        var d=new GamingDesk(this,c,p.Format,time,image);
        if(d.ShowDialog()!=true)return;
        var clips=Clips.Select((v,i)=>i==index||d.ForAll&&v.Media.Width==c.Media.Width&&v.Media.Height==c.Media.Height?d.Change(v):v).ToArray();
        Remember();state=p with{Clips=clips,Format=d.Output};selected=-1;Refresh(time);
        Note("Gaming übernommen. In der Projektvorschau siehst du alle Effekte und Spuren zusammen.");
    }
}
public partial class GamingDesk:Window {
    readonly Clip clip;readonly int previous;readonly double time;readonly BitmapSource still;
    readonly List<HudPart> parts;
    int sel;bool vertical,reset,sync=true;Point start;Rect initial;
    static readonly string[] inks=["#FFBD62","#64E4CF","#95B8FF","#F99DC4","#CBACFF","#EEEC85"];
    static Brush Ink(string v)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(v));
    public GamingDesk(Editor owner,Clip c,int format,double t,BitmapSource image){
        InitializeComponent();Owner=owner;clip=c;time=t;previous=format;still=image;
        foreach(var type in new[]{typeof(Button),typeof(CheckBox),typeof(Slider),typeof(ScrollBar)})Resources[type]=owner.FindResource(type);
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        Height=Min(Height,SystemParameters.WorkArea.Height-20);Width=Min(Width,SystemParameters.WorkArea.Width-20);
        CenterX.Value=c.FocusX??500;CenterX.IsEnabled=c.Camera is not {Length:>0};
        parts=[..c.Game?.Parts??[]];vertical=c.Game?.Vertical??format==3;
        SourceText.Text=$"01    Original    /    {c.Media.Width} × {c.Media.Height}     ·     Rahmen zeichnen";
        Raw.Width=image.PixelWidth;Raw.Height=image.PixelHeight;
        sync=false;Select(parts.Count-1);owner.GuideTips(this);
    }
    public bool ForAll=>All.IsChecked==true;
    public int Output=>reset?clip.Game?.PreviousFormat??previous:vertical?3:clip.Media.Height>=1440?6:2;
    public Clip Change(Clip v)=>reset?(v.Game==null?v:v with{Game=null,FocusX=v.Game.PreviousFocus}):
        v with{FocusX=(int)CenterX.Value,Game=new(vertical,parts.ToArray(),v.Game==null?v.FocusX:v.Game.PreviousFocus,v.Game?.PreviousFormat??previous)};
    void Apply(object s,RoutedEventArgs e)=>DialogResult=true;
    void Reset(object s,RoutedEventArgs e){reset=true;DialogResult=true;}
    void Mode(object s,RoutedEventArgs e){vertical=s==Portrait;Paint();}
    void Update(object s,RoutedEventArgs e)=>Paint();
    void Preset(object s,RoutedEventArgs e)=>Add(int.Parse((string)((Button)s).Tag));
    internal void Add(int i){
        if(parts.Count>=6){SizeLabel.Text="Maximal sechs Anzeigen pro Clip.";return;}
        parts.Add(i switch{
            0=>new("Leben",.01,.71,.13,.26,.025,.966,.21),
            1=>new("Minikarte",.89,.025,.10,.31,.975,.035,.18),
            2=>new("Aktionen",.365,.84,.27,.15,.5,.975,.48),
            _=>new("Ausschnitt",.05,.08,.14,.23,.04,.05,.22)});
        Select(parts.Count-1);
    }
    void DropPart(object s,RoutedEventArgs e){if(sel<0)return;parts.RemoveAt(sel);Select(Min(sel,parts.Count-1));}
    void Select(int n){
        sel=n;sync=true;List.Children.Clear();ScalePart.IsEnabled=Delete.IsEnabled=n>=0;
        for(int i=0;i<parts.Count;i++){
            int j=i;
            var b=new Button{Content=$"●    {i+1}     {parts[i].Label}",HorizontalContentAlignment=HorizontalAlignment.Left,Background=Ink(i==sel?"#324357":"#202737"),Foreground=Ink(inks[i]),ToolTip="Auswählen und im Original neu einrahmen oder unten verschieben."};
            b.Click+=(_,_)=>Select(j);List.Children.Add(b);
        }
        ScalePart.Value=sel<0?20:parts[sel].Size*100;sync=false;Paint();
    }
    void Adjust(object s,RoutedPropertyChangedEventArgs<double> e){
        if(sync)return;
        if(s==ScalePart&&sel>=0)parts[sel]=parts[sel] with{Size=Clamp(e.NewValue/100,.04,.95)};
        Paint();
    }
    void Paint(){
        if(sync)return;
        var c=Change(clip);
        Landscape.Background=Ink(vertical?"#242B39":"#1E504D");Portrait.Background=Ink(!vertical?"#242B39":"#1E504D");
        Screen.MaxWidth=Phone.IsChecked==true?350:double.PositiveInfinity;Screen.MaxHeight=Phone.IsChecked==true?310:double.PositiveInfinity;
        CenterLabel.Text=CenterX.IsEnabled?$"Bildausschnitt horizontal    {CenterX.Value/10:0} %":"Bildausschnitt folgt Kamerapunkten";
        SizeLabel.Text=sel<0?"Noch keine Anzeige gewählt":$"Breite    {ScalePart.Value:0} %   ·   {parts.Count} / 6";
        int tw=Engine.ViewWidth(c),th=c.Media.Height;
        ResultView.Width=tw;ResultView.Height=th;
        DestText.Text="02    "+(vertical?"Shorts    /    1080 × 1920":Output==6?"YouTube    /    2560 × 1440":"YouTube    /    1920 × 1080")+"     ·     Layout ohne Effekte";
        Raw.Children.Clear();ResultView.Children.Clear();
        var view=Tracking.View(c,time,Raw.Width,Raw.Height);
        void Draw(Canvas canvas,Rect dest,Rect src,string? color=null,int id=-1){
            var r=new Rectangle{Width=dest.Width,Height=dest.Height,Fill=new ImageBrush(still){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=src,Stretch=Stretch.Fill},Tag=id};
            if(color!=null){r.Stroke=Ink(color);r.StrokeThickness=canvas==Raw?5:6;}
            if(id>=0){r.Cursor=Cursors.SizeAll;r.ToolTip=parts[id].Label+"   ·   Ziehen zum Positionieren, Mausrad für die Größe.";}
            Canvas.SetLeft(r,dest.Left);Canvas.SetTop(r,dest.Top);canvas.Children.Add(r);
        }
        var full=new Rect(0,0,Raw.Width,Raw.Height);Draw(Raw,full,full);
        Raw.Children[0].Opacity=.48;
        Draw(Raw,view,view,"#E4F3FF");Draw(ResultView,new(0,0,tw,th),view);
        for(int i=0;i<parts.Count;i++){
            var a=parts[i];var r=new Rect(a.X*Raw.Width,a.Y*Raw.Height,a.W*Raw.Width,a.H*Raw.Height);
            Draw(Raw,r,r,inks[i]);var b=a.Box(c.Media.Width,th,tw,th);
            Draw(ResultView,new(b.left,b.top,b.width,b.height),r,i==sel?inks[i]:null,i);
        }
    }
    void StartBox(object s,MouseButtonEventArgs e){
        if(sel<0)Add(3);start=e.GetPosition(Raw);Raw.CaptureMouse();e.Handled=true;
    }
    void MoveBox(object s,MouseEventArgs e){
        if(!Raw.IsMouseCaptured||sel<0)return;
        var p=e.GetPosition(Raw);
        var r=new Rect(start,new Point(Clamp(p.X,0,Raw.Width),Clamp(p.Y,0,Raw.Height)));
        if(r.Width<.005*Raw.Width||r.Height<.005*Raw.Height)return;
        parts[sel]=parts[sel] with{X=r.X/Raw.Width,Y=r.Y/Raw.Height,W=r.Width/Raw.Width,H=r.Height/Raw.Height};Paint();
    }
    void EndBox(object s,MouseButtonEventArgs e){MoveBox(s,e);Raw.ReleaseMouseCapture();}
    void StartDrag(object s,MouseButtonEventArgs e){
        if(e.OriginalSource is not Rectangle{Tag:int i}||i<0)return;
        Select(i);start=e.GetPosition(ResultView);
        var b=parts[i].Box(clip.Media.Width,clip.Media.Height,(int)ResultView.Width,(int)ResultView.Height);
        initial=new Rect(b.left,b.top,b.width,b.height);ResultView.CaptureMouse();e.Handled=true;
    }
    void MoveDrag(object s,MouseEventArgs e){
        if(!ResultView.IsMouseCaptured||sel<0)return;
        var d=e.GetPosition(ResultView)-start;
        parts[sel]=parts[sel] with{U=Clamp((initial.X+d.X)/Max(1,ResultView.Width-initial.Width),0,1),V=Clamp((initial.Y+d.Y)/Max(1,ResultView.Height-initial.Height),0,1)};Paint();
    }
    void EndDrag(object s,MouseButtonEventArgs e){MoveDrag(s,e);ResultView.ReleaseMouseCapture();}
    void ResizePart(object s,MouseWheelEventArgs e){
        if(e.OriginalSource is Rectangle{Tag:int i}&&i>=0)Select(i);
        if(sel>=0)ScalePart.Value+=Sign(e.Delta)*2;e.Handled=true;
    }
}
