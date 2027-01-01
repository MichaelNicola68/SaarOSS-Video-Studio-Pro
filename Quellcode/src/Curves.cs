using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
namespace Studio;

// The three handles control playback speed at source start, midpoint and end.
// Integrate the interpolated time stretch to get a continuous presentation clock.
public record Timing(double A,double B,double C,double Hold=0) {
    public double Length(double length)=>Hold>0?Hold:length*(1/A+2/B+1/C)/4;
    public double Rate(double fraction){
        double u=2*fraction;
        return u<=1?1/((1-u)/A+u/B):1/((2-u)/B+(u-1)/C);
    }
    public string Filter(double length,int fps){
        if(Hold>0)return $"trim=end_frame=1,setpts=PTS-STARTPTS,tpad=stop_mode=clone:stop_duration={Engine.N(Hold+1)},fps={fps}";
        string S(double n)=>Engine.N(n);
        string half=S(length/2);
        string Term(string q,double a,double b)=>$"({q})*({S(1/a)}+({S(1/b-1/a)})*({q})/{S(length)})";
        string t="((PTS-STARTPTS)*TB)";
        string change=$"if(lt({t},{half}),{Term(t,A,B)},{S(length*(1/A+1/B)/4)}+{Term(t+"-"+half,B,C)})";
        return $"settb=AVTB,setpts='{change}/TB',fps={fps},tpad=stop_mode=clone:stop_duration=2";
    }
    public string Sound(string file,double length,CancellationToken ct){
        // Command both tempo stages from the same original audio clock.
        int count=Math.Clamp((int)Math.Ceiling(length*25),2,4096);
        using var f=new StreamWriter(file,false,new System.Text.UTF8Encoding(false));
        for(int i=0;i<count;i++){
            ct.ThrowIfCancellationRequested();
            string value=Engine.N(Math.Sqrt(Rate((i+.5)/count)));
            f.WriteLine($"{Engine.N(i*length/count)} atempo@first tempo {value}, atempo@second tempo {value};");
        }
        var initial=Engine.N(Math.Sqrt(A));
        return $"asetpts=PTS-STARTPTS,aresample=48000,asetnsamples=n=480:p=0,asendcmd=f=parts.txt,atempo@first={initial},atempo@second={initial}";
    }
}
public partial class Editor {
    Timing CurveData()=>new(StartSpeed.Value,MidSpeed.Value,EndSpeed.Value);
    void GraphChanged(object s,RoutedEventArgs e){
        if(CurveLine==null||EndSpeed==null||RateText==null)return;
        var curve=CurveData();
        RateText.Text=$"{curve.A:0.##}×   →   {curve.B:0.##}×   →   {curve.C:0.##}×"+(Current==null?"":$"    ·    {curve.Length(Current.Length):0.##} s");
        CurveLine.Points=new PointCollection(Enumerable.Range(0,101).Select(i=>new Point(i*2,62-30*Math.Log2(curve.Rate(i/100d)))));
    }
    async void TimeVariant(object sender,RoutedEventArgs e){
        if(whole||busy||Current is not Clip clip)return;
        bool still=sender==FreezeButton;
        var timing=CurveData();
        if(still){
            if(!Seconds(HoldTime.Text,out var len)||len is <.1 or >600){Note("Standbild bitte zwischen 0,1 und 600 Sekunden einstellen.");HoldTime.Focus();return;}
            timing=timing with{Hold=len};
            double at=Math.Clamp(Seek.Value,clip.Start,Math.Max(clip.Start,clip.End-1d/state.Fps));
            clip=clip with{Start=at,End=Math.Min(clip.Media.Duration,at+.5)};
        }
        var dlg=new SaveFileDialog{InitialDirectory=Options25.StartPath(Setup25.Export),Title="Zeitkopie speichern",FileName=NameOf(clip.Media)+(still?"-Standbild":"-Tempokurve")+".mp4",Filter="Neues Video|*.mp4",OverwritePrompt=false};
        if(dlg.ShowDialog(this)!=true)return;
        await Work("Zeitkopie wird berechnet …",async ct=>{
            Progress.IsIndeterminate=false;
            var copy=await Engine.TimeCopy(clip,1,false,state.Fps,dlg.FileName,ct,x=>Progress.Value=x,timing);
            media.Add(copy);Replace([..Clips,new Clip(copy,0,copy.Duration,Volume:clip.Volume)],Clips.Length);
            await Thumbs(ct);Note("Zeitkopie an V1 angehängt. Die neue MP4 bitte beim Projekt behalten.");
        });
    }
}
