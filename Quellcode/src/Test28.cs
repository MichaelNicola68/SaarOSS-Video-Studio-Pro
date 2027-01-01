using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;
namespace Studio;
public partial class Editor {
    async Task Test28(){
        File.WriteAllText("Test28.txt","");
        void Pass(bool ok,string s){File.AppendAllText("Test28.txt",s+(ok?" OK":" FEHLER")+"\n");if(!ok)throw new IOException(s);}
        var src=await Engine.Probe(SampleFiles[0]);
        var other=await Engine.Probe(SampleFiles[1]);
        var p=new Project([new(src,0,6),new(other,0,6,Transition:1,Fade:.4),new(src,0,6,Transition:4,Fade:.4)],1);
        SetProject(p,null);Jump(3.2);
        foreach(var (w,h) in new[]{(1280,720),(1080,1920),(5120,1440)}){
            for(int i=0;i<12;i++){
                var l=Titles28.New(i,0,5,h>w);
                byte[] Pixels(double t){
                    var b=ArtStudio.Paint(l,w,h,t,480);var data=new byte[b.PixelWidth*b.PixelHeight*4];b.CopyPixels(data,b.PixelWidth*4,0);return data;
                }
                var start=Pixels(0);var mid=Pixels(2.4);
                if(start.SequenceEqual(mid)||Pixels(.15).SequenceEqual(mid)||mid.All(v=>v==0))throw new IOException("Vorlage "+i);
            }
            Pass(true,"12 bewegte Vorlagen bei "+w+" × "+h);
        }
        var ui=new TitleDesk28(this,p,3.2,null);
        Layer item;
        ui.Show();
        try{
            ui.Select28(6);
            for(int i=0;i<120&&!ui.Ready28;i++)await Task.Delay(50);
            Pass(ui.Ready28,"Standbild");
            ui.Progress.Value=1.5;ui.UpdateLayout();Picture18(ui,"Intro28.png");
            ui.Select28(4);
            for(int i=0;i<120&&!ui.Ready28;i++)await Task.Delay(50);
            ui.Progress.Value=1.52;ui.UpdateLayout();Picture18(ui,"Titel28.png");
            ui.Main.Text="Mein schönster Moment";ui.Sub.Text="RUNDE 01";
            ui.Select28(3);ui.Select28(4);
            Pass(ui.Draft28?.Value=="Mein schönster Moment\nRUNDE 01","Text bei Vorlagenwechsel");
            ui.Length.Text="20";Pass(!ui.Apply.IsEnabled,"Zeitgrenze");
            ui.Length.Text="2,6";PressButton(ui.End);
            Pass(Abs(ui.Draft28!.End-Engine.Length(p))<.002,"Ende und Komma");
            PressButton(ui.Here);item=ui.Draft28!;
            Pass(Abs(item.At-3.2)<.001&&state==p,"Zeitzeiger ohne Projektänderung");
            ui.Width=960;ui.Height=610;ui.UpdateLayout();Picture18(ui,"Klein28.png");
            Pass(ui.Apply.IsVisible,"Kleines Fenster");
        }finally{ui.Close();}
        Pass(state==p,"Verwerfen");
        ApplyTitle28(item,-1);Pass(Lanes.Length==1&&EditTitle28.IsVisible&&selected==0,"Einfügen und Auswahl");
        ApplyTitle28(item with{Value="Zweite Fassung"},0);
        Undo(this,new());Pass(Lanes.Single().Value==item.Value,"Bearbeitung und Rückgängig");
        Undo(this,new());Pass(Lanes.Length==0,"Entfernung per Rückgängig");Redo(this,new());
        Pass(Lanes.Single().Art==49,"Wiederholen");
        ChooseLayer(0,false);StyleName.Text="Stil28";WithWords.IsChecked=true;SaveStyle(this,new());presets.Clear();InitLanes();
        Pass(presets.ContainsKey("Stil28"),"Stil von der Festplatte");ChooseLayer(0,false);Styles.SelectedItem="Stil28";
        Revise(Item! with{Art=0,Title28=null,Value="Anderer Titel"});
        LoadStyle(this,new());Pass(Item?.Title28==item.Title28&&Item?.Art==item.Art,"Stil mit Animation");
        var all=p with{Layers=Enumerable.Range(0,12).Select(i=>Titles28.New(i,i,2)).ToArray()};
        string path=Temp(".svs");Engine.Save(p,path,false);Engine.Save(all,path,true);
        var again=await Engine.Load(path);var bak=await Engine.Load(path+".bak");
        Pass(again.Version==18&&again.Lanes.SequenceEqual(all.Lanes)&&bak.Lanes.Length==0&&bak.Version<18,"Version 18 und alte Sicherung");
        Engine.Save(all with{Layers=[item with{Title28=new("rot",.6)}]},path,true);
        try{await Engine.Load(path);throw new Exception("Farbprüfung");}catch(IOException){Pass(true,"Ungültige Farbe abgewiesen");}
        var demo=p with{Layers=[Titles28.New(6,0,3.4),Titles28.New(4,3.6,3.2),Titles28.New(0,7,3.7),Titles28.New(11,11.1,6.1)]};
        string file=Temp(".mp4");
        await Engine.Render(demo,file,false,default,null,960,WriteTitle,WriteAsset,ArtStudio.Write);
        var media=await Engine.Probe(file);
        Pass(media.Width==1280&&Abs(media.Duration-17.2)<.15&&!media.Audio,"MP4 mit vier Titeln und Übergängen");
        if(command.Contains("--demo28"))File.Copy(file,"Vorlagen28.mp4",true);
        var vertical=new Project([new(src,0,1.35)],3,Layers:[Titles28.New(10,0,1.35,true)]);
        var shortFile=Temp(".mp4");await Engine.Render(vertical,shortFile,true,default,null,720,WriteTitle,WriteAsset,ArtStudio.Write);
        var preview=await Engine.Probe(shortFile);
        Pass(preview.Height==720&&preview.Width<preview.Height,"Hochformat mit Rolltitel");
    }
}
