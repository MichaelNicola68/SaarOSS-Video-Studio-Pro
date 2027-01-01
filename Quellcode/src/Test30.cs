using System.Windows;
using System.Windows.Media.Imaging;
using static System.Math;
namespace Studio;
public partial class Editor {
    async Task Test30(){
        File.WriteAllText("Test30.txt","");
        void Pass(bool ok,string name){File.AppendAllText("Test30.txt",name+(ok?" OK":" FEHLER")+"\n");if(!ok)throw new IOException(name);}
        var a=await Engine.Probe(SampleFiles[0]);var b=await Engine.Probe(SampleFiles[1]);
        var p=new Project(Enumerable.Range(0,8).Select(i=>new Clip(i%2==0?a:b,0,6,Transition:i==0?0:1,Fade:.5)).ToArray(),1,Notes:[new(0,"Start",4),new(13,"Die erste Runde",1),new(26,"Finale",1)]);
        SetProject(p,null);Refresh();Jump(1.2);await stripDone;await Task.Delay(750);Snap("Schnittfenster.png");
        var ch=Channel30.Chapters(p);
        Pass(ch.Contains("00:13  Die erste Runde")&&ch.Contains("00:26  Finale")&&Channel30.Check(ch,Engine.Length(p))=="","Kapitel aus Marken");
        Pass(Channel30.Check("00:00 A\n00:04 B\n00:29 C",33)!=""&&Channel30.Check("00:00 A\n00:11 B\n00:29 C",33)!="","Zu kurze Kapitel abweisen");
        for(int i=30;i<100;i++){
            var q=new Project([new(a,0,i)],Notes:[new(i/2,"Mitten im Video",1)]);
            if(Channel30.Check(Channel30.Chapters(q),i)!=""||Channel30.Chapters(q).Length==0)throw new IOException("Fehler bei "+i);
        }
        Pass(Channel30.Chapters(new([new(a,0,6)])).Length==0,"Kapitelgrenzen und kurze Videos");
        var ui=new TubeDesk30(this,p,1.2);
        async Task Ready(){
            for(int i=0;i<240&&!ui.Ready30;i++)await Task.Delay(50);
            await Task.Delay(140);ui.UpdateLayout();
            if(!ui.Ready30)throw new IOException("Bild fehlt "+ui.Busy.Text);
        }
        Project shortFilm,full;
        ui.Show();
        try{
            ui.Headline.Text="Im ersten Licht";ui.Channel.Text="SaarOSS.de";ui.Topic.Text="Polarlicht";ui.FirstText.Text="Polarlicht";
            ui.Theme.SelectedIndex=1;PressButton(ui.B);PressButton(ui.UseText);PressButton(ui.A);
            await Ready();Picture18(ui,"Studio30.png");
            Pass(ui.VideoTitle.Text.Contains("Meine Highlights")&&ui.Save.IsEnabled,"Vorlage und Bild von V1");
            var folder=ui.Save30(cache);var jpg=Bitmap(Path.Combine(folder,"Titelbild.jpg"));
            Pass(jpg.PixelWidth==1280&&jpg.PixelHeight==720&&File.ReadAllText(Path.Combine(folder,"Beschreibung.txt")).Contains(ch)&&File.Exists(Path.Combine(folder,"Titel.txt"))&&folder!=ui.Save30(cache),"JPG und Textpaket ohne Überschreiben");
            ui.Layout.SelectedIndex=2;ui.Zoom.Value=1.2;PressButton(ui.Phone);PressButton(ui.B);
            await Task.Delay(200);Picture18(ui,"Texte30.png");
            Pass(ui.Device.ActualWidth<=320,"Smartphone");
            ui.Chapters.Text="00:00 Test";try{ui.Save30(cache);throw new Exception("Kapitelfehler");}catch(IOException){Pass(true,"Speichern mit fehlerhaften Kapiteln abgewiesen");}
            ui.Chapters.Text=ch;PressButton(ui.D);PressButton(ui.Desktop);
            ui.Quality.SelectedIndex=1;ui.Intro.SelectedIndex=1;ui.Outro.SelectedIndex=1;
            for(int i=0;i<3;i++){ui.Profile.SelectedIndex=i;var profile=ui.Build30();if(Engine.Size(profile).h!=new[]{1080,1440,2160}[i]||profile.Cq!=16)throw new IOException("Profil");}
            ui.Profile.SelectedIndex=1;full=ui.Build30();await Ready();Picture18(ui,"Ausgabe30.png");
            Pass(full.Lanes.Length==2&&full.Lanes[0].Art==51&&Abs(full.Lanes[1].End-Engine.Length(p))<.001,"Drei Profile und animierte Titel");
            PressButton(ui.C);ui.Limit.SelectedIndex=0;
            ui.Start.Value=0;ui.Add30();ui.Start.Value=6;ui.Add30();ui.Start.Value=12;ui.Add30();ui.Reframe.SelectedIndex=4;ui.Offset.Value=590;
            await Ready();shortFilm=ui.Build30();
            Pass(shortFilm.Clips.All(c=>c.FocusX==590),"Eigener Ausschnitt");
            Pass(ui.Chosen30==3&&shortFilm.Format==3&&shortFilm.Clips.Length==3&&Engine.Length(shortFilm)<=15.001,"Short mit Übergängen und Zeitlimit");
            Picture18(ui,"Shorts30.png");
            ui.Start.Value=1;ui.Add30();await Ready();try{ui.Build30();throw new Exception("Überschneidung");}catch(IOException){Pass(true,"Überlappende Auswahl erkannt");}
            ui.Width=960;ui.Height=605;ui.UpdateLayout();Picture18(ui,"Klein30.png");
            Pass(ui.Apply.IsVisible&&ui.Picture.ActualHeight>32,"Kleines Fenster");
            var check=ui.Scan30();await ui.Scan30();await check;
            Pass(ui.Chosen30==4&&ui.Scan.IsEnabled,"Abbruch ohne Datenverlust");
        }finally{ui.Close();}
        Pass(state==p&&p.Lanes.Length==0,"Original unverändert");
        var scanUi=new TubeDesk30(this,new([new(a,0,5)]),1);scanUi.Show();
        try{scanUi.Select30(2);await scanUi.Scan30();Pass(scanUi.Bar.Value==1,"Lokale Bildanalyse");}finally{scanUi.Close();}
        var validated=await Vault19.Validate(shortFilm,default);
        Pass(validated.Lanes[0].Title28!=null&&validated.Clips.Length==3,"Short im Projektformat");
        var path=Temp(".svs");Engine.Save(p,path,false);Engine.Save(full,path,true);
        var restored=await Engine.Load(path+".bak");var saved=await Engine.Load(path);
        Pass(saved.Format==6&&saved.Lanes.Length==2&&restored.Lanes.Length==0,"Speichern und Sicherung");
        await Draft24(shortFilm,"Test-Short");
        Pass(current21==1&&state.Format==3&&tabs21[0]?.Data==p,"Neuer Reiter und Original");
        await Swap21(0,null,false,default);Pass(state==p,"Rückkehr");
        if(command.Contains("--demo30")){
            foreach(int format in Channel30.Formats){
                var trial=new Project([new(a,0,.7)],format);
                string probe=Temp(".mp4");await Engine.Render(trial,probe,false,default,null);
                var actual=await Engine.Probe(probe);Pass((actual.Width,actual.Height)==Engine.Size(trial),$"Export {actual.Width} × {actual.Height}");
            }
            var demo=shortFilm;
            var file=Temp(".mp4");await Engine.Render(demo,file,false,default,null,960,WriteTitle,WriteAsset,ArtStudio.Write);
            var media=await Engine.Probe(file);
            Pass(media.Width==1080&&media.Height==1920&&Abs(media.Duration-Engine.Length(demo))<.16&&!media.Audio,"Short als MP4 mit Intro und Outro");
            File.Copy(file,"Demo30.mp4",true);
        }
    }
}
