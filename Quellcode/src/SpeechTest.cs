using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
namespace Studio;
public partial class Editor {
    async Task TestSpeech(){
        static void Check(bool ok,string msg){if(!ok)throw new IOException("Sprachtest · "+msg);}
        await VerifySpeech(default);
        var fixture=command.FirstOrDefault(x=>x.EndsWith(".wav",StringComparison.OrdinalIgnoreCase));
        var file=Temp(".mp4");
        var ps=new ProcessStartInfo(Engine.Tool("ffmpeg")){
            UseShellExecute=false,CreateNoWindow=true,ArgumentList={"-v","error","-nostdin","-n","-i",SampleFiles[0]}};
        if(fixture==null){ps.ArgumentList.Add("-f");ps.ArgumentList.Add("lavfi");}
        foreach(var arg in new[]{"-i",fixture??"anullsrc=r=16000:cl=mono","-t","2.2","-c:v","copy","-c:a","aac",file})ps.ArgumentList.Add(arg);
        using var proc=Process.Start(ps)!;await proc.WaitForExitAsync();Check(proc.ExitCode==0,"Testvideo");
        var m=await Engine.Probe(file);
        var no=await Engine.Probe(SampleFiles[1]);
        var p=new Project([new(no,0,1),new(m,0,2.2),new(m,0,2.2,Transition:1,Fade:.4)],Captions:[new(0,.8,"Einleitung")]);
        var parts=SpeechParts(p,-1).ToArray();
        Check(parts.Length==2&&Math.Abs(parts[0].End-3)<.001&&Math.Abs(parts[1].Offset-3)<.001&&Math.Abs(parts[1].Clip.Start-.2)<.001,"Blendengrenzen");
        Check(SpeechParts(p,2).Single().Clip.Start==0,"Einzelausschnitt");
        var longParts=SpeechParts(new([new(m,0,1802)]),0).ToArray();
        Check(longParts.Length==4&&longParts.Sum(x=>x.Clip.Length)==1802,"Langer Clip");
        var adjusted=Arrange(p,[new(0,.4,"Weg"),new(.8,2,"A"),new(1.9,3,"B")],0,0);
        Check(adjusted.Conflicts==1&&adjusted.Lines.Length==2&&adjusted.Lines[1].From==2,"Schutz");
        SetProject(p,null);await Thumbs(default);OpenTool(7);UpdateLayout();
        Check(Transcribe.IsEnabled,"V1 mit stummem Start");
        using var cancel=new CancellationTokenSource();cancel.Cancel();
        try{await Listen(p,-1,0,(_,_)=>{},cancel.Token);throw new IOException("Abbruch fehlt");}catch(OperationCanceledException){}
        Exception? error=null;
        _=Dispatcher.BeginInvoke(new Action(async ()=>{
            var ui=OwnedWindows.OfType<SpeechDialog>().Single(g=>g.IsVisible);
            try{
                Check(ui.Scope.SelectedIndex==1&&ui.Lang.SelectedIndex==0,"Startwerte");
                await ui.Scan();ui.UpdateLayout();
                Check(state==p&&ui.Status.Text.Contains("Clips ohne Tonspur  1"),"Projekt vor Übernahme / "+ui.Status.Text);
                if(fixture==null){
                    Check(!ui.Apply.IsEnabled&&ui.Results.Length==0&&ui.Status.Text.Contains("Stille Abschnitte  2"),"Stille");
                    ui.Close();return;
                }
                Check(ui.Results.Length==2&&ui.Results[0].Words.Contains("Morgen",StringComparison.OrdinalIgnoreCase),"Spracherkennung "+ui.Status.Text+string.Join(" ",ui.Results.Select(x=>x.Words)));
                ui.Results[1].Keep=false;ui.Results[0].Words="  ";Check(!ui.Apply.IsEnabled,"Leerer Text");
                static System.Windows.Controls.TextBox? FindInput(DependencyObject node){
                    if(node is System.Windows.Controls.TextBox t)return t;
                    for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){
                        var hit=FindInput(VisualTreeHelper.GetChild(node,i));
                        if(hit!=null)return hit;
                    }
                    return null;
                }
                var box=FindInput(ui.Rows.ItemContainerGenerator.ContainerFromIndex(0))!;
                box.Text="Guten Morgen zusammen!";
                Check(ui.Results[0].Words==box.Text,"Textfeld");
                Check(ui.Apply.IsEnabled,"Korrektur");
                ui.UpdateLayout();
                var target=new RenderTargetBitmap((int)ui.ActualWidth,(int)ui.ActualHeight,96,96,PixelFormats.Pbgra32);
                target.Render(ui);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(target));using(var fs=File.Create("Untertitel.png"))enc.Save(fs);
                PressButton(ui.Apply);
            }catch(Exception ex){error=ex;ui.Close();}
        }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        PressButton(Transcribe);
        if(error!=null)throw error;
        if(fixture!=null){
            Check(state.Subs.Length==2&&state.Subs[1].Text=="Guten Morgen zusammen!"&&state.Subs[1].From>=1&&state.Subs[1].To<=3,"Übernahme");
            var path=Temp(".svs");Engine.Save(state,path,false);
            var saved=await Engine.Load(path);Check(saved.Subs.SequenceEqual(state.Subs),"Projekt laden");
            var srt=Temp(".srt");File.WriteAllText(srt,Engine.SubRip(saved));Check(ReadSrt(srt).Length==2,"SRT");
            var output=Temp(".mp4");await Engine.Render(saved,output,false,default);
            var info=await Engine.Probe(output);Check(info.Audio&&Math.Abs(info.Duration-5)<.15,"MP4");
            Undo(this,new());Check(state==p,"Undo");Redo(this,new());Check(state.Subs.Length==2,"Redo");
        }else Check(state==p,"Verwerfen");
        File.WriteAllText("Sprache.txt","SHA256, Überblendung, Zuschnitt, Langclip, Konfliktschutz, Abbruch, Dialog und "+(fixture==null?"Stille":"deutsche Sprache, Auswahl, Korrektur, Projekt, SRT, MP4, Undo/Redo")+" OK");
    }
}
