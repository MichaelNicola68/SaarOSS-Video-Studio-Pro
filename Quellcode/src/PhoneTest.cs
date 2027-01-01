using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Windows;
namespace Studio;

internal sealed class DemoPhone(byte[] jpg):IDisposable{
    readonly TcpClient client=new();
    SslStream? ssl;
    internal volatile int Frames;
    internal async Task<bool> Connect(PhoneInvite invite,bool wrong=false){
        await client.ConnectAsync(IPAddress.Loopback,invite.Port);
        client.NoDelay=true;
        ssl=new SslStream(client.GetStream(),false,(_,c,_,_)=>c?.GetCertHashString(HashAlgorithmName.SHA256)[..16]==invite.Pin);
        await ssl.AuthenticateAsClientAsync("localhost",null,SslProtocols.Tls12,false);
        foreach(var value in new[]{0x53564331,wrong?1:invite.Code,invite.Slot-1,invite.Slot-1})await PhoneWire.Send(ssl,value,default);
        if(await PhoneWire.Receive(ssl,default)!=1)return false;
        _=Task.Run(Run);return true;
    }
    async Task Run(){
        try{
            while(true){
                var cmd=await PhoneWire.Receive(ssl!,default);
                if(cmd==2){await PhoneWire.Send(ssl!,2,default);continue;}
                if(cmd is not (3 or 4))break;
                Frames++;await Task.Delay(14);
                await PhoneWire.Send(ssl!,jpg.Length,default);await ssl!.WriteAsync(jpg);
            }
        }catch(Exception e)when(e is IOException or ObjectDisposedException or SocketException){}
    }
    public void Dispose()=>client.Dispose();
}

