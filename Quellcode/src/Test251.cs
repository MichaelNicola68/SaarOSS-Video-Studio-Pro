namespace Studio;
public partial class Editor{
    async Task Test251(){
        File.WriteAllText("Test251.txt","");
        void Pass(bool ok,string name){
            File.AppendAllText("Test251.txt",name+(ok?" OK":" FEHLER")+"\n");if(!ok)throw new IOException(name);
        }
        await Init251();
        Pass(check251!=null&&pc251!=null,"Startprüfung "+Status.Text);
        var pc=pc251!;var probe=check251!;
        Pass(pc.Memory>1&&pc.Threads>0,pc.Processor+" "+pc.Screen+" "+pc.Memory+" GB "+string.Join(", ",pc.Cards.Select(a=>a.Name)));
        Pass(probe.H264.Length>0&&probe.Hevc.Length>0,string.Join(", ",probe.H264)+" / "+string.Join(", ",probe.Hevc));
        Pass(Probe251.Pick(["h264_amf","libx264"],1)=="h264_amf"&&Probe251.Pick(["h264_qsv","libx264"],4)=="libx264","Wechsel ohne gespeicherte GPU");
        Pass(Eta251(.25,10).Contains("00:00:30")&&Eta251(0,0)=="","Restzeit");
        using var meter=new Load251();string current=meter.Read();
        var w=new HardwareDesk251(this,pc,probe,cache,()=>current,0,0);
        w.Show();
        try{
            w.Profile.SelectedIndex=4;w.Preference.SelectedIndex=2;
            Pass(w.Limit.IsEnabled&&w.Preference.IsEnabled,"Manuelle Auswahl");
            w.Profile.SelectedIndex=0;
            await w.Benchmark();
            current=meter.Read();w.Live.Text=current;w.UpdateLayout();
            Pass(w.Bar.Value==1,w.Result.Text+"   "+current);Picture18(w,"Hardware251.png");
        }finally{w.Close();}
        var original=Setup25;
        Commit25(original with{Profile251=4,Preferred251=4,Ceiling251=960});
        Apply251();
        var settings=Options25.Read(SettingsFile25,out _);
        Pass(settings.Preferred251==4&&settings.Ceiling251==960&&settings.Profile251==4,"Profil wieder eingelesen");
        var sample=await Engine.Probe(SampleFiles[0]);
        var file=Temp(".mp4");
        var project=new Project([new Clip(sample,0,1.2)]);
        await Engine.Render(project,file,false,default);Pass((await Engine.Probe(file)).Codec=="h264","MP4 über "+Engine.Name251(false));
        var proxy=Temp(".mp4");
        Pass((await Engine.Proxy(sample,proxy,default)).Width>0,"Proxy auf zweitem Encoder");
        var path=Temp(".mp4");
        await Engine.Render(project with{Mbit=10},path,false,default);
        Pass((await Engine.Probe(path)).Duration>1,"Export mit Bitrate");
        if(Engine.Route251?.Hevc=="libx265"){
            var replay=new Replay24(new CaptureSource("Test","Muster",new(0,0,640,360)),cache,4,30,new(){Width=1920});
            try{
                replay.Start(null);
                for(int i=0;i<130&&replay.Available<2&&replay.Error==null;i++)await Task.Delay(100);
                Pass(replay.Available>=2&&replay.Error==null,"CPU-Puffer "+replay.Error);
                var clip=await replay.Save();
                Pass(clip.Codec=="hevc"&&clip.Duration>1,"Replay auf CPU");
            }finally{await replay.Stop();}
        }
        foreach(string encoder in new[]{"h264_qsv","h264_amf","libx264"}){
            var route=probe.Initial with{H264=encoder,Cuvid264=false,Soft264=true};
            var mapped=Engine.Encode251(["-c:v","h264_nvenc","-preset","p5","-cq","18","-b:v","0","x.mp4"],route);
            Pass(mapped.Contains(encoder)&&!mapped.Contains("-cq")&&!mapped.Contains("p5")&&route.Decoder("h264",true)=="","Parameter "+encoder);
        }
        Commit25(original);Apply251();
        Pass(Setup25==original&&Clips.Length==0,"Projekte unverändert");
    }
}
