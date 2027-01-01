using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Studio;
public partial class Editor{
    async Task TestDirectorUi(){
        var a=await Engine.Probe(SampleFiles[0]);var b=await Engine.Probe(SampleFiles[1]);
        var project=new Project([new Clip(a,0,5.4)],Layers:[
            new("Video",b.Path,0,5.4,.94,.87,25,Input:b),
            new("Video",a.Path,0,5.4,.04,.89,23,Input:a,Cam:new(1,3,"#FFA75B",true)),
            new("Video",b.Path,.1,1.6,.6,.1,20,Input:b)]);
        foreach(var layer in project.Lanes)await CacheVisual(layer,default);
        SetProject(project,null);SwitchPage(6);Jump(.45);UpdateLayout();
        CheckCam(DirectorTool.IsVisible&&DirectorButton.IsVisible,"Mehrkamera öffnen");
        Exception? error=null;bool ran=false;
        var operation=Dispatcher.BeginInvoke(new Action(async ()=>{
            var d=OwnedWindows.OfType<DirectorDesk>().FirstOrDefault(w=>w.IsVisible);
            if(d==null)return;
            void KeyPress(Key key){
                var ev=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(d)!,Environment.TickCount,key){RoutedEvent=Keyboard.PreviewKeyDownEvent};
                d.RaiseEvent(ev);CheckCam(ev.Handled,"Taste "+key);
            }
            try{
                await d.Pictures;await Task.Delay(150);
                CheckCam(d.PictureCount==4&&d.Tiles.Children.Count==4,"Vier Perspektiven: "+d.Status.Text);
                d.UseKey.IsChecked=true;d.Tolerance.Value=15;
                PressButton(d.Dropper);
                var tile=(System.Windows.Controls.Border)d.Tiles.Children[1];
                var tiny=(System.Windows.Controls.Image)((System.Windows.Controls.Grid)tile.Child).Children[0];
                d.TakePixel(0,tiny,new Point(tiny.ActualWidth/2,tiny.ActualHeight/2));
                CheckCam(d.Draft.Lanes[0].Cam is{Key:true} s&&s.Color!="#00FF00","Pipette");
                d.UseKey.IsChecked=false;d.Tolerance.Value=18;
                KeyPress(Key.D1);d.MoveTo(.8);d.Blend.SelectedIndex=1;KeyPress(Key.D4);d.MoveTo(1.35);KeyPress(Key.D2);
                d.MoveTo(2.4);KeyPress(Key.NumPad3);d.MoveTo(3.2);KeyPress(Key.NumPad0);
                CheckCam(d.Draft.Switches.Length==5&&d.Draft.Switches[1].Target==d.Draft.Lanes[2].CameraId,"Tasten und Marken");
                KeyPress(Key.Delete);CheckCam(d.Draft.Switches.Length==4,"Entf");PressButton(d.UndoEdit);
                CheckCam(d.Draft.Switches.Length==5,"Undo");PressButton(d.RedoEdit);KeyPress(Key.D0);
                d.MoveTo(4.05);d.Shape.SelectedIndex=2;d.Shadow.IsChecked=true;d.Edge.Value=4;d.SizeBar.Value=25;d.Zoom.Value=20;
                d.PresetName.Text="Studio";d.SaveStyle(this,new());CheckCam(d.Presets.Items.Count==1,"Vorlage speichern "+d.Status.Text);
                d.Edge.Value=9;d.SaveStyle(this,new());d.RestoreStyle(this,new());
                CheckCam(d.Draft.Lanes[0].Cam is{Shape:2,Border:4,Zoom:20,Shadow:true},"Vorlage wiederherstellen");
                await d.Pictures;await Task.Delay(200);
                KeyPress(Key.Space);await Task.Delay(620);KeyPress(Key.Space);
                CheckCam(d.At>4.25,"Wiedergabe");d.MoveTo(4.05);
                await d.Pictures;await Task.Delay(300);
                CheckCam(d.PictureCount==3,"Bilder nach Spurende");
                d.UpdateLayout();var root=(FrameworkElement)d.Content;
                var shot=new RenderTargetBitmap((int)root.ActualWidth+36,(int)root.ActualHeight+28,96,96,PixelFormats.Pbgra32);
                var draw=new DrawingVisual();
                using(var dc=draw.RenderOpen()){
                    dc.DrawRectangle(d.Background,null,new Rect(0,0,shot.Width,shot.Height));
                    dc.DrawRectangle(new VisualBrush(root),null,new Rect(18,14,root.ActualWidth,root.ActualHeight));
                }
                shot.Render(draw);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));using(var o=File.Create("Mehrkamera.png"))png.Save(o);
                d.Width=950;d.Height=630;d.UpdateLayout();
                CheckCam(d.Play.IsVisible&&d.Accept.IsVisible&&d.Tiles.ActualHeight>60,"Kleine Ansicht");
                ran=true;PressButton(d.Accept);
            }catch(Exception e){error=e;d.Close();}
        }),DispatcherPriority.ApplicationIdle);
        PressButton(DirectorButton);operation.Abort();
        if(error!=null)throw error;
        CheckCam(ran&&state.Switches.Length==5,"Übernahme");
        await Task.Delay(200);
        var edit=state;
        Undo(this,new());CheckCam(state==project,"Projekt rückgängig");Redo(this,new());CheckCam(state==edit,"Projekt wiederholen");
        LogCam("Pipette, Dialog mit vier Perspektiven, Tasten 0–4, Entf, Blenden, Wiedergabe, Vorlagen, kleine Ansicht, Übernahme und Undo/Redo OK");
        var preview=Temp(".mp4");
        await Engine.Render(edit,preview,true,default,null,640,WriteTitle,WriteAsset);
        var result=await Engine.Probe(preview);
        CheckCam(Math.Abs(result.Duration-5.4)<.12,"Mehrkamera-Projektvorschau");
        LogCam("Gerenderte Projektvorschau mit vier Quellen OK");
        Engine.Clean(Path.Combine(cache,"Kameravorlagen","Studio.json"));
        var dir=Path.Combine(cache,"Kameravorlagen");
        if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
    }
}
