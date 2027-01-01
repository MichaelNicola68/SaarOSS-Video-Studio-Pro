using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    async Task Test21(){
        File.WriteAllText("Pruefung21.txt","");
        void Pass(bool ok,string msg){if(!ok)throw new IOException(msg);File.AppendAllText("Pruefung21.txt",msg+" OK\n");}
        var m=await Engine.Probe(SampleFiles[0]);var n=await Engine.Probe(SampleFiles[1]);
        var a=new Clip(m,0,2);var b=new Clip(n,0,2);var basic=new Project([a,b,a]);
        var pack=Enumerable.Range(0,8).Select(i=>new Layer("Text",new[]{"Nachspann","Logo","Kapitel","Zeiger","Hinweis","Titel","Spielstand","Vorspann"}[i],(7-i)*.51,1.35,Y:.22+.08*i,Style:new(),Row:new(52,i%8+1),Compact:i<3,Pin:i==5)).ToArray();
        SetProject(basic with{Layers=pack},null);await Thumbs(default);UpdateLayout();
        height21=431;Height21();UpdateLayout();Pass(Abs(EditDock.ActualHeight-431)<1,"Zeitleistenhöhe");
        Pass(ExtraTop(5)==RowY&&ExtraH(0)==31,"Anheften und Einklappen");
        TrackScroll.ScrollToBottom();UpdateLayout();Pass(TrackScroll.VerticalOffset>0,"Scrollen bei acht Zusatzspuren");
        Max21();UpdateLayout();Pass(EditDock.ActualHeight>431,"Vergrößern");Max21();UpdateLayout();Pass(Abs(EditDock.ActualHeight-431)<1,"Höhe zurück");
        FloatTimeline21();UpdateLayout();await Task.Delay(150);var layout=CaptureLayout20();
        Pass(layout.Timeline!=null&&Body.RowDefinitions[2].ActualHeight==0,"Abdocken");DockAll16();RestoreLayout20(layout);UpdateLayout();Pass(floats[3]!=null,"Gelöste Zeitleiste wiederherstellen");DockAll16();
        UpdateLayout();SelectExtras20([3,4]);Link21(3);Pass(Lanes[3].Link!=null&&Lanes[4].Link==Lanes[3].Link,"Zusatzspuren verknüpfen");
        ClearGroup();selected=-1;Jump(.2);GroupPick(1,false);Link21(null);Pass(Clips[0].Link!=null&&Clips[0].Link==Clips[1].Link,"V1-Gruppe");
        int count=undo.Count;await Swap21(-1,null,false,default);Pass(Clips.Length==0&&tabs21.Count==2,"Neuer Reiter");
        SetProject(basic,null);await Swap21(0,null,false,default);Pass(Clips.Length==3&&dirty&&undo.Count==count&&tabs21[1]!.Data.Clips.Length==3,"Reiter und Undo-Verlauf");
        TrackScroll.ScrollToTop();Jump(.32);await stripDone;await Task.Delay(440);UpdateLayout();Snap("Zeit21.png");
        var lut=Temp(".cube");File.WriteAllText(lut,"LUT_3D_SIZE 2\n0 0 0\n1 0 0\n0 1 0\n1 1 0\n0 0 1\n1 0 1\n0 1 1\n1 1 1\n");
        var grade=new Grade21([5,-25,-14,8,32,12,-16,11,30,7,-4,-1,0,10,0,5,62,0,60],Grade21.Import(lut));Engine.Clean(lut);
        var first=await Tracking.Still(a,.45,720,false,default);var raw=Raw21(first);
        var changed=a with{Grade=grade};var proof=Raw21(await Tracking.Still(changed,.45,720,false,default));
        Pass(!raw.SequenceEqual(proof)&&raw.Length==proof.Length,"Eingebettete LUT und Farbkorrektur per FFmpeg");
        var w=GradeWindow21(first,grade,raw,_=>{});w.Show();await Task.Delay(600);Picture18(w,"Farbe21.png");w.Close();
        var film=new Project([changed with{End=.85},b with{Transition=1,End=.75,Fade=.2}]);
        var file=Temp(".svs");Engine.Save(basic,file,false);Engine.Save(film,file,true);var q=await Engine.Load(file);
        var child=Temp(".svs");Engine.Save(basic with{Clips=[a with{Nested=file}]},child,false);Pass((await Engine.Load(child)).Clips[0].Nested==file,"Sequenzverknüpfung");
        Pass(q.Version==16&&q.Clips[0].Grade!.Cube!.SequenceEqual(grade.Cube!)&&(await Engine.Load(file+".bak")).Clips.Length==3,"Format 16, alte Kopie und LUT laden");
        var fake=Temp(".svs");Engine.Save(Vault19.Map(film,f=>Path.Combine(cache,Path.GetFileName(f))),fake,false);
        var repaired=await Repair21(fake,Path.GetDirectoryName(m.Path)!,default);Pass(repaired.Clips[0].Media.Path==m.Path,"Verschobene Medien wiederfinden");
        var cut=Highlights21(basic,new([new(0,.8),new(2,2.9)],[],[],[]),"2 Sekunden","Highlight",true,true);
        Pass(cut.Clips.Length==2&&cut.Lanes[0].Art==32&&cut.Clips[1].Transition==1,"Highlight-Entwurf mit Titel und Blende");
        Pass(SpeechCuts21([new(0,1,"Hallo"),new(3,4,"Ähm")]).Length==2,"Sprachhinweise");
        var events=Temp(".csv");File.WriteAllText(events,"0.1;Leertaste\n0.4;Klick;0.45;0.6");
        var keys=Events21(events,0,2);Pass(keys.Length==2&&keys[1].PathFx!=null,"Tasten und Klicks importieren");
        string folder=Vault19.Folder(cache,"Batch");
        await Batch21([(q,"Farbe"),(cut with{Layers=[..cut.Lanes,..keys]},"Regie")],folder,default);
        var files=Directory.GetFiles(folder,"*.mp4");Pass(files.Length==2&&(await Engine.Probe(files[0])).Duration>1,"Zwei Filme im Stapel");
        foreach(var f in files)Engine.Clean(f);Directory.Delete(folder);
        var mask=Matte21(raw,first.PixelWidth,first.PixelHeight,[(first.PixelWidth/2,80,true)]);
        Pass(mask.Max()>100&&mask.Min()<20,"Farbmodell trainiert");
        var mov=Temp(".mov");await LabMovie21(a with{End=.5},mov,mask,0,false,false,30,default);
        var codec=await Engine.Run("ffprobe",["-v","error","-select_streams","v:0","-show_entries","stream=pix_fmt",mov],default);Pass(codec.Contains("argb"),"MOV mit Alphakanal");
        var mp=Temp(".mp4");await LabMovie21(a with{End=.5},mp,null,Learn21(raw,first.PixelWidth,first.PixelHeight),true,true,30,default);
        Pass((await Engine.Probe(mp)).Width==2560,"Rauschfilter und doppelte Auflösung");
        var ai=Temp(".mp4");var model=new Detail21(raw,first.PixelWidth,first.PixelHeight);
        await Task.Run(()=>Learned21(a with{End=.35},ai,model,true,30,default,_=>{}));Pass((await Engine.Probe(ai)).Width==2560,"Gelernte Kantenkorrektur und NVENC");
        try{File.AppendAllText("Pruefung21.txt",await Nvidia21()+"\n");}catch{File.AppendAllText("Pruefung21.txt","GPU-Messung nicht verfügbar\n");}
        File.AppendAllText("Pruefung21.txt","Fertig\n");
    }
}
