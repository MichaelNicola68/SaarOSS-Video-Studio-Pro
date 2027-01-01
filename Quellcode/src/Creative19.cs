using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.RegularExpressions;
using static System.Math;
namespace Studio;
public partial class Editor {
    internal sealed partial class Production19:Window {
        internal Task<BitmapSource> Frame(double pos,int width,CancellationToken ct,bool raw=false,Clip? alternate=null){
            var times=CutPlanner.Times(p);int i=Max(0,Array.FindLastIndex(times,t=>t<=pos));var c=alternate??p.Clips[i];
            return Tracking.Still(c,c.Start+pos-times[i],width,raw,ct);
        }
        void Rhythm(){
            subtitle.Text="Takt aus einer lokalen Tonquelle schätzen. Der Assistent analysiert bis zu drei Minuten und setzt ein gleichmäßiges Raster.";
            var tracks=editor.SoundSources();var src=Choice(tracks,Max(0,Array.FindIndex(tracks,t=>t.Id==lane&&lane>=0)),"Wähle eine Spur mit deutlichen Schlägen.");
            var bpm=Field("120","Tempo von 40 bis 240 Schlägen je Minute.");var phase=Field("0","Zeit des ersten Schlags in Projektsekunden.");var step=Choice(new[]{"Jeder Schlag","Jeder 2. Schlag","Jeder 4. Schlag","Jeder 8. Schlag"},2);
            var view=Txt("Wähle eine Musikspur oder trage das Tempo selbst ein.");double limit=end;
            double[] Beats(){
                double start=double.Parse(phase.Text.Replace(',','.'),CultureInfo.InvariantCulture);
                double speed=double.Parse(bpm.Text.Replace(',','.'),CultureInfo.InvariantCulture);
                if(speed is <40 or >240||!double.IsFinite(start)||!double.IsFinite(speed)||start<0||start>=limit)throw new IOException("Tempo oder Beginn prüfen.");
                return Enumerable.Range(0,30000).Select(i=>start+i*60/speed).TakeWhile(t=>t<limit).ToArray();
            }
            src.SelectionChanged+=(_,_)=>{limit=end;phase.Text="0";view.Text="Neue Quelle gewählt. Takt erneut prüfen.";};
            Add19(Card(Stack(Label19("Musikquelle"),src,Row(AsyncBtn("Takt erkennen",async ct=>{
                if(src.SelectedItem is not AudioTrack t)throw new IOException("Zuerst eine Tonspur hinzufügen.");
                var result=await Rhythm19(t.Source.Media,t.Source.Start,t.At,t.Source.Length,ct);
                if(result.bpm==0)throw new IOException("Kein stabiler Takt. Tempo und Beginn bitte von Hand setzen.");
                limit=t.End;bpm.Text=result.bpm.ToString();phase.Text=Engine.N(result.beats[0]);view.Text=$"{result.beats.Length} Schläge geschätzt. Prüfe den ersten Einsatz und das Tempo vor dem Schnitt.";
            },"Erkennt wiederkehrende Lautstärkeanstiege",true),Btn("Gelbe Linie als Beginn",()=>{phase.Text=Engine.N(At);limit=end;})),view)),
            Card(Stack(Label19("Taktraster"),Split19(Split19(Stack(Txt("Schläge / Minute"),bpm),Stack(Txt("Beginn in s"),phase)),Stack(Txt("Abstand"),step)),
            Row(Btn("Taktmarken setzen",()=>{
                var marks=Beats().Where((_,i)=>i%(1<<step.SelectedIndex)==0).Select((t,i)=>new Bookmark(t,"Takt "+(i+1),3)).ToArray();
                if((p.Notes?.Length??0)+marks.Length>2000)throw new IOException("Mehr als 2000 Marken. Abstand vergrößern.");
                Apply19(p with{Notes=(p.Notes??[]).Concat(marks).OrderBy(n=>n.At).ToArray()});
            }),Btn("Schnitte ausrichten",()=>Apply19(Edit19.Align(p,Beats())),"Schnitt oder Blendenmitte zum nächsten Schlag bewegen, sofern beide Quellen genug Material haben. Zusatzspuren bleiben an Ort und Stelle."),Btn("V1 teilen",()=>Apply19(Edit19.Beats(p,Beats(),1<<step.SelectedIndex,false)),"V1 an den Taktmarken teilen, ohne Abschnitte zu löschen."),Btn("Mit Blitzblenden teilen",()=>Apply19(Edit19.Beats(p,Beats(),1<<step.SelectedIndex,true)),"An passenden Schlägen schneiden und eine kurze Blitzblende einsetzen.")))),
            Card(Stack(Label19("Musik und Geräusche"),Txt("Längere Musik am Filmende kürzen und über die letzte Sekunde ausblenden. Die Originaldatei bleibt erhalten. Der Audioregler blendet auch am Anfang ein."),
            Row(Btn("Musik anpassen",()=>{
                if(src.SelectedItem is not AudioTrack t||t.Id<0||p.Lanes[t.Id].Kind!="Audio")throw new IOException("Bitte eine zusätzliche Tonspur wählen.");
                var a=p.Lanes.ToArray();var l=a[t.Id];a[t.Id]=l with{Duration=Min(end-l.At,l.Duration),Ramp=Min(1,(end-l.At)/2)};Apply19(p with{Layers=a});
            }),Btn("Geräusch aufnehmen",()=>Back(()=>editor.VoiceOver(this,new()))),Btn("Soundbibliothek",()=>Back(()=>editor.SoundShelf(this,new())))))));
        }
        void Wide(){
            subtitle.Text="Vergleiche das Original mit deinem Ausschnitt. Über „Anzeigen platzieren“ kannst du bis zu sechs Bereiche wie Minimap und Lebensbalken verschieben.";
            var c=p.Clips[ix];var raw=new Image{Height=260};var result=new Image{Height=260};
            var device=Choice(new[]{"Monitor   ·   16:9","Fernseher   ·   16:9 mit Sicherheitsrand","Handy   ·   9:16","Quadrat   ·   1:1"},0);
            var slider=Slide(0,1000,c.FocusX??500,"Ausschnitt nach links oder rechts verschieben.");var zoom=Slide(100,300,c.Zoom*100,"Zoom für die automatische Kamerafahrt");
            Clip? follow=null;var panel=new Border{Child=result,Background=Brushes.Black,HorizontalAlignment=HorizontalAlignment.Center};
            var label=Txt("Ausschnitt wählen und Vergleich laden.");
            Clip Draft(){
                bool vertical=device.SelectedIndex==2;var basis=follow??c;
                return basis with{FocusX=(int)slider.Value,Game=new(vertical,c.Game?.Parts??[],c.Game?.PreviousFocus??c.FocusX,c.Game?.PreviousFormat??p.Format)};
            }
            async Task Show(CancellationToken ct){
                var a=At;double t=CutPlanner.Times(p)[ix];a=Clamp(a,t,t+c.Length);
                raw.Source=await Frame(a,960,ct,true,c);
                var draft=Draft();result.Source=await Frame(a,960,ct,false,draft);
                result.Height=202;panel.Width=device.SelectedIndex switch{2=>114,3=>202,_=>359};panel.BorderThickness=new(device.SelectedIndex==1?10:0);panel.BorderBrush=Ink19("#615637");
                label.Text=$"{c.Media.Width} × {c.Media.Height}   ·   {draft.Game!.Parts.Length} Anzeigen   ·   {draft.Camera?.Length??0} Kamerapunkte";
            }
            Add19(Card(Stack(Label19("Ausgabeformat"),device,Split19(Stack(Txt("Original"),raw),Stack(Txt("Ausgabe   ·   V1"),panel)),label)),
            Card(Stack(Split19(Stack(Txt("Horizontale Position ohne Kamerafahrt"),slider),Stack(Txt("Zoom für neue Kamerafahrt"),zoom)),
            Row(AsyncBtn("Vergleich laden",Show,"Das Bild an der gelben Linie neu anzeigen.",true),AsyncBtn("Bewegung folgen",async ct=>{
                var track=await Tracking.Track(c,null,new Progress<double>(a=>Say($"Motiv verfolgen   ·   {a:P0}")),ct);
                follow=Tracking.Follow(Draft(),track,c.Start,zoom.Value/100,Engine.Wide(c.Media));await Show(ct);Say($"Entwurf   ·   {track.Held} von {track.Frames} Bildern ohne neue Position. Übernehmen ersetzt die Kamerapunkte dieses Clips.");
            }),Btn("Ausschnitt übernehmen",()=>{
                var clips=p.Clips.ToArray();clips[ix]=Draft();Apply19(p with{Clips=clips,Format=device.SelectedIndex switch{2=>3,3=>4,_=>c.Media.Height>=1440?6:2}});
            })),Row(Btn("Anzeigen platzieren",()=>Back(()=>editor.OpenGame(this,new())),"Rahmen für Minimap, Leben und andere Bereiche ziehen. Vorher den Entwurf übernehmen."),
            Btn("Kamerapunkte bearbeiten",()=>Back(()=>{editor.selected=-1;editor.OpenMotion(this,new());}))),Txt("Die Geräteansicht simuliert Bildformate. Der farbige TV-Rand dient zur Orientierung. Für die vollständige Ausgabe mit Zusatzspuren die Projektvorschau verwenden.",13))));
        }
        internal record Mix19(int[] Ids,double Duration,int Alpha,bool Shake);
        void Lab(){
            subtitle.Text="Mehrere Effekte gleichzeitig über V1 legen. Jede Ebene bleibt in der Zeitleiste einzeln bearbeitbar.";
            var list=List19(294,true);list.ItemsSource=ArtStudio.Names.Take(30).Select((s,i)=>$"{i+1:00}    {s}").ToArray();
            var preview=new Image{Height=200};var alpha=Slide(5,100,70,"Deckkraft der Ebenen");var duration=Field("3","Dauer in Sekunden");var shake=Check19("Kamerabeben als Look für den ganzen Clip");
            string folder=Path.Combine(home,"Effektmischungen");
            var name=Field("Mein Effekt","Kurzer Name ohne Sonderzeichen");var saved=Choice(Array.Empty<string>());
            void Reload(){saved.ItemsSource=Directory.Exists(folder)?Directory.GetFiles(folder,"*.json").Select(Path.GetFileNameWithoutExtension).Order().ToArray():[];saved.SelectedIndex=0;}
            Reload();
            Mix19 Get(){
                var ids=list.SelectedItems.Cast<string>().Select(t=>int.Parse(t[..2])).Order().ToArray();
                var seconds=double.Parse(duration.Text.Replace(',','.'),CultureInfo.InvariantCulture);
                if(ids.Length>8||ids.Length==0&&shake.IsChecked!=true||!double.IsFinite(seconds)||seconds is <.1 or >120)throw new IOException("Wähle bis zu acht Ebenen und 0,1 bis 120 Sekunden.");
                return new(ids,seconds,(int)alpha.Value,shake.IsChecked==true);
            }
            Layer[] Make(Mix19 mix){
                if(end-At<.1)throw new IOException("Zeitzeiger vor das Projektende ziehen.");
                return mix.Ids.Select(i=>ArtStudio.Create(i,At,Min(end-At,mix.Duration)) with{Alpha=mix.Alpha}).ToArray();
            }
            Add19(Split19(Card(Stack(Label19("Ebenen auswählen"),list,shake)),Card(Stack(Label19("Vorschau der Ebenen"),preview,Split19(Stack(Txt("Dauer in s"),duration),Stack(Txt("Deckkraft"),alpha)),Row(AsyncBtn("Vorschau",async ct=>{
                var bg=await Frame(At,800,ct);var v=new DrawingVisual();
                using(var d=v.RenderOpen()){
                    var box=new Rect(0,0,bg.PixelWidth,bg.PixelHeight);d.DrawImage(bg,box);
                    foreach(var l in Make(Get())){d.PushOpacity(l.Alpha*.01);d.DrawImage(ArtStudio.Paint(l,bg.PixelWidth,bg.PixelHeight,l.Duration*.4,800),box);d.Pop();}
                }
                var bmp=new RenderTargetBitmap(bg.PixelWidth,bg.PixelHeight,96,96,PixelFormats.Pbgra32);bmp.Render(v);preview.Source=bmp;
            }),Btn("Einfügen",()=>{
                var mix=Get();var clips=p.Clips.ToArray();if(mix.Shake)clips[ix]=clips[ix] with{Look=18};
                var next=p with{Clips=clips};Apply19(mix.Ids.Length>0?Edit19.Add(next,Make(mix)):next);
            },"Fügt Ebenen am Zeitzeiger ein. Beben ersetzt den bisherigen Look.",true))))),
            Card(Stack(Label19("Eigene Mischungen"),Split19(name,saved),Row(Btn("Neu speichern",()=>{
                var mix=Get();Directory.CreateDirectory(folder);var path=Path.Combine(folder,Safe19(name.Text)+".json");using var f=new FileStream(path,FileMode.CreateNew);JsonSerializer.Serialize(f,mix);Reload();Say("Mischung gespeichert.");
            }),Btn("Mischung laden",()=>{
                var path=Path.Combine(folder,(string?)saved.SelectedItem+".json");
                if(new FileInfo(path).Length>4096)throw new IOException("Ungültige Mischung.");
                var m=JsonSerializer.Deserialize<Mix19>(File.ReadAllBytes(path))!;
                if(m.Ids.Length>8||m.Ids.Any(i=>i<1||i>30))throw new IOException("Ungültige Mischung.");
                list.UnselectAll();foreach(int i in m.Ids)list.SelectedItems.Add(list.Items[i-1]);duration.Text=Engine.N(m.Duration);alpha.Value=m.Alpha;shake.IsChecked=m.Shake;preview.Source=null;
            }),Btn("Übergänge gestalten",()=>Back(()=>editor.Atelier(this,new())),"Eigene Übergänge im Effektstudio gestalten und speichern.")))));
        }
        static string Safe19(string n){
            if(!Regex.IsMatch(n.Trim(),@"^[\p{L}\d _-]{1,60}$"))throw new IOException("Bitte einen Namen mit 1 bis 60 Buchstaben, Ziffern, Leerzeichen oder Bindestrichen wählen.");
            return n.Trim();
        }
    }
}