public partial class Editor{
    async Task TestPhones(){
        File.WriteAllText("StudioCamTest.txt","");
        static void VerifyPhone(bool ok,string msg){if(!ok)throw new IOException(msg);}
        static void Pass(string msg)=>File.AppendAllText("StudioCamTest.txt",msg+"\n");
        var adapter=new PhoneNetwork("Test",IPAddress.Parse("192.168.9.4"),24);
        VerifyPhone(adapter.OnLink(IPAddress.Parse("192.168.9.2"))&&!adapter.OnLink(IPAddress.Parse("192.168.10.3"))&&!adapter.OnLink(IPAddress.Parse("8.8.8.8")),"Subnetz");
        async Task<byte[]> ImageForPhone(int slot){
            using var pipe=new Pipe(["-nostdin","-v","error","-c:v","h264_cuvid","-i",SampleFiles[slot-1],"-vf",slot==1?"scale=640:480:force_original_aspect_ratio=increase,crop=640:480":"scale=1280:720","-frames:v","1","-c:v","mjpeg","-f","image2pipe","pipe:1"],default);
            using var jpg=new MemoryStream();await pipe.Stream.CopyToAsync(jpg);
            var data=jpg.ToArray();
            VerifyPhone(PhoneWire.Frame(data,slot==1?640:1280,slot==1?480:720)&&!PhoneWire.Frame(data,640,360)&&!PhoneWire.Frame(data.AsSpan(0,20),640,480),"JPEG "+data.Length);
            return data;
        }
        using var a=new DemoPhone(await ImageForPhone(1));using var b=new DemoPhone(await ImageForPhone(2));
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        async Task<PhoneLink> Connect(DemoPhone client,int slot){
            using var invite=new PhoneInvite(new("Lokal",IPAddress.Loopback,8),slot);
            var pending=invite.Accept(timeout.Token);
            using var bad=new DemoPhone([]);
            VerifyPhone(!await bad.Connect(invite,true),"Falscher Code angenommen");
            VerifyPhone(await client.Connect(invite),"Kopplung");
            return await pending;
        }
        using var one=await Connect(a,1);using var two=await Connect(b,2);
        await Task.Delay(340);
        VerifyPhone(a.Frames+b.Frames==0&&one.Connected&&two.Connected,"Bilder im Leerlauf");
        Pass("Lokale Netze, JPEG-Grenzen, TLS 1.2, Prüfwert, falscher Code abgewiesen, zwei Verbindungen ohne Bilder im Leerlauf OK");
        var ui=new CaptureDesk(this,false,true);
        var folder=Path.Combine(cache,"SC");Directory.CreateDirectory(folder);
        ui.Show();
        try{
            var pair=new PhonePair(ui,this,1);
            pair.Show();pair.UpdateLayout();VerifyPhone(pair.Invite.ToolTip!=null,"Hilfe");pair.Close();
            ui.Simulate(folder,new([new("Test","Bildschirm   ·   Testbild",new(0,0,1280,720))],
                [new("sim1","Testmikrofon   ·   Stille",false,true),new("sim2","Testausgang   ·   Stille",true,true)],30,true,""));
            ui.AutoImport.IsChecked=false;
            ui.AttachPhone(one);ui.AttachPhone(two);ui.UpdateLayout();
            VerifyPhone(ui.PhoneList.Children.Count==2&&!ui.Pair.IsEnabled,"Handys in der Oberfläche");
            await ui.Begin(true);
            VerifyPhone(!ui.IsReady&&ui.Views.Children.Count==3,"Vorschau "+ui.Status.Text);
            await Task.Delay(600);
            ui.Destination.Text="Videos   /   SaarOSS-Aufnahmen";
            PictureCapture(ui,"StudioCam.png");
            await ui.Finish(false);await Task.Delay(230);
            var idle=a.Frames+b.Frames;await Task.Delay(240);
            VerifyPhone(a.Frames+b.Frames==idle&&idle>0&&!Directory.EnumerateFileSystemEntries(folder).Any(),"Vorschauende");
            Pass("Kopplungsdialog, zwei Handys, Bildschirmvorschau, ohne Speicherung und ohne weitere Bilder nach Ende OK");
            await ui.Begin(false);VerifyPhone(ui.IsTaking,"Aufnahme "+ui.Status.Text);
            await Task.Delay(1800);await ui.Finish(true);
            VerifyPhone(ui.Completed?.Saved!=null&&!ui.IsReady,"Pause "+ui.Status.Text);
            var p=ui.Completed!.Saved!;
            VerifyPhone(p.Lanes.Length==4&&p.Lanes[0].Input!.Width==640&&p.Lanes[1].Input!.Width==1280&&p.Lanes.Take(2).All(l=>l.Kind=="Video"&&l.Duration>1&&l.End<=Engine.Length(p)+.01),"Spuren");
            Pass($"Getrennte Spuren mit 640 × 480 und 1280 × 720, Bildschirm und 2 stummen Tonspuren OK. Hauptbild {Engine.Length(p):F3}s, Kameras {p.Lanes[0].Duration:F3}s und {p.Lanes[1].Duration:F3}s");
            await ui.Begin(false);VerifyPhone(ui.IsTaking,"Fortsetzen "+ui.Status.Text);
            await Task.Delay(760);await ui.Finish(false);
            var save=await Engine.Load(ui.Completed.ProjectFile);
            VerifyPhone(save.Clips.Length==2&&save.Lanes.Length==8&&(await Engine.Load(ui.Completed.ProjectFile+".bak")).Clips.Length==1,"Wiederherstellung");
            SetProject(new([]),null);await ImportTake(p,default);
            Jump(.8);selected=0;SwitchPage(6);Stage();UpdateLayout();
            VerifyPhone(ResizeOverlay.IsVisible&&nodes.ContainsKey(0),"Handy-Eckgriffe");
            var original=Item!;sizing=StartSize(0,new(),nodes[0].Picture);FinishSize(new Point(-65,-50));
            VerifyPhone(Item!.Scale>original.Scale,"Handy skalieren");
            Undo(this,new());VerifyPhone(Lanes[0]==original,"Widerruf");Redo(this,new());
            var target=Temp(".mp4");await Engine.Render(state with{Format=1},target,false,default);
            var result=await Engine.Probe(target);VerifyPhone(result.Width==1280&&result.Audio&&Math.Abs(result.Duration-Engine.Length(p))<.2,"MP4");
            Pass("Fortsetzen, Wiederherstellung, Import, Video per Eckgriff skalieren, Undo/Redo und MP4 OK");
            ui.Kind.SelectedIndex=3;await ui.Begin(true);VerifyPhone(ui.Views.Children.Count==2,"Nur Handys");
            a.Dispose();
            for(int i=0;i<80&&(!ui.IsReady||ui.PhoneList.Children.Count!=1);i++)await Task.Delay(100);
            VerifyPhone(ui.IsReady&&ui.PhoneList.Children.Count==1&&ui.Pair.IsEnabled&&two.Connected,"Verbindungsabbruch "+ui.Status.Text);
            Pass("Nur Handys, Verbindungsabbruch und Freigabe des Platzes OK");
        }finally{
            if(!ui.IsReady)await ui.Finish(false);
            ui.Close();
        }
        VerifyPhone(!two.Connected,"Schließen");SetProject(new([]),null);Pass("Verbindungen geschlossen OK");
        var sc=Path.GetFullPath(folder);
        if(sc==Path.Combine(Path.GetFullPath(cache),"SC")&&sc.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)){
            foreach(var dir in Directory.EnumerateDirectories(sc,"SaarOSS-*")){
                foreach(var file in Directory.EnumerateFiles(dir))Engine.Clean(file);
                if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
            }
            if(!Directory.EnumerateFileSystemEntries(sc).Any())Directory.Delete(sc);
        }
    }
}

