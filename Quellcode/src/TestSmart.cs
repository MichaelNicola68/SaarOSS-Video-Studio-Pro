using System.Windows;
using System.Net;
using System.Net.Http;
using System.Text;
namespace Studio;
public partial class Editor {
    async Task TestSmart(){
        File.WriteAllText("SmartTest.txt","");
        void Pass(bool ok,string s){if(!ok)throw new IOException(s);File.AppendAllText("SmartTest.txt",s+" OK\n");}
        var a=await Engine.Probe(SampleFiles[0]);
        var p=new Project([new(a,0,2.1,Caption:"SaarOSS"),new(a,2.2,4.6,Transition:1,Fade:.4)],1,30,Captions:[new(.1,1,"Beispiel")]);
        var tools=await SmartTools.Locate(default);
        var film=await tools.Analyze(p,default);
        Pass(film.Count==1&&film.Detail>=0,"Rust-Analyse an V1");
        var ui=new SmartWindow(this,p,cache,null,null,true);
        ui.Show();
        try{
            await ui.PaintTest(tools,film);
            ui.UpdateLayout();Picture18(ui,"Smart-Pruefung.png");
            ui.EndTiming(true,566);Pass(ui.Eta.Text.Contains("09:26")&&ui.Eta.Text.StartsWith("Dauer"),"Dauer nach erstem Export");
            ui.BeginTiming(false);Pass(!ui.Eta.Text.Contains("09:26"),"Neuer Export entfernt vorige Dauer");
            ui.RunningTime(163,.32,false);Pass(ui.Eta.Text=="Noch ca. 05:47","Neue Restzeit nach 32 Prozent");
            ui.EndTiming(false,0);Pass(!ui.Eta.Text.Contains("05:47"),"Abbruch entfernt Restzeit");
            ui.BeginTiming(true);ui.RunningTime(3,.8,true);Pass(ui.Eta.Text.StartsWith("Zeitprobe"),"Zeitprobe bleibt getrennt");
            Pass(ui.Codec.SelectedIndex==0&&ui.Review.SelectedIndex==0&&ui.Budget.SelectedIndex==3&&ui.Rate.Text.Length>0,"Vorgaben und Analyse");
            ui.Shape.SelectedIndex=4;ui.Codec.SelectedIndex=1;ui.Budget.SelectedIndex=0;
            Pass(ui.Resolution.Text.Contains("5120")&&ui.Specs.Text.StartsWith("AV1"),"32:9 und AV1");
            ui.PageTest(1);ui.UpdateLayout();Picture18(ui,"LM-Pruefung.png");
            ui.PageTest(2);ui.UpdateLayout();Picture18(ui,"YT-Pruefung.png");
            Pass(SmartWindow.ReadableSize(2500000).EndsWith("MB"),"Größeneinheit bei kleinen Dateien");
            Pass(!ui.Upload.IsEnabled&&ui.Audience.SelectedIndex==0,"Keine automatische Freigabe");
            ui.Shape.SelectedIndex=0;ui.Codec.SelectedIndex=0;
        }finally{ui.Close();}
        var route=await tools.Detect(1,1280,720,30,default);
        foreach(var mode in new[]{0,1,2}){
            var job=new SmartJob(tools,(1280,720),1,8,mode,route,mode==0?3:0);
            string file=Temp(".mp4");
            await Direct(p,file,job,_=>{},default);
            var result=await Engine.Probe(file);
            Pass(result.Width==1280&&result.Height==720&&result.Audio==a.Audio&&Math.Abs(result.Duration-(mode==0?3:Engine.Length(p)))<.10&&
                (job.Score==null)==(mode==0)&&job.Compared==(mode==0?0:mode==1?(job.Frames+11)/12:job.Frames),
                $"Schnitt, Titel, Untertitel, Blende und Prüfung {mode} · {job.Frames} Bilder / {job.Compared} verglichen");
        }
        var cancel=new CancellationTokenSource();
        var stopped=Temp(".mp4");
        try{await Direct(p,stopped,new(tools,(1280,720),1,8,0,route),_=>cancel.Cancel(),cancel.Token);throw new IOException("Abbruch ignoriert");}
        catch(OperationCanceledException){Pass(!File.Exists(stopped),"Abbruch ohne Ausgabe");}
        var text=LocalPick.Prompt(p,film,(1280,720),30,null,"Testspiel",0,1,12);
        Pass(!text.Contains(a.Path)&&!text.Contains(Path.GetFileName(a.Path))&&!text.Contains("Beispiel"),"Technischer Prompt ohne Medienpfade, Ton und Untertitel");
        using var fake=new SmartTestHandler();
        using var client=new HttpClient(fake){BaseAddress=new Uri("http://127.0.0.1:1234/")};
        var pick=await LocalPick.Get("google/gemma-4-12b-qat",text,1280,default,client);
        var stamps=LocalPick.ChapterTimes("00:00  Titel\n00:15  Szenen\n00:40  Abspann",60);
        Pass(LocalPick.Parse(SmartTestHandler.Pick,1280,stamps).Chapters.EndsWith("00:40  Ende"),"Zeitstempel bei KI-Kapitelvorschlägen erhalten");
        Pass(pick.K==1&&pick.Q==1&&pick.Rate==15,"Simulierte LM-Studio-Abfrage und strukturierte Auswahl");
        try{LocalPick.Parse(SmartTestHandler.Pick.Replace("HEVC","H.264"),5120);throw new Exception("Ungültige Breite erlaubt");}catch(IOException){Pass(true,"Unzulässige Empfehlung abgewiesen");}
        Pass(YouTubeClient.ParseReturn("GET /?code=ok&state=id HTTP/1.1","id")=="ok"&&YouTubeClient.ParseReturn("GET /?code=ok&state=no HTTP/1.1","id")==null,"Anmeldung mit passender Sitzungskennung");
        Pass(!YouTubeClient.Allowed(new Uri("https://example.net/upload/youtube/v3/videos?upload_id=test"))&&!YouTubeClient.Allowed(new Uri("http://www.googleapis.com/upload/youtube/v3/videos?upload_id=test")),"Fremde Uploadziele abgewiesen");
        using var stream=new MemoryStream(new byte[8*1024*1024+57]);
        var id=await YouTubeClient.Send("dummy",stream,"Test","Beschreibung",false,new Progress<double>(),default,client);
        Pass(id=="Simuliert01"&&fake.Bytes==stream.Length&&fake.Chunks==2,"Simulierter privater Upload in zwei Blöcken");
        Pass(!YouTubeClient.Valid("", "a")&&!YouTubeClient.Valid("Titel",new string('ä',2800)),"Metadatenlimits");
    }
}
public partial class SmartWindow{
    internal async Task PaintTest(SmartTools pair,SmartFilm result){
        tools=pair;film=result;Refresh(true);await Detect(default);
        StatusLine.Text="Bereit. Einstellungen prüfen oder die ersten drei Sekunden testen.";
    }
    internal void PageTest(int n)=>Page(n);
}
internal sealed class SmartTestHandler:HttpMessageHandler{
    internal int Chunks;internal long Bytes;
    internal const string Pick="""{"codec":"HEVC","profil":"Gaming","bitrate":15,"titel":"Test","beschreibung":"Test #Gaming","grund":"Test.","kapitel":["Los","Spiel","Ende"]}""";
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
        HttpResponseMessage Reply(string s)=>new(HttpStatusCode.OK){Content=new StringContent(s)};
        if(req.RequestUri!.AbsolutePath=="/api/v1/models")
          return Reply("""{"models":[{"type":"llm","loaded_instances":[{"id":"google/gemma-4-12b-qat"}]},{"type":"llm","loaded_instances":[]}]}""");
        if(req.RequestUri.AbsolutePath=="/v1/chat/completions"){
            if(!(await req.Content!.ReadAsStringAsync(ct)).Contains("json_schema"))throw new IOException("Schema fehlt");
            return Reply(JsonSerializer.Serialize(new{choices=new[]{new{message=new{content=Pick}}}}));
        }
        if(req.Method==HttpMethod.Post){
            var content=await req.Content!.ReadAsStringAsync(ct);
            if(!content.Contains("\"privacyStatus\":\"private\"")||!req.RequestUri.Query.Contains("notifySubscribers=false"))throw new IOException("Privatstatus fehlt");
            var r=Reply("{}");r.Headers.Location=new Uri("https://www.googleapis.com/upload/youtube/v3/videos?upload_id=abc");return r;
        }
        var bytes=await req.Content!.ReadAsByteArrayAsync(ct);
        if(req.Content.Headers.ContentRange?.From!=Bytes)throw new IOException("Ungültiger Block");
        Bytes+=bytes.Length;
        if(++Chunks==1){var r=new HttpResponseMessage((HttpStatusCode)308);r.Headers.TryAddWithoutValidation("Range",$"bytes=0-{Bytes-1}");return r;}
        return Reply("""{"id":"Simuliert01","status":{"privacyStatus":"private"}}""");
    }
}
