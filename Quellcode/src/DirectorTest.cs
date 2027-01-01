using System.Windows;
namespace Studio;
public partial class Editor{
    static void CheckCam(bool pass,string text){if(!pass)throw new IOException(text);}
    static void LogCam(string text)=>File.AppendAllText("Regietest.txt",text+"\n");
    async Task<Source> TestColour(string filter,bool audio=false){
        string path=Temp(".mp4");
        List<string> args=["-v","error","-nostdin","-f","lavfi","-i",filter+(filter.Contains("drawbox")?"":":s=640x360:r=30:d=4")];
        if(audio)args.AddRange(["-f","lavfi","-i","anullsrc=r=48000:cl=stereo","-t","4","-c:a","aac"]);
        args.AddRange(["-c:v","h264_nvenc","-pix_fmt","yuv420p",path]);
        using var pipe=new Pipe(args.ToArray(),default);await pipe.Process.WaitForExitAsync();
        if(pipe.Process.ExitCode!=0)throw new IOException(await pipe.Errors);
        return await Engine.Probe(path);
    }
    async Task TestDirector(){
        File.WriteAllText("Regietest.txt","");
        var m=await TestColour("color=blue",true);var a=await TestColour("color=lime:s=640x360:r=30:d=4,drawbox=x=210:y=60:w=220:h=240:color=red:t=fill");
        var b=await TestColour("color=yellow");
        Layer l=new("Video",a.Path,0,4,.5,.5,30,Input:a,Cam:new(2,5,"#FFFFFF",true,true,"#00FF00",20,5,50));
        Layer k=new("Video",b.Path,.2,3.7,0,0,16,Input:b,Cam:new(1,3,"#FB78AB",true),Alpha:70);
        Project p=new([new Clip(m,0,4)],Layers:[l,k]);
        p=Engine.ChangeCamera(p,1.2,0,.2);p=Engine.ChangeCamera(p,1.9,1,.4);p=Engine.ChangeCamera(p,2.7,-1,.2);p=Engine.ChangeCamera(p,3.3,-2,0);
        string file=Temp(".svs");Engine.Save(p,file,false);Engine.Save(p,file,true);
        var saved=await Engine.Load(file);var backup=await Engine.Load(file+".bak");
        CheckCam(saved.Version==9&&saved.Switches.SequenceEqual(p.Switches)&&saved.Lanes[0].Cam==l.Cam&&backup.Switches.Length==4,"Projekt 9");
        try{Engine.ValidateCams(saved with{Cuts=[new(0,"ungültig",.5)]});throw new Exception("Falsche ID akzeptiert");}catch(IOException){}
        CheckCam(!Engine.ValidCam(l.Cam! with{Color="#12zzzz"}),"Farbe");
        LogCam("Speichern, Wiederherstellen und Validierung OK");
        var dest=Temp(".mp4");
        await Engine.Render(saved,dest,false,default,null,960,WriteTitle,WriteAsset);
        var result=await Engine.Probe(dest);
        using var ff=new Pipe(["-v","error","-nostdin",..Engine.Input(new(result,0,result.Duration)),"-an","-pix_fmt","rgb24","-f","rawvideo","pipe:1"],default);
        using var sink=new MemoryStream();await ff.Stream.CopyToAsync(sink);var data=sink.ToArray();
        int n=data.Length/(640*360*3);CheckCam(n>=119&&result.Audio,"Länge und Ton");
        (int r,int g,int b) Pixel(int f,int x=320,int y=180){
            int pos=((f*360+y)*640+x)*3;
            return (data[pos],data[pos+1],data[pos+2]);
        }
        foreach(var f in new[]{1,31,46,57,63,73,91,107})LogCam($"Bild {f}   Mitte {Pixel(f)}   Rand {Pixel(f,25)}");
        LogCam($"Zoom {Pixel(1,380)} -> {Pixel(31,380)}");
        CheckCam(Pixel(1).r>195&&Pixel(1,380).b>185&&Pixel(1,380).g<60&&Pixel(1,237,98).b>180,"Form und Key");
        CheckCam(Pixel(31,380).r>175&&Pixel(31,380).b<95,"Zoom");
        CheckCam(Pixel(46,25).g>190&&Pixel(46).r>180,"V2");
        CheckCam(Pixel(63).g is >60 and <200&&Pixel(63).r>180,"Blende");
        CheckCam(Pixel(73).g>185&&Pixel(73).r>185&&Pixel(91).b>185&&Pixel(107).r>185,"V3, Hauptbild, PiP");
        LogCam("Farbprüfung, Zoom, Greenscreen, Kamerawechsel, Blende und MP4 mit Ton OK");
        var longProject=p with{Clips=[new Clip(m with{Duration=7200},0,7200)],Cuts=null,Layers=[l with{Duration=7200}]};
        for(int i=0;i<300;i++)longProject=Engine.ChangeCamera(longProject,i*23,i%2==0?0:-1,.4);
        var plan=Engine.Program(longProject);
        CheckCam(plan.Length==300&&Engine.MixView(plan,23*298+1).to==2&&Engine.MixView(plan,23*299+1).to==1,"Langprojekt");
        var reordered=p with{Layers=p.Lanes.Reverse().ToArray()};
        CheckCam(Engine.MixView(Engine.Program(reordered),1.6).to==3,"Kamera-ID nach Verschieben");
        var hidden=p with{Layers=[p.Lanes[0] with{Hidden=true},p.Lanes[1]]};
        CheckCam(Engine.MixView(Engine.Program(hidden),1.6).to==1,"Ausgeblendete Kamera");
        LogCam("Zeitberechnung für zwei Stunden mit 300 Marken, Spurwechsel und ausgeblendete Kamera OK");
        Engine.Clean(file+".bak");
        await TestDirectorUi();
    }
}

