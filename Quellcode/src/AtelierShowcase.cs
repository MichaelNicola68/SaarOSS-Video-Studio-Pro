using System.Windows;
namespace Studio;
public partial class Editor {
    static Project Gallery17(Source night,Source dawn){
        string[] labels=["SaarOSS   /   Effektstudio","Sternenstaub","Konfetti","Funkenflug","Lichtwirbel","Schwerelos"];
        int[] titles=[12,13,14,15,16,17];
        var clips=new List<Clip>();
        var art=new List<Layer>();
        for(int i=0;i<6;i++){
            clips.Add(new(i%2==0?night:dawn,0,4,Transition:i==0?0:50+i,Fade:1,Blend:i==0?null:FxDesign.Default(i-1)));
            double t=i==0?0:i*3+.68,len=i==0?3.15:2.48;
            var dust=FxPreset.Make(i+6) with{Seconds=len,Strength=90};
            var text=FxPreset.Make(titles[i]) with{Seconds=len-.22,Text=labels[i],Scale=i==0?88:74,Y=i==2?.82:.55};
            art.Add(dust.Build(t));art.Add(text.Build(t+.09));
        }
        clips.Add(new(night,0,3.8,Transition:56,Fade:1,Blend:FxDesign.Default(5)));
        art.Add((FxPreset.Make(13) with{Seconds=2.8,Text="SaarOSS.de",Scale=78}).Build(19));
        return new(clips.ToArray(),1,Layers:art.ToArray());
    }
    async void OpenGallery17(){
        if(busy||!CanLeave())return;
        await Work("Beispiel für das Effektstudio laden …",async ct=>{
            var p=Gallery17(await Engine.Probe(SampleFiles[0],ct),await Engine.Probe(SampleFiles[1],ct));
            SetProject(p,null);Changed();await Thumbs(ct);SwitchPage(4);Jump(1.25);
            Note("Effektstudio · Beispielprojekt. Die Projektvorschau zeigt alle 18 neuen Vorlagen. Eine Spur anklicken, um sie zu bearbeiten.");
        });
    }
}
