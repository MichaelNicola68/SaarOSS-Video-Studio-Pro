using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Diagnostics;
namespace Studio;
public partial class Editor
{
    async Task TestEffects(){
        static void Verify(bool ok,string msg){if(!ok)throw new IOException("Effekttest · "+msg);}
        void Pass(string msg)=>File.AppendAllText("Effekttest.txt",msg+" OK\n");
        File.WriteAllText("Effekttest.txt","");
        await AddFiles(SampleFiles,true);
        SwitchPage(4);UpdateLayout();
        Verify(Options.Children.Count==65,"Anzahl Looks");
        CheckHints();
        FindFx.Text="HDR";UpdateLayout();
        Verify(Options.Children.Count==1,"Suche");
        var tile=(Button)Options.Children[0];
        var star=(Button)((DockPanel)((StackPanel)tile.Content).Children[1]).Children[0];
        PressButton(star);Verify(prefs.Stars.Contains("L17")&&Current!.Look==0,"Favorit");
        FindFx.Clear();StarOnly.IsChecked=true;Tiles();UpdateLayout();
        Verify(Options.Children.Count==1,"Sternfilter");
        PressButton((Button)Options.Children[0]);StarOnly.IsChecked=false;Tiles();
        Verify(Current!.Look==17,"Look");
        AreaOn.IsChecked=true;EnableArea(this,new());
        areaInputs[0].input.Value=25;areaInputs[2].input.Value=40;
        Verify(Current.Area==new Mosaic(25,35,40,30,3),"Bereich");
        FxName.Text="Saarland";SaveLook(this,new());
        var saved=Current;
        ModifyAt(Current with{Look=1,Area=null});LoadLook(this,new());
        Verify(Current==saved,"Vorlage");
        var keys=Defaults();keys[8]="F8";Verify(SavePrefs(prefs with{Keys=keys}),"Speichern");
        prefs=new([],[],[]);ReadPrefs();Verify(prefs.Styles.Length==1&&prefs.Stars.Single()=="L17"&&KeyName("S")=="F8","Einlesen");
        var ev=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this)!,Environment.TickCount,Key.F8){RoutedEvent=Keyboard.PreviewKeyDownEvent};
        Seek.Value=2;RaiseEvent(ev);Verify(ev.Handled&&Clips.Length==3,"Tasten");
        Undo(this,new());Verify(Clips.Length==2,"Undo");
        Verify(!ValidKeys(Enumerable.Repeat("S",14).ToArray()),"Dublette");
        SavePrefs(prefs with{Keys=Defaults()});
        Pass("Favoriten, Suche, Pixelbereich, Vorlagen, Tasten, Rückgängig");
        UpdateLayout();Verify(FxTarget(new Point(10,40))==0&&FxTarget(new Point(20,103))==-1,"Ziel V1");
        ApplyTile(true,16,0);Verify(index==0&&Current!.Look==16,"Zielclip");
        ApplyTile(false,27,1);Verify(index==1&&Current!.Transition==27,"Zielblende");
        string path=Temp(".svs");
        Engine.Save(state,path,false);Engine.Save(state,path,true);
        var p=await Engine.Load(path+".bak");
        Verify(p.Version==6&&p.Clips[1].Area==saved.Area&&p.Clips[1].Transition==27,"Backup");
        Engine.Save(new([saved with{Area=new(99,50,5,50)}]),path,true);
        bool failed=false;try{await Engine.Load(path);}catch(IOException){failed=true;}
        Verify(failed,"Eingabeprüfung");
        await Engine.Image(saved,Temp(".jpg"),640,default);
        await Engine.Render(new([saved with{End=1,Area=new(0,0,50,40)},saved with{End=1,Transition=27,Fade=.3}],1),Temp(".mp4"),true,default,null,400);
        var sampleTitle=Temp(".mp4");
        var titled=new Project([saved with{End=1,Caption="Test",Look=18}, saved with{End=1,Transition=25,Fade=.3,Caption="SaarOSS"},saved with{End=1,Transition=29,Fade=.25}],1,60,Captions:[new(.1,.7,"Test")]);
        await Engine.Render(titled,sampleTitle,false,default,null,960,WriteTitle);
        Pass("Ziel auf V1, Projekt und Sicherung, Eingabeprüfung, Bereich im Standbild und Export");
        SetProject(new([new(Clips[0].Media,0,4,Look:16),new(saved.Media,0,4,Transition:27)]),null);
        index=1;Refresh(1.8);SwitchPage(3);await Thumbs(default);UpdateLayout();
        Verify(Options.Children.Count==57,"Übergänge");
        foreach(Button b in Options.Children)Verify(((StackPanel)b.Content).Children[0] is Image,"Bild");
        await stripDone;await Task.Delay(750);
        LeftSide.Width=new GridLength(406);Height=Math.Min(1120,SystemParameters.WorkArea.Height-20);
        UpdateLayout();OtherPane.ScrollToEnd();await Task.Delay(180);
        var demo=Engine.StreamPreview(state,3.7,960);
        using(var cancel=new CancellationTokenSource(15000)){
            using var preview=new Pipe(demo.Video,cancel.Token);
            var pair=new byte[demo.Width*demo.Height*8];
            await preview.Stream.ReadExactlyAsync(pair,cancel.Token);
            var frame=Engine.Frame(pair,new byte[pair.Length/2],demo.Width,demo.Height,0,demo.Phases);
            var shown=System.Windows.Media.Imaging.BitmapSource.Create(demo.Width,demo.Height,96,96,System.Windows.Media.PixelFormats.Bgra32,null,frame,demo.Width*4);
            sync=true;Seek.Value=.3;sync=false;Position();Still.Source=shown;
            Snap("Effekte.png");
        }
        SwitchPage(4);UpdateLayout();OtherPane.ScrollToEnd();await Task.Delay(180);Snap("Looks.png");
        Pass("56 Übergänge und harter Schnitt mit Bildern");
        var mix=new Project([new(Clips[0].Media,0,1.3,Look:18),new(saved.Media,0,1.3,Transition:27,Fade:.5,Area:new()),new(Clips[0].Media,0,1.3,Look:19,Transition:21,Fade:.5)]);
        foreach(var (start,rate) in new[]{(0d,30),(.95,30),(.95,60)}){
            var flow=Engine.StreamPreview(mix with{Fps=rate},start,480);
            using var timeout=new CancellationTokenSource(30000);
            using var pipe=new Pipe(flow.Video,timeout.Token);
            var pair=new byte[flow.Width*flow.Height*8];var output=new byte[pair.Length/2];
            int frames=0,blends=0;
            while(await pipe.Stream.ReadAtLeastAsync(pair,pair.Length,false,timeout.Token)==pair.Length){
                var result=Engine.Frame(pair,output,flow.Width,flow.Height,frames/30d,flow.Phases);
                if(result==output){blends++;Verify(pair.AsSpan(output.Length).IndexOfAnyExcept((byte)0,(byte)255)>=0,$"Zweite Bildquelle {start} Bild {frames}");}
                frames++;
            }
            await pipe.Process.WaitForExitAsync(timeout.Token);
            Verify(pipe.Process.ExitCode==0&&Math.Abs(frames-(flow.Stop-start)*30)<2&&blends>19,"Durchlauf "+frames+" "+blends+" "+await pipe.Errors);
        }
        Pass("Laufende Vorschau, zwei Übergänge, Einstieg innerhalb einer Blende");
        var file=Temp(".mp4");
        var info=new ProcessStartInfo(Engine.Tool("ffmpeg")){UseShellExecute=false,CreateNoWindow=true,ArgumentList={"-v","error","-nostdin","-n","-i",saved.Media.Path}};
        string[] input=command.Length==3?["-i",Path.GetFullPath(command[2])]:["-f","lavfi","-i","anullsrc=r=48000:cl=stereo"];
        foreach(string arg in input.Concat(["-t","2","-c:v","copy","-c:a","aac",file]))info.ArgumentList.Add(arg);
        using var proc=Process.Start(info)!;
        await proc.WaitForExitAsync();Verify(proc.ExitCode==0,"Testvideo");
        var clip=new Clip(await Engine.Probe(file),.1,1.9);
        foreach(var rate in Speeds){
            var output=await Engine.TimeCopy(clip,rate,rate==1,60,Temp(".mp4"),default);
            Verify(output.Audio&&Math.Abs(output.Duration-1.8/rate)<.1,"Zeiteffekt "+rate);
        }
        var curve=new Timing(.5,2,.75);
        var fast=await Engine.TimeCopy(clip,1,false,30,Temp(".mp4"),default,null,curve);
        Verify(fast.Audio&&Math.Abs(fast.Duration-curve.Length(1.8))<.1,"Kurve mit Ton");
        var silent=await Engine.TimeCopy(clip with{Detached=true},1,true,30,Temp(".mp4"),default);
        Verify(!silent.Audio,"Abgetrennter Ton");
        Pass("Alle sechs Zeitvarianten, Mehrblock-Rücklauf mit Ton und stumm");
        SetProject(new([]),null);
    }
}
