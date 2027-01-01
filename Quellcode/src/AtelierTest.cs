using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Studio;
public partial class Editor {
    async Task TestAtelier(){
        File.WriteAllText("Ateliertest.txt","");
        void Pass(bool ok,string msg){if(!ok)throw new IOException(msg);File.AppendAllText("Ateliertest.txt",msg+" OK\n");}
        var left=new Clip(await Engine.Probe(SampleFiles[0]),0,1.5);
        var right=new Clip(await Engine.Probe(SampleFiles[1]),0,1.5);
        var p=new Project([left,right],1);
        SetProject(p,null);
        var a=await Tracking.Still(left,.5,960,true,default);
        var b=await Tracking.Still(right,.5,960,true,default);
        var pair=new BlendPreview(a,b,192,108);
        static byte[] Data(BitmapSource bmp){
            var bytes=new byte[bmp.PixelWidth*bmp.PixelHeight*4];bmp.CopyPixels(bytes,bmp.PixelWidth*4,0);return bytes;
        }
        for(int i=0;i<6;i++){
            var fx=FxDesign.Default(i);
            Pass(!Data(pair.Frame(fx,.28)).SequenceEqual(Data(pair.Frame(fx,.67))),FxDesign.Names[i]);
            if(command.Contains("--muster")){
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen())for(int k=0;k<24;k++)dc.DrawImage(pair.Frame(fx,k/23d),new(k%6*192,k/6*108,192,108));
                var bmp=new RenderTargetBitmap(1152,432,96,96,PixelFormats.Pbgra32);bmp.Render(visual);
                var jpg=new JpegBitmapEncoder{QualityLevel=93};jpg.Frames.Add(BitmapFrame.Create(bmp));
                using var output=new FileStream(Path.Combine(AppContext.BaseDirectory,"Beispiele",$"Blende{51+i}.jpg"),FileMode.CreateNew,FileAccess.Write);jpg.Save(output);
            }
            _=Sample(51+i,12);
        }
        for(int i=6;i<18;i++){
            var layer=FxPreset.Make(i).Build(0);
            byte[] Raw(double t)=>Data(ArtStudio.Paint(layer,640,360,t,640));
            var first=Raw(.16);var later=Raw(1.46);
            Pass(!first.SequenceEqual(later)&&later.SequenceEqual(Raw(1.46))&&later.Any(x=>x!=0),FxDesign.Names[i]);
        }
        var one=new AtelierDesk(this,new Project([left with{End=.1}]),.04,1,null,a,null,null,FxPath,true);
        one.Width=980;one.Height=630;one.Show();one.UpdateLayout();
        Pass(!one.Accept.IsEnabled&&one.Preview.ActualWidth>300&&one.Preview.ActualHeight>155,"Einzelclip und kleines Fenster");
        PressButton(one.Tab2);Pass(one.Accept.IsEnabled&&one.Result.Seconds<=.061,"Kurzer Titel am Projektende");one.Close();
        var d=new AtelierDesk(this,p,.2,1,null,a,a,b,FxPath,false);d.Show();d.UpdateLayout();
        await Task.Delay(320);PressButton(d.Play);d.Pick(FxPreset.Make(7));d.CursorTime.Value=.41;
        d.PresetName.Text="Sternenstaub · Nacht";d.Hex.Text="#91ECF2";d.UpdateLayout();
        var root=(FrameworkElement)d.Content;
        var shot=new RenderTargetBitmap((int)root.ActualWidth+32,(int)root.ActualHeight+32,96,96,PixelFormats.Pbgra32);
        var draw=new DrawingVisual();
        using(var dc=draw.RenderOpen()){
            dc.DrawRectangle(d.Background,null,new Rect(0,0,shot.Width,shot.Height));
            dc.DrawRectangle(new VisualBrush(root),null,new Rect(16,16,root.ActualWidth,root.ActualHeight));
        }
        shot.Render(draw);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));using(var o=File.Create("Effektstudio.png"))png.Save(o);
        d.Save(this,new());var stars=d.Result;
        Pass(d.Count==1&&stars.Design.Accent==0x91ECF2&&File.Exists(FxPath),"Lokale Vorlage speichern");
        PressButton(d.Tab2);d.Words.Text="SaarOSS · Test 17";var title=d.Result;
        Pass(title.Text=="SaarOSS · Test 17"&&title.Design.Id>=12,"Titeltext");
        d.Hex.Text="zz";Pass(!d.Accept.IsEnabled,"Farbcode prüfen");
        PressButton(d.Tab0);d.Pick(FxPreset.Make(1));d.Hex.Text="#FF7FB5";var join=d.Result;
        Pass(d.Accept.IsEnabled&&join.Seconds<=.675,"Blendenlänge");
        d.Close();Pass(state==p,"Entwurf abbrechen");
        var again=new AtelierDesk(this,p,.2,1,null,a,a,b,FxPath,false);
        again.Show();PressButton(again.Tab3);Pass(again.Count==1&&again.Result.Design==stars.Design,"Vorlage nach Neustart");again.Close();
        ApplyAtelier(join,0,1,-1);Pause();
        ApplyAtelier(stars with{Seconds=1.6},.1,1,-1);
        ApplyAtelier(title with{Seconds=1.3},.3,1,-1);
        Pass(Lanes.Length==2&&Clips[1].Transition==52,"Einfügen in V1 und zwei Spuren");
        ApplyAtelier(stars with{Seconds=1.2},.1,1,0);Undo(this,new());
        Pass(Lanes[0].Duration==1.6,"Bearbeiten und Rückgängig");
        string path=Temp(".svs");Engine.Save(state,path,false);Engine.Save(state,path,true);
        var back=await Engine.Load(path+".bak");
        Pass(back.Version==13&&back.Clips[1].Blend==join.Design&&back.Lanes[1].Value==title.Text&&back.Lanes[0].Design==stars.Design,"Projekt und Sicherung");
        try{Engine.Save(p with{Layers=[stars.Build(0) with{Design=stars.Design with{Density=50000}}]},Temp(".svs"),false);throw new Exception("Dichte ungültig");}catch(IOException){}
        var flow=Engine.StreamPreview(back,0,480);
        Pass(flow.Phases.Any(q=>q.Design==join.Design),"Eigene Blende in der laufenden Vorschau");
        if(command.Contains("--film")){
            var demo=Gallery17(left.Media,right.Media);
            string outFile=Path.GetFullPath("SaarOSS-Effektstudio-0.17.0.mp4");
            await Engine.Render(demo,outFile,false,default,null,960,WriteTitle,WriteAsset,ArtStudio.Write);
            var m=await Engine.Probe(outFile);
            Pass(Math.Abs(m.Duration-21.8)<.12&&m.Width==1280,"Beispielfilm mit allen Vorlagen");
            var sheet=new DrawingVisual();
            var frames=new List<BitmapSource>();
            foreach(var t in new[]{1.3,3.45,5.1,6.45,7.9,9.45,11,12.45,14,15.45,17,18.45,20.5})
                frames.Add(await Tracking.Still(new Clip(m,0,m.Duration),t,320,true,default));
            using(var dc=sheet.RenderOpen())for(int i=0;i<frames.Count;i++)dc.DrawImage(frames[i],new(i%3*320,i/3*180,320,180));
            var proof=new RenderTargetBitmap(960,900,96,96,PixelFormats.Pbgra32);proof.Render(sheet);
            var proofPng=new PngBitmapEncoder();proofPng.Frames.Add(BitmapFrame.Create(proof));using var proofOut=File.Create("Filmtest.png");proofPng.Save(proofOut);
        }
        foreach(bool preview in new[]{true,false}){
            var path2=Temp(".mp4");await Engine.Render(back,path2,preview,default,null,640,WriteTitle,WriteAsset,ArtStudio.Write);
            var media=await Engine.Probe(path2);
            var picture=await Tracking.Still(new(media,0,media.Duration),.85,640,true,default);
            var pixels=Data(picture);
            Pass(Math.Abs(media.Duration-Engine.Length(back))<.11&&pixels.Where((_,i)=>i%4==2).Count(x=>x>200)>100,preview?"Projektvorschau":"MP4 mit Sternentor, Sternenstaub und Titel");
        }
    }
}
