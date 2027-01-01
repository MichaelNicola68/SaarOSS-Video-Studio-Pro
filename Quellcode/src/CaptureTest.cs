using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;

namespace Studio;
public partial class Editor
{
    static void PictureCapture(CaptureDesk window,string file){
        window.UpdateLayout();
        var root=(FrameworkElement)window.Content;
        int w=(int)root.ActualWidth+40,h=(int)root.ActualHeight+28;
        var shot=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(window.Background,null,new Rect(0,0,w,h));
            dc.DrawRectangle(new VisualBrush(root),null,new Rect(20,14,w-40,h-28));
        }
        shot.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));using var output=File.Create(file);png.Save(output);
    }
    async Task TestCapture(){
        File.WriteAllText("Aufnahmetest.txt","");
        static void Check(bool ok,string msg){if(!ok)throw new IOException("Aufnahme · "+msg);}
        void Pass(string msg)=>File.AppendAllText("Aufnahmetest.txt",msg+"\n");
        Check(new FrameBox(0,0,5120,1440).Center16x9()==new FrameBox(1280,0,2560,1440),"16:9");
        Width=1080;UpdateLayout();
        var last=(System.Windows.Controls.Button)Tools.Children[Tools.Children.Count-1];
        Check(last.TranslatePoint(new Point(last.ActualWidth,0),CaptureTab).X<=0,"Aufnahmereiter überlappt");
        var area=CaptureArea.Pixels(new(-1920,0,1920,1080),new(900,480),new(100,40),960,540);
        Check(area==new FrameBox(-1720,80,1600,880),"Auswahl und Skalierung");
        Check(CaptureDevices.CameraNames("[dshow @ 00] \"Test Cam\" (video)\r\n[dshow @ 00] \"Sound\" (audio)\r\n").SequenceEqual(["Test Cam"]),"Gerätefilter");
        Exception? startupError=null;
        _=Dispatcher.BeginInvoke(new Action(async ()=>{
            var desk=OwnedWindows.OfType<CaptureDesk>().Single(w=>w.IsVisible);
            try{
                await Task.Delay(180);
                for(int attempt=0;attempt<130&&!desk.IsReady;attempt++)await Task.Delay(100);
                Check(desk.IsReady&&desk.Mic.SelectedIndex==0&&desk.Loop.SelectedIndex==0&&desk.Views.Children.Count==0&&desk.AutoImport.IsChecked==true,"Start ohne Freigabe");
            }catch(Exception e){startupError=e;}finally{desk.Close();}
        }));
        PressButton(CaptureTab);
        if(startupError!=null)throw startupError;
        Pass("Reiter, Geräteerkennung, Ton aus und kein automatischer Aufnahmestart OK");
        var screens=CaptureDevices.Monitors();
        string result=$"Monitore {screens.Length}, Kameras {(await CaptureDevices.Cameras()).Length}";
        foreach(bool loop in new[]{false,true}){
            try{result+=$", {(loop?"Ausgänge":"Eingänge")} {await Task.Run(()=>CaptureDevices.Audio(loop).Length)}";}
            catch(Exception e){result+=" / "+e.GetType().Name;}
        }
        Pass(result);
        var scene=new CaptureSetup([new("Test","Testbild   ·   5120 × 1440",new(0,0,5120,1440)),new("Testkamera","Testkamera A",Instance:1),new("Testkamera","Testkamera B")],
            [new("sim1","Testmikrofon   ·   Stille",false,true),new("sim2","Testausgang   ·   Stille",true,true)],30,true,"");
        var folder=Path.Combine(cache,"AV");Directory.CreateDirectory(folder);
        var ui=new CaptureDesk(this,false,true);
        ui.Show();
        try{
            ui.Simulate(folder,scene);
            ui.Kind.SelectedIndex=2;ui.UpdateLayout();PressButton(ui.CenterArea);
            Check(ui.Resolution.Text.Contains("2560"),"Mittiger Bildausschnitt");ui.Kind.SelectedIndex=0;
            ui.AutoImport.IsChecked=false;
            ui.Delay.SelectedIndex=1;
            var count=ui.Begin(false);
            await Task.Delay(180);PressButton(ui.Record);await count;
            Check(ui.IsReady&&!Directory.EnumerateFileSystemEntries(folder).Any(),"Countdown abbrechen");
            ui.Delay.SelectedIndex=0;
            await ui.Begin(true);
            Check(!ui.IsReady&&ui.Views.Children.Count==3,"Vorschau "+ui.Status.Text);
            await Task.Delay(600);await ui.Finish(false);
            Check(ui.IsReady&&!Directory.EnumerateFileSystemEntries(folder).Any(),"Vorschau ohne Dateien");
            Pass("Abbruch und Vorschau ohne Dateien OK");
            await ui.Begin(false);
            Check(ui.IsTaking,"Start "+ui.Status.Text);
            await Task.Delay(1150);
            Check(ui.IsTaking&&ui.Views.Children.Count==3,"Aufnahme "+ui.Status.Text);
            ui.Destination.Text="Videos   /   SaarOSS-Aufnahmen";
            PictureCapture(ui,"Aufnahme.png");
            await ui.Finish(true);
            Check(!ui.IsReady&&ui.Completed?.Saved!=null,"Pause "+ui.Status.Text);
            var first=ui.Completed!.Saved!;
            Check(first.Clips[0].Media.Width==5120&&first.Clips[0].Media.Height==1440&&first.Lanes.Length==4,"Auflösung und Spuren");
            Pass($"Pause, 5120 × 1440, {first.Clips[0].Media.Codec}, zwei Testkameras und zwei stumme WAV-Dateien OK · Länge {Engine.Length(first):0.00}");
            await ui.Begin(false);Check(ui.IsTaking,"Fortsetzung "+ui.Status.Text);
            await Task.Delay(580);await ui.Finish(false);
            Check(ui.IsReady&&ui.Completed?.Saved?.Clips.Length==2,"Stopp "+ui.Status.Text);
            var loaded=await Engine.Load(ui.Completed!.ProjectFile);var backup=await Engine.Load(ui.Completed.ProjectFile+".bak");
            Check(loaded.Clips.Length==2&&loaded.Lanes.Length==8&&backup.Clips.Length==1,"Projekt und Sicherung");
            Check(loaded.Lanes.All(l=>l.End<=Engine.Length(loaded)+.001)&&loaded.Lanes.Skip(4).All(l=>l.At>=Engine.Length(first)-.001),"Spurgrenzen");
            Pass("Fortsetzen, Aufnahmeprojekt, Abschnitte und Sicherung OK");
            var clip=await Engine.Probe(SampleFiles[0]);
            Project previous=new([new(clip,0,1.1)],Fps:60,Master:91);
            SetProject(previous,null);
            await ImportTake(loaded,default);
            Check(state.Clips.Length==3&&state.Lanes.Length==8&&state.Master==91&&state.Fps==60&&state.Lanes.Min(l=>l.At)>=1.099,"Einfügen am Ende");
            Undo(this,new());Check(state==previous,"Undo");
            Redo(this,new());Check(state.Clips.Length==3,"Redo");
            Pass("Anhängen in 60-fps-Projekt und Undo/Redo OK");
            var outFile=Temp(".mp4");
            await Engine.Render(first with{Format=1},outFile,false,default);
            var m=await Engine.Probe(outFile);
            Check(m.Audio&&m.Width==1280&&Math.Abs(m.Duration-Engine.Length(first))<.15,"MP4");
            Pass("MP4 mit Kameraspuren und Ton OK");
        }finally{
            if(!ui.IsReady)await ui.Finish(false);
            ui.Close();
        }
        SetProject(new([]),null);
        var isolated=new Window{Width=630,Height=390,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=this,ShowInTaskbar=false,Title="SaarOSS-Test-"+Guid.NewGuid().ToString("N"),Background=Brushes.DarkCyan,
            Content=new System.Windows.Controls.TextBlock{FontSize=26,Text="SaarOSS   /   Fensteraufnahme",HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Foreground=Brushes.White}};
        isolated.Show();await Task.Delay(400);
        try{
            var input=new CaptureSource("Fenster",isolated.Title,Handle:new WindowInteropHelper(isolated).Handle);
            var recording=new RecordingPart(new([input],[],60,false,""),folder,3);
            try{await recording.Start(default);await Task.Delay(650);}
            finally{await recording.Stop();}
            var captured=await recording.ReadFiles();var window=captured.Clips[0].Media;
            Check(window.Width>=480&&window.Height>=200,"Fenstergröße");
            using(var fps=new Pipe(["-nostdin","-v","error",..Engine.Input(captured.Clips[0]),"-vf","scale=2:2,format=gray","-f","rawvideo","pipe:1"],default)){
                using var frames=new MemoryStream();await fps.Stream.CopyToAsync(frames);
                var actual=frames.Length/4d/window.Duration;
                Check(Math.Abs(actual-60)<3,"Fenster-Bildrate "+actual);
                Pass($"Fensterstream {actual:0.0} Bilder/s OK");
            }
            using var pipe=new Pipe(["-nostdin","-v","error",..Engine.Input(captured.Clips[0]),"-vf","scale=1:1,format=rgb24","-frames:v","1","-f","rawvideo","pipe:1"],default);
            byte[] data=new byte[3];await pipe.Stream.ReadExactlyAsync(data);
            Check(data[1]>75&&data[2]>75&&data[0]<65,"Fensterfarbe "+string.Join(",",data));
            Pass($"Isoliertes Testfenster {window.Width} × {window.Height} mit Bildprüfung OK");
        }finally{isolated.Close();}
        var fixtures=Path.GetFullPath(folder);
        if(fixtures==Path.Combine(Path.GetFullPath(cache),"AV")&&fixtures.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)){
            foreach(var dir in Directory.EnumerateDirectories(fixtures,"SaarOSS-*")){
                foreach(var file in Directory.EnumerateFiles(dir))Engine.Clean(file);
                if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
            }
            foreach(var file in Directory.EnumerateFiles(fixtures))Engine.Clean(file);
            if(!Directory.EnumerateFileSystemEntries(fixtures).Any())Directory.Delete(fixtures);
        }
    }
}
