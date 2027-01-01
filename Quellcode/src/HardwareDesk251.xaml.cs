using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Diagnostics;
namespace Studio;

public partial class Editor{
    Computer251? pc251;
    Probe251? check251;
    readonly CancellationTokenSource end251=new();
    readonly DispatcherTimer meter251=new(){Interval=TimeSpan.FromSeconds(2)};
    string live251="Messwerte werden geladen …";
    async Task Init251(){
        busy=true;Body.IsEnabled=false;Note("Hardware prüfen   ·   Testbilder für H.264 und HEVC …");
        var token=end251.Token;
        Closed+=(_,_)=>{end251.Cancel();meter251.Stop();};
        try{
            pc251=await Task.Run(Computer251.Read);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(23));
            check251=await Task.Run(()=>Probe251.Scan(cache,pc251.Cards.Select(a=>a.Vendor).ToArray(),timeout.Token));
            Apply251();
            Note("Hardware geprüft   ·   "+Engine.Name251(false)+"   ·   Studio + → Hardware-Manager");
        }catch(Exception e){
            Note("Hardwareprüfung unvollständig. "+e.Message);
            Backend251.Text="Prüfung fehlgeschlagen   ·   1.0.0 RC4";
        }finally{busy=false;Body.IsEnabled=true;}
        if(Testing||token.IsCancellationRequested||meter251.IsEnabled)return;
        var load=new Load251();bool reading=false;
        meter251.Tick+=async (_,_)=>{
            if(reading||WindowState==WindowState.Minimized)return;
            reading=true;
            try{
                live251=await Task.Run(()=>{lock(load)return load.Read();});
                Usage251.Text=ActualWidth>=1560&&!busy?live251:"";
            }catch{}finally{reading=false;}
        };
        Closed+=(_,_)=>{lock(load)load.Dispose();};
        meter251.Start();
    }
    void Apply251(){
        if(pc251==null||check251==null)return;
        Engine.Route251=check251.Choose(Setup25.Profile251==4?Setup25.Preferred251:0);
        Engine.QueueMB251=pc251.Budget(Setup25.Profile251);
        Backend251.Text="H.264   /   "+Engine.Name251(false)+"     •     1.0.0 RC4";
        Backend251.ToolTip="Aktiver Exportencoder. Unter Studio + → Hardware-Manager findest du Profile und den Leistungstest.";
    }
    int AutoEdge251(){
        bool heavy=Current!.Media.Width>3840||Current.Game!=null||Lanes.Length>=4;
        int usual=heavy?720:state.Fps>30||Lanes.Length>0?960:1920;
        if(pc251==null)return usual;
        int profile=Setup25.Profile251;
        int limit=pc251.Limit(profile,Setup25.Ceiling251);
        if(profile==0&&heavy&&Engine.UseGpu25&&limit>=1920&&Lanes.Length<4&&Current.Media.Width>3840)
            usual=1440;
        return profile switch{1=>heavy?1440:limit,4=>limit,2=>heavy?960:limit,3=>heavy?540:720,_=>Math.Min(limit,usual)};
    }
    Source[] Suggested251()=>Clips.Select(c=>c.Media).Distinct().Where(m=>
        Math.Max(m.Width,m.Height)>1280&&(m.Width>3840||m.Height>2160||m.Rate22>45||m.Codec is "av1" or "hevc"||pc251?.AutoLimit<=1280)
        &&(!proxies.TryGetValue(m,out var p)||!File.Exists(p.Path))).ToArray();
    async void Hardware251(){
        if(busy)return;
        if(exportJob21!=null){Note("Bitte den laufenden Stapelexport zuerst abschließen.");return;}
        Pause();
        if(pc251==null||check251==null){await Init251();if(pc251==null||check251==null)return;}
        var targets=Suggested251();
        var view=new HardwareDesk251(this,pc251,check251,cache,()=>live251,targets.Length,proxies.Count);
        if(view.ShowDialog()==true){Apply251();Note("Leistungsprofil gespeichert. Manuelle Vorschau und Exportauflösung bleiben erhalten.");}
        else if(view.MakeProxy){
            await Work("Empfohlene Proxys werden erzeugt …",async ct=>{
                ReturnToEdit();
                int index=0;
                foreach(var m in targets){
                    if(Options25.Free(cache)<500_000_000+Math.Ceiling(m.Duration*800_000))throw new IOException("Zu wenig Speicher für den nächsten Proxy.");
                    Note($"Proxy {++index} von {targets.Length}   ·   "+NameOf(m));await BuildProxy(m,ct);
                }
                Refresh(Seek.Value);Note("Proxy-Vorschau aktiv. Ton und Export verwenden deine Originale.");
            });
        }
    }
}

