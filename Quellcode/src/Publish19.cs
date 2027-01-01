using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.RegularExpressions;
using static System.Math;
namespace Studio;
public partial class Editor {
    internal sealed partial class Production19:Window {
        static string Stamp19(double t)=>TimeSpan.FromSeconds(t).ToString(t>=3600?@"hh\:mm\:ss":@"mm\:ss");
        internal static BitmapSource Cover(BitmapSource source,string title,string channel,bool right,int accent){
            var v=new DrawingVisual();var color=Ink19(new[]{"#5AEAD2","#FFC575","#C6A0FF","#F88178"}[accent]);
            using(var g=v.RenderOpen()){
                double scale=Max(1280d/source.PixelWidth,720d/source.PixelHeight);
                double w=source.PixelWidth*scale,h=source.PixelHeight*scale;
                g.DrawImage(source,new Rect((1280-w)/2,(720-h)/2,w,h));
                g.DrawRectangle(new LinearGradientBrush(Color.FromArgb(245,7,13,26),Color.FromArgb(10,7,13,26),right?180:0),null,new Rect(0,0,1280,720));
                double left=right?484:64;
                void Text(string s,int y,int size,Brush ink,int lines){
                    var ft=new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),size,ink,1){MaxTextWidth=732,MaxLineCount=lines,Trimming=TextTrimming.CharacterEllipsis};
                    g.DrawText(ft,new Point(left,y));
                }
                g.DrawRectangle(color,null,new Rect(left,131,84,8));Text(channel.ToUpperInvariant(),157,30,color,1);
                Text(title,222,86,Brushes.White,3);
            }
            var b=new RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);b.Render(v);b.Freeze();return b;
        }
        internal static void Jpg(BitmapSource bmp,string path){
            var enc=new JpegBitmapEncoder{QualityLevel=92};enc.Frames.Add(BitmapFrame.Create(bmp));using var fs=new FileStream(path,FileMode.CreateNew);enc.Save(fs);
        }
        internal static string Chapters(Project p){
            var marks=(p.Notes??[]).Where(m=>m.At<Engine.Length(p)).OrderBy(m=>m.At).ToList();
            if(marks.Count==0){
                var starts=CutPlanner.Times(p);
                for(int i=0;i<starts.Length;i++)marks.Add(new(starts[i],p.Clips[i].Caption.Length>0?p.Clips[i].Caption:"Kapitel "+(i+1),0));
            }
            if(marks.Count==0||marks[0].At>=1)marks.Insert(0,new(0,"Start",0));
            return string.Join("\r\n",marks.GroupBy(m=>Floor(m.At)).Select(g=>Stamp19(g.Key)+"   "+g.First().Text.Replace('\n',' ')));
        }
        void Channel(){
            subtitle.Text="Gestalte ein Titelbild aus einem V1-Standbild. Speichere Titel, Beschreibung und Kapitel lokal. Es erfolgt kein Upload.";
            Add19(Btn("YouTube-Studio öffnen …",()=>Back(()=>editor.YouTube30(editor,new())),"Titelbilder, Kapitel, Texte, Shorts und Ausgabe. Speichere eigene Texte in dieser Ansicht vor dem Wechsel.",true));
            var channel=Choice(new[]{"Saarland-Gamer.de","SaarOSS.de"});channel.IsEditable=true;
            var title=Field(Path.GetFileNameWithoutExtension(p.Clips[ix].Media.Path),"Videotitel und Text auf dem Titelbild");title.MaxLength=100;
            var desc=Field(Chapters(p),"Hier Beschreibung und Kapitel direkt bearbeiten.",4);
            var side=Choice(new[]{"Links","Rechts"});var color=Choice(new[]{"Mint","Gold","Lavendel","Koralle"});
            var pic=new Image{Height=240,Stretch=Stretch.Uniform};BitmapSource? frame=null;
            var tips=new WrapPanel();
            void Draw(){if(frame!=null)pic.Source=Cover(frame,title.Text,channel.Text,side.SelectedIndex==1,Max(0,color.SelectedIndex));}
            async Task Choose(double t,CancellationToken ct){frame=await Frame(t,1280,ct);Draw();Say("Bild bei "+SoundRoom.Stamp(t));}
            side.SelectionChanged+=(_,_)=>Draw();color.SelectionChanged+=(_,_)=>Draw();title.TextChanged+=(_,_)=>Draw();channel.LostKeyboardFocus+=(_,_)=>Draw();
            Add19(Split19(Card(Stack(Label19("Kanal und Titel"),channel,title,Split19(side,color),Txt("Beschreibung und Kapitel"),desc)),
                Card(Stack(Label19("Thumbnail   ·   1280 × 720"),pic,Row(AsyncBtn("Zeitzeiger",ct=>Choose(At,ct)),AsyncBtn("Bilder vorschlagen",async ct=>{
                    var s=await Scan(ct);tips.Children.Clear();
                    foreach(var x in s.Hits.OrderByDescending(x=>x.Score).Take(5)){
                        double t=(x.A+x.B)/2;var pick=AsyncBtn(Stamp19(t),c=>Choose(t,c),"Bild bei "+Stamp19(t)+" auswählen");
                        pick.Content=Stack(new Image{Width=94,Height=54,Source=await Frame(t,180,ct)},Txt(Stamp19(t),12));tips.Children.Add(pick);
                    }
                    if(tips.Children.Count==0)Say("Keine hellen Szenen gefunden. Wähle den Zeitzeiger.");
                })))),1.05),tips,
                Row(Btn("Titelbild und Text speichern",()=>{
                    if(frame==null)throw new IOException("Zuerst ein Bild auswählen.");
                    Draw();if(Folder19("Ziel für Titelbild und Text") is not string path)return;
                    var folder=Vault19.Folder(path,"YouTube");Jpg((BitmapSource)pic.Source,Path.Combine(folder,"Titelbild.jpg"));
                    File.WriteAllText(Path.Combine(folder,"Video.txt"),title.Text+"\r\n"+channel.Text+"\r\n\r\n"+desc.Text);Say("Gespeichert   ·   "+folder);
                },"Neuer Unterordner mit JPG und Textdatei",true),Btn("Intro und Outro einfügen",()=>Apply19(Edit19.Channel(p,title.Text,channel.Text)),"Kurze animierte Einblendungen über dem Anfang und Ende des Videos"),Btn("Mehrere Formate",()=>Switch(10))),
                Txt("Die Kapitel verwenden Markierungen oder Clipanfänge. Prüfe die Zeiten vor dem Veröffentlichen. Titelbild ohne zusätzliche Spuren.",13));
        }
        static readonly string[] formats19=["HD   ·   720p","Full HD   ·   1080p","Hochformat   ·   9:16","Quadrat   ·   1:1","UHD   ·   2160p","YouTube   ·   1440p"];
        internal static async Task Export19(Project project,int[] formats,string dir,Action<string> info,CancellationToken ct){
            foreach(int n in formats){
                string target=Path.Combine(dir,$"Film-{n}.mp4");
                await Engine.Render(project with{Format=n},target,false,ct,r=>info($"{formats19[n-1]}   ·   {r:P0}"),960,WriteTitle,WriteAsset,ArtStudio.Write);
            }
        }
        void Batch(){
            subtitle.Text="Mehrere MP4-Dateien in einem Durchgang erstellen. Für einen anderen Ausschnitt zuerst Ultrawide verwenden.";
            var checks=formats19.Select((s,i)=>Check19(s,i+1==(p.Format==0?2:p.Format))).ToArray();
            int[] Selected(){
                var a=Enumerable.Range(1,6).Where(i=>checks[i-1].IsChecked==true).ToArray();
                if(a.Length==0)throw new IOException("Mindestens ein Format wählen.");return a;
            }
            var dirLabel=Txt("Für jede Ausgabe entsteht ein eigener Ordner. Abbrechen erhält fertiggestellte Filme.");
            Add19(Card(Stack(Label19("Lokale Warteschlange"),Split19(Stack(checks[..3]),Stack(checks[3..])),Row(AsyncBtn("Auswahl exportieren",async ct=>{
                var ids=Selected();
                if(editor.autoAudit19){
                    var audit=await Scan(ct);
                    if(MessageBox.Show(this,$"Schwarzbilder {audit.Black.Count}   ·   Pegelwarnungen {audit.Peaks.Count}   ·   mögliche Pausen {audit.Idle.Count}\n\nJetzt exportieren? Einzelheiten findest du in der Qualitätskontrolle.","Stapelprüfung",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes){Switch(0);return;}
                }
                if(Folder19("Ordner für die Filme wählen") is not string parent)return;
                var dir=Vault19.Folder(parent,"Filme");dirLabel.Text=dir;await Export19(p,ids,dir,Say,ct);Say($"{ids.Length} Filme exportiert   ·   "+dir);
            },"Nacheinander auf der lokalen Grafikkarte rendern",true),Btn("Zur Qualitätskontrolle",()=>Switch(0))),dirLabel)),
            Card(Stack(Label19("Arbeit auf weitere Rechner aufteilen"),Txt("Das Renderpaket kopiert alle verwendeten Medien und erstellt pro Format einen eigenen Auftrag. Übertrage es vollständig auf jeden kompatiblen PC. Unter „Projekte“ einen anderen Auftrag pro PC prüfen, öffnen und exportieren. Keine Netzwerkverbindung und keine automatische Verteilung."),
            AsyncBtn("Renderpaket erstellen",async ct=>{
                var ids=Selected();if(Folder19("Ordner für Renderpaket") is not string parent)return;Say("Paket geprüft   ·   "+await Vault19.Archive(p,parent,ids,Say,ct));
            },"Enthält auch Originalaufnahmen und ausgeblendete Quellen. Nur auf eigene vertrauenswürdige Geräte kopieren."))));
        }
        void Vault(){
            subtitle.Text="Projektstände vergleichen und als eigene Kopie öffnen. Neue Rücksicherungen überschreiben deine Arbeit nicht.";
            var list=List19(225);var image=new Image{Height=147};var result=Txt("Stand auswählen und prüfen oder eine .svs-Datei öffnen.");Project? other=null;
            var dir=Path.Combine(home,"Verlauf");
            var files=Directory.Exists(dir)?Directory.GetFiles(dir,"*.svs").OrderDescending().Take(200).ToList():[];
            var recovery=Path.Combine(home,"Wiederherstellung.svs");if(File.Exists(recovery))files.Insert(0,recovery);
            list.ItemsSource=files.Select(Path.GetFileNameWithoutExtension).ToArray();
            async Task PreviewFile(string path,CancellationToken ct){
                var q=await Engine.Load(path,ct);image.Source=q.Clips.Length==0?null:await Tracking.Still(q.Clips[0],q.Clips[0].Start,480,false,ct);
                other=q;result.Text=Vault19.Compare(p,q);Say("Vergleich   ·   "+Path.GetFileName(path));
            }
            list.SelectionChanged+=(_,_)=>{other=null;image.Source=null;result.Text="Gewählten Stand prüfen.";};
            Add19(Split19(Card(Stack(Label19("Verlauf und Wiederherstellung"),list,Row(AsyncBtn("Stand prüfen",async ct=>{if(list.SelectedIndex<0)throw new IOException("Bitte einen Stand wählen.");await PreviewFile(files[list.SelectedIndex],ct);}),AsyncBtn("Datei vergleichen",async ct=>{
                if(Pick("Projekte|*.svs;*.svs.bak","Projektstand vergleichen") is string path)await PreviewFile(path,ct);
            })))),Card(Stack(Label19("Vergleich mit aktuellem Schnitt"),image,result,Btn("Als Kopie öffnen",()=>Apply19(other??throw new IOException("Zuerst einen Projektstand prüfen."),0,true),"Kopie als neues Projekt öffnen",true)))),
            Card(Stack(Label19("Sicherung mit Originaldateien"),Txt("Das Archiv enthält auch ausgeblendete Medien, getrennte Tondateien und Kommentare. Die Prüfsummen helfen beim Erkennen von Kopierfehlern."),
            Row(AsyncBtn("Archiv erstellen",async ct=>{if(p.Clips.Length==0)throw new IOException("Projekt laden.");if(Folder19("Ziel für Sicherung") is string target)Say("Gesichert   ·   "+await Vault19.Archive(p,target,[],Say,ct));}),
            AsyncBtn("Paket prüfen und öffnen",async ct=>{if(Pick("Archiv oder Auftrag|Archiv.svs;Auftrag-*.svs","Sicherung oder Renderauftrag öffnen") is string f){Say("Medien und Prüfsummen prüfen …");Apply19(await Vault19.Restore(f,ct),0,true);}},"Kopiertes Archiv am neuen Speicherort prüfen und Medien neu verknüpfen",true)))));
        }
        void Templates(){
            subtitle.Text="Speichere den Schnitt als Vorlage. Die Kopie behält Zeiten, Übergänge, Effekte und Spuren. Originalmedien bleiben verknüpft.";
            string folder=Path.Combine(home,"Projektvorlagen");
            var name=Field("Neue Folge","Name für eine neue Vorlage");var list=Choice(Array.Empty<string>());
            var title=Field("Mein Video","Ersetzt {Titel}");var number=Field("01","Ersetzt {Folge}");var channel=Field("Saarland-Gamer.de","Ersetzt {Kanal}");
            var sources=new StackPanel();var swap=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            Project? draft=null;
            void LoadNames(){list.ItemsSource=Directory.Exists(folder)?Directory.GetFiles(folder,"*.svs").Select(Path.GetFileNameWithoutExtension).Order().ToArray():[];list.SelectedIndex=0;}
            LoadNames();
            list.SelectionChanged+=(_,_)=>{sources.Children.Clear();swap.Clear();draft=null;};
            Add19(Card(Stack(Label19("Vorlagenmanager"),Txt("Setze in deinen Texten vor dem Speichern die Platzhalter {Titel}, {Folge} und {Kanal} ein. Vorhandene Vorlagen bleiben erhalten."),
                Split19(Stack(name,Btn("Aktuellen Schnitt speichern",()=>{
                    if(p.Clips.Length==0)throw new IOException("Zuerst ein Projekt laden.");
                    Directory.CreateDirectory(folder);string file=Path.Combine(folder,Safe19(name.Text)+".svs");Engine.Save(p,file,false);LoadNames();list.SelectedItem=name.Text.Trim();Say("Vorlage gespeichert.");
                })),Stack(list,Btn("Quellen anzeigen",()=>{
                    if(list.SelectedItem is not string sel)throw new IOException("Keine Vorlage ausgewählt.");
                    var file=Path.Combine(folder,sel+".svs");if(new FileInfo(file).Length>16000000)throw new IOException("Vorlage zu groß.");
                    var obj=JsonSerializer.Deserialize<Project>(File.ReadAllBytes(file))!;
                    if(obj.Version is <1 or >17)throw new IOException("Unbekannte Vorlage.");
                    draft=obj;swap.Clear();sources.Children.Clear();
                    foreach(var f in Vault19.Paths(obj)){
                        var label=Txt(Path.GetFileName(f));label.ToolTip=f;
                        sources.Children.Add(Split19(label,Btn("Ersetzen …",()=>{if(Pick("Mediendatei|*.*","Ersatz für "+Path.GetFileName(f)) is string replacement){swap[f]=replacement;label.Text=Path.GetFileName(f)+"   →   "+Path.GetFileName(replacement);}},"Alle Vorkommen ersetzen. Der Ersatz muss für die Schnittzeiten lang genug sein."),2));
                    }
                }))))),Card(Stack(Label19("Neue Folge"),Split19(Stack(Txt("Titel"),title),Split19(Stack(Txt("Folge"),number),Stack(Txt("Kanal"),channel))),sources,AsyncBtn("Neue Folge als Kopie öffnen",async ct=>{
                    var q=Vault19.Fill(draft??throw new IOException("Vorlage wählen und Quellen anzeigen."),swap,title.Text,number.Text,channel.Text);Apply19(await Vault19.Validate(q,ct),0,true);
                },"Medien, Zeitfenster und Texte prüfen. Die Vorlage bleibt unverändert.",true))));
        }
    }
}
