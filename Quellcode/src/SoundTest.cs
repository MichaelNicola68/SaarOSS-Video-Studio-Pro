using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NAudio.Wave;
using static System.Math;
namespace Studio;
public partial class Editor {
    static void Picture18(Window win,string filename){
        win.UpdateLayout();var root=(FrameworkElement)win.Content;
        int w=(int)root.ActualWidth+36,h=(int)root.ActualHeight+36;
        var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(win.Background,null,new Rect(0,0,w,h));
            dc.DrawRectangle(new VisualBrush(root),null,new Rect(18,18,w-36,h-36));
        }
        target.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));using var outFile=File.Create(filename);encoder.Save(outFile);
    }
    async Task TestSound18(){
        File.WriteAllText("Tontest.txt","");
        void Pass(bool ok,string text){if(!ok)throw new IOException(text);File.AppendAllText("Tontest.txt",text+" OK\n");}
        var m=await Engine.Probe(SampleFiles[0]);
        var file=Temp(".wav");
        using(var wave=new WaveFileWriter(file,new WaveFormat(48000,16,1))){
            for(int j=0;j<48000*3;j++)wave.WriteSample((float)(.135*Sin(2*PI*1000*j/48000d)));
        }
        var audio=await Engine.AudioSource(file,default);
        var source=new Layer("Audio",file,0,3,Input:audio,Alias:"Kommentar");
        var p=new Project([new(m,0,1.8),new(m,1,2.7,Transition:51,Fade:.4)],1,Layers:[source]);
        SetProject(p,null);
        var room=new SoundRoom(this,p,.2,false,cache);
        room.Show();await room.Ready;
        Pass(room.Selected!=null&&room.Accept.IsEnabled,"Bibliothek bereit "+room.Status.Text);
        foreach(var cue in SoundBank.Stock){
            await room.SelectSound(cue);
            var samples=await SoundRoom.Envelope(room.Selected!,default);
            Pass(samples.Max() is >.22f and <.9f&&samples.Length==208,"Geräusch "+cue.Name);
        }
        await room.SelectSound(SoundBank.Stock[6]);
        Picture18(room,"Sounds.png");
        var impact=room.Selected!;
        await room.AddFiles([file,file],default);await room.Ready;
        Pass(room.Items.Children.Count==1&&room.Selected?.Path==file,"Lokale Datei verknüpfen, Duplikat überspringen");
        room.Close();
        var again=new SoundRoom(this,p,.2,false,cache);again.Show();again.Groups.SelectedIndex=5;await again.Ready;
        Pass(again.Selected?.Path==file&&again.Selected.Duration>=2.99,"Bibliothek nach erneutem Öffnen");again.Close();
        InsertSound(impact,"Druckwelle",2.5,72);
        Pass(Lanes.Length==2&&Lanes[1].Gain==72&&Abs(Lanes[1].At-2.5)<.001&&Abs(Lanes[1].End-Duration)<.001,"Position, Lautstärke und Ende");
        Undo(this,new());Pass(Lanes.Length==1&&File.Exists(impact.Path),"Rückgängig erhält Quelle");
        var dialog=new AudioDesk(this,state,SoundSources(),.1);dialog.Show();
        dialog.Aim.SelectedIndex=0;dialog.Preset.SelectedIndex=1;dialog.Solo.IsChecked=true;
        Pass(dialog.Apply.IsEnabled&&dialog.Result!.Lanes[0].Level?.Fx?.Eq?.Presence==3,"Direkter Klangentwurf und Solo");
        dialog.Noise.SelectedIndex=1;dialog.Voice.IsChecked=true;dialog.Aim.SelectedIndex=1;
        await dialog.Scan();dialog.UpdateLayout();
        Pass(dialog.Result!=null&&dialog.AB.IsEnabled&&dialog.Result.Lanes[0].Level!.Fx!.Clarity,"Analyse mit Rauschminderung und Stimme "+dialog.Status.Text);
        PictureAudio(dialog,"Audiostudio.png");
        dialog.Preset.SelectedIndex=2;Pass(dialog.Result==null&&!dialog.Apply.IsEnabled,"Veraltete Messung verworfen");
        dialog.Close();
        var track=SoundSources().Single();
        var eq=track.Apply(p,new SoundProfile(Eq:new Equalizer(Mid:6)));
        var dry=await ScanMix(p,null,default);var wet=await ScanMix(eq,null,default);
        Pass(Abs(wet.Integrated-dry.Integrated-6)<.5,"EQ 1 kHz um 6 dB   "+dry.Label+" / "+wet.Label);
        var path=Temp(".svs");Engine.Save(eq,path,false);Engine.Save(eq,path,true);
        var restored=await Engine.Load(path+".bak");
        Pass(restored.Version==14&&restored.Lanes[0].Level?.Fx?.Eq?.Mid==6,"Projektformat 14 und Sicherung");
        try{Engine.Treatment(new SoundProfile(Eq:new Equalizer(13)),0);throw new Exception("EQ-Limit fehlt");}catch(IOException){}
        string outFile=Temp(".mp4");await Engine.Render(restored,outFile,false,default);
        var media=await Engine.Probe(outFile);
        var actual=await ScanMix(new([new(media,0,media.Duration)]),null,default);
        Pass(media.Audio&&Abs(actual.Integrated-wet.Integrated)<.75,"AAC-Export vs. Mixer   "+actual.Label);
        var booth=new SoundRoom(this,p,1.15,true,cache,true);
        booth.Show();await booth.Ready;
        Pass(booth.Picture.Source!=null,"Stummes V1-Startbild");
        var dev=new SoundDevice("Test","Stummer Testeingang",false,true);
        var canceled=booth.Record(dev,3);await Task.Delay(320);PressButton(booth.ExitBtn);await canceled;
        Pass(booth.Selected==null&&booth.IsVisible,"Abbruch im Vorlauf ohne Mikrofon");
        var partialTake=booth.Record(dev,0);
        for(int i=0;i<120&&!booth.Action.Content.ToString()!.Contains("Stoppen");i++)await Task.Delay(50);
        await Task.Delay(350);
        PressButton(booth.Action);await partialTake;
        Pass(booth.Selected is {} shortTake&&shortTake.Duration is >.15 and <1.7,"Manuell gestoppter Kommentar");
        await booth.Record(dev,0);
        Pass(booth.Selected is {} take&&Abs(take.Duration-(Duration-1.15))<.15&&File.Exists(take.Path),"WAV-Testeingang über Blende bis Projektende "+booth.Status.Text);
        InsertSound(booth.Selected!,"Testkommentar",1.15,100);booth.Close();
        Pass(Lanes.Length==2&&Abs(Lanes[1].At-1.15)<.0001,"Kommentar als zusätzliche Spur");
        foreach(var name in new[]{"Kommentare","Geräusche"}){
            var dir=Path.Combine(cache,name);
            if(!Directory.Exists(dir))continue;
            foreach(var f in Directory.GetFiles(dir,"*.wav"))Engine.Clean(f);
            if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
        }
    }
}
