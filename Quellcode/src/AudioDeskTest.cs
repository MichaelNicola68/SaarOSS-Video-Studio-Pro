using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
namespace Studio;
public partial class Editor
{
    static void PictureAudio(AudioDesk win,string file){
        win.UpdateLayout();var root=(FrameworkElement)win.Content;
        int w=(int)root.ActualWidth+44,h=(int)root.ActualHeight+32;
        var shot=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(win.Background,null,new Rect(0,0,w,h));
            dc.DrawRectangle(new VisualBrush(root),null,new Rect(22,16,w-44,h-32));
        }
        shot.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(shot));using var output=File.Create(file);png.Save(output);
    }
    async Task TestDesk(){
        File.WriteAllText("Audiotest.txt","");
        static void Check(bool ok,string msg){if(!ok)throw new IOException("Audio-Assistent · "+msg);}
        void Pass(string msg)=>File.AppendAllText("Audiotest.txt",msg+" OK\n");
        var fixture=command.FirstOrDefault(x=>x.EndsWith(".wav",StringComparison.OrdinalIgnoreCase));
        var file=Path.Combine(cache,"Polarlicht.mp4");
        var ps=new ProcessStartInfo(Engine.Tool("ffmpeg")){UseShellExecute=false,CreateNoWindow=true,ArgumentList={"-v","error","-nostdin","-n","-i",SampleFiles[0]}};
        if(fixture==null){ps.ArgumentList.Add("-f");ps.ArgumentList.Add("lavfi");}
        foreach(var arg in new[]{"-i",fixture??"anullsrc=r=16000:cl=mono:d=2.2","-filter_complex","[1:a]asplit[a][b];[a]apad=whole_dur=3.6[x];[x][b]concat=n=2:v=0:a=1[all]","-map","0:v:0","-map","[all]","-t","5.8","-c:v","copy","-c:a","aac",file})ps.ArgumentList.Add(arg);
        using var proc=Process.Start(ps)!;await proc.WaitForExitAsync();Check(proc.ExitCode==0,"Testvideo");
        var m=await Engine.Probe(file);
        var narration=await Engine.AudioSource(fixture??file,default);
        var p=new Project([new(m,0,5.75,Volume:55,Level:new(false,[new(0,92),new(5.75,98)]))],Layers:[new Layer("Audio",narration.Path,.02,Math.Min(1.78,narration.Duration),Gain:34,Input:narration)]);
        SetProject(p,null);await Thumbs(default);SwitchPage(1);UpdateLayout();
        var primary=SoundSources().First();
        var (usable,blocked)=SafePauses(p,primary,[new(.1,1.9),new(2.35,3.55)]);
        Check(usable.Count==1&&blocked==1,"Spurschutz");
        var dip=LowerAt(primary,[new(.5,1.2),new(1.3,2)],25);
        Check(dip.Length==4&&Engine.Curve(dip,.8)==25&&Engine.Curve(dip,2.5)==100,"Absenkung");
        var test=primary.Apply(p,new(1,true,-1,dip));
        test=WithLevel(test,ClipBus(0),new(75,true,0,p.Clips[0].Level!.Points));
        Check(test.Clips[0].Level?.Fx?.Dip==dip&&test.Clips[0].Level!.Muted,"Manuelle Regler");
        var plan=CutPlanner.Make(p with{Captions=[new(4.4,5,"Text")]},new(),usable,false);
        Check(plan.Cuts==1&&plan.Next.Subs[0].From<4,"Verschiebung");
        using var canceled=new CancellationTokenSource();canceled.Cancel();
        try{await ScanMix(p,null,canceled.Token);throw new IOException("Abbruch fehlt");}catch(OperationCanceledException){}
        Pass("Abbruch, geschützte Spuren, manuelle Punkte, Sprachkurve, Schnitt");
        Exception? error=null;
        Project? clean=null,duck=null,final=null;
        _=Dispatcher.BeginInvoke(new Action(async ()=>{
            var ui=OwnedWindows.OfType<AudioDesk>().Single(w=>w.IsVisible);
            try{
                ui.Noise.SelectedIndex=1;ui.Voice.IsChecked=true;
                await ui.Scan();ui.UpdateLayout();
                Check(state==p&&ui.SourceList.SelectedIndex==0,"Vorschau unverändert");
                if(fixture==null){
                    Check(!ui.Apply.IsEnabled&&ui.Status.Text.Contains("Ton"),"Stille "+ui.Status.Text);
                    ui.SelectMode(2);await ui.Scan();Check(!ui.Apply.IsEnabled,"Kein Komplettschnitt");
                    return;
                }
                Check(ui.Apply.IsEnabled&&ui.Result!.Clips[0].Level?.Fx is {Clarity:true,Noise:1},"Filter "+ui.Status.Text);
                clean=ui.Result;PictureAudio(ui,"Audio-Assistent.png");
                ui.SelectMode(1);Check(!ui.Apply.IsEnabled,"Veraltete Werte");
                await ui.Scan();Check(ui.Apply.IsEnabled&&ui.Result!.Clips[0].Level?.Fx?.Dip?.Length>0,"Kommentar "+ui.Status.Text);
                duck=ui.Result;PictureAudio(ui,"Absenkung.png");
                ui.SelectMode(3);await ui.Scan();
                Check(ui.Apply.IsEnabled&&ui.Result!.FinishDb!=0,"Master "+ui.Status.Text);final=ui.Result;
                PictureAudio(ui,"Master.png");ui.SelectMode(2);await ui.Scan();
                var box=ui.Findings.Children.OfType<CheckBox>().FirstOrDefault();
                Check(!ui.Apply.IsEnabled&&box!=null,"Pausensuche "+ui.Status.Text);
                box!.IsChecked=true;ui.ReviewSelection();ui.UpdateLayout();
                Check(ui.Apply.IsEnabled&&ui.Result!.Clips.Length==2,"Schnittvorschlag "+ui.Status.Text);
                PictureAudio(ui,"Pause.png");PressButton(ui.Apply);
            }catch(Exception e){error=e;}finally{if(ui.IsVisible)ui.Close();}
        }));
        PressButton(AudioLabButton);if(error!=null)throw error;
        if(fixture==null){
            Check(state==p,"Abbruch");
            var timer=Stopwatch.StartNew();
            await Task.Run(()=>ListenBack(p,4.7,default));
            Pass("Hörvergleich komplett in "+timer.ElapsedMilliseconds+" ms");timer.Restart();
            using var cancelPlay=new CancellationTokenSource(650);
            try{await Task.Run(()=>ListenBack(p,0,cancelPlay.Token));throw new IOException("Abbruch Hörvergleich");}catch(OperationCanceledException){}
            Check(timer.ElapsedMilliseconds<3500,"Abbruch zu langsam");Pass("Stille, Abbruch nach "+timer.ElapsedMilliseconds+" ms, keine Änderung");return;
        }
        Check(Clips.Length==2&&undo.Count==1,"Bestätigung");
        Undo(this,new());Check(state==p,"Rückgängig");Redo(this,new());Check(Clips.Length==2,"Wiederholen");
        Pass("Dialog, lokales Whisper, Vorschau, Schnitt, Undo/Redo");
        var fx=clean!.Clips[0].Level!.Fx! with{Dip=duck!.Clips[0].Level!.Fx!.Dip};
        var combined=primary.Apply(p,fx) with{FinishDb=-1.5};
        var path=Temp(".svs");Engine.Save(p,path,false);Engine.Save(combined,path,true);
        var saved=await Engine.Load(path);var backup=await Engine.Load(path+".bak");
        Check(saved.Version==8&&saved.Clips[0].Level?.Fx?.Noise==1&&saved.Clips[0].Level?.Fx?.Dip?.Length>0&&backup.Clips[0].Level?.Fx==null,"Sicherung");
        var bad=Temp(".svs");Engine.Save(primary.Apply(p,fx with{Noise=9}),bad,false);
        bool invalid=false;try{await Engine.Load(bad);}catch(IOException){invalid=true;}
        Check(invalid,"Ungültiges Profil");
        Pass("Projektformat 8, Sicherung und ungültiges Profil");
        foreach(var (candidate,name) in new[]{(saved,"Filter und Ducking"),(final!,"Master")}){
            var live=await ScanMix(candidate,null,default);
            var mp4=Temp(".mp4");await Engine.Render(candidate,mp4,false,default);var rendered=await Engine.Probe(mp4);
            var encoded=await ScanMix(new([new(rendered,0,Engine.Length(candidate))]),null,default);
            var msg=name+"  "+live.Label+" / "+encoded.Label;
            Check(Math.Abs(live.Integrated-encoded.Integrated)<.65&&Math.Abs(rendered.Duration-Engine.Length(candidate))<.09,msg);
            if(name=="Master")Check(live.Peak<=-1.8&&live.Integrated<=-13.8,"Reserve "+msg);
            Pass(msg);
        }
        SetProject(new([]),null);
    }
}
