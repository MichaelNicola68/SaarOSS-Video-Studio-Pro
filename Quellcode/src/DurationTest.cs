using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Studio;
public partial class Editor
{
    async Task TestDuration(){
        static void Check(bool ok,string msg){if(!ok)throw new IOException("Dauertest · "+msg);}
        void Right(FrameworkElement element,Action<DurationWindow> run){
            bool opened=false;Exception? err=null;
            var task=Dispatcher.BeginInvoke(new Action(()=>{
                var modal=OwnedWindows.OfType<DurationWindow>().SingleOrDefault(w=>w.IsVisible);
                if(modal==null)return;
                try{opened=true;run(modal);}
                catch(Exception e){err=e;}
                finally{if(modal.IsVisible)modal.Close();}
            }),DispatcherPriority.ApplicationIdle);
            var evt=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=UIElement.PreviewMouseRightButtonUpEvent};
            element.RaiseEvent(evt);task.Abort();
            if(err!=null)throw err;
            Check(opened&&evt.Handled,"Rechtsklick auf "+element.Name);
        }
        Button Chip()=>Track.Children.OfType<Button>().First(b=>b.Tag as string=="Blende");
        var first=await Engine.Probe(SampleFiles[0]);
        var second=await Engine.Probe(SampleFiles[1]);
        var original=new Project([new(first,0,5),new(second,0,5,Transition:7,Fade:1),new(first,0,5,Transition:4,Fade:.6)]);
        SetProject(original,null);await Thumbs(default);UpdateLayout();
        var before=state;
        Right(Chip(),d=>{
            Check(d.Frames==30&&!d.Apply.IsEnabled,"Ausgangswert");
            foreach(string invalid in new[]{"","abc","0","2,1","1.2.3","-1","1,5.2","NaN","0,01"}){
                d.Seconds.Text=invalid;
                Check(!d.Apply.IsEnabled,"Ungültige Eingabe "+invalid);
            }
            d.Seconds.Text="0.1";Check(d.Frames==3&&!d.Less.IsEnabled,"Minimum");
            d.Seconds.Text="2";Check(d.Frames==60&&!d.More.IsEnabled,"Maximum");
            d.Seconds.Text="1,25";Check(d.Frames==38,"Rundung");
            PressButton(d.CancelEdit);
        });
        Check(before==state&&index==0&&undo.Count==0,"Abbruch");
        PickJoin(1);UpdateLayout();
        Right(Chip(),d=>{
            d.Seconds.Text="1.25";Check(d.Frames==38,"Punkt");
            PressButton(d.Less);Check(d.Frames==37,"Minus eins");PressButton(d.More);
            Check(d.Frames==38,"Plus eins");
            d.Seconds.Text="1,25";d.Seconds.Select(4,0);d.UpdateLayout();
            var view=(FrameworkElement)d.Content;
            int w=(int)Math.Ceiling(view.ActualWidth+view.Margin.Left+view.Margin.Right),h=(int)Math.Ceiling(view.ActualHeight+view.Margin.Top+view.Margin.Bottom);
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            var scene=new DrawingVisual();
            using(var dc=scene.RenderOpen()){
                dc.DrawRectangle(d.Background,null,new Rect(0,0,w,h));
                dc.DrawRectangle(new VisualBrush(view),null,new Rect(view.Margin.Left,view.Margin.Top,view.ActualWidth,view.ActualHeight));
            }
            bmp.Render(scene);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create("Dauer.png"))enc.Save(f);
            PressButton(d.Apply);
        });
        Check(HasJoin&&index==1&&Clips[0]==original.Clips[0]&&Clips[2]==original.Clips[2]&&Clips[1]==(original.Clips[1] with{Fade=38/30d}),"Nur gewählte Blende");
        Check(undo.Count==1&&Math.Abs(Duration-(15-38/30d-.6))<1e-6&&FadeText.Text.Contains("1"),"Länge");
        Undo(this,new());Check(state==before,"Undo");
        Redo(this,new());Check(Clips[1].Fade==38/30d,"Redo");
        string path=Temp(".svs");Engine.Save(before,path,false);Engine.Save(state,path,true);
        var loaded=await Engine.Load(path);var backup=await Engine.Load(path+".bak");
        Check(loaded.Clips[1].Fade==38/30d&&backup.Clips[1].Fade==1,"Projekt und Sicherung");
        SetProject(original with{Fps=60},null);PickJoin(1);UpdateLayout();
        Right(FadeText,d=>{d.Seconds.Text="1,25";Check(d.Frames==75,"60 Bilder");PressButton(d.Apply);});
        Check(Clips[1].Fade==1.25&&Engine.Fade(Clips,1,60)==1.25,"Übernahme 60 fps");
        Right(Fade,d=>{d.Seconds.Text="1,5";PressButton(d.CancelEdit);});
        Check(Clips[1].Fade==1.25,"Regler Abbruch");
        SwitchPage(0);Jump(.1);Play(this,new());
        Right(Chip(),d=>{d.Seconds.Text="1,4";PressButton(d.Apply);});
        Check(playing&&Clips[1].Fade==1.4,"Wiedergabe nach Änderung");
        for(int retry=0;retry<120&&playing&&index==0;retry++)await Task.Delay(50);
        Pause();Check(index==1,"Vorschau durch die Blende");
        Check(FadeText.Text=="1,4 s","Zeitwert");
        Right(Chip(),d=>{d.Seconds.Text="1.25";PressButton(d.Apply);});
        var bridge=new Project([Clips[0] with{End=3},Clips[1] with{End=3}],Fps:60);
        string renderedTest=Temp(".mp4");
        await Engine.Render(bridge,renderedTest,true,default,null,480);
        Check(Math.Abs((await Engine.Probe(renderedTest)).Duration-4.75)<.02,"60 FPS MP4");
        var shortProject=new Project([new(first,0,1.1),new(second,0,1,Transition:1,Fade:1)]);
        SetProject(shortProject,null);UpdateLayout();
        Right(Chip(),d=>{
            Check(d.Frames==13&&!d.More.IsEnabled,"Kurze Clips");
            d.Seconds.Text="0,5";Check(!d.Apply.IsEnabled,"Überlänge");
            d.Seconds.Text="0,4";PressButton(d.Apply);
        });
        Check(Math.Abs(Duration-1.7)<1e-6,"Kurze Blende");
        string video=Temp(".mp4");await Engine.Render(state,video,true,default,null,480);
        var probe=await Engine.Probe(video);
        Check(Math.Abs(probe.Duration-1.7)<.04,"MP4");
        SetProject(new([new(first,0,.1),new(second,0,.1,Transition:1)]),null);PickJoin(1);UpdateLayout();
        Right(FadeText,d=>Check(d.Frames==1&&!d.Apply.IsEnabled&&d.Seconds.IsReadOnly,"Nur ein Bild"));
        SetProject(new([]),null);
        File.WriteAllText("Dauertest.txt","Rechtsklick, Komma und Punkt, 30/60 FPS, Einzelbilder, Zeitgrenzen, Abbrechen, Undo/Redo, SVS, Sicherung und MP4 OK");
    }
}
