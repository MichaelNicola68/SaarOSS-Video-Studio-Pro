using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    record Tab21(Project Data,string? File,bool Dirty,double Time,Source[] Media,(Project,int)[] Undo,(Project,int)[] Redo,string Session);
    readonly List<Tab21?> tabs21=[null];
    int current21;
    Tab21 Capture21()=>new(state,projectPath,dirty,ProjectTime,media.ToArray(),undo.ToArray(),redo.ToArray(),session16);
    bool Leave21(){
        if(Testing)return true;
        if(exportJob21!=null){Note("Stapel läuft. Zuerst abschließen oder unter Studio + abbrechen.");return false;}
        var n=tabs21.Count(t=>t?.Dirty==true);
        return n==0||MessageBox.Show(this,$"Noch {n} weitere geänderte Projekte offen. Die letzte Kopie pro Reiter liegt im Versionsverlauf. Wirklich schließen?","Weitere Projekte",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    }
    void NewTab21(){if(!busy)Switch21(-1);}
    async void Open21(bool repair=false){
        var f=new OpenFileDialog{InitialDirectory=Options25.StartPath(Setup25.Project),Filter="Videoprojekte|*.svs;*.svs.bak"};
        if(f.ShowDialog(this)!=true)return;
        string? dir=null;
        if(repair){
            var pick=new OpenFolderDialog{Title="Ordner mit den Originaldateien auswählen"};
            if(pick.ShowDialog(this)!=true)return;dir=pick.FolderName;
        }
        await Work("Dateien prüfen …",async ct=>{
            var p=repair?await Repair21(f.FileName,dir!,ct):await Engine.Load(f.FileName,ct);
            foreach(var l in p.Lanes)await CacheVisual(l,ct);
            await Swap21(-1,new(p,repair?null:f.FileName,repair,0,[],[],[],Guid.NewGuid().ToString("N")[..10]),false,ct);
            if(repair)Note("Verknüpfungen als Kopie geöffnet. Bitte die Zuordnung vor dem Speichern kontrollieren.");
        });
    }
    static async Task<Project> Repair21(string file,string dir,CancellationToken ct){
        if(!Engine.Local(file)||!Engine.Local(dir)||new FileInfo(file).Length>16000000)throw new IOException("Bitte ein lokales Projekt und einen lokalen Ordner auswählen.");
        var p=JsonSerializer.Deserialize<Project>(await File.ReadAllTextAsync(file,ct))??throw new IOException("Projekt nicht lesbar.");
        var names=Vault19.Paths(p).Where(x=>!Engine.Local(x)||!File.Exists(x)).ToArray();
        var byName=names.ToLookup(x=>Path.GetFileName(x),StringComparer.OrdinalIgnoreCase);
        var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        await Task.Run(()=>{
            foreach(var f in Directory.EnumerateFiles(dir,"*",new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=20,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.System})){
                ct.ThrowIfCancellationRequested();var name=Path.GetFileName(f);if(!byName.Contains(name))continue;
                if(byName[name].Count()!=1||!map.TryAdd(byName[name].First(),f))throw new IOException("Mehrdeutige Datei. Bitte einen genaueren Ordner auswählen. "+name);
            }
        },ct);
        if(map.Count!=names.Length)throw new IOException("Nicht gefunden. "+string.Join(", ",names.Where(x=>!map.ContainsKey(x)).Take(5).Select(x=>Path.GetFileName(x))));
        var q=Vault19.Map(p,x=>map.GetValueOrDefault(x,x));
        var tmp=Path.Combine(Engine.Work25,Guid.NewGuid()+".svs");
        try{await File.WriteAllBytesAsync(tmp,JsonSerializer.SerializeToUtf8Bytes(q),ct);return await Engine.Load(tmp,ct);}finally{Engine.Clean(tmp);}
    }
    async void Switch21(int to,bool close=false){
        if(busy||to==current21||close&&!CanLeave())return;
        await Work("Projektreiter wechseln …",ct=>Swap21(to,null,close,ct));
    }
    async Task Swap21(int to,Tab21? incoming,bool close,CancellationToken ct){
        Pause();ReturnToEdit();
        if(!close&&dirty&&!Testing)Archive16(true);
        var t=incoming??(to>=0?tabs21[to]:null)??new Tab21(new([]),null,false,0,[],[],[],Guid.NewGuid().ToString("N")[..10]);
        foreach(var layer in t.Data.Lanes)await CacheVisual(layer,ct);
        if(to<0){to=tabs21.Count;tabs21.Add(null);}
        tabs21[current21]=Capture21();
        if(close){tabs21.RemoveAt(current21);if(to>current21)to--;}
        current21=to;tabs21[to]=null;
        SetProject(t.Data,t.File);session16=t.Session;undo.AddRange(t.Undo);redo.AddRange(t.Redo);
        foreach(var m in t.Media)if(!media.Contains(m))media.Add(m);
        if(t.Dirty)Changed();Refresh();ShowTabs21();
        if(Current!=null){Jump(Clamp(t.Time,0,Duration));await Thumbs(ct);}
        else ShowLibrary();
    }
    void ShowTabs21(){
        if(Pages21==null)return;Pages21.Children.Clear();Visible(TabStrip21,tabs21.Count>1);
        if(tabs21.Count<2)return;
        for(int i=0;i<tabs21.Count;i++){
            int n=i;var x=tabs21[i];var path=i==current21?projectPath:x?.File;
            string name=Path.GetFileNameWithoutExtension(path)??"Entwurf "+(n+1);
            var b=Action20(name,path??"Zum Projekt wechseln");
            b.Content=name+((i==current21?dirty:x?.Dirty==true)?"  •":"");
            b.Padding=new(14,4,14,4);b.Margin=new(4,1,1,2);b.MaxWidth=248;
            if(n==current21){b.Background=ColorOf("#214744");b.Foreground=ColorOf("#7BFFE0");}
            b.Click+=(_,_)=>Switch21(n);Pages21.Children.Add(b);
        }
        var plus=Action20("＋","Neuer Reiter");plus.Click+=(_,_)=>NewTab21();
        var close=Action20("×","Aktiven Reiter schließen");close.Click+=(_,_)=>Switch21(current21>0?current21-1:1,true);
        foreach(var b in new[]{plus,close}){b.MinWidth=34;b.Margin=new(4,1,1,2);b.Padding=new(9,4,9,4);Pages21.Children.Add(b);}
    }
    void PlusMenu21(object sender,RoutedEventArgs e){
        if(busy)return;
        var m=Pop16();bool ok=Current!=null;
        Entry16(m,"Geführter Einstieg   ·   Highlight-Video",()=>GuideClick(this,new()));
        Entry16(m,"Einstellungen   ·   Ordner, Leistung und Tasten",Settings25);
        Entry16(m,"Spurzentrale   ·   Profi-Schnitt",()=>Tracks26(),ok);
        Entry16(m,"Audiostudio 2.0   ·   Gaming-Mix",()=>Audio26(true),ok);
        Entry16(m,"Hardware-Manager   ·   Profile und Test",Hardware251);
        Entry16(m,"Instant Replay   ·   letzte Sekunden sichern",Instant24);
        Entry16(m,"NVIDIA-Aufnahmen …",()=>Folder22(this,new()));
        Entry16(m,wide22?"Ultrawide ausblenden":"Ultrawide   ·   32:9",Toggle22);
        m.Items.Add(new Separator());
        Entry16(m,"Sicherungen und Wiederherstellung …",()=>HistoryRC(this,new()));
        Entry16(m,"Handbuch öffnen",ManualRC);
        Entry16(m,"Neuer Projektreiter",NewTab21);
        Entry16(m,"Weiteres Projekt öffnen …",()=>Open21());
        Entry16(m,"Fehlende Medien suchen …",()=>Open21(true));
        Entry16(m,"Sequenz aus Projekt einsetzen …",Nest21,ok);
        m.Items.Add(new Separator());
        Entry16(m,"Farbstudio   ·   Vorher und Nachher",()=>ColorStudio21(),ok);
        Entry16(m,"Bildlabor   ·   Freistellen und Vergrößern",Lab21,ok);
        Entry16(m,"Regie   ·   Highlights und Sprache",Director21,ok);
        Entry16(m,"Gaming-Assistent 2.0   ·   Pausen und Highlights",Review23,ok);
        Entry16(m,"Gaming   ·   Anzeigen und Shorts",()=>OpenGame(this,new()),ok);
        Entry16(m,"Smart Encoder   ·   MP4 und YouTube",()=>SmartExport(this,new()),ok);
        Entry16(m,"YouTube-Studio   ·   Titelbild, Kapitel und Shorts",()=>YouTube30(this,new()),ok);
        Entry16(m,"Übergangsstudio …",()=>OpenJoin29(this,new()));
        Entry16(m,"Titel- und Animationsstudio …",()=>NewTitle28(this,new()),ok);
        Entry16(m,"Titel, Pfeile und Eingabedaten",Title21,ok);
        Entry16(m,"Animation und Effektvorlagen",()=>Atelier(this,new()),ok);
        Entry16(m,"Schnittbilder vergleichen",()=>Compare21(Max(1,index)),Clips.Length>1);
        m.Items.Add(new Separator());
        RailMenu21(m);
        Entry16(m,"GPU und Sicherungsintervall …",Gpu21);
        Entry16(m,exportJob21!=null?"Stapel anzeigen / abbrechen …":"Projektreiter im Hintergrund exportieren …",Queue21,ok||exportJob21!=null);
        Display16(m,(FrameworkElement)sender,true);
    }
}
