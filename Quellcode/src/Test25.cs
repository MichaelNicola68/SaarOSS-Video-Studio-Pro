using System.Windows;
namespace Studio;
public partial class Editor {
    async Task Test25(){
        File.WriteAllText("Test25.txt","");
        void Pass(bool ok,string name){
            if(!ok)throw new IOException(name);
            File.AppendAllText("Test25.txt",name+" OK\n");
        }
        Pass(Testing&&SettingsFile25.StartsWith(cache)&&Setup25.Seconds==60&&Setup25.Rate==30&&Setup25.Hardware,"Isolierte Standardwerte");
        var settings=new SettingsDesk25(this);
        settings.Show();
        try{
            await Task.Delay(150);
            Pass(settings.Drives.Children.Count>=1&&Options25.Free(cache[..3])>0,"Freier Speicher am Laufwerk");
            Picture18(settings,"Einstellungen25.png");
            PressButton(settings.SystemPage);settings.UpdateLayout();
            Pass(settings.Decoder.IsVisible&&settings.History.IsVisible,"Leistung und Verlauf");
            Picture18(settings,"Leistung25.png");
            PressButton(settings.Keys);settings.UpdateLayout();
            Pass(settings.SaveKey.IsVisible&&settings.StopKey.IsVisible,"Tasten und Replay");
            Picture18(settings,"Tasten25.png");
            settings.SaveKey.SelectedIndex=9;PressButton(settings.Apply);
            Pass(!File.Exists(SettingsFile25)&&settings.Info.Text.Contains("verschiedene"),"Tastenkonflikt abgefangen");
            settings.Width=700;settings.Height=485;settings.UpdateLayout();
            Pass(settings.Apply.IsVisible,"Kleines Einstellungsfenster");
        }finally{settings.Close();}
        var o=new Options25{Recording=cache,Cache=cache,Project=cache,Export=cache,Seconds=300,Rate=60,Width=1920,Mbit=35,Hardware=false,SaveKey=6,StopKey=7,WarnGB=1};
        Options25.Writable(cache);
        Commit25(o);
        var read=Options25.Read(SettingsFile25,out var message);
        Pass(read==o&&read.ReplayFolder==cache&&message==""&&Options25.StartPath(read.Recording)==cache,"Ordner und Werte gespeichert");
        var av=new Clip(new Source("demo",3,5120,1440,"av1",false),0,3);
        Pass(!Engine.PreviewInput222(av,true).Contains("-hwaccel"),"AV1 Standarddecoder");
        var hevc=av with{Media=av.Media with{Codec="hevc"}};
        Pass(!Engine.PreviewInput222(hevc,true).Contains("hevc_cuvid"),"HEVC Standarddecoder");
        var desk=new ReplayDesk24(this,true);
        desk.Show();
        try{
            await Task.Delay(120);desk.UpdateLayout();
            Pass(desk.Duration.SelectedIndex==4&&desk.Rate.SelectedIndex==1&&!desk.Quality.IsEnabled&&desk.Hotkeys.Text.Contains("F6")&&desk.Listen.IsChecked!=true,"5 Minuten, 60 FPS, CBR, Mikrofon aus");
            desk.Bitrate.SelectedIndex=0;
            Pass(desk.Quality.IsEnabled,"CQ umschaltbar");
            desk.Bitrate.SelectedIndex=3;
            Picture18(desk,"Replay25.png");
            desk.Folder.Text=cache;desk.Bitrate.SelectedIndex=4;PressButton(desk.Remember);
            Pass(Options25.Read(SettingsFile25,out _).Mbit==50&&desk.Info.Text.Contains("Gespeichert"),"Merken ohne Aufnahme");
            Commit25(o);
        }finally{desk.Close();}
        Commit25(o with{Cq=18});File.WriteAllText(SettingsFile25,"{");
        Pass(Options25.Read(SettingsFile25,out message)==o&&message.Contains("Sicherung"),"Einstellungen aus Sicherung wiederhergestellt");
        Commit25(new());Pass(Engine.PreviewInput222(av,true).Contains("-hwaccel"),"GPU wieder aktiv");
        Pass(Replay24.Recommended(300,100,2)>Replay24.Recommended(120,65,1),"Platzbedarf mit Reserve");
        using(var audio=new RingSound24(new SoundDevice("s","System",true,true),new TakeClock(),300)){
            var mark=new byte[192000];mark[^1]=77;
            audio.Write(mark,mark.Length,321);
            string wave=Temp(".wav");audio.Extract(wave,21,300);
            using var input=new NAudio.Wave.WaveFileReader(wave);
            input.Position=input.Length-4;
            var end=new byte[4];
            Pass(input.TotalTime.TotalSeconds==300&&input.Read(end,0,4)==4&&end[3]==77,"Fünf Minuten Ton nach Pufferumlauf");
        }
        var screen=new CaptureSource("Test","Test",new(0,0,2560,1440));
        var replay=new Replay24(screen,cache,4,30,o with{Width=1920});
        try{
            replay.Start(new SoundDevice("s","System",true,true),new SoundDevice("m","Mikro",false,true));
            for(int i=0;i<140&&(replay.Available<4||!replay.Metrics.Contains("Mbit/s"))&&replay.Error==null;i++)await Task.Delay(100);
            Pass(replay.Available>=4&&replay.Metrics.Contains("Mbit/s"),"NVENC und Leistungsanzeige "+replay.Error);
            var clip=await replay.Save();
            Pass(clip.Tracks22==2&&clip.Width==1920&&clip.Height==1080,"Getrennte AAC-Spuren und verkleinerte HEVC-Ausgabe");
            var p=await ReplayProject25(clip);
            Pass(p.Lanes.Length==1&&p.Lanes[0].Alias=="Mikrofon"&&p.Lanes[0].Input?.Stream22==1&&p.Lanes[0].Follow22==p.Clips[0].AudioId22,"Mikrofonspur an Video gekoppelt");
            var fn=Temp(".svs");Engine.Save(p,fn,false);
            var saved=await Engine.Load(fn);Pass(saved.Lanes[0].Input?.Stream22==1,"Projekt mit zweiter Spur neu geladen");
            var dest=Temp(".mp4");await Engine.Render(saved,dest,false,default);Pass((await Engine.Probe(dest)).Audio,"MP4-Testexport mit Audiomix");
        }finally{await replay.Stop();}
        Pass(!Directory.Exists(replay.Cache),"Replay-Puffer bereinigt");
        var voice=new Replay24(screen,cache,4,30,new Options25{Cq=18});
        try{
            voice.Start(null,new SoundDevice("m","Mikro",false,true));await Task.Delay(2800);
            var single=await voice.Save();
            Pass(single.Tracks22==1&&(await Labels22(single,default))[0]=="Mikrofon","Nur Mikrofon mit CQ");
        }finally{await voice.Stop();}
    }
}
