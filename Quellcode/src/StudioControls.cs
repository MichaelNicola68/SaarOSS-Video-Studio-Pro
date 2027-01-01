using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Studio;
public partial class Editor
{
    readonly Dictionary<int,BitmapSource> sheets=[];
    readonly DispatcherTimer sampleTimer=new(){Interval=TimeSpan.FromMilliseconds(67)};
    Image? hover;
    int previewMode,previewFrame;
    void InitControls(){
        sampleTimer.Tick+=(_,_)=>{
            if(hover==null||!hover.IsVisible){StopDemo();return;}
            previewFrame=(previewFrame+1)%24;
            hover.Source=Sample(previewMode,previewFrame);
        };
        RateMode.ItemsSource=new[]{"Qualitätswert (CQ)","Zielbitrate (VBR)"};
    }
    BitmapSource Sample(int n,int frame){
        if(!sheets.TryGetValue(n,out var bmp)){
            bmp=Bitmap(Path.Combine(AppContext.BaseDirectory,"Beispiele",$"Blende{n:00}.jpg"));
            sheets[n]=bmp;
        }
        var tile=new CroppedBitmap(bmp,new Int32Rect(frame%6*192,frame/6*108,192,108));
        tile.Freeze();return tile;
    }
    void StopDemo(){
        sampleTimer.Stop();
        if(hover!=null&&sheets.ContainsKey(previewMode))hover.Source=Sample(previewMode,12);
        hover=null;
    }
    void StartDemo(Image picture,int mode){
        StopDemo();hover=picture;previewMode=mode;previewFrame=0;
        picture.Source=Sample(mode,0);sampleTimer.Start();
    }
    void TransitionDemo(StackPanel panel,int n){
        try{
            var picture=new Image{Source=Sample(n,12),Width=166,Height=93.375,Margin=new Thickness(0,0,0,4)};
            panel.Children.Add(picture);
            panel.MouseEnter+=(_,_)=>StartDemo(picture,n);
            panel.MouseLeave+=(_,_)=>{if(hover==picture)StopDemo();};
        }catch(IOException){/* Ohne Vorschaubilder bleiben alle Übergänge wählbar. */}
    }
    bool rateSync;
    void SyncRate(){
        rateSync=true;
        RateMode.SelectedIndex=state.Mbit>0?1:0;Rate.Value=state.Mbit>0?state.Mbit:18;QualityLevel.Value=state.Cq;
        rateSync=false;RateLabels();
    }
    void GoRate(object sender,RoutedEventArgs e){
        RateMode.Focus();Inspector.ScrollToBottom();
    }
    void RateLabels(){
        bool manual=state.Mbit>0;
        Visible(Rate,manual);Visible(QualityLevel,!manual);
        RateValue.Text=manual?$"{state.Mbit} Mbit/s":"CQ "+state.Cq;
        BitrateBtn.Content="Bitrate  ·  "+RateValue.Text;
        double audio=OutputAudio(state,Duration);
        double mb=Duration*(state.Mbit+audio)/8;
        RateInfo.Text=!manual?(state.Cq switch{<=14=>"Sehr hohe Qualität. Große Dateien sind möglich.",<=17=>"Hohe Qualität für schnelle Bewegungen. Die Größe hängt vom Bildinhalt ab.",<=20=>"Für den Alltag. Kleinere CQ-Werte erhalten meist mehr Details.",_=>"Spart meist Platz. Prüfe feine Schrift und schnelle Bewegungen."}):Current==null?"Zielwert für die variable Videobitrate.":$"Grobe Schätzung  ·  {(mb>=1000?(mb/1000).ToString("0.00")+" GB":mb.ToString("0.#")+" MB")}. Je nach Bildinhalt kann die Größe abweichen.";
    }
    void RateChanged(object sender,RoutedEventArgs e){
        if(sync||rateSync||RateMode.SelectedIndex<0)return;
        int mb=RateMode.SelectedIndex==1?(int)Math.Round(Rate.Value):0;
        int quality=(int)Math.Round(QualityLevel.Value);
        if(mb==state.Mbit&&quality==state.Cq)return;
        GroupChange(sender);
        state=state with{Mbit=mb,Cq=quality};RateLabels();
    }
    void GroupChange(object source){
        if(previousSlider!=source||(DateTime.Now-lastAdjust).TotalMilliseconds>500||redo.Count>0||undo.Count==0)Remember();else Changed();
        previousSlider=source;lastAdjust=DateTime.Now;
    }
    void CropZoom(Clip c,double to,double px,double py,object input){
        c=Engine.AtTime(c,Seek.Value);to=Math.Clamp(to,1,5);
        if(to==c.Zoom&&to!=1)return;
        double Pan(double old,double focus)=>to<=1?.5:Math.Clamp((old*(1-1/c.Zoom)+focus*(1/c.Zoom-1/to))/(1-1/to),0,1);
        SetView(c with{Zoom=to,PanX=Pan(c.PanX,px),PanY=Pan(c.PanY,py)},input);
    }
    void SetView(Clip c,object input){
        if(Current is not Clip originalClip)return;
        if(originalClip.Camera is {Length:>0}){
            double t=CameraTime(originalClip);
            try{
                c=Engine.PutKey(originalClip,new(t,c.Zoom,c.PanX,c.PanY,c.FocusX??Engine.Pose(originalClip,t).Focus),KeyTolerance);
            }catch(IOException ex){SyncCamera();Note(ex.Message);return;}
            if(Math.Abs(previousCameraTime-t)>KeyTolerance)previousSlider=null;
            previousCameraTime=t;
        }
        if(c==originalClip)return;
        Pause();GroupChange(input);
        var a=Clips.ToArray();a[index]=c;state=state with{Clips=a};
        if(c.Camera!=null)DrawCamera();
        SyncCamera();UpdateWide();ShowStill();
    }
    void VideoWheel(object sender,MouseWheelEventArgs e){
        if(whole||busy||Current is not Clip c||sizing!=null||original!=null||Mouse.Captured!=null)return;
        var point=e.GetPosition(Frame);
        double r=Math.Min(Frame.Width/Engine.ViewWidth(c),Frame.Height/c.Media.Height);
        double x=(point.X-Frame.Width/2)/(r*Engine.ViewWidth(c))+.5;
        double y=(point.Y-Frame.Height/2)/(r*c.Media.Height)+.5;
        if(x<0||x>1||y<0||y>1)return;
        CropZoom(c,Engine.AtTime(c,Seek.Value).Zoom*Math.Pow(1.09,e.Delta/120d),x,y,VideoZoom);e.Handled=true;
    }
    void ResetView(object s,RoutedEventArgs e){if(!whole&&Current is Clip c)CropZoom(c,1,.5,.5,s);}
    void ChangeView(object s,RoutedEventArgs e){if(!sync&&!whole&&Current is Clip c)CropZoom(c,VideoZoom.Value,.5,.5,s);}
    Point panStart;
    Clip? panClip;
    void PanStart(object s,MouseButtonEventArgs e){
        if(whole||busy||Current is not Clip c||(Engine.AtTime(c,Seek.Value).Zoom<=1&&c.FocusX==null)||Mouse.Captured!=null)return;
        Pause();panStart=e.GetPosition(Frame);panClip=Engine.AtTime(c,Seek.Value);Frame.CaptureMouse();e.Handled=true;
    }
    void PanMove(object s,MouseEventArgs e){
        if(panClip is not Clip c||!Frame.IsMouseCaptured)return;
        if(e.RightButton!=MouseButtonState.Pressed){PanEnd(s,e);return;}
        var delta=e.GetPosition(Frame)-panStart;
        double scale=Math.Min(Frame.Width/Engine.ViewWidth(c),Frame.Height/c.Media.Height);
        if(c.Zoom<=1){
            if(c.FocusX is int start&&c.Media.Width>Engine.ViewWidth(c)){
                int focus=(int)Math.Round(Math.Clamp(start-1000*delta.X/(scale*(c.Media.Width-Engine.ViewWidth(c))),0,1000));
                SetView(c with{FocusX=focus},Frame);
            }
            return;
        }
        double r=scale*(c.Zoom-1);
        SetView(c with{PanX=Math.Clamp(c.PanX-delta.X/(r*Engine.ViewWidth(c)),0,1),PanY=Math.Clamp(c.PanY-delta.Y/(r*c.Media.Height),0,1)},Frame);
    }
    void PanEnd(object s,MouseEventArgs e){
        if(panClip==null)return;panClip=null;if(Frame.IsMouseCaptured)Frame.ReleaseMouseCapture();
    }
    async void DetachAudio(object sender,RoutedEventArgs e){
        if(busy||Current==null)return;
        ReturnToEdit();
        if(Current is not Clip c||!c.Media.Audio)return;
        if(c.Detached){
            if(MessageBox.Show(this,"Den Originalton auf V1 wieder einschalten? Die separate Tonspur bleibt bestehen. Wenn beide hörbar sind, kann es zu doppeltem Ton kommen.","Originalton wieder einschalten",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            ModifyAt(c with{Detached=false});return;
        }
        if(Lanes.Length>=500){Note("Keine weitere Spur verfügbar.");return;}
        await Work("Originalton wird als eigene Spur vorbereitet …",async ct=>{
            var source=await Engine.AudioSource(c.Media.Path,ct);
            ct.ThrowIfCancellationRequested();
            var lane=new Layer("Audio",source.Path,ClipStart(index),c.Length,Offset:c.Start,Gain:c.Volume,Input:source,Ramp:c.Ramp,Level:c.Level);
            Remember();var a=Clips.ToArray();a[index]=c with{Detached=true};
            state=state with{Clips=a,Layers=[..Lanes,lane]};selected=Lanes.Length-1;
            Refresh(Seek.Value);ChooseLayer(Lanes.Length-1,false);TrackScroll.UpdateLayout();
            TrackScroll.ScrollToVerticalOffset(Math.Max(0,RowY+RowH+4-TrackScroll.ViewportHeight));
            Note("Originalton getrennt. Die eigene Tonspur lässt sich verschieben, kürzen oder teilen. Strg+Z macht die Trennung rückgängig.");
        });
    }
}