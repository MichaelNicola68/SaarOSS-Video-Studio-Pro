using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

namespace Studio;
public partial class Editor {
    async Task TestAnimation(){
        File.WriteAllText("Animationstest.txt","");
        void Pass(bool ok,string msg){if(!ok)throw new IOException(msg);File.AppendAllText("Animationstest.txt",msg+" OK\n");}
        var wide=Temp(".mp4");
        string input="color=0x112139:s=5120x1440:d=2:r=30[bg];color=white:s=230x230:d=2:r=30,drawbox=x=46:y=46:w=138:h=138:color=0xe94e54:t=fill[box];[bg][box]overlay=x='1000+1400*t':y=600";
        using(var make=new Pipe(["-nostdin","-v","error","-f","lavfi","-i",input,"-c:v","hevc_nvenc","-preset","p2",wide],default)){
            await make.Process.WaitForExitAsync();Pass(make.Process.ExitCode==0,"HEVC-Quelle 5120 × 1440 "+await make.Errors);
        }
        var c=new Clip(await Engine.Probe(wide),0,2);
        var manual=await Tracking.Track(c,new Point(.218,.5),new Progress<double>(),default);
        var auto=await Tracking.Track(c,null,new Progress<double>(),default);
        Pass(manual.Points[^1].X>.69&&manual.Points[0].X<.25&&manual.Held<=2,$"Objekt von {manual.Points[0].X:0.00} bis {manual.Points[^1].X:0.00}, {manual.Held} unsicher");
        Pass(auto.Points[^1].X>.58&&auto.Points.Any(p=>p.X<.42),"Bewegungsanalyse");
        var followed=Tracking.Follow(c,manual,0,1,true);
        var export=Temp(".mp4");
        await Engine.Render(new([followed],6),export,false,default);
        var m=await Engine.Probe(export);Pass(m.Width==2560&&m.Height==1440,"16:9 in 1440p");
        foreach(double t in new[]{.1,1,1.8}){
            var image=await Tracking.Still(new Clip(m,0,2),t,640,true,default);
            byte[] buf=new byte[image.PixelWidth*4];image.CopyPixels(new Int32Rect(0,image.PixelHeight/2,image.PixelWidth,1),buf,buf.Length,0);
            var positions=Enumerable.Range(0,image.PixelWidth).Where(i=>buf[4*i+2]>175).ToArray();
            Pass(positions.Length>25&&Math.Abs(positions.Average()-320)<60,"Motiv im Zentrum bei "+t+" s");
        }
        var a=await Engine.Probe(SampleFiles[0]);
        var b=await TestColour("color=lime:s=640x360:r=30:d=4,drawbox=x=160:y=60:w=320:h=240:color=red:t=fill",true);
        MotionPath path=new([new(0,.1,.18,43,100,-9),new(1,.5,.5,59,100,0),new(2,.97,.74,44,80,12)],[],Shadow:true,Glow:true,Mirror:true);
        var polygon=path with{Mask=[new(.05,.1),new(.95,.1),new(.82,.93),new(.2,.8)]};
        var camera=new Layer("Video",b.Path,0,2,Input:b,Cam:new(Key:true),PathFx:polygon);
        var demo=ArtStudio.Create(40,0,2) with{PathFx=path};
        var img=System.IO.Path.Combine(AppContext.BaseDirectory,"Beispiele","Blende01.jpg");
        var photo=new Layer("Bild",img,.2,1.5,PathFx:polygon);
        var fx=ArtStudio.Create(25,0,2) with{PathFx=path};
        var title=new Layer("Text","SaarOSS",0,2,Style:new(),PathFx:path);
        var full=new Project([new Clip(a,0,2)],Layers:[photo,camera,fx,title]);
        var project=Temp(".svs");Engine.Save(full,project,false);Engine.Save(full,project,true);
        var saved=await Engine.Load(project+".bak");
        Pass(saved.Version==11&&saved.Lanes[1].PathFx!.Mask.Length==4&&saved.Lanes[2].PathFx!.At(1).Scale==59,"Format 11, Maske und Sicherung");
        try{(path with{Keys=[new(-1,.5,2,44,100)]}).Validate();throw new Exception("Ungültiger Punkt");}catch(IOException){}
        string combined=Temp(".mp4");
        await Engine.Render(saved,combined,true,default,null,480,WriteTitle,WriteAsset,ArtStudio.Write);
        Pass((await Engine.Probe(combined)).Audio,"Animiertes Bild, Video, Text, Partikel und Ton");
        var keyed=full with{Layers=[camera]};
        var dest=Temp(".mp4");await Engine.Render(keyed,dest,false,default,null,960,WriteTitle,WriteAsset,ArtStudio.Write);
        var output=await Engine.Probe(dest);
        var still=await Tracking.Still(new(output,0,2),1,640,true,default);
        var pixels=new byte[4];still.CopyPixels(new Int32Rect(320,180,1,1),pixels,4,0);
        Pass(pixels[2]>175&&pixels[1]<70&&output.Audio,"Video und Ton im Export");
        still.CopyPixels(new Int32Rect(191,180,1,1),pixels,4,0);Pass(pixels[1]<205,"Grün entfernt");
        var uiProject=full with{Layers=[demo]};
        SetProject(uiProject,null);ChooseLayer(0,true);
        Jump(.82);UpdateLayout();
        var d=new MotionDesk(this,uiProject,0,0,.82);
        try{
            d.Show();
            for(int i=0;i<60&&d.Back.Source==null;i++)await Task.Delay(100);
            Pass(d.Back.Source!=null&&d.Front.Source!=null,"Dialog und Vorschau "+d.Status.Text);
            d.Scrub.Value=1.5;PressButton(d.AddKey);
            Pass(d.Result.Lanes[0].PathFx?.Keys.Length==4,"Punkt eingefügt");
            PressButton(d.UndoOne);Pass(d.Result.Lanes[0].PathFx?.Keys.Length==3,"Rückgängig");
            PressButton(d.RedoOne);Pass(d.Result.Lanes[0].PathFx?.Keys.Length==4,"Wiederholen");
            d.Scrub.Value=.73;await Task.Delay(700);d.UpdateLayout();
            var root=(FrameworkElement)d.Content;
            var shot=new RenderTargetBitmap((int)root.ActualWidth+36,(int)root.ActualHeight+28,96,96,PixelFormats.Pbgra32);
            var draw=new DrawingVisual();
            using(var dc=draw.RenderOpen()){
                dc.DrawRectangle(d.Background,null,new Rect(0,0,shot.Width,shot.Height));
                dc.DrawRectangle(new VisualBrush(root),null,new Rect(18,14,root.ActualWidth,root.ActualHeight));
            }
            shot.Render(draw);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));using(var o=File.Create("Animation.png"))png.Save(o);
            PressButton(d.Play);
            for(int i=0;i<60&&d.Scrub.Value<1;i++)await Task.Delay(100);
            Pass(d.Scrub.Value>=1,"Bewegungsvorschau "+d.Status.Text);
            if(d.Play.Content.ToString()!.Contains("Pause"))PressButton(d.Play);
            d.Follow(manual,c,0);Pass(d.Result.Lanes[0].PathFx!.Keys.Length==manual.Points.Length,"Ebene folgt Motiv");
        }finally{d.Close();}
        Jump(.8);selected=0;Split(this,new());
        Pass(Lanes.Length==2&&Math.Abs(Lanes[1].PathFx!.At(.4).X-path.At(1.2).X)<.001,"Punkte nach Schnitt");
        Undo(this,new());Pass(Lanes.Length==1,"Projekt-Undo");
        var pi=new MotionDesk(this,keyed,0,0,.4);
        try{
            pi.Show();
            for(int i=0;i<60&&pi.Front.Source==null;i++)await Task.Delay(100);
            PressButton(pi.Dropper);
            pi.ReadColor((BitmapSource)pi.Back.Source,new Point(.07,.1));
            Pass(pi.Result.Lanes[0].Cam!.Color.StartsWith("#00F"),"Pipette "+pi.Result.Lanes[0].Cam!.Color);
            PressButton(pi.Mask);
            foreach(var pos in new[]{new Point(.33,.31),new Point(.38,.31),new Point(.34,.38)})pi.AddPoint(new Point(pi.Frame.Width*pos.X,pi.Frame.Height*pos.Y));
            PressButton(pi.Mask);
            Pass(pi.Result.Lanes[0].PathFx!.Mask.Length==3,"Gezeichnete Maske");
        }finally{pi.Close();}
        var ai=new MotionDesk(this,new Project([c]),0,-1,0);
        try{
            ai.Show();PressButton(ai.Auto);
            for(int i=0;i<300&&ai.StopScan.Visibility==Visibility.Visible;i++)await Task.Delay(100);
            Pass(ai.Result.Format==6&&ai.Result.Clips[0].Camera?.Length>1,"Automatischer 16:9-Entwurf "+ai.Status.Text);
            PressButton(ai.UndoOne);Pass(ai.Result.Format==0&&ai.Result.Clips[0].Camera==null,"Kamerafahrt rückgängig");
        }finally{ai.Close();}
        SetProject(new([]),null);
    }
}
