using System.Windows;
using System.Windows.Controls;
namespace Studio;
public partial class Editor {
    async Task TestProgress221(){
        File.WriteAllText("Fortschritt.txt","");
        void Pass(bool ok,string msg){if(!ok)throw new IOException(msg);File.AppendAllText("Fortschritt.txt",msg+" OK\n");}
        var file=Temp(".mp4");
        await Engine.Run("ffmpeg",["-nostdin","-v","error","-n","-f","lavfi","-i","testsrc2=size=480x270:rate=8","-f","lavfi","-i","anoisesrc=color=white:amplitude=0.1:sample_rate=8000","-t","120","-c:v","h264_nvenc","-preset","p2","-c:a","aac",file],default);
        var source=await Engine.Probe(file);
        var p=new Project([new(source,0,120)],Format:6,Cq:16);SetProject(p,null);
        var dialog=new AssistantDialog(this,p,cache);dialog.Show();
        try{
            dialog.Width=740;dialog.Height=540;dialog.UpdateLayout();
            var cancelJob=dialog.RunAnalysis();
            await Task.Delay(60);dialog.UpdateLayout();
            Pass(dialog.ScanPanel.IsVisible&&dialog.ScanPanel.ActualHeight>90&&dialog.CancelBtn.IsVisible,"Kleines Fenster");
            PressButton(dialog.CancelBtn);await cancelJob;
            Pass(dialog.Status.Text.Contains("Abgebrochen")&&!dialog.ScanPanel.IsVisible&&dialog.AnalyzeBtn.IsEnabled&&state==p,"Abbruch ohne Änderung");
            dialog.Width=956;dialog.Height=748;dialog.UpdateLayout();
            bool snapshot=false,audio=false,backwards=false;int updates=0;
            dialog.BusyBar.ValueChanged+=(_,ev)=>{
                if(ev.NewValue<ev.OldValue)backwards=true;
                if(ev.NewValue>0&&ev.NewValue<50)updates++;
                if(dialog.Phase.Text.StartsWith("Originalton"))audio=true;
                if(!snapshot&&ev.NewValue>=15&&ev.NewValue<50){
                    snapshot=true;
                    Dispatcher.BeginInvoke(new Action(()=>{
                        if(dialog.ScanPanel.IsVisible)Picture18(dialog,"Analyse221.png");
                    }),System.Windows.Threading.DispatcherPriority.Normal);
                }
            };
            await dialog.RunAnalysis();dialog.UpdateLayout();
            Pass(snapshot&&updates>=2&&audio&&!backwards&&dialog.BusyBar.Value==100,"Einzelclip mit laufendem Bild- und Tonfortschritt");
            Pass(!dialog.Apply.IsEnabled&&dialog.Outcome.Text.Contains("Keine kürzbare Pause")&&dialog.NextStep.Text.Contains("Schließen")&&state==p,"Kein Treffer, Hinweis zum manuellen Kürzen");
            Picture18(dialog,"Ergebnis221.png");
            dialog.Prompt.Text=AssistantDialog.Examples[1];dialog.UpdateLayout();
            Pass(!dialog.ResultPanel.IsVisible,"Altes Ergebnis ausblenden");
            await dialog.RunAnalysis();
            Pass(!dialog.ScanPanel.IsVisible&&dialog.Outcome.Text.Contains("Keine Änderung"),"Auftrag ohne Pausensuche");
        }finally{dialog.Close();}
        var b=await Engine.Probe(SampleFiles[0]);
        var mixed=new Project([new(b,0,1.5),new(b,0,5),new(source,1,7)]);
        List<ScanProgress> samples=[];
        var progress=new Progress<ScanProgress>(s=>samples.Add(s));
        await Task.Run(()=>FindGaps(mixed,progress,default));await Task.Delay(150);
        Pass(samples.Count>=6&&samples.First().Clip==1&&samples.Last().Fraction==1&&samples.Zip(samples.Skip(1)).All(x=>x.First.Fraction<=x.Second.Fraction)&&samples.Any(x=>x.Clip==1&&!x.Audio)&&samples.Any(x=>x.Clip==2&&x.Audio),"Mehrere Clips, kurze Abschnitte und stumme Quellen");
        await TestAssistant();
    }
}
