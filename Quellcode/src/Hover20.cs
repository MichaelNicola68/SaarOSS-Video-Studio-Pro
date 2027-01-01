using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using static System.Math;
using System.Windows.Controls.Primitives;
namespace Studio;
public partial class Editor {
    bool hoverEnabled20=true;
    CancellationTokenSource? peekJob20;
    readonly Popup pop20=new(){AllowsTransparency=true,IsHitTestVisible=false,StaysOpen=true,Placement=PlacementMode.Top};
    readonly Image img20=new(){Width=272,Height=153,Stretch=Stretch.Uniform};
    readonly TextBlock stamp20=Text20("",13,"#84EAD8");
    (Clip src,double t)? shown20;
    void SetHover20(bool value){hoverEnabled20=value;HidePeek20();Note("Mausvorschau "+(value?"eingeschaltet. Halte die Maus kurz über ein Vorschaubild.":"ausgeschaltet."));}
    void HidePeek20(){
        peekJob20?.Cancel();shown20=null;pop20.IsOpen=false;pop20.PlacementTarget=null;img20.Source=null;
    }
    void Watch20(FrameworkElement el,Clip c,bool mediaCard){
        ToolTipService.SetPlacement(el,PlacementMode.Bottom);
        el.MouseLeave+=(_,_)=>{if(pop20.PlacementTarget==el)HidePeek20();};
        el.Unloaded+=(_,_)=>{if(pop20.PlacementTarget==el)HidePeek20();};
        el.PreviewMouseDown+=(_,_)=>HidePeek20();
        el.MouseMove+=(_,e)=>{
            if(!hoverEnabled20||busy||playing||Mouse.Captured!=null||armed20||e.LeftButton!=MouseButtonState.Released||!IsActive){HidePeek20();return;}
            var pt=e.GetPosition(el);
            if(!mediaCard&&pt.Y>VideoH-21){HidePeek20();return;}
            double t=Clamp(Round((c.Start+c.Length*Clamp(pt.X/Max(1,el.ActualWidth),0,1))*state.Fps)/state.Fps,c.Start,c.End);
            if(shown20 is {} previous&&previous.src==c&&previous.t==t&&pop20.PlacementTarget==el)return;
            peekJob20?.Cancel();shown20=(c,t);
            pop20.PlacementTarget=el;
            pop20.PlacementRectangle=new Rect(pt.X,0,1,el.ActualHeight);
            pop20.HorizontalOffset=-139;pop20.VerticalOffset=-6;
            _=FetchPeek20(el,c,t);
        };
    }
    async Task FetchPeek20(FrameworkElement el,Clip c,double time,bool test=false){
        bool Away()=>!(Testing&&test)&&(!el.IsMouseOver||!IsActive);
        using var op=peekJob20=new CancellationTokenSource();
        try{
            await Task.Delay(pop20.IsOpen?110:380,op.Token);
            if(Away()||Mouse.Captured!=null||playing||busy){HidePeek20();return;}
            var img=await Tracking.Still(OfflineView(c),time,480,false,op.Token);
            if(op.IsCancellationRequested||Away()||Mouse.Captured!=null||playing||busy||quitting)return;
            if(pop20.Child==null){
                stamp20.Margin=new(5,6,0,3);
                pop20.Child=new Border{Background=ColorOf("#101724"),BorderBrush=ColorOf("#43526B"),BorderThickness=new(1),CornerRadius=new(6),Padding=new(5),Child=new StackPanel{Children={img20,stamp20}}};
            }
            img20.Source=img;stamp20.Text="Quelle   ·   "+Time(time)+"      /      "+KeyName("F5")+" aus";
            pop20.IsOpen=true;
        }catch(OperationCanceledException){}catch{if(!op.IsCancellationRequested)HidePeek20();}
        finally{if(peekJob20==op)peekJob20=null;}
    }
}
