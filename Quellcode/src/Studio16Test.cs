using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

namespace Studio;
public partial class Editor {
    async Task TestStudio(){
        File.WriteAllText("Studiotest.txt","");
        void Pass(bool ok,string msg){if(!ok)throw new IOException(msg);File.AppendAllText("Studiotest.txt",msg+" OK\n");}
        var wide=Temp(".mp4");
        string input="scale=5120:2880,crop=5120:1440:0:650,drawbox=x=52:y=1022:w=664:h=374:color=0x08182D@0.9:t=fill,drawbox=x=84:y=1080:w=598:h=52:color=0xEB4757:t=fill,drawbox=x=84:y=1160:w=445:h=44:color=0x48CFFF:t=fill,drawbox=x=84:y=1232:w=330:h=22:color=0xF5CD73:t=fill,drawbox=x=4556:y=36:w=512:h=446:color=0x143635:t=fill,drawbox=x=4590:y=72:w=440:h=370:color=0x50F3C9:t=12,drawbox=x=4780:y=180:w=85:h=100:color=0x40EF80:t=fill,drawbox=x=4640:y=306:w=40:h=40:color=0xFFD355:t=fill";
        using(var make=new Pipe(["-nostdin","-v","error",..Engine.Input(new Clip(await Engine.Probe(SampleFiles[0]),0,2)),"-vf",input,"-t","2","-c:v","hevc_nvenc","-preset","p2",wide],default)){
            await make.Process.WaitForExitAsync();Pass(make.Process.ExitCode==0,"HEVC-Quelle 5120 × 1440 "+await make.Errors);
        }
        var c=new Clip(await Engine.Probe(wide),0,2);
        var original=await Tracking.Still(c,.3,1920,true,default);
        var d=new GamingDesk(this,c,0,.3,original);d.Show();d.Add(0);d.Add(1);d.UpdateLayout();await Task.Delay(350);
        var root=(FrameworkElement)d.Content;
        var shot=new RenderTargetBitmap((int)root.ActualWidth+36,(int)root.ActualHeight+36,96,96,PixelFormats.Pbgra32);
        var draw=new DrawingVisual();
        using(var dc=draw.RenderOpen()){
            dc.DrawRectangle(d.Background,null,new Rect(0,0,shot.Width,shot.Height));
            dc.DrawRectangle(new VisualBrush(root),null,new Rect(18,18,root.ActualWidth,root.ActualHeight));
        }
        shot.Render(draw);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));using(var o=File.Create("Gaming.png"))png.Save(o);
        var g=d.Change(c);Pass(d.Output==6&&Engine.ViewWidth(g)==2560&&Engine.LeftPixel(g)==1280,"16:9 mit zwei Live-Ausschnitten");
        PressButton(d.Portrait);
        var portrait=d.Change(c);Pass(d.Output==3&&Engine.ViewWidth(portrait)==810,"9:16");
        d.Close();
        bool Colors(BitmapSource bmp,Clip v){
            foreach(var a in v.Game!.Parts){
                var b=a.Box(5120,1440,bmp.PixelWidth,bmp.PixelHeight);
                byte[] pix=new byte[b.width*b.height*4];
                bmp.CopyPixels(new Int32Rect(b.left,b.top,b.width,b.height),pix,b.width*4,0);
                if(Enumerable.Range(0,pix.Length/4).Count(i=>a.Label=="Leben"?pix[4*i+2]>175&&pix[4*i+1]<130:pix[4*i+1]>175&&pix[4*i+2]<135)<25)return false;
            }
            return true;
        }
        Pass(Colors(await Tracking.Still(g,.2,960,false,default),g),"Bildkontrolle beider Anzeigen");
        var project=new Project([g with{End=1},g with{Start=1,Transition=1,Fade=.2}],6,Rows:new("Spiel","Ton"),Notes:[new(.3,"Test",2)]);
        foreach(var v in new[]{project,new Project([portrait],3)}){
            var file=Temp(".mp4");await Engine.Render(v,file,false,default);
            var media=await Engine.Probe(file);
            Pass((media.Width,media.Height)==Engine.Size(v)&&Colors(await Tracking.Still(new(media,0,media.Duration),.85,960,true,default),v.Clips[0]),"Export "+media.Width+" × "+media.Height+" mit Randanzeigen");
        }
        SetProject(project,null);
        await BuildProxy(c.Media,default);
        Pass(OfflineView(g).Media.Width==1280&&Clips[0].Media.Width==5120&&Colors(await Tracking.Still(OfflineView(g),.2,960,false,default),g),"Proxy und Original getrennt");
        var flow=Engine.StreamPreview(OfflineView(project),0,720);
        using(var pipeline=new Pipe(flow.Video,default)){
            using var timeout=new CancellationTokenSource(15000);
            var buffer=new byte[flow.Width*flow.Height*4];int frames=0;
            while(await pipeline.Stream.ReadAsync(buffer.AsMemory(0,1),timeout.Token)>0){await pipeline.Stream.ReadExactlyAsync(buffer.AsMemory(1),timeout.Token);frames++;}
            await pipeline.Process.WaitForExitAsync(timeout.Token);
            Pass(frames>=51&&pipeline.Process.ExitCode==0,"Fortlaufende Proxy-Vorschau mit Übergang "+frames+" Bilder "+await pipeline.Errors);
        }
        var dark=await Tracking.Still(g with{Dark=true,Look=9},.3,320,false,default);
        var black=new byte[dark.PixelWidth*4];dark.CopyPixels(new Int32Rect(0,dark.PixelHeight/2,dark.PixelWidth,1),black,black.Length,0);
        Pass(!black.Where((_,i)=>i%4!=3).Any(v=>v>20),"V1 ausgeblendet trotz Negativfilter");
        var path=Archive16(true);var back=await Engine.Load(path);
        Pass(back.Version==12&&back.Notes![0].Text=="Test"&&back.Rows!.Video=="Spiel"&&back.Clips[1].Game!.Parts.Length==2&&back.Clips[0].Media.Path==wide,"Version 12 und Wiederherstellung ohne Proxypfad");
        Flush16();Pass(!proxies.Any()&&File.Exists(wide),"Cache leeren");
        var normal=await Engine.Probe(SampleFiles[0]);var a=new Clip(normal,0,1);var b=a with{Start=1,End=2};var z=a with{Start=2,End=3};
        SetProject(new([a,b,z]),null);GroupPick(1,false);MoveGroup(3);
        Pass(Clips.SequenceEqual(new[]{z,a,b}),"Gruppe verschieben");
        Undo(this,new());Pass(Clips[0]==a,"Rückgängig");
        UpdateLayout();Snap("Schnitt16.png");var span=spans[1];
        Pass(Start16(new Point(span.x+5,77),false),"Anfang greifen");End16(span.x+5+Track.Width/Duration*.2);
        Pass(Math.Abs(Clips[1].Start-1.2)<.01,"Links kürzen");span=spans[1];
        Pass(Start16(new Point(span.x+span.w-5,77),false),"Ende greifen");End16(span.x+span.w-5-Track.Width/Duration*.2);
        Pass(Math.Abs(Clips[1].End-1.8)<.01&&Math.Abs(Duration-2.6)<.01,"Rechts kürzen und Lücke schließen");
        stored=state with{Rows=new(LockVideo:true)};Replace([a],0);Pass(Clips.Length==3,"Schnittsperre");
        var layer=new Layer("Text","Test",0,1,Locked:true,Alias:"Titel");stored=state with{Layers=[layer]};Commit([], -1);
        Pass(Lanes.Length==1&&Lanes[0].Name=="Titel","Spursperre und Name");
        Float16(0);Float16(1);Float16(2);FloatTimeline21();await Task.Delay(200);SaveDesk16();DockAll16();LoadDesk16();
        Pass(floats.All(w=>w?.IsVisible==true),"Fenster und Layout wiederhergestellt");
        DockAll16();Pass(LeftDock.Parent is Grid&&RightDock.Parent is Grid,"Andocken");
        Engine.Clean(path);Directory.Delete(History16);
    }
}
