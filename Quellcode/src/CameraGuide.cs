using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using static System.Math;

namespace Studio;
public partial class MotionDesk {
    // All coordinates are in the original-frame viewbox, never in the render graph.
    internal sealed class GuideLayer:FrameworkElement {
        public readonly DrawingGroup Art=new();
        protected override void OnRender(DrawingContext dc)=>dc.DrawDrawing(Art);
    }
    readonly GuideLayer guideLayer=new(){IsHitTestVisible=false};
    static readonly Brush Gold=new SolidColorBrush(Color.FromRgb(255,199,70));
    static readonly Brush Dark=new SolidColorBrush(Color.FromArgb(238,7,14,25));
    Point? pointer;
    double goalZoom;
    bool FullFrame=>Engine.ViewWidth(C)==C.Media.Width&&Engine.Pose(C,C.Start+T).Zoom<=1.00001;
    bool EmptyView=>Camera&&FullFrame&&C.Camera is not {Length:>0}&&T+.1<Scrub.Maximum;
    bool QuickAim=>EmptyView&&mode==""&&scan==null&&run==null&&drag==""&&Paths.IsChecked==true;
    double TargetAt{
        get{
            double t=C.Start+T;
            var next=C.Camera?.FirstOrDefault(k=>k.At>t+Epsilon&&k.At<=C.End);
            double end=Min(C.End-.001,t+TravelSeconds.Value);
            return next!=null&&next.At<=end+Epsilon?next.At:end;
        }
    }
    internal CameraKey Goal(Point p,double zoom){
        double cw=Engine.ViewWidth(C)/(double)C.Media.Width;
        double left=Clamp(p.X/w-cw/zoom/2,0,1-cw/zoom);
        double edge=Clamp(p.X/w-cw/2,0,1-cw);
        double pan=cw*(1-1/zoom);
        return new(TargetAt,zoom,pan<1e-8?.5:Clamp((left-edge)/pan,0,1),
            zoom<=1?.5:Clamp((p.Y/h-.5/zoom)/(1-1/zoom),0,1),
            cw>=1?500:(int)Round(1000*edge/(1-cw)));
    }
    Rect BoxOf(CameraKey k)=>Tracking.View(C with{Camera=[k]},k.At,w,h);
    static Point Middle(Rect r)=>new(r.X+r.Width/2,r.Y+r.Height/2);
    void Aim(object sender,RoutedEventArgs e){
        if(!Camera||mode!=""||scan!=null)return;
        Stop();
        if(TargetAt-C.Start-T<=Epsilon*2){Status.Text="Zu wenig Platz bis zum nächsten Punkt. Bitte etwas zurückgehen.";return;}
        goalZoom=FullFrame?1.75:Engine.Pose(C,C.Start+T).Zoom;
        pointer=Middle(Tracking.View(C,C.Start+T,w,h));Paths.IsChecked=true;
        mode="aim";
        UndoOne.IsEnabled=RedoOne.IsEnabled=Settings.IsEnabled=Transport.IsEnabled=Scrub.IsEnabled=ApplyButton.IsEnabled=Track.IsEnabled=Auto.IsEnabled=Reset.IsEnabled=false;
        Status.Text="Ziel im Bild anklicken. Mausrad ändert den Zielzoom. Esc verwirft die Vorschau.";
        Paint();
    }
    internal void AimHere(Point p){
        if(mode!="aim"&&!QuickAim)return;
        var target=Goal(p,mode=="aim"?goalZoom:1.75);
        double now=C.Start+T;
        var begin=Engine.Pose(C,now);
        if(target.At-now<=Epsilon*2){Status.Text="Für die Fahrt etwas weiter zurückgehen.";return;}
        try{
            var clip=Engine.PutKey(C,begin,Epsilon);
            clip=Engine.PutKey(clip,target,Epsilon);
            pointer=null;ClearMode();Change(edit with{Clip=clip});
            Status.Text=$"Fahrt über {target.At-now:0.##} s im Entwurf. Leertaste spielt sie ab. Strg+Z nimmt beide Punkte zurück.";
        }catch(IOException ex){Status.Text=ex.Message;}
    }
    void TogglePath(object sender,RoutedEventArgs e){if(!sync){pointer=null;Paint();}}
    void LeaveView(object sender,MouseEventArgs e){
        if(!Board.IsMouseCaptured&&mode!="aim"&&scan==null&&pointer!=null){
            pointer=null;Paint();
        }
    }
    void PathTime(object s,RoutedPropertyChangedEventArgs<double> e){
        if(sync||TravelLabel==null)return;
        TravelLabel.Text=$"{TravelSeconds.Value:0.#} s";Paint();
    }
    void PointerAt(Point p){
        if(scan!=null||run!=null||drag!="")return;
        if(mode is "target" or "aim"||QuickAim){
            pointer=p;Paint();
        }
    }
    static void Label(DrawingContext dc,Rect r,Brush color,string text,bool lower=false){
        var f=new FormattedText(text,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),16,color,1);
        double x=r.X+7,y=lower?r.Bottom-f.Height-16:r.Y+7;
        dc.DrawRoundedRectangle(Dark,null,new(x,y,f.Width+20,f.Height+10),5,5);
        dc.DrawText(f,new(x+10,y+5));
    }
    static void Edge(DrawingContext dc,Rect r,Brush color,bool dash){
        r.Inflate(-2.8,-2.8);
        if(r.IsEmpty)return;
        dc.DrawRectangle(null,new Pen(Dark,5),r);
        dc.DrawRectangle(null,new Pen(color,3){DashStyle=dash?new DashStyle([5,3],0):DashStyles.Solid},r);
        double size=Min(19,Min(r.Width,r.Height)/4);
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}){
            var v=new Point(i>0?r.Left:r.Right,j>0?r.Top:r.Bottom);
            dc.DrawLine(new Pen(color,5),v,v+new Vector(i*size,0));
            dc.DrawLine(new Pen(color,5),v,v+new Vector(0,j*size));
        }
    }
    static void Pin(DrawingContext dc,Point pt,Brush color,double r=7){
        dc.DrawEllipse(Dark,new Pen(Dark,4),pt,r+1,r+1);
        dc.DrawEllipse(Dark,new Pen(color,2.5),pt,r,r);
        if(r>=6)dc.DrawEllipse(color,null,pt,2.7,2.7);
    }
    static void Arrow(DrawingContext dc,Point a,Point b){
        var u=b-a;double len=u.Length;
        if(len<5)return;
        u.Normalize();var v=new Vector(-u.Y,u.X);
        dc.DrawLine(new Pen(Dark,6),a,b);dc.DrawLine(new Pen(Gold,3),a,b);
        if(len<30)return;
        Point tip=a+u*(len*.64);
        double d=Min(15,len*.32);
        var g=new StreamGeometry();
        using(var path=g.Open()){
            path.BeginFigure(tip,true,true);
            path.LineTo(tip-u*d+v*d*.6,true,false);
            path.LineTo(tip-u*d-v*d*.6,true,false);
        }
        dc.DrawGeometry(Gold,new Pen(Dark,1.3),g);
    }
    void Connect(DrawingContext dc,Rect a,Rect b){
        if((Middle(a)-Middle(b)).Length>19)Arrow(dc,Middle(a),Middle(b));
        else if(Abs(a.Width-b.Width)>8){
            Arrow(dc,a.BottomLeft,b.BottomLeft);Arrow(dc,a.TopRight,b.TopRight);
        }
    }
    internal Rect? ShownGoal{get;private set;}
    internal int DrawnSegments{get;private set;}
    void DrawGuide(){
        ShownGoal=null;DrawnSegments=0;
        guideLayer.Width=w;guideLayer.Height=h;
        Board.Children.Add(guideLayer);
        using var dc=guideLayer.Art.Open();
        if(mode=="target"||scan!=null){
            Guide.Text=scan!=null?(pointer!=null?"Das markierte Motiv wird gesucht.":"Die stärkste Bildbewegung wird ermittelt."):"Motiv mit klaren Kanten im gelben Suchrahmen anklicken. Esc bricht ab.";
            if(pointer is Point p){
                double a=Max(12,w*10/384d);
                var r=new Rect(p.X-a,p.Y-a,2*a,2*a);Edge(dc,r,Gold,false);Pin(dc,p,Gold,5);
                ShownGoal=r;
            }
            return;
        }
        var now=C.Start+T;
        var view=Tracking.View(C,now,w,h);
        var center=Middle(view);
        bool show=Paths.IsChecked==true;
        Guide.Text=FullFrame?"100 % zeigt das ganze Bild. Mit dem Mausrad hineinzoomen oder „Ziel wählen“ anklicken.":"Rahmen ziehen oder mit dem Mausrad zoomen. Mit K Punkte setzen.";
        if(!show)return;
        var list=(C.Camera??[]).Where(k=>k.At>=C.Start&&k.At<=C.End).ToArray();
        var next=list.FirstOrDefault(k=>k.At>now+.00001);
        var prev=list.LastOrDefault(k=>k.At<now-.00001&&(next!=null||BoxOf(k)!=view));
        bool preview=mode=="aim"||QuickAim&&pointer!=null;
        bool moving=drag=="view";
        CameraKey? dest=preview?Goal(pointer??center,mode=="aim"?goalZoom:1.75):next;
        var before=moving?Tracking.View(beforeDrag.Clip,now,w,h):prev==null?Rect.Empty:BoxOf(prev);
        Rect target=dest==null?Rect.Empty:BoxOf(dest);
        if(!preview&&!moving&&list.Length>1){
            var route=list.Select(k=>Middle(BoxOf(k))).ToArray();
            for(int i=1;i<route.Length;i++){
                dc.DrawLine(new Pen(Dark,4),route[i-1],route[i]);
                dc.DrawLine(new Pen(Gold,2),route[i-1],route[i]);DrawnSegments++;
            }
            foreach(var p in route)Pin(dc,p,Gold,3.5);
        }
        Edge(dc,view,Mint,false);
        if(!moving&&dest!=null){
            ShownGoal=target;
            Edge(dc,target,Gold,true);Connect(dc,view,target);
            Pin(dc,Middle(target),Gold,9);
            string caption=preview?"Zielvorschau":"Ziel";
            Label(dc,target,Gold,$"{caption}   ·   +{dest.At-now:0.##} s   ·   {dest.Zoom*100:0.#} %",true);
            Guide.Text=preview?(mode=="aim"?"Maus bewegen, Zielzoom mit dem Mausrad einstellen und zum Setzen klicken. Esc bricht ab.":"Gelb zeigt das mögliche Ziel. Ein Klick setzt Start und Ziel. Mit dem Mausrad zoomst du das aktuelle Bild."):"Türkis zeigt den aktuellen Ausschnitt. Gelb markiert den Weg und den nächsten Kamerapunkt.";
        }else if(!before.IsEmpty){
            ShownGoal=before;
            Edge(dc,before,Gold,true);Connect(dc,before,view);
            Pin(dc,Middle(before),Gold);Label(dc,before,Gold,moving?"Ausgangslage":"Vorheriger Punkt",true);
            Guide.Text=moving?"Gelb zeigt die Ausgangslage. Der türkise Rahmen folgt der Maus.":"Der Pfeil führt vom vorherigen Punkt zur aktuellen Position.";
        }else if(QuickAim)Guide.Text="100 % zeigt das ganze Bild. Bewege die Maus ins Bild, um das Zoomziel zu sehen. Ein Klick setzt die Fahrt.";
        if(FullFrame&&dest==null&&before.IsEmpty&&list.Length>0)Guide.Text="Für einen Schwenk zuerst hineinzoomen. Mit „Ziel wählen“ erstellst du eine Fahrt.";
        if(!preview&&!moving&&dest!=null&&view==target)
            Guide.Text="Bis zum nächsten Punkt bleibt der Ausschnitt unverändert. „Ziel wählen“ legt eine neue Position fest.";
        Pin(dc,center,Mint,8);
        Label(dc,view,Mint,$"Jetzt   ·   {Engine.Pose(C,now).Zoom*100:0.#} %");
    }
}
