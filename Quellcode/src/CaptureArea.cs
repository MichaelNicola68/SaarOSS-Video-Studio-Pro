using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Studio;

internal sealed class CaptureArea:Window
{
    [DllImport("user32.dll")]static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")]static extern nint SetThreadDpiAwarenessContext(nint context);
    public FrameBox? Selection{get;private set;}
    internal static FrameBox Pixels(FrameBox screen,Point a,Point b,double width,double height){
        int X(double v)=>Math.Clamp((int)Math.Round(v*screen.Width/width),0,screen.Width);
        int Y(double v)=>Math.Clamp((int)Math.Round(v*screen.Height/height),0,screen.Height);
        int x=X(Math.Min(a.X,b.X)),y=Y(Math.Min(a.Y,b.Y));
        return new FrameBox(screen.X+x,screen.Y+y,X(Math.Max(a.X,b.X))-x,Y(Math.Max(a.Y,b.Y))-y).Even();
    }
    internal CaptureArea(Window owner,FrameBox screen){
        Owner=owner;Title="Aufnahmebereich aufziehen";WindowStyle=WindowStyle.None;AllowsTransparency=true;ShowInTaskbar=false;
        ResizeMode=ResizeMode.NoResize;Topmost=true;Background=Brushes.Transparent;Cursor=Cursors.Cross;
        var canvas=new Canvas{Background=new SolidColorBrush(Color.FromArgb(78,3,7,18)),ClipToBounds=true};
        var rect=new Rectangle{Stroke=Brushes.Aquamarine,StrokeThickness=2,Fill=new SolidColorBrush(Color.FromArgb(38,60,243,210))};
        var hint=new TextBlock{Foreground=Brushes.White,Background=new SolidColorBrush(Color.FromRgb(16,28,44)),FontSize=15,Padding=new Thickness(12,7,12,7),Text="Bereich mit der Maus aufziehen   ·   Esc bricht ab"};
        canvas.Children.Add(rect);canvas.Children.Add(hint);Canvas.SetLeft(hint,24);Canvas.SetTop(hint,24);Content=canvas;
        Loaded+=(_,_)=>{
            var old=SetThreadDpiAwarenessContext(-4);
            try{SetWindowPos(new WindowInteropHelper(this).Handle,-1,screen.X,screen.Y,screen.Width,screen.Height,0x0040);}
            finally{if(old!=0)SetThreadDpiAwarenessContext(old);}
        };
        Point start=default;
        MouseLeftButtonDown+=(_,e)=>{start=e.GetPosition(canvas);CaptureMouse();};
        MouseMove+=(_,e)=>{
            if(!IsMouseCaptured)return;
            var p=e.GetPosition(canvas);var r=new Rect(start,p);
            rect.Width=r.Width;rect.Height=r.Height;Canvas.SetLeft(rect,r.Left);Canvas.SetTop(rect,r.Top);
            hint.Text=Pixels(screen,start,p,canvas.ActualWidth,canvas.ActualHeight).Size+" px   ·   Loslassen zum Auswählen";
        };
        MouseLeftButtonUp+=(_,e)=>{
            if(!IsMouseCaptured)return;
            var box=Pixels(screen,start,e.GetPosition(canvas),canvas.ActualWidth,canvas.ActualHeight);
            ReleaseMouseCapture();
            if(box.Width<64||box.Height<64){hint.Text="Mindestens 64 × 64 Pixel aufziehen. Esc bricht ab.";return;}
            Selection=box;DialogResult=true;
        };
        KeyDown+=(_,e)=>{if(e.Key==Key.Escape)Close();};
        MouseRightButtonUp+=(_,_)=>Close();
    }
}
