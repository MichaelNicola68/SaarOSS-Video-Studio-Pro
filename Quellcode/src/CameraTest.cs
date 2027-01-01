using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
namespace Studio;
public partial class Editor
{
    async Task TestCamera(){
        static void Check(bool ok,string msg){if(!ok)throw new IOException("Kamerafahrt · "+msg);}
        var pattern=Temp(".mp4");
        var info=new ProcessStartInfo(Engine.Tool("ffmpeg")){
            UseShellExecute=false,CreateNoWindow=true,ArgumentList={"-v","error","-nostdin","-n","-f","lavfi","-i",
            "color=red:s=5120x1440:d=1.8:r=30,drawbox=x=1280:y=0:w=2560:h=1440:color=lime:t=fill,drawbox=x=3840:y=0:w=1280:h=1440:color=blue:t=fill","-c:v","hevc_nvenc","-preset","p2",pattern}};
        using var proc=Process.Start(info)!;
        await proc.WaitForExitAsync();Check(proc.ExitCode==0,"HEVC-Quelle");
        var src=await Engine.Probe(pattern);SetProject(new([new(src,0,1.8)]),null);SwitchPage(0);
        PressButton(WideCrop);WideSlider.Value=0;
        var ev=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this)!,Environment.TickCount,Key.K){RoutedEvent=Keyboard.PreviewKeyDownEvent};
        RaiseEvent(ev);Check(ev.Handled&&Current!.Camera?.Length==1,"K");
        Jump(.8);WideSlider.Value=500;VideoZoom.Value=2;
        Jump(1.6);WideSlider.Value=1000;VideoZoom.Value=1;
        Check(Current!.Camera?.Length==3&&cameraMarks.Count==3,"Punkte");
        PressButton(PreviousKey);Check(Seek.Value==.8&&VideoZoom.Value==2,"Zurück");
        PressButton(NextKey);Check(Seek.Value==1.6&&WideSlider.Value==1000,"Vor");
        PressButton(SetKey);Check(Current!.Camera?.Length==2,"Entfernen");
        Undo(this,new());Check(Current!.Camera?.Length==3,"Undo");
        Jump(.4);Check(Math.Abs(VideoZoom.Value-4d/3)<.001&&WideSlider.Value==250,"Mitte");
        Jump(.2);double eased=VideoZoom.Value;
        EaseKeys.IsChecked=false;EaseCamera(this,new());
        Check(Current!.LinearCamera&&VideoZoom.Value>eased,"Sanft und linear");
        EaseKeys.IsChecked=true;EaseCamera(this,new());
        var before=state;
        PressButton(ClearKeys);Check(Current!.Camera==null&&Current.Zoom==eased,"Fixieren");
        Undo(this,new());Check(state==before,"Wiederherstellen");
        Jump(.4);Split(this,new());
        Check(Clips.Length==2&&Math.Abs(Engine.Pose(Clips[1],.4).Zoom-4d/3)<.001,"Schnitt");
        Undo(this,new());
        string path=Temp(".svs");
        Engine.Save(state,path,false);var saved=await Engine.Load(path);
        Check(saved.Version==5&&saved.Clips[0].Camera!.SequenceEqual(Current!.Camera!),"Projekt speichern und laden");
        try{Engine.CheckCamera(Current with{Camera=[new(2,1,.5,.5)]});throw new Exception("Ungültiger Punkt");}catch(IOException){}
        string movie=Temp(".mp4");await Engine.Render(saved,movie,false,default);var result=await Engine.Probe(movie);
        Check(result.Width==2560&&result.Height==1440,"1440p");
        async Task Edges(Source sample,double time,int left,int right){
            var file=Temp(".jpg");await Engine.Image(new(sample,time,time+.15),file,640,default);
            var shot=new FormatConvertedBitmap(Bitmap(file),PixelFormats.Bgra32,null,0);
            byte[] Pixel(int x){var px=new byte[4];shot.CopyPixels(new Int32Rect(x,180,1,1),px,4,0);return px;}
            Check(Pixel(35)[left]>170&&Pixel(605)[right]>170,"Ausschnitt bei "+time+" · "+string.Join(",",Pixel(35))+" / "+string.Join(",",Pixel(605)));
            if(time==.4||time==1.2)Check(Pixel(160)[1]>170&&Pixel(480)[1]>170,"Zoom bei "+time);
        }
        await Edges(result,0,2,1);await Edges(result,.4,2,1);await Edges(result,.8,1,1);await Edges(result,1.2,1,0);await Edges(result,1.6,1,0);
        var mix=saved with{Clips=[Current! with{End=1},Current! with{Start=.4,Transition=1,Fade=.2}],Fps=60};
        var pre=Temp(".mp4");await Engine.Render(mix,pre,true,default);
        var preview=await Engine.Probe(pre);await Edges(preview,1.2,1,1);
        var stream=Engine.StreamPreview(mix,.4,640);
        using(var pipe=new Pipe(stream.Video,default)){
            byte[] pixels=new byte[stream.Width*stream.Height*4];int count=await pipe.Stream.ReadAtLeastAsync(pixels,pixels.Length,false);
            Check(count==pixels.Length&&pixels[(stream.Width*180+35)*4+2]>170,"Vorschau nach Sprung");
        }
        SetProject(new([]),null);
        Exception? error=null;
        _=Dispatcher.BeginInvoke(new Action(()=>{
            var modal=OwnedWindows.OfType<ExportGuide>().Single(g=>g.IsVisible);
            try{
                modal.CameraHelp.IsChecked=true;modal.UpdateLayout();
                Check(modal.TryCamera.IsVisible&&!modal.Use.IsVisible,"Kamerahilfe");
                PressButton(modal.TryCamera);
            }catch(Exception ex){error=ex;modal.Close();}
        }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        PressButton(HelpKey);
        for(int i=0;i<200&&busy;i++)await Task.Delay(50);
        if(error!=null)throw error;
        Check(Clips.Length==1&&Current!.Camera?.Length==5,"Beispiel laden");
        var many=Current! with{Camera=Enumerable.Range(0,128).Select(i=>new CameraKey(i/30d,1+(i%6)/20d,.4,.6)).ToArray()};
        var longPreview=Engine.StreamPreview(new([many]),0,640);
        using(var pipe=new Pipe(longPreview.Video,default)){
            byte[] buf=new byte[640*360*4];int read=await pipe.Stream.ReadAtLeastAsync(buf,buf.Length,false);
            if(read!=buf.Length)throw new IOException("128 Punkte · "+await pipe.Errors);
        }
        Jump(2.4);Inspector.ScrollToTop();Note("Kamerafahrt   ·   Mit K einen Punkt setzen oder entfernen. Die türkisen Rauten sind anklickbar.");
        await stripDone;await Task.Delay(680);UpdateLayout();Snap("Kamerafahrt.png");
        var output=command.Contains("--kamera")?Path.GetFullPath("Kamerabeispiel-"+Guid.NewGuid().ToString("N")[..6]+".mp4"):Temp(".mp4");
        await Engine.Render(state,output,false,default);
        Check(Math.Abs((await Engine.Probe(output)).Duration-6)<.07,"Beispiel");
        Play(this,new());await Task.Delay(1100);Check(Seek.Value>2.6&&playing,"Vorschau "+Status.Text);Pause();
        File.WriteAllText("Kameratest.txt","K, Setzen, Ändern, Entfernen, Zurück, Vor, Sanft, Linear, Fixieren, Undo, Schnitt, Laden, 5120x1440, MP4 1440p, Übergang 60 FPS, Vorschau und Beispiel OK");
    }
}
