using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Studio;
public partial class Editor
{
    sealed class JoinDrag(int target,double start,double edge,double unit,bool resume){
        public int Target=target;
        public double Start=start,Edge=edge,Unit=unit;
        public bool Resume=resume,Active;
        public Clip? Changed;
        public Border Band=new(){Height=59,BorderThickness=new Thickness(1.5),BorderBrush=ColorOf("#81FFDC"),CornerRadius=new CornerRadius(4),
            Background=new LinearGradientBrush(ColorOf("#DB1EA895").Color,ColorOf("#5534CEB8").Color,0),IsHitTestVisible=false};
        public TextBlock Badge=new(){Foreground=ColorOf("#101824"),Background=ColorOf("#80F3D6"),Padding=new Thickness(8,3,8,3),FontWeight=FontWeights.SemiBold,IsHitTestVisible=false};
    }
    JoinDrag? blending;
    void JoinHandle(int i,double end,double span){
        if(i+1>=Clips.Length||span<18)return;
        var grip=new Border{Width=12,Height=26,Background=ColorOf("#ED225A59"),CornerRadius=new CornerRadius(4),Cursor=Cursors.SizeWE,
            Child=new TextBlock{Text="›",FontSize=18,FontWeight=FontWeights.Bold,Foreground=ColorOf("#92FFE4"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        Help(grip,"Nach rechts ziehen, um die Clips zu überblenden. Zurückziehen verkürzt die Blende. Danach links den Übergang auswählen."+(Clips[i+1].Transition!=0?" Rechtsklick ändert die Dauer.":""));
        if(Clips[i+1].Transition!=0)AttachDuration(grip,i+1);
        Place(Track,grip,end-16,45);
    }
    Clip DragValue(int target,double deltaSeconds){
        var right=Clips[target];
        double originalFade=Engine.Fade(Clips,target,state.Fps);
        double cap=Math.Min(2,.45*Math.Min(Clips[target-1].Length,right.Length));
        double length=Math.Clamp(Math.Round((originalFade+deltaSeconds)*state.Fps)/state.Fps,0,cap);
        if(length<Math.Min(.05,cap)/2)return right with{Transition=0,Blend=null};
        return right with{Fade=Math.Max(.1,length),Transition=right.Transition==0?1:right.Transition};
    }
    bool StartJoin(Point p,bool onLine){
        if(p.Y<30||p.Y>=30+VideoH||blending!=null)return false;
        for(int i=0;i<spans.Count-1;i++){
            var (left,width)=spans[i];double edge=left+width;
            if(p.X<left||p.X>=edge)continue;
            bool handle=width>=18&&p.X>=edge-16&&p.X<=edge-4&&p.Y>=45&&p.Y<=71;
            if(onLine&&!handle)return false;if(MainLocked())return false;
            if(!Track.CaptureMouse())return false;
            blending=new JoinDrag(i+1,p.X,edge,Track.Width/Duration,playing);
            Pause();
            return true;
        }
        return false;
    }
    void MoveJoin(double x){
        if(blending is not JoinDrag g)return;
        if(!g.Active){
            if(Math.Abs(x-g.Start)<SystemParameters.MinimumHorizontalDragDistance)return;
            g.Active=true;
            Track.Cursor=Cursors.SizeWE;Track.ForceCursor=true;
            g.Band.Height=VideoH;Place(Track,g.Band,g.Edge,30);Place(Track,g.Badge,0,2);
        }
        var c=g.Changed=DragValue(g.Target,(x-g.Start)/g.Unit);
        var clips=Clips.ToArray();clips[g.Target]=c;
        double seconds=Engine.Fade(clips,g.Target,state.Fps);
        double from=g.Edge-Engine.Fade(Clips,g.Target,state.Fps)*g.Unit/2;
        g.Band.Width=Math.Max(2,seconds*g.Unit);
        Canvas.SetLeft(g.Band,Math.Max(0,from));
        g.Badge.Text=Engine.Transitions[c.Transition]+"   ·   "+seconds.ToString("0.00")+" s";
        Canvas.SetLeft(g.Badge,Math.Clamp(x-62,TrackScroll.HorizontalOffset,Math.Max(TrackScroll.HorizontalOffset,TrackScroll.HorizontalOffset+TrackScroll.ViewportWidth-208)));
    }
    void FinishJoin(double? x){
        if(blending is not JoinDrag g)return;
        if(x.HasValue)MoveJoin(x.Value);
        blending=null;
        Track.Children.Remove(g.Band);Track.Children.Remove(g.Badge);
        Track.ClearValue(FrameworkElement.CursorProperty);Track.ForceCursor=false;
        if(Track.IsMouseCaptured)Track.ReleaseMouseCapture();
        if(x==null)return;
        if(!g.Active||g.Changed==null){
            SelectAt(new Point(g.Start,50));return;
        }
        if(g.Changed!=Clips[g.Target]){
            Remember();
            var a=Clips.ToArray();a[g.Target]=g.Changed;state=state with{Clips=a};
        }
        selected=-1;index=g.Target;Refresh(Clips[index].Start);SwitchPage(3);
        Note("Übergang links auswählen. Für die genaue Dauer rechts auf die Sekundenanzeige klicken.");
        if(g.Resume)Play(this,new());
    }
}