using System.Windows;
using System.Windows.Media;
using System.Diagnostics;

namespace Studio;
public partial class Editor {
    int epochRC;
    long pendingRC;
    bool savingRC;
    string RecoveryPathRC=>Testing?Path.Combine(cache,"Wiederherstellung.svs"):recovery;
    const string HintRC="Sicherungen als Kopie öffnen. Der Punkt am Projektnamen bleibt bis zum manuellen Speichern sichtbar.";
    void MarkRC(string label,bool error=false,string? detail=null){
        ShieldRC.Content=label;
        ShieldRC.Foreground=ColorOf(error?"#FFB28F":"#75EBD4");
        ShieldRC.ToolTip=detail??HintRC;
    }
    void ResetRC(string label){
        epochRC++;pendingRC=0;saver.Stop();MarkRC(label);
    }
    static int DelayRC(long elapsed)=> (int)Math.Clamp(5000-elapsed,1,900);
    void ScheduleRC(){
        if(Testing||quitting)return;
        long now=Environment.TickCount64;
        if(pendingRC==0){pendingRC=now;MarkRC("Sicherung folgt");}
        if(now-pendingRC>=5000&&saver.IsEnabled)return;
        saver.Stop();saver.Interval=TimeSpan.FromMilliseconds(DelayRC(now-pendingRC));saver.Start();
    }
    // Stage a single immutable edit state off the dispatcher. Only the dispatcher can
    // publish it, and only while this project is still unsaved and active.
    async Task BackupRC(bool forceTest=false){
        saver.Stop();
        if(quitting||!dirty||Testing&&!forceTest)return;
        if(savingRC){saver.Interval=TimeSpan.FromMilliseconds(300);saver.Start();return;}
        savingRC=true;pendingRC=0;
        var snapshot=state;int epoch=epochRC;
        string path=RecoveryPathRC;
        string stage=Path.Combine(Home16,".autosave-"+Guid.NewGuid().ToString("N")+".svs");
        bool valid()=>epoch==epochRC&&!quitting&&dirty;
        bool written=false;
        try{
            MarkRC("Sichere …");
            await Task.Run(()=>{
                Directory.CreateDirectory(Path.GetDirectoryName(stage)!);
                Engine.Save(snapshot,stage,false);
                using var stream=File.Open(stage,FileMode.Open,FileAccess.Write,FileShare.None);
                stream.Flush(true);
            });
            if(!valid())return;
            if(File.Exists(path))File.Replace(stage,path,path+".bak");else File.Move(stage,path);
            written=true;
            if(DateTime.UtcNow-lastCopy16>=TimeSpan.FromSeconds(history21)){
                var (key,file)=HistoryPathRC();
                string tmp=file+".tmp";
                try{
                    File.Copy(path,tmp,false);
                    File.Move(tmp,file,false);
                    FinishHistoryRC(key);
                }finally{Engine.Clean(tmp);}
            }
            if(pendingRC==0)MarkRC("Auto "+DateTime.Now.ToString("HH:mm:ss"));
        }catch(Exception e){
            if(!valid())return;
            string msg=(written?"Wiederherstellung gesichert, Verlauf fehlt. ":"Automatische Sicherung fehlgeschlagen. ")+e.Message;
            MarkRC("Sicherung prüfen",true,msg+" Erneuter Versuch in 10 Sekunden. "+HintRC);Note(msg);
            if(!Testing&&!saver.IsEnabled){saver.Interval=TimeSpan.FromSeconds(10);saver.Start();}
        }finally{Engine.Clean(stage);savingRC=false;}
    }
    static List<string> PreserveRC(string path,string copy){
        List<string> saved=[];
        foreach(var (src,dst) in new[]{(path,copy),(path+".bak",Path.ChangeExtension(copy,"vorher.svs"))})
            if(File.Exists(src)){File.Move(src,dst,false);saved.Add(dst);}
        return saved;
    }
    static async Task<(Project data,int index)> ReadRC(IReadOnlyList<string> paths,CancellationToken ct){
        Exception? error=null;
        for(int i=0;i<paths.Count;i++){
            ct.ThrowIfCancellationRequested();
            try{return(await Engine.Load(paths[i],ct),i);}
            catch(OperationCanceledException){throw;}
            catch(Exception e){error=e;}
        }
        throw new IOException("Keine lesbare Kopie. Die Dateien bleiben erhalten. Prüfe unter „Sicherungen“ ältere Stände. "+error?.Message,error);
    }
    async Task RecoverRC(IReadOnlyList<string> paths){
        await Work("Sicherung wird geprüft …",async ct=>{
            var (p,n)=await ReadRC(paths,ct);
            ct.ThrowIfCancellationRequested();
            await Swap21(-1,new(p,null,true,0,[],[],[],Guid.NewGuid().ToString("N")[..10]),false,ct);
            Note((n>0?"Neuester Stand unlesbar. Vorherigen Stand als Kopie geöffnet. ":"Sicherung als Kopie geöffnet. ")+"Bitte unter neuem Namen speichern.");
        });
    }
    internal record RestorePointRC(string File,string Kind,DateTime When){
        public string Name=>Path.GetFileName(File);
        public string Stamp=>When.ToString("dd.MM.yyyy   HH:mm:ss");
    }
    internal List<RestorePointRC> PointsRC(){
        List<RestorePointRC> rows=[];
        void Add(string f,string kind){
            var info=new FileInfo(f);
            if(info.Exists&&!info.Attributes.HasFlag(FileAttributes.ReparsePoint))rows.Add(new(f,kind,info.LastWriteTime));
        }
        Add(RecoveryPathRC,"Aktive Sitzung");Add(RecoveryPathRC+".bak","Vorheriger Stand");
        if(Directory.Exists(Home16))foreach(var f in Directory.EnumerateFiles(Home16,"Sitzung-*.svs"))Add(f,"Frühere Sitzung");
        if(Directory.Exists(History16))foreach(var f in Directory.EnumerateFiles(History16,"*.svs"))Add(f,"Verlauf");
        if(projectPath!=null)Add(projectPath+".bak","Vor dem Speichern");
        return rows.OrderByDescending(x=>x.When).ToList();
    }
    async void HistoryRC(object sender,RoutedEventArgs args){
        if(busy||quitting)return;
        try{
            Pause();
            // The modal preview must not switch to a different generation while the user chooses.
            bool resume=saver.IsEnabled;
            saver.Stop();
            try{
                if(savingRC){Note("Sicherung läuft noch. Gleich erneut öffnen.");return;}
                var win=new RecoveryDeskRC(this,PointsRC());
                if(win.ShowDialog()!=true)return;
                if(win.Choice is {} file)await RecoverRC([file]);
                else if(win.Manual){
                    Archive16(true);MarkRC("Stand "+DateTime.Now.ToString("HH:mm:ss"));
                    Note("Kopie im Versionsverlauf gesichert. Strg+S speichert dein Projekt.");
                }
            }finally{if(resume&&dirty&&!quitting&&!saver.IsEnabled)saver.Start();}
        }catch(Exception ex){Error(ex);}
    }
    void ManualRC(){
        try{
            string file=Path.Combine(AppContext.BaseDirectory,"Handbuch.html");
            if(!File.Exists(file))throw new IOException("Öffne Handbuch.html im entpackten Programmpaket.");
            Process.Start(new ProcessStartInfo(file){UseShellExecute=true});
        }catch(Exception e){Error(e);}
    }
}
