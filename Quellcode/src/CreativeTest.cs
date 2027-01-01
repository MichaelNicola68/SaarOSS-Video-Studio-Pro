using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
namespace Studio;
public partial class Editor {
    void ArtSamples(){
        for(int i=1;i<=44;i++){
            string file=Path.Combine(AppContext.BaseDirectory,"Beispiele",$"Blende{120+i}.jpg");
            if(File.Exists(file))continue;
            var l=ArtStudio.Create(i,0,3);
            var sheet=new DrawingVisual();
            using(var dc=sheet.RenderOpen()){
                for(int j=0;j<24;j++){
                    int x=j%6*192,y=j/6*108;
                    dc.PushClip(new RectangleGeometry(new(x,y,192,108)));
                    dc.DrawImage(Sample(100,j),new(x,y,192,108));
                    var (w,h)=Engine.ArtSize(l,192,108);
                    double t=j/8d;
                    if(i==1||i==13)t=(j+12)%24/15d;
                    dc.PushOpacity(l.Alpha*.01);dc.DrawImage(ArtStudio.Paint(l,768,432,t,768),new(x+(192-w)*l.X,y+(108-h)*l.Y,w,h));dc.Pop();dc.Pop();
                }
            }
            var target=new RenderTargetBitmap(1152,432,96,96,PixelFormats.Pbgra32);target.Render(sheet);
            var jpg=new JpegBitmapEncoder{QualityLevel=92};jpg.Frames.Add(BitmapFrame.Create(target));
            using var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write);jpg.Save(output);
        }
    }
    async Task TestCreative(){
        if(command.Contains("--art-sheets"))ArtSamples();
        File.WriteAllText("Kreativtest.txt","Start\n");
        void Check(bool ok,string msg){if(!ok)throw new IOException(msg);File.AppendAllText("Kreativtest.txt",msg+" OK\n");}
        await AddFiles(SampleFiles,true);
        for(int i=1;i<=44;i++){
            var l=ArtStudio.Create(i,0,3);
            byte[] Pixels(double t){var bmp=ArtStudio.Paint(l,384,216,t,384);var data=new byte[bmp.PixelWidth*bmp.PixelHeight*4];bmp.CopyPixels(data,4*bmp.PixelWidth,0);return data;}
            if(Pixels(.12).SequenceEqual(Pixels(1.38)))throw new IOException("Keine Bewegung "+i);
            _=Sample(120+i,12);
        }
        Check(ArtStudio.Names.Length==44,"44 bewegte Vorlagen und Kacheln");
        var p=new Project([new(Clips[0].Media,0,1.3),new(Clips[1].Media,0,1.2,Transition:50,Fade:.3)],1,Layers:[ArtStudio.Create(26,.2,1.5),ArtStudio.Create(33,.3,1.8)]);
        string path=Temp(".svs");Engine.Save(p,path,false);Engine.Save(p,path,true);
        var saved=await Engine.Load(path+".bak");
        Check(saved.Version==10&&saved.Lanes.SequenceEqual(p.Lanes),"Projektformat 10 und Sicherung");
        Engine.Save(p with{Layers=[p.Lanes[0] with{Art=45}]},path,true);
        try{await Engine.Load(path);throw new Exception("Art-ID");}catch(IOException){}
        foreach(var small in new[]{true,false}){
            string file=Temp(".mp4");
            await Engine.Render(saved,file,small,default,null,480,WriteTitle,WriteAsset,ArtStudio.Write);
            var result=await Engine.Probe(file);
            if(!small){
                string stillPath=Temp(".jpg");
                await Engine.Image(new(result,.88,1.3),stillPath,720,default);
                File.Copy(stillPath,"Kontrollbild.jpg",true);
            }
            Check(result.Width==(small?480:1280)&&Math.Abs(result.Duration-2.2)<.09,small?"Vorschau":"Export");
        }
        SwitchPage(4);FxGroup.SelectedIndex=7;UpdateLayout();Check(Options.Children.Count==6,"Kategorie Fantasy");
        ApplyTile(true,46,0,.2);Check(Item?.Art==26,"Portal auf V1");
        Alpha.Value=69;Check(Item?.Alpha==69,"Intensität");
        SwitchPage(4);ApplyTile(true,60,0,.2);Check(Item?.Art==40,"Logo");
        var selectedLogo=Item!;
        StyleName.Text="Beispiel";WithWords.IsChecked=true;SaveStyle(this,new());
        Check(presets["Beispiel"].Art==40,"Vorlagen");
        Revise(Item! with{Art=31,Value="Probe"});LoadStyle(this,new());Check(Item==selectedLogo,"Vorlage laden");
        using(var stop=new CancellationTokenSource(100)){
            string target=Temp(".mp4");
            try{await Engine.Render(saved,target,false,stop.Token,null,480,WriteTitle,WriteAsset,ArtStudio.Write);throw new IOException("Abbruch fehlt");}
            catch(OperationCanceledException){Check(!File.Exists(target),"Abbruch ohne Zieldatei");}
        }
        SwitchPage(4);FxGroup.SelectedIndex=7;
        LeftSide.Width=new GridLength(435);UpdateLayout();
        await stripDone;await Task.Delay(500);Snap("Kreativ.png");CheckHints();
        var still=await Engine.TimeCopy(p.Clips[0],1,false,30,Temp(".mp4"),default,null,new(1,1,1,1.5));
        Check(!still.Audio&&Math.Abs(still.Duration-1.5)<.05,"Standbild 1,5 s");
        var curve=new Timing(1,.25,4);
        var speed=await Engine.TimeCopy(p.Clips[0],1,false,60,Temp(".mp4"),default,null,curve);
        Check(Math.Abs(speed.Duration-curve.Length(1.3))<.06,"Tempokurve 60 fps");
        SetProject(new([]),null);
    }
}
