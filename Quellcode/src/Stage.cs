using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;

namespace Studio;
public partial class Editor
{
    internal static BitmapSource DecodePicture(string path){
        if(!Engine.ImagePath(path)||!Engine.Local(path)||new FileInfo(path).Length>100_000_000)throw new IOException("Bitte ein lokales PNG, JPG oder BMP bis 100 MB wählen.");
        using var stream=File.OpenRead(path);
        var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.None);
        var f=decoder.Frames[0];
        if((long)f.PixelWidth*f.PixelHeight>50000000||f.PixelWidth>16384||f.PixelHeight>16384)throw new IOException("Bild zu groß. Bitte auf maximal 50 Megapixel verkleinern.");
        stream.Position=0;
        var image=new BitmapImage();image.BeginInit();image.StreamSource=stream;image.CacheOption=BitmapCacheOption.OnLoad;
        if(f.PixelWidth>4096)image.DecodePixelWidth=4096;
        image.EndInit();image.Freeze();return image;
    }
    internal static BitmapSource Artwork(Layer l,int w,int h,BitmapSource? bitmap=null){
        if(l.Cam!=null&&l.Kind is "Video" or "Mask" or "Rim")return CamArt.Paint(l,w,h,bitmap);
        var visual=new DrawingVisual();
        double width,height;
        using(var dc=visual.RenderOpen()){
            if(l.Kind=="Text"){
                var s=l.Style!;
                var type=new Typeface(new FontFamily(s.Family),s.Italic?FontStyles.Italic:FontStyles.Normal,s.Bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
                double em=s.Size*h/1080.0;
                var text=new FormattedText(string.IsNullOrEmpty(l.Value)?" ":l.Value,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,type,em,Brushes.White,1);
                if(s.Underline)text.SetTextDecorations(TextDecorations.Underline);
                double pad=0;
                for(int i=0;i<60;i++){
                    pad=Math.Max(1,em*.32);text.MaxTextWidth=Math.Max(1,w*.985-2*pad);
                    if(text.Height+pad*2<h*.99||em<2)break;
                    em*=.9;text.SetFontSize(em);
                }
                width=Math.Min(w,Math.Ceiling(text.Width+2*pad));height=Math.Min(h,Math.Ceiling(text.Height+2*pad));
                text.MaxTextWidth=Math.Max(1,width-2*pad+.1);
                text.TextAlignment=TextAlignment.Center;
                if(s.Back){
                    dc.PushOpacity(s.BackAlpha/100d);dc.DrawRoundedRectangle(ColorOf(s.Paper),null,new Rect(0,0,width,height),em*.15,em*.15);dc.Pop();
                }
                var shape=text.BuildGeometry(new Point(pad,pad));
                if(s.Shadow){
                    dc.PushTransform(new TranslateTransform(em*.048,em*.062));
                    dc.DrawGeometry(ColorOf("#A8000000"),new Pen(ColorOf("#54000000"),em*.04),shape);dc.Pop();
                }
                var pen=s.Outline?new Pen(Brushes.Black,em*.08){LineJoin=PenLineJoin.Round}:null;
                if(pen!=null)dc.DrawGeometry(null,pen,shape);
                dc.DrawGeometry(ColorOf(s.Ink),null,shape);
            }else{
                bitmap??=DecodePicture(l.Value);
                double r=Math.Min(w*l.Scale/100/bitmap.PixelWidth,h/(double)bitmap.PixelHeight);
                width=Math.Max(1,Math.Round(bitmap.PixelWidth*r));height=Math.Max(1,Math.Round(bitmap.PixelHeight*r));
                RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
                dc.DrawImage(bitmap,new Rect(0,0,width,height));
            }
        }
        var target=new RenderTargetBitmap(Math.Max(2,(int)width),Math.Max(2,(int)height),96,96,PixelFormats.Pbgra32);
        target.Render(visual);target.Freeze();return target;
    }
    static void WriteAsset(Layer layer,int width,int height,string file){
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(Artwork(layer,width,height)));
        using var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write);png.Save(output);
    }
    readonly Dictionary<string,BitmapSource> pictures=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<int,(Layer Layer,Image Picture)> nodes=[];

    async Task CacheVisual(Layer l,CancellationToken ct){
        if(l.Kind is "Audio" or "Text"||pictures.ContainsKey(l.Value))return;
        if(l.Kind=="Bild"){pictures[l.Value]=await Task.Run(()=>DecodePicture(l.Value),ct);return;}
        var file=Temp(".jpg");
        try{
            await Engine.Image(new(l.Input!,l.Offset,l.Input!.Duration),file,640,ct);
            pictures[l.Value]=Bitmap(file);
        }finally{Engine.Clean(file);}
    }
    double ClipStart(int i)=>Clips.Take(i).Select((c,j)=>Math.Round(c.Length*state.Fps)/state.Fps-Engine.Fade(Clips,j+1,state.Fps)).Sum();
    double Duration=>Engine.Length(state);
    double ProjectTime=>whole?Seek.Value:Current==null?0:Math.Clamp(ClipStart(index)+Seek.Value-Current.Start,0,Duration);
    void Jump(double time){
        if(Clips.Length==0)return;
        time=Math.Clamp(time,0,Duration);
        int i=0;while(i+1<Clips.Length&&ClipStart(i+1)<=time)i++;
        double local=Math.Clamp(Clips[i].Start+time-ClipStart(i),Clips[i].Start,Clips[i].End);
        if(whole||index!=i){index=i;Refresh(local);}else{Pause();Seek.Value=local;Position();}
    }
    readonly Border soloMatte=new(){Background=Brushes.Black,IsHitTestVisible=false};
    void Stage(bool clear=false){
        if(!IsInitialized||Frame==null)return;
        var (w,h)=Current==null?(1280,720):Engine.Size(state);
        if(Frame.Width!=w||Frame.Height!=h){Frame.Width=w;Frame.Height=h;clear=true;}
        if(clear||whole||Current==null){Surface.Children.Clear();nodes.Clear();}
        if(whole||Current==null){ShowCorners();return;}
        double time=ProjectTime;
        var target=Engine.ViewAt(state,time);
        if(target!=Engine.LayoutView&&target!=Engine.MainView&&Lanes.Any(l=>l.CameraId==target&&Engine.Available(l,time))){
            soloMatte.Width=w;soloMatte.Height=h;
            if(!Surface.Children.Contains(soloMatte)){Panel.SetZIndex(soloMatte,-1);Surface.Children.Add(soloMatte);}
        }else if(Surface.Children.Contains(soloMatte))Surface.Children.Remove(soloMatte);
        foreach(int i in nodes.Keys.Where(i=>i>=Lanes.Length).ToArray()){Surface.Children.Remove(nodes[i].Picture);nodes.Remove(i);}
        for(int i=0;i<Lanes.Length;i++){
            var item=Lanes[i];int n=i;
            bool solo=item.Kind=="Video"&&item.CameraId==target;
            bool show=(item.Kind!="Video"||target==Engine.LayoutView||solo)&&!item.Hidden&&item.Kind!="Audio"&&time>=item.At-.000001&&time<item.End;
            if(!show){if(nodes.TryGetValue(i,out var old))old.Picture.Visibility=Visibility.Collapsed;continue;}
            if(!solo&&item.PathFx is {} path){
                if(!nodes.TryGetValue(i,out var mapped)||mapped.Layer.PathFx==null){
                    if(mapped.Picture!=null)Surface.Children.Remove(mapped.Picture);
                    var overlay=new Image{Width=w,Height=h,IsHitTestVisible=false,Stretch=Stretch.Fill};
                    Surface.Children.Add(overlay);nodes[i]=mapped=(item,overlay);
                }
                var (cw,ch)=MotionCanvas.Size(w,h,960);
                var view=mapped.Picture;
                view.Visibility=Visibility.Visible;view.Width=w;view.Height=h;view.IsHitTestVisible=false;
                Canvas.SetLeft(view,0);Canvas.SetTop(view,0);
                Panel.SetZIndex(view,i+(state.Switches.Length>0&&item.Kind!="Video"?1000:0));
                if(item.Kind=="Text"||pictures.ContainsKey(item.Value)){
                    var layout=MotionCanvas.Place(item,cw,ch,time-item.At,pictures.GetValueOrDefault(item.Value));
                    view.Source=MotionCanvas.Render(layout,path,cw,ch);
                }
                continue;
            }
            if(!nodes.TryGetValue(i,out var node)||node.Layer.PathFx!=null||node.Layer.Kind!=item.Kind||node.Layer.Value!=item.Value||node.Layer.Style!=item.Style||node.Layer.Scale!=item.Scale||node.Layer.Cam!=item.Cam||node.Layer.Art!=item.Art){
                if(node.Picture!=null){Surface.Children.Remove(node.Picture);nodes.Remove(i);}
                if(item.Kind!="Text"&&!pictures.ContainsKey(item.Value))continue;
                BitmapSource bmp;
                try{bmp=item.Art>0?ArtStudio.Paint(item,w,h,time-item.At,960):Artwork(item,w,h,pictures.GetValueOrDefault(item.Value));}
                catch(Exception ex){Note("Element kann nicht angezeigt werden. "+ex.Message);continue;}
                var img=new Image{Source=bmp,Width=bmp.PixelWidth,Height=bmp.PixelHeight,Cursor=Cursors.SizeAll,Stretch=Stretch.Fill};
                Help(img,item.Art is >0 and <=30?"Effektspur verschieben. Stärke, Breite und Dauer rechts einstellen.":item.Kind=="Bild"?"Bild ziehen, um es zu verschieben. Zum Vergrößern oder Verkleinern eine Ecke ziehen.":item.Kind=="Video"?"Das Standbild verschieben oder an einer Ecke skalieren. In der Projektvorschau läuft das Video.":"Text ziehen, um ihn zu verschieben. Die Schriftgröße findest du links unter „Texte“.");
                img.MouseLeftButtonDown+=(_,e)=>BeginStageDrag(n,e);
                Surface.Children.Add(img);nodes[i]=node=(item,img);
            }
            var pic=node.Picture;pic.Visibility=Visibility.Visible;
            if(item.Art>0){
                var (aw,ah)=Engine.ArtSize(item,w,h);pic.Width=aw;pic.Height=ah;
                pic.IsHitTestVisible=item.Scale<100||item.Art>30;
                pic.Source=ArtStudio.Paint(item,w,h,time-item.At,960);
            }
            Panel.SetZIndex(pic,i+(state.Switches.Length>0&&item.Kind!="Video"?1000:0));
            if(solo){
                var raw=pictures[item.Value];double factor=Math.Min(w/(double)raw.PixelWidth,h/(double)raw.PixelHeight);
                pic.Source=raw;pic.Width=raw.PixelWidth*factor;pic.Height=raw.PixelHeight*factor;
                Canvas.SetLeft(pic,(w-pic.Width)/2);Canvas.SetTop(pic,(h-pic.Height)/2);
                pic.Opacity=1;pic.IsHitTestVisible=false;
                continue;
            }
            if(item.Kind=="Video"){
                if(!pic.IsHitTestVisible){pic.Source=Artwork(item,w,h,pictures[item.Value]);pic.IsHitTestVisible=true;}
                var bmp=(BitmapSource)pic.Source;
                var zoom=Engine.ZoomRatio(item,time-item.At);
                pic.Width=bmp.PixelWidth*zoom;pic.Height=bmp.PixelHeight*zoom;
            }
            double secs=Math.Max(0,time-item.At),phase=Math.Min(1,secs/Engine.MotionTime(item));
            double x=(w-pic.Width)*item.X,y=(h-pic.Height)*item.Y,opacity=item.Alpha/100d;
            switch(item.Motion){
                case 1:opacity*=Math.Min(phase,(item.End-time)/Engine.MotionTime(item));break;
                case 2:x=-pic.Width+(pic.Width+x)*phase;break;
                case 3:y=h+(y-h)*phase;break;
                case 4:x=w-(w+pic.Width)*secs/item.Duration;break;
            }
            Canvas.SetLeft(pic,x);Canvas.SetTop(pic,y);pic.Opacity=Math.Clamp(opacity,0,1);
        }
        ShowCorners();
    }
    Point startDrag;
    Layer? original;
    Image? dragPic;
    void BeginStageDrag(int i,MouseButtonEventArgs e){
        if(whole||busy)return;
        e.Handled=true;Pause();selected=i;SwitchPage(Lanes[i].Kind=="Text"&&Lanes[i].Art is 0 or >30?2:6);
        startDrag=e.GetPosition(Surface);original=Lanes[i];dragPic=nodes[i].Picture;
        Surface.CaptureMouse();Draw();
    }
    Layer Moved(Point p){
        var item=original!;var img=dragPic!;
        double x=item.Motion==4?item.X:Math.Clamp(item.X+(p.X-startDrag.X)/Math.Max(1,Frame.Width-img.Width),0,1);
        double y=Math.Clamp(item.Y+(p.Y-startDrag.Y)/Math.Max(1,Frame.Height-img.Height),0,1);
        return item with{X=x,Y=y};
    }
    void StageMove(object s,MouseEventArgs e){
        if(original==null||dragPic==null)return;
        var item=Moved(e.GetPosition(Surface));
        if(item.Motion!=4)Canvas.SetLeft(dragPic,(Frame.Width-dragPic.Width)*item.X);
        Canvas.SetTop(dragPic,(Frame.Height-dragPic.Height)*item.Y);ShowCorners();
    }
    void StageEnd(object s,MouseButtonEventArgs e){
        if(original==null)return;
        var item=Moved(e.GetPosition(Surface));original=null;dragPic=null;Surface.ReleaseMouseCapture();
        Revise(item);UpdateTools();Stage();e.Handled=true;
    }
    void StageLost(object s,MouseEventArgs e){if(original!=null){original=null;dragPic=null;Stage();}}
}
