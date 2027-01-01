using System.Windows;
using System.Windows.Controls;
using static System.Math;
namespace Studio;
public partial class Editor {
    async Task Test26(){
        File.WriteAllText("Test26.txt","");
        void Pass(bool ok,string msg){File.AppendAllText("Test26.txt",msg+(ok?" OK":" FEHLER")+"\n");if(!ok)throw new IOException(msg);}
        string file=Temp(".mp4");
        await Engine.Run("ffmpeg",["-nostdin","-v","error","-n","-i",SampleFiles[0],"-f","lavfi","-i","anoisesrc=color=pink:amplitude=0.15:sample_rate=48000:d=6","-f","lavfi","-i","anoisesrc=color=pink:amplitude=0.5:sample_rate=48000:d=6","-filter_complex","[2:a]volume='if(between(t,0.6,2.4)+between(t,3.8,4.7),1,0)':eval=frame[voice]","-map","0:v:0","-map","1:a:0","-map","[voice]","-metadata:s:a:1","handler_name=Mikrofon","-t","5.8","-c:v","copy","-c:a","aac",file],default);
        var media=await Engine.Probe(file);
        var p=await ReplayProject25(media);SetProject(p,null);
        Jump(1.6);Split(this,new());Jump(3.2);Split(this,new());
        Pass(Clips.Length==3&&Lanes.Length==3,"Dreiteiliges Replay mit gekoppeltem Mikrofon");
        var orig=state;
        var ui=new AudioDesk(this,state,SoundSources(),0);
        ui.Show();
        try{
            ui.SelectMode(4);ui.UpdateLayout();
            Pass(ui.Analyze.IsEnabled,"Gaming-Mix bereit");
            await ui.Scan();ui.UpdateLayout();
            Pass(ui.Apply.IsEnabled&&ui.Result!=null,"Mixentwurf "+ui.Status.Text);
            Pass(state==orig&&ui.Result!.Clips.All(c=>c.Level?.Fx?.Dip?.Length>0),"Ducking über beide Schnitte, Original erhalten");
            var duck=ui.Result!;
            Pass(duck.Lanes.All(l=>l.Level?.Fx is {Noise:1,Clarity:true})&&duck.Lanes.All(l=>l.Follow22.HasValue),"Sprachfilter und Zuordnung");
            Pass(Engine.Curve(duck.Clips[0].Level!.Fx!.Dip,1.58)==25&&Engine.Curve(duck.Clips[1].Level!.Fx!.Dip,1.62)==25&&Engine.Curve(duck.Clips[1].Level!.Fx!.Dip,3.1)==100,"Sanfte Absenkung ohne Lautstärkesprung");
            PictureAudio(ui,"Mix26.png");
            CommitAudio(duck,ui.Position);
            Pass(Clips[0].Level?.Fx?.Dip!=null,"Mix übernommen");
            Undo(this,new());Pass(state==orig,"Mix rückgängig");
            var saved=Temp(".svs");Engine.Save(duck,saved,false);duck=await Engine.Load(saved);
            Pass(duck.Clips.All(c=>c.Level?.Fx?.Dip?.Length>0),"Projekt mit Automation neu geladen");
            var live=await ScanMix(duck,null,default);
            var mp4=Temp(".mp4");await Engine.Render(duck,mp4,false,default);var rendered=await Engine.Probe(mp4);
            var encoded=await ScanMix(new([new(rendered,0,rendered.Duration)]),null,default);
            Pass(Abs(live.Integrated-encoded.Integrated)<.75&&live.Peak<=-1.85&&Abs(rendered.Duration-Engine.Length(duck))<.1,"Vorschau und MP4 "+live.Label+" / "+encoded.Label);
            ui.Volume26.SelectedIndex=0;
            Pass(ui.Result==null&&!ui.Apply.IsEnabled,"Veraltete Messung verworfen");
        }finally{ui.Close();}
        var titles=new[]{new Layer("Text","Der erste Angriff",.2,1.2,Style:new(),Row:new(60,1)),new Layer("Text","Der Bosskampf",2.4,1.2,Style:new(),Row:new(62,2)),new Layer("Text","Sieg!",4.45,1.05,Style:new(),Row:new(70,3))};
        var extra=orig with{Layers=[..orig.Lanes,..titles]};
        SetProject(extra,null);UpdateLayout();
        var sheet=new TrackDesk26(this,state,[3,4,5],1);
        sheet.Show();
        try{
            var row=(System.Windows.Controls.DockPanel)((Border)sheet.Rows.Children[2]).Child;
            var height=Controls(row).OfType<Slider>().Single();height.Value=104;
            Pass(sheet.Draft.Lanes[5].Row?.Height==104&&state.Lanes[5].Row?.Height==70,"Individuelle Höhe");
            var boxes=Controls(row).OfType<CheckBox>().ToArray();
            boxes[^1].IsChecked=true;boxes[^1].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Pass(sheet.Draft.Lanes[5].Locked,"Spur im Entwurf gesperrt");
            sheet.Execute26("reset");sheet.Close();
            sheet=new TrackDesk26(this,state,[3,4,5],1);sheet.Show();
            sheet.Execute26("pack");sheet.UpdateLayout();
            Pass(Abs(sheet.Draft.Lanes[5].At-2.6)<.001&&state==extra,"Lücken der Auswahl im Entwurf geschlossen");
            sheet.Execute26("link");sheet.Execute26("move");
            Pass(sheet.Draft.Lanes[5].Link!=null&&sheet.Draft.Lanes[3].Link==sheet.Draft.Lanes[5].Link&&Abs(sheet.Draft.Lanes[3].At-1)<.001,"Gruppe zur gelben Linie");
            sheet.UpdateLayout();Picture18(sheet,"Spuren26.png");
            sheet.Execute26("free");
            Pass(sheet.Draft.Lanes[5].Link==null,"Gruppe gelöst");
            AcceptTracks26(sheet.Draft);Undo(this,new());Pass(state==extra,"Spurzentrale rückgängig");
        }finally{sheet.Close();}
        var swap=Exchange26(extra.Lanes,3,5);
        Pass(swap[3].Value==titles[2].Value&&swap[3].At==titles[2].At&&swap[3].Row==titles[0].Row,"Spurtausch mit Position und Zeilenhöhe");
        Pass(DragRow26(3,new Point(20,ExtraTop(5)+6))&&drop26==5&&target26!=null,"Sichtbarer Zielrahmen");ClearTarget26();
        var protect=titles.ToArray();protect[1]=protect[1] with{Locked=true};
        try{Exchange26(protect,0,1);throw new Exception("Sperre fehlt");}catch(IOException){Pass(true,"Tausch auf gesperrte Spur blockiert");}
        try{Batch26.Arrange(protect,[0,1],"pack",0,6);throw new Exception("Sperre fehlt");}catch(IOException){Pass(true,"Gruppensperre");}
        try{Batch26.Arrange(extra.Lanes,[0],"move",.4,6);throw new Exception("Kopplung verloren");}catch(IOException){Pass(true,"Mikrofon vor Zeitversatz geschützt");}
        SetProject(new([]),null);
    }
}