public partial class HardwareDesk251:Window{
    readonly Editor editor;
    readonly Computer251 pc;
    readonly Probe251 check;
    readonly string folder;
    readonly DispatcherTimer tick=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly int[] edges=[720,960,1280,1920,2560];
    internal bool MakeProxy;
    CancellationTokenSource? job;
    readonly string[] brands=["Automatisch","NVIDIA NVENC","AMD AMF","Intel Quick Sync","Software / Windows"];
    internal HardwareDesk251(Editor host,Computer251 device,Probe251 supported,string cache,Func<string> meter,int count,int present){
        Owner=editor=host;pc=device;check=supported;folder=cache;InitializeComponent();
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);
        foreach(var type in new[]{typeof(Button),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})Resources[type]=host.FindResource(type);
        Apply.Style=(Style)host.FindResource("Accent");
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        Cpu.Text=pc.Processor;
        Memory.Text=(pc.Cores>0?pc.Cores+" Kerne   ·   ":"")+pc.Threads+" Threads   ·   "+$"{pc.Memory:0.#} GB RAM";
        Cards.Text=pc.Cards.Length==0?"Keine Grafikkarte gemeldet":string.Join("\n",pc.Cards.Select(c=>c.Name+(c.Vram>0?$"   ·   {c.Vram/1073741824d:0.#} GB VRAM":"")));
        Screen.Text="Hauptmonitor   ·   "+pc.Screen;Disk.Text="Cache   ·   "+folder[..2]+"   ·   "+Options25.Display(Options25.Free(folder))+" frei";
        H264.Text=Labels(check.H264);Hevc.Text=Labels(check.Hevc);
        var r=check.Initial;
        Readback.Text="Lesen   ·   H.264 "+Decode(r,"h264")+"   /   HEVC "+Decode(r,"hevc");
        string Labels(string[] names)=>names.Length==0?"Kein Test erfolgreich":string.Join("   /   ",names.Select(Engine.Label251));
        string Decode(Routes251 c,string codec)=>c.Decoder(codec,host.Setup25.Hardware) switch{""=>c.Soft(codec)?"Standard":"ungeprüft",var name=>name.EndsWith("cuvid")?"NVDEC":"QSV"};
        Profile.ItemsSource=new[]{"Automatisch","Maximale Leistung","Ausgewogen","Energiesparend","Benutzerdefiniert"};
        Preference.ItemsSource=brands;Limit.ItemsSource=edges.Select(x=>x+" Pixel");
        var o=editor.Setup25;Profile.SelectedIndex=o.Profile251;Preference.SelectedIndex=o.Preferred251;Limit.SelectedIndex=Array.IndexOf(edges,o.Ceiling251);
        foreach(var c in new[]{Profile,Preference,Limit})c.SelectionChanged+=(_,_)=>Update251();
        Make.IsEnabled=count>0;
        ProxyText.Text=$"Vorschaukopien   ·   {present} vorhanden   ·   {count} empfohlen\n"+(count>0?"Nur für aufwendige V1-Quellen. Der Export nutzt die Originale.":"Derzeit sind keine weiteren Proxys empfohlen.");
        Live.Text=meter();tick.Tick+=(_,_)=>Live.Text=meter();tick.Start();
        Closed+=(_,_)=>{tick.Stop();job?.Cancel();};
        if(!check.Initial.Soft264&&!check.Initial.Cuvid264&&!check.Initial.Qsv264)
            Info.Text="H.264 kann hier nicht gelesen werden. Bitte eine vollständige FFmpeg-Version bereitstellen.";
        host.GuideTips(this);Update251();
    }
    Routes251 Selected=>check.Choose(Profile.SelectedIndex==4?Preference.SelectedIndex:0);
    void Update251(){
        int p=Profile.SelectedIndex;
        if(p<0||Limit.SelectedIndex<0||Preference.SelectedIndex<0)return;
        var route=Selected;bool custom=p==4;
        Preference.IsEnabled=Limit.IsEnabled=custom;
        if(!custom){
            if(Preference.SelectedIndex!=0)Preference.SelectedIndex=0;
            int target=Array.IndexOf(edges,pc.Limit(p,1280));if(Limit.SelectedIndex!=target)Limit.SelectedIndex=target;
        }
        Rule.Text="H.264   ·   "+Engine.Label251(route.H264)+"       HEVC   ·   "+Engine.Label251(route.Hevc)+"       Bildpuffer   ·   "+pc.Budget(p)+" MB";
        bool matches(string s)=>Preference.SelectedIndex switch{1=>s.EndsWith("_nvenc"),2=>s.EndsWith("_amf"),3=>s.EndsWith("_qsv"),4=>s.EndsWith("_mf")||s.StartsWith("libx"),_=>true};
        Notice.Text=(!matches(route.H264)||!matches(route.Hevc)?"Wunschencoder fehlt für mindestens ein Format. Dafür gilt die Automatik. ":"")+
          (route.H264==""||route.Hevc==""||(!route.Soft264&&!route.Cuvid264&&!route.Qsv264)?"Codec fehlt. Prüfe Treiber und die lokale FFmpeg-Version. ":
           p==0?"Bei großen Clips passt das Studio die Vorschau zusätzlich an. Manuelle Größen haben Vorrang.":"Die Einstellung gilt für die automatische Vorschau. Die Ausgabegröße bleibt erhalten.");
        Result.Text="120 Testbilder in Full HD und 16 MiB im Cache. Deine Videos bleiben geschlossen.";
        Bar.Value=0;Advice.Text="";
    }
    void Accept(object s,RoutedEventArgs e){
        try{
            var o=editor.Setup25;bool custom=Profile.SelectedIndex==4;
            editor.Commit25(o with{Profile251=Profile.SelectedIndex,Preferred251=custom?Preference.SelectedIndex:o.Preferred251,Ceiling251=custom?edges[Limit.SelectedIndex]:o.Ceiling251});
            DialogResult=true;
        }catch(Exception ex){Info.Text=ex.Message;}
    }
    void Dismiss(object s,RoutedEventArgs e)=>Close();
    void Proxy(object s,RoutedEventArgs e){MakeProxy=true;DialogResult=false;}
    async void RunTest(object s,RoutedEventArgs e)=>await Benchmark();
    internal async Task Benchmark(){
        if(job!=null){job.Cancel();return;}
        if(Selected.H264==""){Result.Text="Für den Test wird ein H.264-Encoder benötigt.";return;}
        using var cts=job=new();var token=cts.Token;
        Profile.IsEnabled=Preference.IsEnabled=Limit.IsEnabled=Apply.IsEnabled=false;
        bool make=Make.IsEnabled;Make.IsEnabled=false;Start.Content="Abbrechen";Bar.Value=.15;
        try{
            Result.Text="Schreibgeschwindigkeit im Cache prüfen …";
            var disk=await Task.Run(()=>Computer251.WriteTest(folder,token),token);
            token.ThrowIfCancellationRequested();
            Bar.Value=.45;Result.Text="120 Bilder in 1920 × 1080 verarbeiten …";Advice.Text="";
            var args=Engine.Encode251(["-f","lavfi","-i","testsrc2=s=1920x1080:r=30","-frames:v","120","-an","-c:v","h264_nvenc","-preset","p5","-cq","18","-b:v","0","-pix_fmt","yuv420p","-f","null","-"],Selected);
            var sw=Stopwatch.StartNew();
            bool valid=await Task.Run(()=>Probe251.Trial(args,token,40000),token);
            token.ThrowIfCancellationRequested();
            if(!valid)throw new IOException("Full-HD-Test fehlgeschlagen. Prüfe das Leistungsprofil.");
            double rate=120/sw.Elapsed.TotalSeconds;
            Bar.Value=1;
            Result.Text=$"{Engine.Label251(Selected.H264)}   ·   {rate:0.0} Bilder/s   ·   Cache "+(disk>0?$"{disk:0} MB/s beim Schreiben":"nicht gemessen");
            Advice.Text="Empfehlung   ·   "+(rate<30||disk is >0 and <20?"Energiesparend und Proxys":rate<60||pc.AutoLimit<1920?"Ausgewogen":"Automatisch")+"   ·   Der Test enthält keine Spielelast.";
        }catch(OperationCanceledException){Result.Text="Leistungstest abgebrochen.";Bar.Value=0;}
        catch(Exception ex){Result.Text=ex.Message;Bar.Value=0;}
        finally{job=null;Start.Content="Leistung testen";Profile.IsEnabled=Apply.IsEnabled=true;Preference.IsEnabled=Limit.IsEnabled=Profile.SelectedIndex==4;Make.IsEnabled=make;}
    }
}
