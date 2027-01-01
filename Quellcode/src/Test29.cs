using System.Windows;
using System.Windows.Media.Imaging;
using static System.Math;
namespace Studio;
public partial class Editor {
    async Task Test29(){
        File.WriteAllText("Test29.txt","");
        void Pass(bool ok,string name){File.AppendAllText("Test29.txt",name+(ok?" OK":" FEHLER")+"\n");if(!ok)throw new IOException(name);}
        var a=await Engine.Probe(SampleFiles[0]);var b=await Engine.Probe(SampleFiles[1]);
        if(command.Contains("--bilder29")){
            await Sheets29(a,b);return;
        }
        var p=new Project([new(a,0,4),new(b,0,4,Transition:4,Fade:1),new(a,0,4,Transition:51,Fade:.8,Blend:FxDesign.Default(0) with{Reverse=true})],1);
        SetProject(p,null);SwitchPage(3);UpdateLayout();
        Pass(JoinOpen29.IsVisible,"Übergangsstudio erreichbar");
        Pass(Engine.Transitions.Length==57&&Enumerable.Range(0,57).All(i=>Thumb29(i,0)!=null&&Thumb29(i,12)!=null&&Thumb29(i,23)!=null&&Info29(i).Length>0),"Alle 57 Bildserien und Erklärungen");
        var d=new JoinDesk29(this,p,1);d.Show();
        Clip next;
        try{
            await Task.Delay(350);
            Pass(d.Total29==9&&!d.Apply.IsEnabled&&d.Id29==4,"Ausgangsschnitt und Raster");
            d.Progress.Value=.46;Picture18(d,"Studio29.png");
            Pass(d.Screen.Source is BitmapSource {PixelWidth:512},"Scharfe Detailansicht");
            var first=(System.Windows.Controls.Button)d.Tiles.Children[2];
            PressButton(first);Pass(d.Id29==2&&d.Apply.IsEnabled,"Vorschaukachel wählen");
            PressButton(d.Next);Pass(d.Total29==9&&d.Prev.IsEnabled,"Blättern");
            d.Category.SelectedIndex=6;Pass(d.Total29==6,"Kategorie Effektstudio");
            d.Query.Text="Wabenfeld";Pass(d.Total29==1,"Suche");
            PressButton(d.Reset);
            Pass(Toggle29(54)&&Star29(54),"Favorit");
            d.Stars.IsChecked=true;d.Stars.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Pass(d.Total29==1,"Favoritenfilter");PressButton(d.Reset);
            d.Target.SelectedIndex=1;d.Duration.Value=19;
            Pass(d.Right==2&&d.Draft29()?.Blend?.Reverse==true,"Eigene Gestaltung bei Daueränderung");
            d.Pick29(0);Pass(d.Draft29() is {Transition:0,Blend:null}&&d.Apply.IsEnabled,"Harter Schnitt");
            d.Target.SelectedIndex=0;
            d.Pick29(2);var load=d.Preview29();d.Pick29(5);await load;
            Pass(d.Film29==0&&d.Id29==5,"Schneller Wechsel bricht Ladevorgang ab");
            d.Pick29(27);d.Duration.Value=30;
            await d.Preview29();Pass(d.Film29>=58,"Bewegte Vorschau 3D-Würfel");
            d.Progress.Value=.52;d.Category.SelectedIndex=4;Picture18(d,"Vorschau29.png");
            d.Pick29(1);await d.Preview29();Pass(d.Film29>=58,"Standardblende mit V1");
            d.Category.SelectedIndex=6;d.Pick29(54);d.Duration.Value=24;await d.Preview29();
            Pass(d.Film29>=52,"Effektstudio mit V1");next=d.Draft29()!;
            d.Width=960;d.Height=605;d.Progress.Value=.48;Picture18(d,"Klein29.png");
            Pass(d.Apply.IsVisible&&d.Apply.IsEnabled&&d.Screen.ActualHeight>32,"Kleines Fenster");
        }finally{d.Close();}
        Pass(state==p,"Schließen ohne Projektänderung");
        Accept29(1,next);
        Pass(Clips[1].Transition==54&&Abs(Engine.Fade(Clips,1,30)-.8)<.001&&Clips[0]==p.Clips[0]&&Clips[2]==p.Clips[2],"Nur gewählten Schnitt ändern");
        Undo(this,new());Pass(state==p,"Rückgängig");Redo(this,new());Pass(Clips[1]==next,"Wiederholen");
        string path=Temp(".svs");Engine.Save(p,path,false);Engine.Save(state,path,true);
        var saved=await Engine.Load(path);var backup=await Engine.Load(path+".bak");
        Pass(saved.Clips[1].Transition==54&&backup.Clips[1].Transition==4,"Speichern und Sicherung");
        foreach(var clips in new Clip[][]{[],[new(a,0,2)],[new(a,0,.15),new(b,0,1)]}){
            var x=new JoinDesk29(this,new Project(clips),1);x.Show();
            try{Pass(!x.Apply.IsEnabled&&!x.Try.IsEnabled,"Kein gültiger Schnitt mit "+clips.Length+" Clips");}finally{x.Close();}
        }
        var locked=new JoinDesk29(this,p with{Rows=new(LockVideo:true)},1);locked.Show();
        try{locked.Pick29(2);Pass(!locked.Apply.IsEnabled,"Gesperrte V1");}finally{locked.Close();}
        var vertical=p with{Format=3,Fps=60};
        var movie=await Frames29(vertical,1,vertical.Clips[1],default);
        Pass(movie.Count>=58&&movie[0].PixelHeight>movie[0].PixelWidth,"60 FPS und Hochformat");
        if(command.Contains("--demo29")){
            var show=new Project([new(a,0,3.8),new(b,0,4,Transition:4,Fade:1.2),new(a,0,4,Transition:27,Fade:1.4),new(b,0,4,Transition:54,Fade:1.4),new(a,0,4,Transition:1,Fade:1.4)],1);
            string file=Temp(".mp4");
            await Engine.Render(show,file,false,default,null,960,WriteTitle,WriteAsset,ArtStudio.Write);
            var media=await Engine.Probe(file);
            Pass(media.Width==1280&&Abs(media.Duration-Engine.Length(show))<.2&&!media.Audio,"MP4 mit vier Übergängen");
            File.Copy(file,"Demo29.mp4",true);
        }
    }
}
