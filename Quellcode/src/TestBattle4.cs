using System.Windows;
using System.Net.Http;
namespace Studio;

public partial class Editor {
    sealed class LocalMock4:HttpMessageHandler {
        internal int Images;
        internal bool Invalid;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
            var uri=req.RequestUri!;
            if(uri.Host!="127.0.0.1"||uri.Port!=1234||uri.Scheme!="http")throw new IOException("Ziel");
            if(uri.AbsolutePath=="/api/v1/models"&&req.Method==HttpMethod.Get)
                return new(){Content=new StringContent("""{"models":[{"type":"llm","loaded_instances":[{"id":"google/gemma-4-12b-qat"}]}]}""")};
            string payload=await req.Content!.ReadAsStringAsync(ct);
            if(uri.AbsolutePath!="/v1/chat/completions"||!payload.Contains("data:image/jpeg;base64,")||payload.Contains(".mp4")||
                payload.Contains("file:")||payload.Contains("audio")||!payload.Contains("google/gemma-4-12b-qat"))throw new IOException("Anfrage");
            Images++;
            string label=Invalid?"befehl":"kampf";
            return new(){Content=new StringContent(JsonSerializer.Serialize(new{choices=new[]{new{message=new{content=JsonSerializer.Serialize(new{szene=label})}}}}))};
        }
    }
    async Task TestBattle4(){
        File.WriteAllText("BattleTest.txt","");
        void Pass(bool ok,string s){if(!ok)throw new IOException(s);File.AppendAllText("BattleTest.txt",s+" OK\n");}
        var m=new Source("Beispiel – Battlefield 6.mp4",1100,5120,1440,"hevc",true){Rate22=60,Tracks22=1};
        var raw=GuideCut.Original(m);var old=state;
        var scene=new Battle4([new(20,99,"Rangaufstieg"),new(36,80,"Beschuss"),new(61,74,"Punkteanzeige"),new(112,60,"Abschusssymbol")],
            [new(90,100)],true);
        var all=scene.Cut(115,60,180,0,10,5);
        Pass(all.Length==3&&all[0]==new Range4(570,2490)&&all[^1].B==6900,"Verbinden, Chronologie und Aufnahmeende");
        Pass(scene.Cut(115,60,180,0,25,25).All(x=>x.B<=2700||x.A>=3000),"Wartezeit bildet Schnittgrenze");
        Pass(scene.Cut(115,60,180,60,10,5)[0].A==3600,"Vorlauf greift nicht ins Intro");
        Pass(scene.Cut(115,60,180,115,10,5).Length==0,"Leere Auswahl");
        Pass(scene.Cut(115,60,180,0,0,0)[0].B-scene.Cut(115,60,180,0,0,0)[0].A==60,"Eine Sekunde Ereigniskern");
        var random=new Random(412);
        var demo=new Battle4(Enumerable.Range(0,43).Select(i=>new Sight4(18+i*24+random.Next(16),random.Next(20,110),
            new[]{"Punkteanzeige","Beschuss","Abschusssymbol","Rangaufstieg","Spielton"}[i%5])).ToArray(),[new(202,225),new(900,958)],true);
        foreach(int fps in new[]{30,60})foreach(int limit in new[]{60,180,300,600})foreach(int pre in new[]{0,3,15,60})foreach(int post in new[]{0,8,60}){
            var cuts=demo.Cut(m.Duration,fps,limit,30,pre,post);
            if(cuts.Length==0||cuts.Sum(x=>x.B-x.A)>fps*limit||cuts.Any(x=>x.A<30*fps||x.B>m.Duration*fps||x.B<=x.A||
                demo.Pauses.Any(r=>r.A*fps/2<x.B&&r.B*fps/2>x.A))||cuts.Zip(cuts.Skip(1)).Any(x=>x.First.B>=x.Second.A))throw new IOException("Schnittgrenzen");
        }
        Pass(true,"96 Kombinationen aus FPS, Zeitlimits und Randzeiten");
        var dark=Battle4.Read(new byte[Battle4.Bytes],32d/9,new byte[3600]);
        Pass(Battle4.Detect(Enumerable.Repeat(dark with{Move=80},30).ToArray(),[]).Shots.Length==0,"Laufen allein ergibt kein Gefecht");
        var views=Enumerable.Repeat(dark with{Squad=40,State=80,Move=40},80).ToArray();
        for(int i=10;i<14;i++)views[i]=views[i] with{Title=6};
        for(int i=30;i<34;i++)views[i]=views[i] with{Digits=38,Badge=70};
        for(int i=45;i<65;i++)views[i]=views[i] with{Squad=0,Down=240};
        var silent=Battle4.Detect(views,[]);
        Pass(!silent.Audio&&silent.Shots.Length==2&&silent.Shots[0].Reason.StartsWith("Rang")&&silent.Shots[1].Reason.StartsWith("Abschuss")&&silent.Pauses.Length==1,"Rang, Symbol und Wiederbelebung ohne Ton");
        var pulse=new byte[16000];
        for(int i=320;i<640;i+=2)pulse[i+1]=(byte)(i%4==0?100:156);
        var sound=Battle4.Listen(pulse);
        Pass(sound.Attack>.5&&Battle4.Listen(new byte[16000]).Level==0,"Tonimpuls und Stille");
        var noise=new Sound4[views.Length];noise[70]=noise[72]=sound;
        Pass(Battle4.Detect(views,noise).Shots.Length>silent.Shots.Length,"Akustische Hinweise ergänzen das Bild");
        using var cancel=new CancellationTokenSource();cancel.Cancel();
        try{await BattlePipe4.Scan(raw,true,null,cancel.Token);throw new IOException("Abbruch");}catch(OperationCanceledException){Pass(true,"Abbruch vor dem Lesen");}
        var test=await Engine.Probe(SampleFiles[0]);
        var file=GuideCut.Original(test);
        var measured=await BattlePipe4.Scan(file,true,null,default);
        Pass(measured.battle.Audio==test.Audio,"FFmpeg-Bild und erste Tonspur");
        var snap=await BattlePipe4.Snapshot(file.Clips[0],.5,default);
        Pass(snap[0]==255&&snap[1]==216,"JPEG im Arbeitsspeicher");
        var mock=new LocalMock4();
        using var client=new HttpClient(mock){BaseAddress=LocalPick.Local.BaseAddress};
        var vote=await Gemma4.Rate(demo,(_,_)=>Task.FromResult(snap),0,_=>{},default,client);
        Pass(mock.Images==6&&vote.Shots.Count(x=>x.Bonus==18)==6&&demo.Shots.All(x=>x.Bonus==0),"LM-Studio-Test mit simulierten Antworten, begrenzt und reversibel");
        mock.Invalid=true;
        try{await Gemma4.Rate(demo,(_,_)=>Task.FromResult(snap),0,_=>{},default,client);throw new IOException("Ungültige Antwort");}
        catch(InvalidDataException){Pass(demo.Shots.All(x=>x.Bonus==0),"Fremde Kategorien verworfen");}
        var ui=new Guided(this,m,raw){ShowActivated=false};ui.Show();
        try{
            ui.Choose(m);ui.ShowStep(1);Picture18(ui,"Kampf2.png");
            Pass(ui.BFOptions.IsVisible&&ui.UseSound.IsEnabled&&ui.BattleMode.IsChecked==true,"Optionen für Battlefield 6");
            ui.BattleResult(demo,[]);
            ui.UpdateLayout();Picture18(ui,"Kampf4.png");
            Pass(ui.StyleChoice.SelectedIndex==2&&ui.Draft!=null&&ui.Go.IsEnabled&&ui.Before.SelectedIndex==15&&ui.After.SelectedIndex==8,"15 s Vorlauf, 8 s Nachlauf, Entwurf bereit");
            var first=ui.Draft!;ui.Before.SelectedIndex=5;ui.After.SelectedIndex=2;
            Pass(ui.Draft!=null&&!first.Clips.SequenceEqual(ui.Draft.Clips)&&Engine.Length(ui.Draft)<=600.001,"Sofortige Neuberechnung");
            ui.StyleChoice.SelectedIndex=0;
            Pass(!ui.BattleTools.IsVisible&&ui.Draft==null,"Bisherige Auswahl verfügbar");
            ui.ShowStep(0);ui.Choose(test with{Audio=false});ui.ShowStep(1);ui.Profile.SelectedIndex=2;
            Pass(!ui.UseSound.IsEnabled&&ui.Draft==null&&ui.StyleChoice.Items.Count==2,"Stumme Quelle ohne alte Auswahl");
            ui.Profile.SelectedIndex=0;Pass(!ui.BFOptions.IsVisible,"Andere Spielprofile unverändert");
        }finally{ui.Close();}
        Pass(ReferenceEquals(old,state),"Projekt unverändert");
    }
}
