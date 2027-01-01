using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
namespace Studio;
public partial class Editor
{
    async Task TestAssistant(){
        static void Check(bool valid,string msg){if(!valid)throw new IOException("Schnittassistent: "+msg);}
        const string answer="SAAROSS1|JA|WEICH|1440|0|0";
        Check(Request.Parse(answer)==new Request(true,1,1440),"Antwortformat");
        Check(Request.Basic(AssistantDialog.Examples[0])==Request.Parse(answer),"Beispiel");
        Check(Request.Basic(AssistantDialog.Examples[1])==new Request(false,4,1440,16),"Gaming");
        Check(Request.Basic(AssistantDialog.Examples[2])==new Request(false,2,1080,0,1),"Kino");
        Check(Request.Basic("Keine Pausen entfernen")==new Request(),"Verneinung");
        foreach(var bad in new[]{"","SAAROSS1|JA|0|999|0|0",answer+"\nweiter",answer+"|cmd","https://example.com",new string('x',2000)}){
            try{Request.Parse(bad);throw new IOException("Ungültige Eingabe akzeptiert");}catch(InvalidDataException){}
        }
        Check(AssistantDialog.ChatAddress(true)=="https://copilot.microsoft.com/"&&AssistantDialog.ChatAddress(false)=="https://chatgpt.com/","Browserziele");
        var test=Temp(".mp4");
        var ps=new ProcessStartInfo(Engine.Tool("ffmpeg")){
            UseShellExecute=false,CreateNoWindow=true,ArgumentList={"-v","error","-nostdin","-n","-c:v","h264_cuvid","-i",SampleFiles[0],"-f","lavfi","-i","anullsrc=r=48000:cl=stereo","-vf","trim=end_frame=1,tpad=stop_mode=clone:stop_duration=6","-t","6","-c:v","h264_nvenc","-preset","p2","-c:a","aac",test}};
        using var proc=Process.Start(ps)!;await proc.WaitForExitAsync();Check(proc.ExitCode==0,"Testclip");
        var m=await Engine.Probe(test);
        var b=await Engine.Probe(SampleFiles[1]);
        var p=new Project([new(m,0,6),new(b,0,2.7)]);
        SetProject(p,null);await Thumbs(default);UpdateLayout();
        var copy=Request.ForChat(AssistantDialog.Examples[0]);Check(copy.EndsWith(AssistantDialog.Examples[0])&&!copy.Contains(m.Path)&&!copy.Contains(b.Path),"Zweckgebundener Text");
        var protectedProject=p with{Captions=[new(2,3,"Geschützt")]};
        var safe=await FindGaps(protectedProject,null,default);
        Check(safe.blocked==1&&safe.gaps.Count==0,"Untertitelschutz");
        var shifted=CutPlanner.Make(p with{Captions=[new(6.7,7.3,"Hallo")]},new Request(Blend:1),[],false);
        Check(shifted.Shifted==1&&Math.Abs(shifted.Next.Subs[0].From-6.2)<.00001,"Zeitverschiebung");
        var guard=CutPlanner.Make(p with{Layers=[new Layer("Text","Test",5.5,1.3,Style:new())]},new Request(Blend:1),[],false);
        Check(guard.NewFades==0&&guard.Skipped==1,"Spurschutz");
        var existing=CutPlanner.Make(new([new(m,0,6),new(b,0,2.7,Transition:4)]),new Request(Blend:1),[],false);
        Check(existing.NewFades==0&&existing.Next.Clips[1].Transition==4,"Blende erhalten");
        var wide=new Project([new(m with{Width=5120,Height=1440},0,6)]);
        var framed=CutPlanner.Make(wide,new Request(Height:1440),[],true);
        Check(framed.Next.Clips[0].FocusX==500&&framed.Next.Format==6,"Fokus");
        var ui=new AssistantDialog(this,p,cache);
        ui.Show();
        try{
            await ui.ImportAnswer("ungültig");Check(!ui.Apply.IsEnabled,"Ungültige Antwort");
            await ui.RunAnalysis();ui.UpdateLayout();Check(ui.Apply.IsEnabled&&ui.Cuts.Children.Count==1,"Lokale Analyse "+ui.Status.Text);
            await ui.ImportAnswer(answer);ui.UpdateLayout();Check(ui.Apply.IsEnabled&&ui.Cuts.Children.Count==1,"Import "+ui.Status.Text);
            var box=Controls(ui.Cuts).OfType<CheckBox>().Single();
            Check(box.IsChecked==false,"Auswahl");box.IsChecked=true;
            Check(ui.Totals.Text.Contains("3 Clips"),"Plan "+ui.Totals.Text);
            ui.UpdateLayout();Check(state==p,"Vorabänderung");
            var target=new RenderTargetBitmap((int)ui.ActualWidth,(int)ui.ActualHeight,96,96,PixelFormats.Pbgra32);
            target.Render(ui);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(target));using(var fs=File.Create("Assistent.png"))enc.Save(fs);
            ui.Prompt.Text="Test";Check(!ui.Apply.IsEnabled,"Veralteter Plan");
            ui.Width=740;ui.Height=540;ui.UpdateLayout();Check(ui.Scroll.ScrollableHeight>0,"Scrollen");
        }finally{ui.Close();}
        Exception? error=null;
        _=Dispatcher.BeginInvoke(new Action(async ()=>{
            var modal=OwnedWindows.OfType<AssistantDialog>().Single(g=>g.IsVisible);
            try{
                await modal.ImportAnswer(answer);modal.UpdateLayout();
                Controls(modal.Cuts).OfType<CheckBox>().Single().IsChecked=true;
                PressButton(modal.Apply);
            }catch(Exception ex){error=ex;modal.Close();}
        }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        PressButton(AssistBtn);
        if(error!=null)throw error;
        Check(Clips.Length==3&&Clips[1].Transition==1&&Clips[2].Transition==1&&state.Format==6,"Übernahme");
        var store=Temp(".svs");Engine.Save(state,store,false);
        var output=Temp(".mp4");await Engine.Render(await Engine.Load(store),output,false,default);
        var info=await Engine.Probe(output);Check(info.Audio&&info.Width==2560&&info.Height==1440&&Math.Abs(info.Duration-Duration)<.13,"Videoausgabe");
        Undo(this,new());Check(state==p,"Undo");Redo(this,new());Check(state.Clips.Length==3,"Redo");Undo(this,new());
        File.WriteAllText("Schnittassistent.txt","Lokale Aufträge, Chatformat, URLs ohne Parameter, Ablehnung, Pausen, Spuren, Undo/Redo, Speichern und H.264 in 1440p OK");
    }
}