using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using System.Runtime.InteropServices;
namespace Studio;
public partial class Editor {
    readonly Dictionary<Source,Source> proxies=new();
    Clip OfflineView(Clip c)=>proxies.TryGetValue(c.Media,out var m)&&File.Exists(m.Path)?c with{Media=m}:c;
    Project OfflineView(Project p)=>proxies.Count==0?p:p with{Clips=p.Clips.Select(OfflineView).ToArray()};
    async Task BuildProxy(Source m,CancellationToken ct){
        if(proxies.TryGetValue(m,out var previous)&&File.Exists(previous.Path))return;
        var path=Temp("-proxy.mp4");
        try{
            var mini=await Engine.Proxy(m,path,ct);
            if(Math.Abs(m.Duration-mini.Duration)>.15)throw new IOException("Die Proxy-Laufzeit weicht vom Original ab.");
            proxies[m]=mini with{Duration=m.Duration,Audio=m.Audio};
        }catch{Engine.Clean(path);throw;}
    }
    async void BuildAll16(){
        var sources=Clips.Select(c=>c.Media).Distinct().Where(m=>Math.Max(m.Width,m.Height)>1280&&!proxies.ContainsKey(m)).ToArray();
        if(sources.Length==0){Note("Keine weiteren V1-Quellen über 1280 Pixel Kantenlänge.");return;}
        await Work("Proxys werden erzeugt …",async ct=>{
            ReturnToEdit();
            for(int i=0;i<sources.Length;i++){
                Note($"Proxy {i+1} / {sources.Length}   ·   "+NameOf(sources[i]));
                await BuildProxy(sources[i],ct);
            }
            Refresh(Seek.Value);Note("Proxy-Vorschau aktiv. Ton und Export verwenden die Originale.");
        });
    }
    void Flush16(){
        Pause();stillJob?.Cancel();stripJob?.Cancel();
        foreach(var v in proxies.Values)Engine.Clean(v.Path);
        proxies.Clear();tiles.Clear();Draw();ShowStill();Note("Vorschau wieder mit Originalen. Zeitleistenbilder werden bei Bedarf neu aufgebaut.");
    }
    string Home16=>Testing?cache:Path.GetDirectoryName(recovery)!;
    string History16=>Path.Combine(Home16,"Verlauf");
    string session16=Guid.NewGuid().ToString("N")[..10];
    DateTime lastCopy16;
    string Archive16(bool force=false){
        if(!force&&DateTime.UtcNow-lastCopy16<TimeSpan.FromSeconds(history21))return "";
        var (key,file)=HistoryPathRC();
        Engine.Save(state,file,false);
        FinishHistoryRC(key);
        return file;
    }
    (string,string) HistoryPathRC(){
        var key=projectPath==null?session16:Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(projectPath.ToUpperInvariant())))[..12];
        string name=Path.GetFileNameWithoutExtension(projectPath)??"Entwurf";
        name=name[..Math.Min(name.Length,48)];
        Directory.CreateDirectory(History16);
        string file=Path.Combine(History16,$"{DateTime.Now:yyyyMMdd-HHmmss-fffffff} {name} -{key}.svs");
        return (key,file);
    }
    void FinishHistoryRC(string key){
        lastCopy16=DateTime.UtcNow;
        foreach(var f in Directory.GetFiles(History16,"*-"+key+".svs").Where(p=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),@"^\d{8}-\d{6}-\d{7} ")).OrderDescending().Skip(20))Engine.Clean(f);
    }
    async void Restore16(){
        try{
        Directory.CreateDirectory(History16);
        var dlg=new OpenFileDialog{InitialDirectory=History16,Filter="Projektstände|*.svs",Title="Versionsverlauf  ·  Sicherung als Kopie öffnen"};
        if(dlg.ShowDialog(this)==true&&CanLeave())await LoadPath(dlg.FileName,true);
        }catch(Exception ex){Error(ex);}
    }
    record Dock16(double X,double Y,double W,double H,bool Max);
    record Desk16(double LeftPanel,double RightPanel,Dock16? Left,Dock16? Right,Dock16? Screen,int Quality,double Height=0,Dock16? Timeline=null,bool Wide22=false);
    readonly Window?[] floats=new Window?[4];
    string Layout16=>Path.Combine(Home16,"Arbeitsbereich.json");
    readonly double[] former=[281,278];
    [DllImport("user32.dll")]static extern bool SetWindowPos(nint h,nint order,int x,int y,int w,int height,uint flags);
    void Float16(int n,Dock16? layout=null){
        if(floats[n] is {} old){old.Close();return;}
        var pane=n==0?LeftDock:RightDock;
        var host=(Grid)(n==2?LeftSide.Parent:pane.Parent);
        var col=n==0?LeftSide:RightSide;
        var w=new Window{Owner=this,Width=n==2?900:Math.Max(322,col.ActualWidth+32),Height=Math.Min(760,SystemParameters.WorkArea.Height-30),MinWidth=275,MinHeight=265,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,FontSize=FontSize,FontFamily=FontFamily,
            Title="SaarOSS   ·   "+new[]{"Werkzeuge","Eigenschaften","Vorschau   ·   Doppelklick für Vollbild"}[n]};
        floats[n]=w;w.SourceInitialized+=(_,_)=>DarkTitle(w);
        foreach(var key in Resources.Keys)w.Resources[key]=Resources[key];
        if(n==2){
            w.Background=Brushes.Black;w.Content=new System.Windows.Shapes.Rectangle{Fill=new VisualBrush(Frame){Stretch=Stretch.Uniform}};
            w.MouseDoubleClick+=(_,_)=>w.WindowState=w.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
        }else{
            former[n]=col.ActualWidth;host.Children.Remove(pane);w.Content=pane;
            col.MinWidth=0;col.Width=new GridLength(0);host.ColumnDefinitions[n==0?1:3].Width=new GridLength(0);
            w.PreviewKeyDown+=Keyed;
        }
        w.Closed+=(_,_)=>{
            floats[n]=null;
            if(n!=2){
                w.Content=null;host.Children.Add(pane);col.MinWidth=n==0?225:222;col.Width=new GridLength(former[n]);
                host.ColumnDefinitions[n==0?1:3].Width=new GridLength(7);
            }
        };
        if(layout is {} d&&d.W is >=275 and <=16384&&d.H is >=265 and <=10000&&d.X>=SystemParameters.VirtualScreenLeft&&d.X+90<SystemParameters.VirtualScreenLeft+SystemParameters.VirtualScreenWidth&&d.Y>=SystemParameters.VirtualScreenTop&&d.Y+45<SystemParameters.VirtualScreenTop+SystemParameters.VirtualScreenHeight){
            w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=d.X;w.Top=d.Y;w.Width=d.W;w.Height=d.H;
        }
        w.Show();
        if(layout?.Max==true)w.WindowState=WindowState.Maximized;
        if(n==2&&layout==null){
            var monitors=CaptureDevices.Monitors();
            var center=PointToScreen(new Point(ActualWidth/2,ActualHeight/2));
            if(monitors.Length>1&&monitors.Select(m=>m.Box!).FirstOrDefault(b=>center.X<b.X||center.X>=b.X+b.Width||center.Y<b.Y||center.Y>=b.Y+b.Height) is {} target){
                SetWindowPos(new WindowInteropHelper(w).Handle,0,target.X+30,target.Y+30,target.Width-60,target.Height-60,4);w.WindowState=WindowState.Maximized;
            }
        }
    }
    void DockAll16(){foreach(var win in floats.ToArray())win?.Close();}
    Desk16 CaptureLayout20(){
        Dock16? Get(int i){
            if(floats[i] is not {} w)return null;
            var b=w.RestoreBounds;
            return new(b.Left,b.Top,b.Width,b.Height,w.WindowState==WindowState.Maximized);
        }
        return new Desk16(floats[0]==null?LeftSide.ActualWidth:former[0],floats[1]==null?RightSide.ActualWidth:former[1],Get(0),Get(1),Get(2),Quality.SelectedIndex,height21,Get(3),wide22);
    }
    void SaveDesk16(){
        var setup=CaptureLayout20();
        Directory.CreateDirectory(Home16);
        var tmp=Layout16+".tmp";
        File.WriteAllText(tmp,JsonSerializer.Serialize(setup));File.Move(tmp,Layout16,true);
        Note("Arbeitsbereich lokal gespeichert.");
    }
    void LoadDesk16(){
        var d=JsonSerializer.Deserialize<Desk16>(File.ReadAllText(Layout16))??throw new IOException("Arbeitsbereich nicht lesbar.");
        RestoreLayout20(d);
    }
    void RestoreLayout20(Desk16 d){
        wide22=d.Wide22;Wide22();FitSides22(Workspace.ActualWidth);
        DockAll16();
        LeftSide.Width=new GridLength(Math.Clamp(d.LeftPanel,225,700));RightSide.Width=new GridLength(Math.Clamp(d.RightPanel,222,700));Quality.SelectedIndex=Math.Clamp(d.Quality,0,4);
        UpdateLayout();
        if(d.Left!=null)Float16(0,d.Left);if(d.Right!=null)Float16(1,d.Right);if(d.Screen!=null)Float16(2,d.Screen);
        height21=double.IsFinite(d.Height)?Math.Clamp(d.Height,0,10000):0;big21=false;Height21();if(d.Timeline!=null)FloatTimeline21(d.Timeline);
    }
    void StudioMenu(object sender,RoutedEventArgs e){
        if(busy)return;
        var menu=Pop16();
        RailMenu21(menu);
        Entry16(menu,"Zeitleiste und Zwischenablage  …",()=>EditMenu20((FrameworkElement)sender));
        Entry16(menu,"Arbeitsbereiche …    "+KeyName("F6"),Desks20);
        Entry16(menu,"Tasten anpassen …",()=>Customize(this));
        Entry16(menu,"Produktion · Schnitt, Kontrolle und Ausgabe …",()=>Produce19(this,new()));
        Entry16(menu,"Audiostudio 2.0 · Klang und Mix …",()=>OpenAudioLab(this,new()),Current!=null);
        Entry16(menu,"Kommentar aufnehmen …",()=>VoiceOver(this,new()),Current!=null);
        Entry16(menu,"Soundbibliothek …",()=>SoundShelf(this,new()),Current!=null);
        menu.Items.Add(new Separator());
        Entry16(menu,"✦   Effektstudio …",()=>Atelier(this,new()),Current!=null);
        Entry16(menu,"Effektstudio · Beispielprojekt öffnen …",OpenGallery17);
        Entry16(menu,"Gaming   ·   Bildausschnitte …",()=>OpenGame(this,new()),Current!=null);
        Entry16(menu,"Markierung setzen …",()=>StudioMark(this,new()),Current!=null);
        menu.Items.Add(new Separator());
        for(int i=0;i<3;i++){
            int n=i;Entry16(menu,new[]{"Werkzeuge","Eigenschaften","Zweite Vorschau"}[i]+"   ·   "+(n==2?floats[n]==null?"öffnen":"schließen":floats[n]==null?"lösen":"andocken"),()=>Float16(n));
        }
        Entry16(menu,"Arbeitsbereich speichern",SaveDesk16);
        Entry16(menu,"Arbeitsbereich laden",LoadDesk16,File.Exists(Layout16));
        Entry16(menu,"Alle Fenster andocken",DockAll16);
        menu.Items.Add(new Separator());
        Entry16(menu,"Proxys für große V1-Videos erstellen",BuildAll16,Current!=null);
        double mb=proxies.Values.Sum(v=>File.Exists(v.Path)?new FileInfo(v.Path).Length:0)/1048576d;
        Entry16(menu,$"Cache leeren   ·   {proxies.Count} Proxys ({mb:0.0} MB) und {tiles.Count} Bilder",Flush16);
        Entry16(menu,"Projektstand sichern",()=>{Archive16(true);Note("Projektstand gesichert. Unter Studio → Versionsverlauf findest du die Kopie.");},Current!=null);
        Entry16(menu,"Versionsverlauf öffnen …",Restore16);
        Display16(menu,(FrameworkElement)sender,true);
    }
}
