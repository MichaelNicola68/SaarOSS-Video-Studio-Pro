using System.Windows;
using System.Diagnostics;
namespace Studio;
public partial class Editor {
    Exception? playbackFault222;
    async Task TestPlayback222(){
        var m=await Engine.Probe(command[2]);
        var from=m.Duration>80?68.433:0;
        var len=Math.Min(m.Duration-from,8);
        var c=new Clip(m,from,from+len);
        var project=new Project([c],MasterMuted:true);
        SetProject(project,null);Quality.SelectedIndex=1;UpdateLayout();
        await Task.Delay(500);
        Seek.Value=from;
        var timer=Stopwatch.StartNew();
        var stamps=new List<(double media,double wall)>();
        void Record(object sender,RoutedPropertyChangedEventArgs<double> e){
            if(playing)stamps.Add((e.NewValue,timer.Elapsed.TotalSeconds));
        }
        Seek.ValueChanged+=Record;
        Play(this,new());
        while(playing&&timer.Elapsed.TotalSeconds<45)await Task.Delay(50);
        Seek.ValueChanged-=Record;
        await Task.Delay(200);var decoder=Status.Text;bool timeout=playing;if(timeout)Pause();
        if(timeout||stamps.Count<2)throw new IOException("Keine Bildfolge. "+Status.Text);
        var gaps=stamps.Zip(stamps.Skip(1),(a,b)=>(b.wall-a.wall)*1000).Order().ToArray();
        double real=stamps[^1].wall-stamps[0].wall;
        var delta=stamps[^1].media-stamps[0].media;
        File.WriteAllText("Vorschautest.txt",$"{decoder}\n" + $"{m.Codec} {m.Width}x{m.Height} Quelle {m.Rate22:0.00} fps, Vorschau {PreviewEdge}px\n{stamps.Count} Schritte in {real:0.000} s, Videozeit {delta:0.000} s. P95 {gaps[(int)(gaps.Length*.95)]:0.0} ms, Maximum {gaps.Last():0.0} ms, >65ms {gaps.Count(n=>n>65)}\n");
        if(playbackFault222!=null)throw playbackFault222;
        if(!decoder.Contains("D3D11VA")||stamps.Count<len*27||Math.Abs(real-delta)>.25)throw new IOException("Keine flüssige AV1-Wiedergabe.");
        if(Engine.Input(c).Contains("-hwaccel"))throw new IOException("Exportpfad verändert");
        void Pass(string msg)=>File.AppendAllText("Vorschautest.txt",msg+" OK\n");
        Seek.Value=from;Play(this,new());
        await Task.Delay(120);Pause();await Task.Delay(180);
        Seek.Value=from+.33;Play(this,new());
        for(int i=0;i<80&&Seek.Value<from+.7;i++)await Task.Delay(50);
        if(!playing||Seek.Value<from+.7)throw new IOException("Neustart");
        Pause();await Task.Delay(350);
        if(playbackFault222!=null)throw playbackFault222;
        Pass("Stopp und Neustart");
        if(len>=4){
            SetProject(project with{Clips=[c with{End=from+2},c with{Start=from+2,End=from+4}]},null);
            Play(this,new());
            for(int i=0;i<260&&playing;i++)await Task.Delay(50);
            if(playing||index!=1||Seek.Value<from+3.9)throw new IOException("Schnitt "+Status.Text);
            await Task.Delay(200);
            if(playbackFault222!=null)throw playbackFault222;
            Pass("Durchlauf am Schnitt");
        }
        var input=Engine.PreviewInput222(c with{End=from+.25},true);
        input[1]="unavailable222";
        using var limit=new CancellationTokenSource(15000);
        await using var q=new PreviewBuffer222(["-nostdin","-v","error",..input,"-an","-vf","scale=320:90,format=bgra","-f","rawvideo","pipe:1"],320*90*4,limit.Token);
        if(await q.Next(limit.Token)==null||q.Accelerated)throw new IOException("Softwaredecoder");
        Pass("Ersatzdecoder");
    }
}
