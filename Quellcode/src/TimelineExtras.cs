using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Studio;
public partial class Editor
{
    int markedJoin=-1;
    bool HasJoin=>!whole&&markedJoin>=1&&markedJoin<Clips.Length&&Clips[markedJoin].Transition!=0;
    void ClearJoin(){
        markedJoin=-1;
        if(RemoveBtn!=null)RemoveBtn.Content="Entfernen";
    }
    void PickJoin(int target){
        if(busy||target<=0||target>=Clips.Length||Clips[target].Transition==0)return;
        Pause();selected=-1;index=target;Refresh(Clips[target].Start);SwitchPage(3);
        markedJoin=target;Draw();
        RemoveBtn.Content="Blende löschen";RemoveBtn.Focus();
        Note("Übergang markiert. Rechtsklick ändert die Dauer. Entf entfernt nur die Blende. Die beiden Clips bleiben erhalten.");
    }
    void EraseJoin(){
        if(!HasJoin)return;
        int target=markedJoin;ClearJoin();index=target;selected=-1;
        ModifyAt(Clips[target] with{Transition=0,Blend=null});
        Note("Übergang entfernt. Strg+Z stellt ihn wieder her.");
    }
    void PutJoin(int i,double x,double width){
        if(i==0||Clips[i].Transition==0||width<15)return;
        bool active=HasJoin&&markedJoin==i;
        var b=new Button{Tag="Blende",Content=width>95?$"◇  {DurationLabel(Engine.Fade(Clips,i,state.Fps))} s":"◇",
            Padding=new Thickness(3,1,3,2),Margin=new Thickness(0),Width=Math.Min(66,width-4),Height=21,FontSize=11,
            Foreground=ColorOf(active?"#13202C":"#E6FAFF"),Background=ColorOf(active?"#FFCA72":"#D0224260")};
        Help(b,Engine.Transitions[Clips[i].Transition]+" auswählen. Mit Rechtsklick die Dauer in Sekunden eingeben. Entf entfernt nur den Übergang.");
        AttachDuration(b,i);b.Click+=(_,_)=>PickJoin(i);Place(Track,b,x+3,32);
    }
    static bool IsJoinChip(object? obj){
        for(var e=obj as DependencyObject;e is Visual;e=VisualTreeHelper.GetParent(e))
            if(e is Button b&&b.Tag as string=="Blende")return true;
        return false;
    }
    readonly Border snap21=new(){Width=2,IsHitTestVisible=false,Background=ColorOf("#6FFED4")};
    void SnapMark21(double? time=null){
        if(time==null){Track.Children.Remove(snap21);return;}
        if(!Track.Children.Contains(snap21)){Panel.SetZIndex(snap21,7);Place(Track,snap21,0,0);}
        Canvas.SetLeft(snap21,Math.Min(Track.Width-2,time.Value*Track.Width/Duration));snap21.Height=Track.Height;
    }
    double SnapDelta(Layer l,int n,int edge,double delta,double pixelsPerSecond,bool skip){
        SnapMark21();double? mark=null;
        if(skip||pixelsPerSecond<=0)return delta;
        double best=8/pixelsPerSecond,move=delta;
        void Target(double t){
            if(t<0||t>Duration)return;
            void Edge(double pos){
                double change=t-pos;
                double gap=Math.Abs(change-delta);
                if(gap<best){best=gap;move=change;mark=t;}
            }
            if(edge<=0)Edge(l.At);
            if(edge>=0)Edge(l.End);
        }
        Target(0);Target(Duration);Target(ProjectTime);
        double time=0;
        for(int i=0;i<Clips.Length;i++){
            time-=Engine.Fade(Clips,i,state.Fps);Target(time);
            time+=Math.Round(Clips[i].Length*state.Fps)/state.Fps;Target(time);
        }
        for(int i=0;i<Lanes.Length;i++)if(i!=n){Target(Lanes[i].At);Target(Lanes[i].End);}
        if(Mouse.Captured!=null)SnapMark21(mark);
        return Math.Abs(move-delta)<1e-8?delta:move;
    }
}