using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using static System.Math;
namespace Studio;

public partial class SoundRoom {
    bool running;
    TakeClock? clock;
    RecordingSound? capture;
    double endTime;
    bool quiet;
    readonly DispatcherTimer meter=new(){Interval=TimeSpan.FromMilliseconds(50)};
    void RefreshDevices(object s,RoutedEventArgs e){
        try{
            Devices.ItemsSource=CaptureDevices.Audio(false);
            Devices.SelectedIndex=Devices.Items.Count==0?-1:0;
            Status.Text=Devices.SelectedIndex<0?"Kein Mikrofon gefunden. Gerät anschließen und Liste aktualisieren.":"Bereit. Das Mikrofon wird erst nach dem Start und dem gewählten Vorlauf geöffnet.";
        }catch(Exception ex){Status.Text=ex.Message;}
        Sync();
    }
    void ChooseFolder(object s,RoutedEventArgs e){
        var picker=new OpenFolderDialog{Title="Lokalen Aufnahmeordner wählen"};
        if(picker.ShowDialog(this)!=true)return;
        try{
            if(!Engine.Local(picker.FolderName))throw new IOException("Bitte einen lokalen Ordner auswählen.");
            Folder.Text=picker.FolderName;
        }catch(Exception ex){Status.Text=ex.Message;}
    }
    async Task InitialFrame(){
        using var c=selection=new CancellationTokenSource();
        try{
            var starts=CutPlanner.Times(project);
            int i=Max(0,Array.FindLastIndex(starts,time=>time<=at));var v=project.Clips[i];
            var still=await Tracking.Still(v,v.Start+at-starts[i],720,false,c.Token);
            if(!c.IsCancellationRequested)Picture.Source=still;
        }catch(Exception ex){if(!c.IsCancellationRequested)Status.Text=ex.Message;}
        finally{if(selection==c)selection=null;}
    }
    void Stop(){
        if(clock!=null&&running){endTime=Min(endTime,clock.Now);capture?.EndInput();}
        op?.Cancel();
    }
    void Tick(object? sender,EventArgs e){
        if(!running||clock==null||capture==null)return;
        double t=clock.Now;
        if(t>=available||capture.Error!=null){Stop();return;}
        capture.Heartbeat();double peak=capture.Peak;
        if(peak>.0003)quiet=false;
        Level.Width=InputMeter.ActualWidth*Clamp(peak,0,1);
        Level.Background=Ink(peak>.95?"#FD917C":"#66E7C9");
        DurationLabel.Text=Stamp(t)+"   /   "+Stamp(at+t);
        Label.Text="●   Aufnahme   ·   "+(peak<.0001?"kein Pegel":$"{20*Log10(peak):0.0} dBFS");
    }
    async void Run(object s,RoutedEventArgs e){
        if(running){Stop();return;}
        if(op!=null||Devices.SelectedItem is not SoundDevice device)return;
        await Record(device,Delay.SelectedIndex switch{1=>3,2=>5,_=>0});
    }
    // Warm up the video pipeline before opening the input. The microphone and
    // displayed V1 frames use the same monotonic clock, even across cuts.
    internal async Task Record(SoundDevice device,int countdown){
        if(op!=null||!mic||device.Loop)return;
        selection?.Cancel();
        using var c=op=new CancellationTokenSource();
        string file="";bool started=false;quiet=true;endTime=available;
        var previous=Selected;Selected=null;Sync();
        try{
            string folder=Folder.Text;
            if(!Engine.Local(folder))throw new IOException("Bitte einen lokalen Ordner auswählen.");
            Directory.CreateDirectory(folder);
            file=Path.Combine(folder,$"Kommentar-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.wav");
            Status.Text="V1-Vorschau wird vorbereitet …";
            var preview=MonitorV1(c.Token);
            await using var frames=preview.GetAsyncEnumerator(c.Token);
            if(!await frames.MoveNextAsync())throw new IOException("Kein Vorschaubild an dieser Position.");
            var first=frames.Current;
            var bitmap=new WriteableBitmap(first.Width,first.Height,96,96,PixelFormats.Bgra32,null);
            var area=new Int32Rect(0,0,first.Width,first.Height);
            bitmap.WritePixels(area,first.Data,first.Width*4,0);Picture.Source=bitmap;
            for(int i=countdown;i>0;i--){
                Countdown.Text=i.ToString();Countdown.Visibility=Visibility.Visible;Status.Text="Vorlauf   ·   Esc bricht ab.";
                await Task.Delay(1000,c.Token);
            }
            Countdown.Visibility=Visibility.Collapsed;c.Token.ThrowIfCancellationRequested();
            clock=new TakeClock();
            capture=new(device,clock,file);
            capture.Start();started=true;running=true;Sync();meter.Tick+=Tick;meter.Start();
            Status.Text="Mikrofon aktiv   ·   „Stoppen“ oder Esc beendet und speichert die Aufnahme.";
            try{
                while(await frames.MoveNextAsync()){
                    var frame=frames.Current;double remaining=frame.Time-clock.Now;
                    if(remaining>.001)await Task.Delay(TimeSpan.FromSeconds(remaining),c.Token);
                    if(remaining>-.11)bitmap.WritePixels(area,frame.Data,frame.Width*4,0);
                }
                if(available>clock.Now)await Task.Delay(TimeSpan.FromSeconds(available-clock.Now),c.Token);
            }catch(OperationCanceledException)when(c.IsCancellationRequested){}
            catch(Exception)when(c.IsCancellationRequested){}
        }catch(Exception ex){
            Status.Text=c.IsCancellationRequested?"Abgebrochen.":ex.Message;
        }finally{
            meter.Stop();meter.Tick-=Tick;Countdown.Visibility=Visibility.Collapsed;
            double length=Min(endTime,clock?.Now??0);
            running=false;Sync();
            try{
                if(capture!=null)await capture.Stop(started?length:0);
                if(started&&length>=.1){
                    var m=await Engine.AudioSource(file,default);
                    Selected=m with{Duration=Min(m.Duration,length)};
                    SoundName="Kommentar "+DateTime.Now.ToString("HH-mm-ss");
                    DurationLabel.Text=Stamp(Selected.Duration);
                    Label.Text="Kommentar   ·   "+Stamp(Selected.Duration);
                    Status.Text=(capture?.Error!=null?"Gerätefehler, Teilaufnahme prüfen. ":quiet?"Kein deutlicher Pegel erkannt. Bitte vorhören. ":"Gespeichert. ")+file;
                }else if(started)Status.Text="Aufnahme kürzer als 0,1 Sekunden. Datei im Aufnahmeordner prüfen.";
            }catch(Exception ex){Status.Text=ex.Message+" "+file;}
            if(Selected==null)Selected=previous;
            capture=null;clock=null;op=null;Level.Width=0;Sync();if(closeAfter)Close();
        }
    }
    internal async IAsyncEnumerable<(double Time,int Width,int Height,byte[] Data)> MonitorV1([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct){
        double start=at;
        while(start<at+available-.001){
            var flow=Engine.StreamPreview(project,start,640);
            int w=flow.Width,h=flow.Height,size=w*h*4;
            using var video=new Editor.Pipe(flow.Video,ct);
            byte[] data=new byte[flow.Phases.Length>0?size*2:size],dst=new byte[size];
            int i=0;
            while(await video.Stream.ReadAtLeastAsync(data,data.Length,false,ct)==data.Length){
                ct.ThrowIfCancellationRequested();
                double t=i++/30d;
                if(clock!=null&&clock.Now>start-at+t+.11)continue;
                var frame=flow.Phases.Length>0?Engine.Frame(data,dst,w,h,t,flow.Phases):data;
                yield return(start-at+t,w,h,frame);
            }
            ct.ThrowIfCancellationRequested();
            if(i==0||flow.Stop-start<=0)throw new IOException("V1-Vorschau unterbrochen.");
            if(flow.Last==project.Clips.Length-1)yield break;
            start=flow.Stop;
        }
    }
}
