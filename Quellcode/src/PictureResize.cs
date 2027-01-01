using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Studio;

public partial class Editor
{
    readonly Border outlineBox=new(){BorderBrush=ColorOf("#72F1D9"),BorderThickness=new Thickness(1.5),IsHitTestVisible=false};
    readonly Border[] corners=new Border[4];
    sealed record Sizing(int Index,Layer Entry,Image Picture,int Corner,Point Start,Rect Box,double Aspect);
    Sizing? sizing;
    void InitResize(){
        ResizeOverlay.Children.Add(outlineBox);
        for(int i=0;i<4;i++){
            int id=i;
            var grip=corners[i]=new Border{Width=14,Height=14,Background=Brushes.Transparent,
                Cursor=i==0||i==3?Cursors.SizeNWSE:Cursors.SizeNESW,
                Child=new Border{Margin=new Thickness(1.5),CornerRadius=new CornerRadius(2),Background=ColorOf("#88FFDE"),BorderThickness=new Thickness(1.5),BorderBrush=ColorOf("#10272D")}};
            Help(grip,"Mit gedrückter linker Maustaste ziehen, um das Bild proportional zu skalieren. Esc bricht ab.");
            grip.MouseLeftButtonDown+=(_,e)=>{
                if(busy||playing||whole||sizing!=null||Item?.Kind is not ("Bild" or "Video")||!nodes.TryGetValue(selected,out var node))return;
                e.Handled=true;
                var start=StartSize(id,e.GetPosition(Surface),node.Picture);
                if(grip.CaptureMouse())sizing=start;
            };
            grip.MouseMove+=(_,e)=>{
                if(sizing==null||!grip.IsMouseCaptured)return;
                e.Handled=true;
                if(e.LeftButton!=MouseButtonState.Pressed){FinishSize(null);return;}
                PreviewSize(sizing,e.GetPosition(Surface));
            };
            grip.MouseLeftButtonUp+=(_,e)=>{
                if(sizing==null||!grip.IsMouseCaptured)return;
                e.Handled=true;FinishSize(e.GetPosition(Surface));
            };
            grip.LostMouseCapture+=(_,_)=>{if(sizing?.Corner==id)FinishSize(null);};
            ResizeOverlay.Children.Add(grip);
        }
        ResizeOverlay.SizeChanged+=(_,_)=>ShowCorners();
        ShowCorners();
    }
    void ShowCorners(){
        if(ResizeOverlay==null||corners[0]==null)return;
        double w=ResizeOverlay.ActualWidth,h=ResizeOverlay.ActualHeight;
        if(w<16||h<16||whole||playing||Current==null||Item?.Kind is not ("Bild" or "Video")||Item.Hidden||
            !nodes.TryGetValue(selected,out var node)||!node.Picture.IsHitTestVisible||node.Picture.Visibility!=Visibility.Visible){
            ResizeOverlay.Visibility=Visibility.Hidden;return;
        }
        var image=node.Picture;
        double ratio=Math.Min(w/Frame.Width,h/Frame.Height);
        double x=(w-Frame.Width*ratio)*.5+Canvas.GetLeft(image)*ratio;
        double y=(h-Frame.Height*ratio)*.5+Canvas.GetTop(image)*ratio;
        double width=image.Width*ratio,height=image.Height*ratio;
        ResizeOverlay.Visibility=Visibility.Visible;
        Canvas.SetLeft(outlineBox,x);Canvas.SetTop(outlineBox,y);
        outlineBox.Width=width;outlineBox.Height=height;
        // Kleine Bilder in der Mitte weiterhin zum Verschieben erreichbar lassen.
        double dx=Math.Max(0,12-width/2),dy=Math.Max(0,12-height/2);
        for(int i=0;i<4;i++){
            double cx=x+((i&1)==0?-dx:width+dx),cy=y+(i<2?-dy:height+dy);
            Canvas.SetLeft(corners[i],Math.Clamp(cx-7,-3,w-11));
            Canvas.SetTop(corners[i],Math.Clamp(cy-7,-3,h-11));
        }
    }
    Sizing StartSize(int corner,Point start,Image pic){
        var bmp=pictures[Item!.Value];
        return new(selected,Item!,pic,corner,start,new Rect(Canvas.GetLeft(pic),Canvas.GetTop(pic),pic.Width,pic.Height),
            Item!.Cam?.Shape==2?1:(double)bmp.PixelWidth/bmp.PixelHeight);
    }
    (Layer item,Rect box) ResizeAt(Sizing r,Point point){
        var d=point-r.Start;
        if(d.LengthSquared<.01)return (r.Entry,r.Box);
        bool left=(r.Corner&1)==0,top=r.Corner<2;
        double w=Frame.Width,h=Frame.Height;
        double ax=Math.Clamp(left?r.Box.Right:r.Box.Left,0,w);
        double ay=Math.Clamp(top?r.Box.Bottom:r.Box.Top,0,h);
        double next=r.Box.Width+((left?-d.X:d.X)+(top?-d.Y:d.Y)/r.Aspect)/(1+1/(r.Aspect*r.Aspect));
        double limit=Math.Min(w,h*r.Aspect);
        double maxWidth=Math.Min(left?ax:w-ax,(top?ay:h-ay)*r.Aspect);
        double minWidth=Math.Min(limit,Math.Max(2,.01*w));
        double width=Math.Clamp(next,minWidth,Math.Max(minWidth,Math.Min(limit,maxWidth)));
        double pct=Math.Clamp(width/w*100/Engine.ZoomRatio(r.Entry,ProjectTime-r.Entry.At),1,100);
        width=Math.Max(2,Math.Round(Math.Min(w*pct/100*Engine.ZoomRatio(r.Entry,ProjectTime-r.Entry.At),h*r.Aspect)));
        double height=Math.Max(2,Math.Round(Math.Min(w*pct/100*Engine.ZoomRatio(r.Entry,ProjectTime-r.Entry.At)/r.Aspect,h)));
        double x=Math.Clamp(left?ax-width:ax,0,w-width),y=Math.Clamp(top?ay-height:ay,0,h-height);
        double u=width>=w||r.Entry.Motion==4?r.Entry.X:x/(w-width);
        double v=height>=h?r.Entry.Y:y/(h-height);
        if(r.Entry.Motion==4)x=w-(w+width)*(ProjectTime-r.Entry.At)/r.Entry.Duration;
        return (r.Entry with{X=u,Y=v,Scale=pct},new Rect(x,y,width,height));
    }
    void PreviewSize(Sizing r,Point point){
        var (item,box)=ResizeAt(r,point);
        r.Picture.Width=box.Width;r.Picture.Height=box.Height;
        Canvas.SetLeft(r.Picture,box.Left);Canvas.SetTop(r.Picture,box.Top);
        ScaleLabel.Text=item.Scale.ToString("0.#")+" %";ShowCorners();
    }
    void FinishSize(Point? point){
        if(sizing is not Sizing r)return;
        sizing=null;
        if(corners[r.Corner].IsMouseCaptured)corners[r.Corner].ReleaseMouseCapture();
        r.Picture.Width=r.Box.Width;r.Picture.Height=r.Box.Height;
        if(point.HasValue&&r.Index==selected&&Item==r.Entry)Revise(ResizeAt(r,point.Value).item);
        UpdateTools();Stage();
    }
}