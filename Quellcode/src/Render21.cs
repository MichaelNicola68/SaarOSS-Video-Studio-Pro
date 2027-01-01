using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    CancellationTokenSource? exportJob21;
    string progress21="";
    static async Task<string> Nvidia21(){
        var si=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe")){
            UseShellExecute=false,RedirectStandardOutput=true,CreateNoWindow=true,ArgumentList={"--query-gpu=name,utilization.gpu,memory.used,memory.total,utilization.encoder","--format=csv,noheader,nounits"}};
        using var p=System.Diagnostics.Process.Start(si)??throw new IOException();
        using var timer=new CancellationTokenSource(4500);
        try{
            var output=await p.StandardOutput.ReadToEndAsync(timer.Token);await p.WaitForExitAsync(timer.Token);
            var fields=output.Split('\n')[0].Split(',',StringSplitOptions.TrimEntries);
            if(fields.Length!=5)throw new IOException("Keine NVIDIA-Messdaten.");
            return $"{fields[0]}\nGPU   {fields[1]} %      ·      NVENC   {fields[4]} %\nGrafikspeicher   {fields[2]} / {fields[3]} MiB";
        }catch{try{p.Kill();}catch{}throw;}
    }
    void Gpu21(){
        var root=Sheet20("Grafikkarte und Sicherungen");var w=Modal20("Leistung",root,560);
        var label=Text20("Messwerte werden geladen …",17,"#78E4D6");root.Children.Add(label);
        root.Children.Add(Text20("H.264-Export über "+Engine.Name251(false)+". Automatische Vorschau passt die Auflösung an das Projekt an. Proxys lassen sich im Menü Studio erstellen."));
        var fields=new[]{10,30,60,120,300,600,1800};
        var times=new ComboBox{ItemsSource=fields.Select(n=>n<60?n+" Sekunden":n/60+" Min."),SelectedIndex=Array.IndexOf(fields,(int)history21),ToolTip="Mindestabstand zwischen zwei automatisch gesicherten Projektständen."};
        root.Children.Add(Text20("Versionsverlauf bei Änderungen   ·   bis zu 20 Stände"));root.Children.Add(times);
        root.Children.Add(Text20("Die Sicherung zur Wiederherstellung bleibt zusätzlich aktiv."));
        var save=Action20("Übernehmen","Intervall für den Verlauf speichern.",true);root.Children.Add(save);
        save.Click+=(_,_)=>{if(times.SelectedIndex>=0)history21=fields[times.SelectedIndex];StoreHeight21();w.Close();};
        var watch=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};bool active=false;
        async void Read(object? sender,EventArgs args){
            if(active)return;active=true;try{label.Text=await Nvidia21();}catch{label.Text="Weitere Messwerte findest du im Hardware-Manager.";}finally{active=false;}
        }
        watch.Tick+=Read;w.Closed+=(_,_)=>watch.Stop();watch.Start();Read(null,EventArgs.Empty);w.ShowDialog();
    }
    async Task Batch21((Project data,string name)[] jobs,string dir,CancellationToken ct){
        int n=0;
        foreach(var (data,name) in jobs){
            ct.ThrowIfCancellationRequested();n++;
            var path=Path.Combine(dir,$"{n:00} - {name[..Min(name.Length,64)]}.mp4");
            var value=await Vault19.Validate(data,ct);
            var time251=System.Diagnostics.Stopwatch.StartNew();
            void Show(double t){progress21=$"Export {n}/{jobs.Length}   ·   {name}   ·   {100*Clamp(t,0,1):0} %"+Eta251(t,time251.Elapsed.TotalSeconds);Dispatcher.InvokeAsync(()=>{if(exportJob21!=null)Note(progress21);});}
            Show(0);await Engine.Render(value,path,false,ct,Show,960,WriteTitle,WriteAsset,ArtStudio.Write);
        }
    }
    async void Queue21(){
        if(exportJob21!=null){
            if(MessageBox.Show(this,progress21+"\nStapel abbrechen? Fertige Filme bleiben erhalten.","Stapelexport",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)exportJob21?.Cancel();
            return;
        }
        var jobs=tabs21.Select((s,i)=>(s??Capture21(),i)).Where(x=>x.Item1.Data.Clips.Length>0).Select(x=>(data:x.Item1.Data,name:Path.GetFileNameWithoutExtension(x.Item1.File)??"Entwurf "+(x.i+1))).ToArray();
        if(jobs.Length==0)return;
        var panel=Sheet20("Im Hintergrund exportieren");var w=Modal20("Stapelexport",panel,550);
        panel.Children.Add(Text20("Jedes Projekt verwendet seine eigenen Ausgabeeinstellungen. Änderungen nach dem Start sind im laufenden Export nicht enthalten."));
        var list=jobs.Select(x=>new CheckBox{IsChecked=true,Content=x.name+"   ·   "+Time(Engine.Length(x.data)),Margin=new(0,6,0,9),Foreground=Brushes.White,ToolTip="Dieses Projekt exportieren"}).ToArray();
        foreach(var item in list)panel.Children.Add(item);
        var go=Action20("Zielordner auswählen","Neuen Unterordner anlegen und Stapel starten.",true);go.Click+=(_,_)=>{if(list.Any(b=>b.IsChecked==true))w.DialogResult=true;};panel.Children.Add(go);
        if(w.ShowDialog()!=true)return;
        var f=new OpenFolderDialog{Title="Zielordner für die Filme"};if(f.ShowDialog(this)!=true)return;
        exportJob21=new();
        try{var dir=Vault19.Folder(f.FolderName,"Stapelexport");await Batch21(jobs.Where((_,i)=>list[i].IsChecked==true).ToArray(),dir,exportJob21.Token);Note("Stapel fertig   ·   "+dir);}
        catch(OperationCanceledException){Note("Stapel abgebrochen. Bereits fertige Dateien bleiben erhalten.");}catch(Exception e){Error(e);}
        finally{exportJob21.Dispose();exportJob21=null;}
    }
    async void Child21(int id,string file,bool update){
        if(!File.Exists(file)){Note("Sequenzprojekt fehlt. "+file);return;}
        if(MessageBox.Show(this,"Verknüpftes Projekt laden?\n"+file,"Sequenz",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
        var old=Clips[id];string? target=null;
        if(update){
            if(MainLocked())return;
            var save=new SaveFileDialog{InitialDirectory=Options25.StartPath(Setup25.Export),Filter="Video|*.mp4",FileName=Path.GetFileNameWithoutExtension(file)+"-Aktualisiert.mp4",Title="Neue Fassung der Sequenz speichern"};
            if(save.ShowDialog(this)!=true)return;target=save.FileName;
        }
        await Work("Sequenz laden …",async ct=>{
            var p=await Engine.Load(file,ct);
            if(!update){
                await Swap21(-1,new(p,file,false,0,[],[],[],Guid.NewGuid().ToString("N")[..10]),false,ct);return;
            }
            if(Engine.Length(p)+.01<old.End)throw new IOException("Neue Fassung kürzer als der benutzte Bereich. Bitte zuerst den Clip im Hauptprojekt kürzen.");
            await Engine.Render(p,target!,false,ct,null,960,WriteTitle,WriteAsset,ArtStudio.Write);
            var src=await Engine.Probe(target!,ct);var a=Clips.ToArray();
            a[id]=old with{Media=src,End=Min(old.End,src.Duration)};
            var result=await Vault19.Validate(state with{Clips=a},ct);Remember();state=result;index=id;media.Add(src);Refresh(a[id].Start);await Thumbs(ct);
        });
    }
    async void Nest21(){
        if(Current==null||MainLocked())return;
        var f=new OpenFileDialog{Title="Sequenz als eigenständige MP4-Kopie einsetzen",Filter="Videoprojekt|*.svs"};
        if(f.ShowDialog(this)!=true)return;
        var save=new SaveFileDialog{InitialDirectory=Options25.StartPath(Setup25.Export),Filter="Video|*.mp4",FileName=Path.GetFileNameWithoutExtension(f.FileName)+"-Sequenz.mp4",Title="Neue Filmdatei speichern und als Clip einfügen"};
        if(save.ShowDialog(this)!=true)return;
        var t=ProjectTime;
        await Work("Sequenz als eigenständigen Clip rendern …",async ct=>{
            var p=await Engine.Load(f.FileName,ct);if(p.Clips.Length==0)throw new IOException("Die Sequenz ist leer.");
            await Engine.Render(p,save.FileName,false,ct,null,960,WriteTitle,WriteAsset,ArtStudio.Write);
            var m=await Engine.Probe(save.FileName,ct);
            await PasteData20(new([new(m,0,m.Duration,Nested:f.FileName)],[]),t,ct);
        });
    }
}
