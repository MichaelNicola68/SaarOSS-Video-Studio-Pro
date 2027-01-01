using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Diagnostics;
namespace Studio;
public partial class Editor
{
    async Task TestMixer(){
        File.WriteAllText("Mixertest.txt","");
        static void Check(bool ok,string msg){if(!ok)throw new IOException("Mixer - "+msg);}
        void Pass(string msg)=>File.AppendAllText("Mixertest.txt",msg+" OK\n");
        var file=Path.Combine(cache,"Polarlicht.mp4");
        var info=new ProcessStartInfo(Engine.Tool("ffmpeg")){UseShellExecute=false,CreateNoWindow=true,ArgumentList={"-v","error","-nostdin","-n","-i",SampleFiles[0]}};
        string[] input=command.Length==3?["-i",Path.GetFullPath(command[2])]:["-f","lavfi","-i","anullsrc=r=48000:cl=stereo"];
        foreach(string arg in input.Concat(["-t","2","-c:v","copy","-c:a","aac",file]))info.ArgumentList.Add(arg);
        using var proc=Process.Start(info)!;
        await proc.WaitForExitAsync();Check(proc.ExitCode==0,"Testvideo");
        var src=await Engine.Probe(file);
        var audioPath=Path.Combine(cache,"Kommentar.mp4");File.Copy(file,audioPath);
        var videoPath=Path.Combine(cache,"Zweitkamera.mp4");File.Copy(file,videoPath);
        var sound=await Engine.AudioSource(audioPath,default);
        var video=await Engine.Probe(videoPath);
        var reference=new Project([new(src,0,2)]);
        var p=reference with{Layers=[new("Audio",audioPath,0,2,Input:sound),new("Video",videoPath,0,2,Input:video)]};
        Width=Math.Min(1620,SystemParameters.WorkArea.Width-20);Height=Math.Min(1180,SystemParameters.WorkArea.Height-20);
        LeftSide.Width=new GridLength(314);
        SetProject(p,null);await Thumbs(default);await waveDone;await stripDone;PressButton(MasterButton);UpdateLayout();
        CheckHints();
        Check(channels.Count==5&&lines.Count==3,"Spuren "+channels.Count+"/"+lines.Count);
        channels[MainBus].Slider.Value=80;channels[0].Slider.Value=32;PressButton(channels[1].Mute);
        Check(state.MainGain==80&&Lanes[0].Gain==32&&Lanes[1].Level?.Muted==true&&Current!.Volume==100,"Kanalwahl");
        PressButton(channels[1].Mute);
        int id=ClipBus(0);UpdateLayout();
        foreach(var (bus,data) in lines){
            var target=data.overlay.InputHitTest(new(data.hit.Width*.4,5+data.hit.Y(LevelOf(state,bus).Percent)));
            Check(target is FrameworkElement{Tag:LevelHit h}&&h.Bus==bus,"Mausziel "+bus+" "+target+" "+data.overlay.ActualWidth);
        }
        var hit=lines[id].hit;var f=LevelOf(state,id);
        levelDrag=new(hit,new Point(200,100),f,f);MoveLevel(new Point(200,113));
        Check(audition!.Clips[0].Volume==74&&Current!.Volume==100,"Live-Ziehen");
        FinishLevel(true);Check(Current!.Volume==74,"Ziehen");Undo(this,new());Check(Current!.Volume==100,"Undo");
        UpdateLayout();
        bool opened=false;Exception? err=null;
        var task=Dispatcher.BeginInvoke(new Action(()=>{
            var modal=OwnedWindows.OfType<Window>().SingleOrDefault(w=>w.IsVisible);
            if(modal==null)return;
            try{
                opened=true;
                var entry=Controls(modal).OfType<TextBox>().Single(x=>x.Name=="PercentInput");
                var save=Controls(modal).OfType<Button>().Single(x=>x.IsDefault);
                foreach(var invalid in new[]{"201","-1","1.5","x",""}){
                    entry.Text=invalid;Check(!save.IsEnabled,"Wert "+invalid);
                }
                entry.Text="72";Controls(modal).OfType<ComboBox>().Single().SelectedIndex=1;PressButton(save);
            }catch(Exception e){err=e;}finally{if(modal.IsVisible)modal.Close();}
        }),DispatcherPriority.ApplicationIdle);
        var evt=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){RoutedEvent=UIElement.PreviewMouseRightButtonUpEvent};
        lines[id].overlay.Children[0].RaiseEvent(evt);task.Abort();
        if(err!=null)throw err;
        Check(opened&&evt.Handled&&Current.Volume==72&&Current.Ramp==.25,"Rechtsklick "+opened+" "+Current.Volume+" "+Current.Ramp);
        var curve=AddPoint(LevelOf(state,id),.65,0,2,72);
        curve=AddPoint(curve,1.3,0,2,25);curve=AddPoint(curve,1.5,0,2,72);
        SetLevel(id,curve);
        hit=lines[id].hit;
        levelDrag=new(hit with{Point=1},new Point(350,100),curve,curve);
        MoveLevel(new Point(350+hit.Width*.05,121));FinishLevel(true);
        var key=Current.Level!.Points![1];
        Check(Math.Abs(key.Time-.75)<1e-6&&key.Percent==30,"Punkt verschieben");
        Pass("Kanäle, Stumm, Ziehen, Rückgängig, Rechtsklick, Prozent, Blende und Punkte");
        channels[1].Slider.Value=22;channels[MasterBus].Slider.Value=85;
        string path=Temp(".svs");Engine.Save(reference,path,false);Engine.Save(state,path,true);
        var loaded=await Engine.Load(path);var backup=await Engine.Load(path+".bak");
        Check(loaded.Master==85&&loaded.MainGain==80&&loaded.Clips[0].Level!.Points![1]==key&&backup.Master==100,"Sicherung");
        string old=Temp(".svs");File.WriteAllText(old,System.Text.Json.JsonSerializer.Serialize(p with{Version=6}));
        var prior=await Engine.Load(old);Check(prior.Lanes[1].Level?.Muted==true,"Altprojekt");
        Pass("Projekt und Sicherung, alte Videospur stumm");
        async Task<double> Measure(Project project,bool display=false){
            using var live=new LiveMix(project,0,2);
            var buffer=new byte[3840];var pcm=new short[1920];double power=0;int samples=0;
            int n;
            while((n=await live.Read(project,buffer,default))>0){
                Buffer.BlockCopy(buffer,0,pcm,0,n);
                for(int i=0;i<n/2;i++)power+=(double)pcm[i]*pcm[i];
                samples+=n/2;
            }
            if(display){Note("Lautstärke direkt auf der Linie ziehen. Strg + Klick setzt einen Punkt, Rechtsklick öffnet die Eingabe.");ShowMeters(live.Peaks);UpdateLayout();Snap("Mixer.png");}
            Check(samples==192000,"Laufzeit");return Math.Sqrt(power/samples);
        }
        var original=await Measure(reference);
        if(command.Length==3)Check(original>1,"Pegel der Testaufnahme");
        var result=await Measure(loaded,true);
        using(var live=new LiveMix(p,0,2)){
            var b=new byte[3840];bool hasOutput=false;
            for(int i=0;i<100;i++){
                bool mute=i>=25&&i<70;
                await live.Read(p with{MasterMuted=mute},b,default);
                if(mute)Check(b.AsSpan(900).IndexOfAnyExcept((byte)0)<0,"Live Stumm");
                else if(i>=70)hasOutput|=b.Any(x=>x!=0);
            }
            Check(original==0||hasOutput,"Live Ton an");
        }
        ShowMeters(new(){{MasterBus,1.1f}});Check(MeterWords.Text.Contains("hoch"),"Übersteuerung");ResetMeters();
        Pass("Live-Stummschaltung, Pegelwarnung");
        async Task Compare(Project project,double expected,string what){
            var output=Temp(".mp4");await Engine.Render(project,output,false,default);
            var rendered=await Engine.Probe(output);Check(rendered.Audio,"Ton "+what);
            var measured=await Measure(new([new(rendered,0,2)]));
            var msg=$"{what} RMS {expected:F2} / {measured:F2}";
            Check(Math.Abs(measured-expected)<Math.Max(1,expected*.05),msg);Pass(msg);
        }
        var low=p with{MainGain=20,Master=50,Layers=[p.Lanes[0] with{Gain=10},p.Lanes[1] with{Gain=20}]};
        Check(Math.Abs(await Measure(low)-original*.25)<1,"V1 + A2 + V2");
        await Compare(low,original*.25,"25 %");
        await Compare(loaded,result,"Kurve");
        await Compare(low with{MasterMuted=true},0,"Master stumm");
        var solo=low with{MainMuted=true,Layers=[p.Lanes[1] with{Gain=40}]};
        await Compare(solo,original*.2,"Nur V2");
        if(command.Length==2){
            SetProject(p,null);SwitchPage(1);Play(this,new());
            await Task.Delay(350);
            channels[0].Slider.Value=61;PressButton(channels[1].Mute);
            Check(playing&&Lanes[0].Gain==61&&Lanes[1].Level?.Muted==true,"Live-Regler");
            await Task.Delay(600);Check(playing&&ProjectTime>0,"Wiedergabe läuft weiter");Pause();
            Pass("Live-Regler bei laufender Wiedergabe");
        }
        SetProject(new([]),null);
    }
}
