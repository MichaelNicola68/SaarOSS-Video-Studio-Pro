using System.Windows;
using Microsoft.Win32;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace Studio;

internal sealed record Options25 {
    public string Recording {get;init;}="";
    public string Replay {get;init;}="";
    public string Project {get;init;}="";
    public string Export {get;init;}="";
    public string Cache {get;init;}="";
    public bool Hardware {get;init;}=true;
    public int WarnGB {get;init;}=5;
    public int SaveKey {get;init;}=8;
    public int StopKey {get;init;}=10;
    public int Seconds {get;init;}=60;
    public int Rate {get;init;}=30;
    public int Monitor {get;init;}
    public string LoopId {get;init;}="";
    public string MicId {get;init;}="";
    public bool Ding {get;init;}
    public int Cq {get;init;}=21;
    public int Mbit {get;init;}
    public int Profile251 {get;init;}
    public int Preferred251 {get;init;}
    public int Ceiling251 {get;init;}=1280;
    public int Width {get;init;}
    internal static readonly int[] Lengths=[30,60,120,180,300], Rates=[0,10,20,35,50,65,80,100], Cqs=[16,18,21,24,27], Widths=[0,3840,2560,1920];
    internal static string Videos=>Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
    internal string TakeFolder=>Recording==""?Videos:Recording;
    internal string ReplayFolder=>Replay==""?TakeFolder:Replay;
    internal static bool Local(string? s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=178&&s.Length>3&&char.IsAsciiLetter(s[0])&&s[1]==':'&&s[2]=='\\'&&
        !s.AsSpan(2).Contains(':')&&s.IndexOfAny(Path.GetInvalidPathChars())<0&&DriveLocal(s);
    internal static bool DriveLocal(string? s){
        try{return s is {Length:>=3}&&char.IsAsciiLetter(s[0])&&s[1]==':'&&s[2]=='\\'&&new DriveInfo(s[..3]).DriveType!=DriveType.Network;}catch{return false;}
    }
    internal static string StartPath(string? s)=>Local(s)&&Directory.Exists(s)?s:"";
    internal static long Free(string s){
        try{return DriveLocal(s)?new DriveInfo(s[..3]).AvailableFreeSpace:-1;}catch{return -1;}
    }
    internal static string Display(long bytes)=>bytes<0?"Nicht verfügbar":bytes>=1_000_000_000_000?$"{bytes/1e12:0.00} TB":$"{bytes/1e9:0.0} GB";
    internal void Validate(){
        if(Profile251 is <0 or >4||Preferred251 is <0 or >4||Ceiling251 is not (720 or 960 or 1280 or 1920 or 2560)||!Lengths.Contains(Seconds)||Rate is not (30 or 60)||!Rates.Contains(Mbit)||!Cqs.Contains(Cq)||!Widths.Contains(Width)||
            Monitor is <0 or >128||WarnGB is not (1 or 5 or 10 or 20)||LoopId==null||MicId==null||LoopId.Length>1024||MicId.Length>1024)
            throw new IOException("Ungültige Einstellungen. Bitte die Werte prüfen.");
        if(SaveKey==StopKey||SaveKey is <1 or >12||StopKey is <1 or >12)
            throw new IOException("Für Sichern und Stopp zwei verschiedene Funktionstasten wählen.");
        foreach(var f in new[]{Recording,Replay,Project,Export,Cache})
            if(f!=""&&!Local(f))throw new IOException("Bitte lokale Ordner mit höchstens 178 Zeichen wählen.");
    }
    internal static void Writable(string path){
        if(!Local(path)||!Directory.Exists(path))throw new IOException("Lokalen Ordner prüfen   ·   "+path);
        string file=Path.Combine(path,".SaarOSS-"+Guid.NewGuid().ToString("N")+".tmp");
        using var probe=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose);
        probe.WriteByte(0);probe.Flush(true);
    }
    internal static Options25 Read(string file,out string notice){
        notice="";
        foreach(var path in new[]{file,file+".bak"}){
            if(!File.Exists(path))continue;
            try{
                if(new FileInfo(path).Length>32768)throw new IOException();
                var result=JsonSerializer.Deserialize<Options25>(File.ReadAllText(path))??throw new IOException();
                result.Validate();
                if(path!=file)notice="Einstellungen aus der Sicherung geladen.";
                return result;
            }catch{notice="Einstellungen unlesbar. Standardwerte aktiv.";}
        }
        return new();
    }
    internal void Write(string file){
        Validate();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(tmp,JsonSerializer.Serialize(this));
            if(!File.Exists(file))File.Move(tmp,file);
            else{
                _=Read(file,out var warning);
                File.Replace(tmp,file,warning==""?file+".bak":null);
            }
        }finally{Engine.Clean(tmp);}
    }
}

public partial class Editor {
    internal Options25 Setup25=new();
    string SettingsFile25=>Path.Combine(Home16,"Studio25.json");
    string startup25="";
    string Prepare25(){
        if(!Testing)Setup25=Options25.Read(SettingsFile25,out startup25);
        Engine.UseGpu25=Setup25.Hardware;
        string folder=Path.GetTempPath();
        if(Setup25.Cache!=""){
            try{Options25.Writable(Setup25.Cache);folder=Setup25.Cache;}
            catch{startup25="Cache-Ordner nicht erreichbar. Windows-Temp aktiv. Prüfe Studio + → Einstellungen.";}
        }
        var dir=Path.Combine(folder,"SaarOSS-Video-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);Engine.Work25=dir;
        return dir;
    }
    internal void Commit25(Options25 next){
        next.Write(SettingsFile25);Setup25=next;Engine.UseGpu25=next.Hardware;
    }
    internal void CheckKeys25(int save,int stop){
        if(new[]{save,stop}.Any(key=>prefs.Keys.Contains("Strg+Umschalt+F"+key)))
            throw new IOException("Die gewählte Replay-Taste ist im Studio belegt. Bitte die Tastenbelegung prüfen.");
    }
    internal int History25=>(int)history21;
    internal void UpdateHistory25(int seconds){history21=seconds;StoreHeight21();}
    void Settings25(){
        if(busy)return;
        Pause();ReturnToEdit();
        var dialog=new SettingsDesk25(this);
        if(dialog.ShowDialog()==true)Note("Einstellungen gespeichert."+(dialog.Restart?" Neuer Cache-Ordner ab dem nächsten Start.":""));
    }
    void StorageWarning25(){
        var view=new[]{Setup25.ReplayFolder,Setup25.TakeFolder,Setup25.Export,Setup25.Project,cache}.Where(Options25.Local).Select(p=>p[..3]).Distinct(StringComparer.OrdinalIgnoreCase);
        var low=view.Where(path=>Options25.Free(path)<Setup25.WarnGB*1_000_000_000L).ToArray();
        if(startup25!=""||low.Length>0)Note(startup25!=""?startup25:"Speicher knapp oder Laufwerk fehlt   ·   "+string.Join("   ",low)+"   ·   Studio + → Einstellungen");
    }
}

