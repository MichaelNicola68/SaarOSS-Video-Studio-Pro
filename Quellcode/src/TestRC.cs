namespace Studio;
public partial class Editor {
    async Task TestRC(){
        File.WriteAllText("RC1.txt","");
        void Pass(bool ok,string s){if(!ok)throw new IOException(s);File.AppendAllText("RC1.txt",s+" OK\n");}
        if(command.Contains("--dauerRC")){
            var large=new Replay24(new("Test","Ultrawide",new(0,0,5120,1440)),cache,60,30);
            try{
                large.Start(new SoundDevice("s","System",true,true),new SoundDevice("m","Mikro",false,true));
                for(int i=0;i<960&&large.Available<60&&large.Error==null;i++)await Task.Delay(100);
                Pass(large.Available>=60&&large.Error==null,"60 Sekunden Puffer gefüllt "+large.Error);
                await Task.Delay(6300);
                var t=System.Diagnostics.Stopwatch.StartNew();
                var saved=await large.Save();
                Pass(saved.Width==5120&&saved.Height==1440&&saved.Tracks22==2&&saved.Rate22>29.9&&saved.Duration>57.9&&saved.Duration<60.2,"5120 × 1440, HEVC, 30 fps, zwei Tonspuren, Länge "+saved.Duration.ToString("F2")+" s, Speicherdauer "+t.Elapsed.TotalSeconds.ToString("F2")+" s");
                await large.Stop();
                Pass(!Directory.Exists(large.Cache)&&File.Exists(saved.Path),"Nach Stopp Puffer entfernt und MP4 vorhanden");
                await Engine.Run("ffmpeg",["-nostdin","-v","error","-xerror",..Engine.Input(new(saved,0,saved.Duration)),"-map","0:v","-map","0:a","-f","null","-"],default);
                Pass(true,"Video und beide Audiospuren vollständig dekodiert");
                return;
            }finally{if(Directory.Exists(large.Cache))await large.Stop();}
        }
        var sample=await Engine.Probe(SampleFiles[0]);
        Project p=new([new Clip(sample,0,3)],Master:87);
        string file=Path.Combine(cache,"Polarlicht.svs");
        Engine.Save(p,file,false);
        SetProject(p,file);Changed();
        Pass(DelayRC(0)==900&&DelayRC(4800)==200&&DelayRC(6000)==1,"Sicherungsfrist bei laufender Bearbeitung");
        await BackupRC(true);
        var path=RecoveryPathRC;
        Pass((await Engine.Load(path)).Master==87&&PointsRC().Count==2,"Erste Sicherung und Version");
        state=p with{Master=73};Changed();await BackupRC(true);
        Pass((await Engine.Load(path)).Master==73&&(await Engine.Load(path+".bak")).Master==87&&PointsRC().Count==3,"Zwei Generationen und Intervall");
        for(int i=0;i<22;i++)Archive16(true);
        Pass(PointsRC().Count==22,"20 Verlaufskopien und zwei Sitzungsstände");
        var desk=new RecoveryDeskRC(this,PointsRC());
        desk.Show();
        try{
            desk.Search.Text="nicht vorhanden";Pass(!desk.Open.IsEnabled,"Kein falscher Treffer");
            desk.Search.Text="Polarlicht";Pass(desk.Entries.Items.Count==20&&desk.Open.IsEnabled,"Projektfilter");
            desk.Search.Text="";desk.UpdateLayout();Picture18(desk,"SicherungRC.png");
        }finally{desk.Close();}
        state=p with{Master=64};Changed();
        var pending=BackupRC(true);SetProject(p,null);await pending;
        Pass((await Engine.Load(path)).Master==73,"Keine veraltete Sicherung nach Reiterwechsel");
        File.WriteAllText(path,"{");
        var pair=PreserveRC(path,Path.Combine(cache,"Sitzung-Test.svs"));
        var result=await ReadRC(pair,default);
        Pass(result.index==1&&result.data.Master==87&&pair.All(File.Exists),"Defekte Sitzung bewahrt und Vorgänger geladen");
        await RecoverRC(pair);
        Pass(current21==1&&dirty&&projectPath==null&&tabs21[0]?.Data==p&&state.Master==87,"Kopie in neuem Reiter");
        await Swap21(0,null,false,default);
        Pass(state==p&&(await Engine.Load(file)).Master==87,"Original erhalten");
        var source=new CaptureSource("Test","Muster",new(0,0,1280,720));
        var ring=new Replay24(source,cache,4,30);
        try{
            ring.Start(null);
            for(int i=0;i<180&&ring.Available<4&&ring.Error==null;i++)await Task.Delay(100);
            Pass(ring.Available>=4&&ring.Error==null,"Videopuffer");
            var a=ring.Save();
            bool blocked=false;
            try{await ring.Save();}catch(IOException){blocked=true;}
            var first=await a;
            Pass(blocked&&File.Exists(first.Path),"Paralleles Speichern abgefangen");
            await Task.Delay(4700);
            var second=await ring.Save();
            Pass(second.Duration>1.8&&second.Duration<=4.2&&second.Path!=first.Path&&!Directory.GetFiles(ring.Cache,"fix*").Any(),"Ringumlauf und erneutes Speichern ohne Segmentkopien");
            await Engine.Run("ffmpeg",["-nostdin","-v","error","-xerror","-i",second.Path,"-f","null","-"],default);
            Pass(File.Exists(first.Path),"Beide MP4 erhalten und letzte Datei decodiert");
        }finally{await ring.Stop();}
        Pass(!Directory.Exists(ring.Cache),"Nur temporären Puffer entfernt");
    }
}
