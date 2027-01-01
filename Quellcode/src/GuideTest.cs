using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;

namespace Studio;
public partial class MotionDesk {
    internal void HoverTest(Point position)=>PointerAt(position);
    internal void CancelTest()=>ClearMode();
    internal bool MoveEnabled=>fields["Horizontal"].slide.IsEnabled||fields["Vertikal"].slide.IsEnabled;
}
public partial class Editor {
    async Task TestPath(){
        File.WriteAllText("Wegtest.txt","");
        void Check(bool success,string msg){
            if(!success)throw new IOException(msg);
            File.AppendAllText("Wegtest.txt",msg+" OK\n");
        }
        var a=await Engine.Probe(SampleFiles[0]);
        var p=new Project([new Clip(a,0,6,PanX:0,PanY:1)],2);
        var d=new MotionDesk(this,p,0,-1,.4);
        try{
            d.Show();
            for(int i=0;i<60&&d.Back.Source==null;i++)await Task.Delay(100);
            Check(d.Back.Source!=null&&d.Result==p&&d.Result.Clips[0].Camera==null&&!d.MoveEnabled,"100 %, kein Punkt, Vollbild");
            var point=new Point(d.Frame.Width*.76,d.Frame.Height*.32);
            d.HoverTest(point);
            Check(d.ShownGoal is Rect preview&&preview.Width<d.Frame.Width*.6&&preview.Contains(point)&&d.Result==p,"Zielvorschau ohne Änderung");
            PressButton(d.PickGoal);d.HoverTest(point);d.CancelTest();
            Check(d.Result==p&&d.ApplyButton.IsEnabled,"Ziel abbrechen");
            d.TravelSeconds.Value=2.5;
            PressButton(d.PickGoal);d.HoverTest(point);d.AimHere(point);
            var clip=d.Result.Clips[0];
            Check(clip.Camera is {Length:2} keys&&Math.Abs(keys[1].At-2.9)<.001&&keys[1].Zoom==1.75&&d.DrawnSegments==1,"Start, Ziel und Weg");
            Check(d.ShownGoal==Tracking.View(clip,2.9,d.Frame.Width,d.Frame.Height),"Zielrahmen entspricht Kamerabild");
            d.UpdateLayout();await Task.Delay(200);
            var root=(FrameworkElement)d.Content;
            var shot=new RenderTargetBitmap((int)root.ActualWidth+36,(int)root.ActualHeight+28,96,96,PixelFormats.Pbgra32);
            var draw=new DrawingVisual();
            using(var dc=draw.RenderOpen()){
                dc.DrawRectangle(d.Background,null,new Rect(0,0,shot.Width,shot.Height));
                dc.DrawRectangle(new VisualBrush(root),null,new Rect(18,14,root.ActualWidth,root.ActualHeight));
            }
            shot.Render(draw);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));using(var o=File.Create("Fahrt.png"))png.Save(o);
            d.Paths.IsChecked=false;d.Scrub.Value=1;
            Check(d.ShownGoal==null&&d.DrawnSegments==0&&d.Result.Clips[0]==clip,"Weg ausblenden");
            d.Paths.IsChecked=true;d.Scrub.Value=1.5;
            Check(d.DrawnSegments==1&&d.MoveEnabled&&d.ShownGoal!=null,"Fahrt und Schwenk");
            d.Scrub.Value=3;
            Check(d.ShownGoal!=null,"Vorheriger Rahmen");
            PressButton(d.UndoOne);Check(d.Result==p,"Rückgängig");
            PressButton(d.RedoOne);Check(d.Result.Clips[0]==clip,"Wiederholen");
            PressButton(d.Track);d.HoverTest(point);Check(d.ShownGoal?.Contains(point)==true,"Fadenkreuz in der Motivsuche");d.CancelTest();
            d.Scrub.Value=1.2;
            PressButton(d.PickGoal);d.AimHere(new(220,260));
            var changed=d.Result.Clips[0].Camera!;
            Check(changed.Length==3&&d.DrawnSegments==2&&Math.Abs(changed[^1].At-2.9)<.001,"Am nächsten Punkt begrenzt");
            var project=Temp(".svs");Engine.Save(d.Result,project,false);Engine.Save(d.Result,project,true);
            var backup=await Engine.Load(project+".bak");
            Check(backup.Clips[0].Camera!.SequenceEqual(changed),"Sicherung und Wiederherstellung");
            var video=Temp(".mp4");await Engine.Render(backup,video,true,default,null,640);
            Check(Math.Abs((await Engine.Probe(video)).Duration-6)<.08,"Export ohne Bedienhilfen");
        }finally{d.Close();}
    }
}
