using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Studio;

public partial class Editor
{
    const double GripHalf=7;
    bool scrubbing,nextScrubFrame;
    double grabOffset;

    static Grid MakePlayhead(){
        var gold=ColorOf("#FFCA72");
        var grip=new Grid{
            Width=GripHalf*2,Background=Brushes.Transparent,Cursor=Cursors.SizeWE,
            ToolTip="Abspielposition mit der linken Maustaste verschieben"
        };
        grip.Children.Add(new Border{Width=2,Background=gold,HorizontalAlignment=HorizontalAlignment.Center});
        grip.Children.Add(new Polygon{
            Fill=gold,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,
            Points=new PointCollection{new(0,0),new(14,0),new(14,8),new(7,15),new(0,8)}
        });
        return grip;
    }

    void TimelineWheel(object sender,MouseWheelEventArgs e){
        if(e.Handled||busy||sync||Mouse.Captured!=null)return;
        if(Keyboard.Modifiers==ModifierKeys.Shift){TrackScroll.ScrollToHorizontalOffset(TrackScroll.HorizontalOffset-e.Delta);e.Handled=true;return;}
        if(Keyboard.Modifiers==ModifierKeys.None&&TrackScroll.ScrollableHeight>0){TrackScroll.ScrollToVerticalOffset(TrackScroll.VerticalOffset-e.Delta*.52);e.Handled=true;return;}
        double x=e.GetPosition(Track).X-TrackScroll.HorizontalOffset;
        e.Handled=ZoomAt(x,e.Delta,Keyboard.Modifiers);
    }
    bool ZoomAt(double x,int delta,ModifierKeys modifiers){
        if(modifiers!=ModifierKeys.Control||delta==0||scrubbing||Current==null||!(Track.Width>0))return false;
        double next=Math.Clamp(Zoom.Value*Math.Pow(1.2,delta/120d),Zoom.Minimum,Zoom.Maximum);
        if(Math.Abs(next-Zoom.Value)<1e-8)return true;
        double visible=Math.Min(TrackScroll.ViewportWidth,Track.Width);
        if(x<0||x>visible)x=visible*.5;
        double anchor=(TrackScroll.HorizontalOffset+x)/Track.Width;
        Zoom.Value=next; // Der vorhandene Regler zeichnet alle Spuren neu.
        TrackScroll.UpdateLayout();
        TrackScroll.ScrollToHorizontalOffset(Math.Clamp(anchor*Track.Width-x,0,TrackScroll.ScrollableWidth));
        TrackScroll.UpdateLayout();
        return true;
    }

    void TrackPress(object sender,MouseButtonEventArgs e){
        if(e.Handled||sync||busy||scrubbing||Current==null||Mouse.Captured!=null)return;
        HidePeek20();
        if(armed20||Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)){
            e.Handled=true;ReturnToEdit();BeginBox20(e.GetPosition(Track));return;
        }
        if(e.OriginalSource is FrameworkElement{Tag:LevelHit h}){BeginLevel(h,e);return;}
        if(quickLanes.IsMouseOver||IsJoinChip(e.OriginalSource))return;
        Point p=e.GetPosition(Track);
        double distance=p.X-Canvas.GetLeft(playhead)-GripHalf;
        bool onLine=Math.Abs(distance)<=GripHalf;
        if(e.OriginalSource is FrameworkElement{Tag:Bookmark m}){e.Handled=true;Jump(m.At);return;}
        if(Start16(p,onLine)){e.Handled=true;return;}
        if(!onLine&&e.OriginalSource is Polygon {Tag:CameraKey target}){
            e.Handled=true;GoKey(target);return;
        }
        if(StartJoin(p,onLine)){e.Handled=true;return;}
        if(!onLine&&p.Y>=28)return;
        if(!Track.CaptureMouse())return;
        e.Handled=true;
        BeginScrub(onLine?distance:0);
        if(!onLine)ScrubTo(p.X);
    }
    void BeginScrub(double offset){
        if(HasJoin){ClearJoin();Draw();}
        Pause();
        grabOffset=offset;scrubbing=true;nextScrubFrame=false;
        Track.Cursor=Cursors.SizeWE;Track.ForceCursor=true;
        Total.Text=Time(ProjectTime)+" / "+Time(Duration);
    }
    void TrackDrag(object sender,MouseEventArgs e){
        if(rect20!=null){e.Handled=true;MoveBox20(e.GetPosition(Track));return;}
        if(multiMove20!=null){e.Handled=true;MoveMulti20(e.GetPosition(Track).X);return;}
        if(gesture!=null){e.Handled=true;DragPreview(e.GetPosition(Track).X);return;}
        if(levelDrag!=null){e.Handled=true;if(e.LeftButton==MouseButtonState.Pressed)MoveLevel(e.GetPosition(Track));else FinishLevel(false);return;}
        if(blending!=null){
            e.Handled=true;
            if(e.LeftButton==MouseButtonState.Pressed)MoveJoin(e.GetPosition(Track).X);else FinishJoin(null);
            return;
        }
        if(!scrubbing||!Track.IsMouseCaptured)return;
        e.Handled=true;
        if(e.LeftButton!=MouseButtonState.Pressed){StopScrub();return;}
        ScrubTo(e.GetPosition(Track).X);
    }
    void ScrubTo(double x){
        if(!scrubbing||Current==null||!(Track.Width>0))return;
        double time=Math.Clamp((x-grabOffset)/Track.Width,0,1)*Duration;
        if(Math.Abs(time-ProjectTime)>1e-7){
            if(whole)Seek.Value=time;
            else Jump(time);
        }
        Total.Text=Time(ProjectTime)+" / "+Time(Duration);
    }
    void TrackRelease(object sender,MouseButtonEventArgs e){
        if(rect20!=null){e.Handled=true;FinishBox20(e.GetPosition(Track));return;}
        if(multiMove20!=null){e.Handled=true;FinishMulti20(e.GetPosition(Track).X);return;}
        if(gesture!=null){e.Handled=true;End16(e.GetPosition(Track).X);return;}
        if(levelDrag!=null){e.Handled=true;FinishLevel(true);return;}
        if(blending!=null){e.Handled=true;FinishJoin(e.GetPosition(Track).X);return;}
        if(!scrubbing)return;
        e.Handled=true;
        ScrubTo(e.GetPosition(Track).X);
        StopScrub();
    }
    void TrackLost(object sender,MouseEventArgs e){
        if(!Track.IsMouseCaptured){FinishBox20(null);FinishMulti20(null);}
        if(gesture!=null&&!Track.IsMouseCaptured)End16(null);
        if(levelDrag!=null&&!Track.IsMouseCaptured)FinishLevel(false);
        if(blending!=null&&!Track.IsMouseCaptured)FinishJoin(null);
        if(scrubbing&&!Track.IsMouseCaptured)StopScrub();
    }
    void StopScrub(){
        scrubbing=false;nextScrubFrame=false;
        Track.ClearValue(FrameworkElement.CursorProperty);Track.ForceCursor=false;
        if(Track.IsMouseCaptured)Track.ReleaseMouseCapture();
        Total.Text=Time(Duration);ShowStill();
    }
}
