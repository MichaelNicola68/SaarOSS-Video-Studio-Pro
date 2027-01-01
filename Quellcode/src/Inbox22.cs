using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    record Watch22(string Folder,bool Enabled,bool All,bool Youtube);
    record File22(string Path,string Game,long Bytes,DateTime Changed){
        public string Name=>System.IO.Path.GetFileNameWithoutExtension(Path);
        public string Info=>$"{Changed.ToLocalTime():dd.MM.yyyy   HH:mm}     ·     {Bytes/1048576d:N1} MB";
        public override string ToString()=>Game+"     /     "+Info+"     /     "+Name;
    }
    static string Default22=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"NVIDIA");
    string Config22=>Path.Combine(Home16,"Aufnahmen22.json");
    Watch22 watch22=new("",false,true,false);
    bool allTracks22=>watch22.All;
    readonly System.Windows.Threading.DispatcherTimer clock22=new(){Interval=TimeSpan.FromSeconds(5)};
    File22[] previous22=[],ready22=[];
    int generation22;bool reading22;
    static bool Local22(string path)=>Engine.Local(path)&&Directory.Exists(path)&&!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
    static (File22[] snapshot,File22[] ready) Read22(string dir,File22[] old){
        if(!Local22(dir))throw new IOException("Ordner nicht verfügbar");
        var files=new List<File22>();
        var opts=new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,MaxRecursionDepth=8,AttributesToSkip=FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Hidden};
        foreach(var f in new DirectoryInfo(dir).EnumerateFiles("*",opts)){
            try{
                if(f.Extension.ToLowerInvariant() is not (".mp4" or ".mkv" or ".mov" or ".m4v" or ".avi" or ".webm")||f.Name.StartsWith('.')||f.Length<=0)continue;
                var rel=Path.GetRelativePath(dir,f.FullName).Split(Path.DirectorySeparatorChar);
                files.Add(new(f.FullName,rel.Length>1?rel[0]:new DirectoryInfo(dir).Name,f.Length,f.LastWriteTimeUtc));
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        var previous=old.ToHashSet();var current=files.OrderByDescending(f=>f.Changed).ThenBy(f=>f.Path).Take(1000).ToArray();
        List<File22> ready=[];
        foreach(var item in current)if(previous.Contains(item)){
            try{using var test=new FileStream(item.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(test.Length==item.Bytes&&File.GetLastWriteTimeUtc(item.Path)==item.Changed)ready.Add(item);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return(current,ready.ToArray());
    }
    void Start22(){
        var w=new Watch22(Default22,Directory.Exists(Default22),true,false);
        try{if(File.Exists(Config22))w=JsonSerializer.Deserialize<Watch22>(File.ReadAllText(Config22))??w;}
        catch{w=w with{Enabled=false};}
        clock22.Tick+=async(_,_)=>await Refresh22();Switch22(w);
    }
    void Stop22(){generation22++;clock22.Stop();}
    void Switch22(Watch22 w){
        Stop22();watch22=w;previous22=[];ready22=[];reading22=false;
        Cards22();if(!w.Enabled)return;
        clock22.Start();_=Refresh22();
    }
    async Task Refresh22(){
        if(quitting||!watch22.Enabled||reading22)return;
        int gen=generation22;reading22=true;var folder=watch22.Folder;var old=previous22;
        try{
            var data=await Task.Run(()=>Read22(folder,old));
            if(quitting||generation22!=gen)return;
            previous22=data.snapshot;
            bool changed=!ready22.SequenceEqual(data.ready);
            if(changed)ready22=data.ready;Cards22(changed);
        }catch(Exception){if(gen==generation22&&!quitting){previous22=[];ready22=[];Cards22();SourceFolder22.Content="NVIDIA   ·   Ordner prüfen";}}
        finally{if(gen==generation22)reading22=false;}
    }
    void Cards22(bool rebuild=true){
        SourceFolder22.Content=!watch22.Enabled?"NVIDIA   ·   Ordner wählen …":$"NVIDIA   ·   {ready22.Length} bereit"+(previous22.Length>ready22.Length?"   ·   prüft …":"   ⚙");
        if(!rebuild)return;
        RecordCards22.Children.Clear();if(ready22.Length==0)return;
        RecordCards22.Children.Add(Text20("NEUESTE AUFNAHMEN",11,"#7CEAD6"));
        foreach(var f in ready22.Take(3)){
            var stack=new StackPanel();
            var game=Text20("＋   "+f.Game,14,"#D3FBF3");game.TextWrapping=TextWrapping.NoWrap;game.TextTrimming=TextTrimming.CharacterEllipsis;game.Margin=new(0,0,0,3);
            stack.Children.Add(game);
            var info=Text20(f.Info,11);info.Margin=new(0);stack.Children.Add(info);
            var b=new Button{Content=stack,Background=ColorOf("#1F3541"),Margin=new(0,0,0,5),Padding=new(8,6,8,6),HorizontalContentAlignment=HorizontalAlignment.Left,ToolTip=f.Name+"\nAufnahme an die Zeitleiste anhängen."};
            ToolTipService.SetShowOnDisabled(b,true);b.Click+=(_,_)=>Take22([f]);RecordCards22.Children.Add(b);
        }
        RecordCards22.Children.Add(Text20("IM PROJEKT",11));
    }
    async void Take22(File22[] files)=>await TakeAsync22(files);
    async Task TakeAsync22(File22[] files){
        if(busy||files.Length==0||MainLocked())return;
        Pause();ReturnToEdit();
        await Work("Aufnahmen und Tonspuren einlesen …",async ct=>{
            List<Clip> input=[];
            foreach(var f in files){
                using var hold=new FileStream(f.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(hold.Length!=f.Bytes||File.GetLastWriteTimeUtc(f.Path)!=f.Changed)throw new IOException("Datei wurde noch verändert. Bitte kurz warten.");
                var src=await Engine.Probe(f.Path,ct);
                input.Add(new(src,0,src.Duration));
            }
            await Import22(input,allTracks22,watch22.Youtube,false,ct);
        });
    }
    void Folder22(object sender,RoutedEventArgs e){if(!busy){Pause();Dialog22().ShowDialog();}}
    Window Dialog22(){
        var root=Sheet20("NVIDIA-Aufnahmen");var w=Modal20("NVIDIA-Aufnahmen",root,790);
        string folder=watch22.Folder;
        var path=Text20(folder,13,"#84E5CF");path.TextWrapping=TextWrapping.NoWrap;path.TextTrimming=TextTrimming.CharacterEllipsis;path.ToolTip=folder;path.VerticalAlignment=VerticalAlignment.Center;
        var top=new DockPanel();var browse=Action20("Ordner wählen …","Wähle den lokalen Aufnahmeordner mit den Spielordnern aus.");
        DockPanel.SetDock(browse,Dock.Right);top.Children.Add(browse);top.Children.Add(path);root.Children.Add(top);
        CheckBox Option(string label,bool value,string tip){
            var box=new CheckBox{Content=label,IsChecked=value,ToolTip=tip,Margin=new(0,10,0,3)};
            root.Children.Add(box);return box;
        }
        var active=Option("Diesen Ordner im Studio beobachten",watch22.Enabled,"Alle fünf Sekunden lokal prüfen. Die neuesten 1.000 Videos werden berücksichtigt.");
        var tracks=Option("Weitere Tonspuren aus Videos separat einfügen",allTracks22,"Gilt auch beim normalen Import. A1 bleibt der erste Ton, weitere Spuren erhalten eigene Regler.");
        var fit=Option("Bei neuer 32:9-Aufnahme mit 16:9 für YouTube starten",watch22.Youtube,"Beim ersten Clip im leeren Projekt auf 2560 × 1440 zuschneiden. Über Gaming den Ausschnitt ändern.");
        root.Children.Add(Text20("Die Dateien bleiben am Originalort. Erst beim Einfügen liest das Studio Bild und Ton ein. Bei gemischtem Ton gibt es nur A1.",13));
        var filter=new TextBox{ToolTip="Spiel, Aufnahmedatum oder Dateiname eingeben, z. B. Diablo oder Highlights.",Padding=new(8,5,8,5),Margin=new(0,5,0,6)};
        root.Children.Add(Text20("Suche nach Spiel, Datum oder Dateiname",14,"#EAF6FF"));root.Children.Add(filter);
        var list=new ListBox{Height=216,Background=ColorOf("#111925"),Foreground=ColorOf("#D3E5F6"),BorderBrush=ColorOf("#35485D"),SelectionMode=SelectionMode.Extended,ToolTip="Mehrere Aufnahmen mit Strg oder Umschalt markieren. Die Auswahl wird in zeitlicher Reihenfolge eingefügt."};
        root.Children.Add(list);
        var status=Text20("",13,"#7EEDD7");root.Children.Add(status);
        var buttons=new WrapPanel();var save=Action20("Einstellungen speichern","Geänderten Ordner und Optionen anwenden und die Suche starten.");
        var add=Action20("Auswahl einfügen","Einstellungen speichern und die gewählten Videos an V1 anhängen.",true);
        var cancel=Action20("Schließen","Ohne Änderungen schließen.");cancel.IsCancel=true;
        buttons.Children.Add(add);buttons.Children.Add(save);buttons.Children.Add(cancel);root.Children.Add(buttons);
        void Fill(){
            var selected=list.SelectedItems.Cast<File22>().ToArray();
            var found=ready22.Where(i=>i.ToString().Contains(filter.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)).ToArray();
            bool valid=active.IsChecked==true&&Same22(folder,watch22.Folder)&&watch22.Enabled;
            list.ItemsSource=valid?found:Array.Empty<File22>();
            foreach(var i in selected)if(list.Items.Contains(i))list.SelectedItems.Add(i);
            status.Text=!valid?"Einstellungen speichern, um die Ordnerauswahl anzuwenden.":$"{found.Length} Treffer   ·   {SourceFolder22.Content}   ·   Mehrfachauswahl mit Strg";
            ToolTipService.SetShowOnDisabled(add,true);add.IsEnabled=valid&&list.SelectedItems.Count>0;
        }
        browse.Click+=(_,_)=>{var pick=new OpenFolderDialog{Title="Lokalen Aufnahmeordner wählen"};if(pick.ShowDialog(w)==true){folder=pick.FolderName;path.Text=folder;path.ToolTip=folder;active.IsChecked=true;Fill();}};
        filter.TextChanged+=(_,_)=>Fill();active.Checked+=(_,_)=>Fill();active.Unchecked+=(_,_)=>Fill();
        list.SelectionChanged+=(_,_)=>add.IsEnabled=list.SelectedItems.Count>0;
        void Apply(bool insert){
            try{
                var next=new Watch22(folder,active.IsChecked==true,tracks.IsChecked==true,fit.IsChecked==true);
                if(next.Enabled&&!Local22(folder))throw new IOException("Bitte einen erreichbaren lokalen Ordner auswählen.");
                var chosen=list.SelectedItems.Cast<File22>().OrderBy(f=>f.Changed).ToArray();
                Directory.CreateDirectory(Home16);
                string temp=Config22+"."+Guid.NewGuid().ToString("N");File.WriteAllText(temp,JsonSerializer.Serialize(next));File.Move(temp,Config22,true);
                if(next.Folder!=watch22.Folder||next.Enabled!=watch22.Enabled)Switch22(next);else watch22=next;
                w.Close();if(insert)Take22(chosen);
            }catch(Exception ex){status.Text=ex.Message;}
        }
        save.Click+=(_,_)=>Apply(false);add.Click+=(_,_)=>Apply(true);
        var refresh=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        var last=ready22;object? label=SourceFolder22.Content;
        refresh.Tick+=(_,_)=>{if(last!=ready22||!Equals(label,SourceFolder22.Content)){last=ready22;label=SourceFolder22.Content;Fill();}};
        w.Loaded+=(_,_)=>refresh.Start();w.Closed+=(_,_)=>refresh.Stop();Fill();return w;
    }
}
