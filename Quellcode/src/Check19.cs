using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.RegularExpressions;
using static System.Math;
namespace Studio;
public partial class Editor {
    internal sealed partial class Production19:Window {
        internal Scan19? scan;
        async Task<Scan19> Scan(CancellationToken ct)=>scan??=await Analyze19(p,Say,ct);
        static ListBox List19(double height=236,bool multi=false)=>new(){Height=height,Background=Ink19("#0E1522"),BorderThickness=new(0),Foreground=Ink19("#E1ECFA"),Margin=new(0,6,0,9),Padding=new(6),SelectionMode=multi?SelectionMode.Multiple:SelectionMode.Single,ItemContainerStyle=Item19()};
        static Style Item19(){
            var s=new Style(typeof(ListBoxItem));s.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,6,8,6)));
            var t=new ControlTemplate(typeof(ListBoxItem));var frame=new FrameworkElementFactory(typeof(Border));frame.Name="box";
            frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(4));frame.SetValue(Border.BackgroundProperty,Brushes.Transparent);
            var child=new FrameworkElementFactory(typeof(ContentPresenter));child.SetValue(FrameworkElement.MarginProperty,new Thickness(9,7,9,7));frame.AppendChild(child);
            t.VisualTree=frame;
            foreach(var pair in new[]{(UIElement.IsMouseOverProperty,"#25364B"),(ListBoxItem.IsSelectedProperty,"#205653")}){
                var trigger=new Trigger{Property=pair.Item1,Value=true};trigger.Setters.Add(new Setter(Border.BackgroundProperty,Ink19(pair.Item2),"box"));t.Triggers.Add(trigger);
            }
            s.Setters.Add(new Setter(Control.TemplateProperty,t));return s;
        }
        static UIElement Tile(string key,string val)=>Card(Stack(Txt(key,11,"#A6BBD1",true),Txt(val,19,"#71E9D1",true)),"#182433");
        internal void Audit(){
            subtitle.Text="Prüfe Bild, Mix und Spuren. Ein Klick auf eine Fundstelle führt direkt zur Zeit im Schnitt.";
            var (w,h)=Engine.Size(p);
            double rate=p.Mbit>0?p.Mbit:Max(1,w*h/1e6*5*Pow(p.Fps/30d,.75)*Pow(2,(18-p.Cq)/6d));
            Add19(Split19(Split19(Tile("BILDGRÖSSE",$"{w} × {h}"),Tile("BILDRATE",$"{p.Fps} Bilder/s")),Split19(Tile("LAUFZEIT",SoundRoom.Stamp(end)),Tile("SCHÄTZUNG",$"≈ {(rate+.2)*end/8:0.#} MB"))));
            var results=new StackPanel();
            void Finding(string text,double? t=null,string ink="#7AE6D3"){
                var r=new DockPanel{Margin=new(1,2,1,2)};
                var mark=Txt(t==null?"✓   ":"◆   ",14,ink,true);r.Children.Add(mark);
                if(t is {} pos){
                    var jump=Btn(SoundRoom.Stamp(pos)+"    ↗",()=>Go(pos),"Zum Zeitpunkt springen");jump.Padding=new(10,3,10,3);jump.MinHeight=25;DockPanel.SetDock(jump,Dock.Right);r.Children.Add(jump);
                }
                r.Children.Add(Txt(text,14,"#E1EAF6"));results.Children.Add(r);
            }
            void Fill(){
                results.Children.Clear();
                var missing=Vault19.Paths(p).Where(f=>!File.Exists(f)).ToArray();
                if(missing.Length==0)Finding($"Alle {Vault19.Paths(p).Length} Mediendateien gefunden");
                foreach(var f in missing)Finding("Datei fehlt   ·   "+Path.GetFileName(f),0,"#FFA68C");
                Finding("V1 ist lückenlos aufgebaut");
                var issues=p.Lanes.Where(l=>!l.Hidden&&l.Kind=="Text"&&(l.Art==0||l.Art>30)&&(l.X<.05||l.X>.95||l.Y<.05||l.Y>.95||l.Value.Split('\n').Max(s=>s.Length)*(l.Style?.Size??76)*.53>w*.9)).ToArray();
                if(issues.Length==0)Finding("Keine auffällige Textposition im Randtest");
                foreach(var l in issues)Finding("Textrand prüfen   ·   "+l.Name,l.At,"#FBC778");
                foreach(var l in p.Lanes.Where(l=>!l.Hidden&&l.End>end+.03))Finding("Am Projektende gekürzt   ·   "+l.Name,l.At,"#FBC778");
                if(scan==null)return;
                if(scan.Black.Count==0)Finding("Keine Schwarzbilder in der Stichprobe");
                if(!p.Clips.Any(c=>c.Media.Audio&&!c.Detached)&&!p.Lanes.Any(l=>!l.Hidden&&Engine.HasSound(l)))Finding("Keine Tonquelle vorhanden",0,"#FBC778");
                else if(scan.Peaks.Count==0)Finding("Keine Übersteuerung im Mischsignal gefunden");
                foreach(var s in scan.Black.Concat(scan.Peaks).Concat(scan.Idle).OrderBy(x=>x.A).Take(250))Finding(s.Label,s.A,"#FBC778");
            }
            Fill();
            var opt=Check19("Vor jedem Export in dieser Sitzung automatisch prüfen",editor.autoAudit19);
            opt.Click+=(_,_)=>editor.autoAudit19=opt.IsChecked==true;
            var next=preflight?Btn("Export fortsetzen",()=>{ContinueExport=true;Close();},"Prüfung abschließen und Dateinamen wählen.",true):Btn("Zur Ausgabe   →",()=>Switch(10));
            next.IsEnabled=!preflight;
            async Task Inspect(CancellationToken ct){await Scan(ct);Fill();next.IsEnabled=true;Say($"Prüfung abgeschlossen   ·   {scan!.Black.Count} dunkle Abschnitte   ·   {scan.Peaks.Count} Pegelwarnungen   ·   {scan.Idle.Count} mögliche Pausen");}
            if(preflight)Loaded+=(_,_)=>Run19(Inspect);
            Add19(Row(AsyncBtn("Bild und Ton prüfen",Inspect,"Vier Bildproben je Sekunde und den kompletten Audiomix auswerten",true),next),opt,Card(Stack(Label19("Projekt und Medien"),results)),Txt("Die Prüfung nutzt V1 vor Einblendungen und den Gesamtmix. Textränder und Dateigröße sind Schätzungen. Bei variabler Qualität kann die Größe stark abweichen. Maximal 250 zeitliche Treffer werden angezeigt.",13));
        }
        void Highlights(){
            subtitle.Text="Entwurf aus Bildbewegung und Originalton. Wähle die Stellen, die dir gefallen. Die Reihenfolge bleibt erhalten.";
            var text=Field("5 Minuten Highlights mit viel Action","Zieldauer in Sekunden oder Minuten. Schlüsselwörter Action, laut oder Pause.");
            var list=List19(254,true);var summary=Txt("Klicke zum An- oder Abwählen auf die Zeitbereiche.");bool remove=false;
            var mode=Choice(new[]{"Action und Ton","Lauteste Stellen","Ladepausen entfernen"},0,"Die Textangabe ergänzt diese Vorauswahl.");
            var still=new Image{Height=184,Stretch=Stretch.Uniform};var guide=Txt("Markierung auswählen und Bild prüfen.");
            Range19? last=null;
            list.SelectionChanged+=(_,ev)=>{last=ev.AddedItems.OfType<Range19>().LastOrDefault()??list.SelectedItem as Range19;summary.Text=$"{list.SelectedItems.Count} Bereiche   ·   {list.SelectedItems.Cast<Range19>().Sum(x=>x.Span):0.0} s   ·   "+(remove?"entfernen":"behalten");};
            var start=AsyncBtn("Vorschlag erstellen",async ct=>{
                var s=await Scan(ct);var q=text.Text.ToLowerInvariant();
                var match=Regex.Match(q,@"(\d+(?:[.,]\d+)?)\s*(sek|s\b|min|m\b)");
                double target=match.Success?double.Parse(match.Groups[1].Value.Replace(',','.'),CultureInfo.InvariantCulture)*(match.Groups[2].Value.StartsWith('m')?60:1):300;
                remove=mode.SelectedIndex==2||Regex.IsMatch(q,"paus|ladebild|wartezeit");
                bool loud=mode.SelectedIndex==1||q.Contains("laut");
                var entries=remove?s.Idle:s.Hits.Where(h=>!s.Idle.Any(g=>g.A<=h.A&&g.B>=h.B)).OrderByDescending(h=>loud?int.Parse(Regex.Match(h.Label,@"Ton (\d+)").Groups[1].Value):h.Score).ToList();
                if(!remove&&entries.Count==0)entries=s.Hits.OrderByDescending(a=>a.Score).ToList();
                List<Range19> selected=[];
                foreach(var part in entries){if(!remove&&target<.1)break;selected.Add(remove?part:part with{B=Min(part.B,part.A+target)});target-=part.Span;}
                list.ItemsSource=selected.OrderBy(x=>x.A).ToList();list.SelectAll();
                Say(selected.Count==0?"Keine passenden Stellen gefunden.":"Zeitbereiche prüfen. Das Verfahren erkennt Bewegung und Pegel, keine Spielereignisse.");
            },"Wertet Zieldauer sowie die Begriffe laut und Pause aus.",true);
            Add19(Card(Stack(Label19("Schnittauftrag"),text,Row(mode,start))),Split19(Card(Stack(Label19("Zeitbereiche"),list,summary)),Card(Stack(Label19("Kontrollbild"),still,guide,AsyncBtn("Auswahl anzeigen",async ct=>{if(last!=null){still.Source=await Frame(last.A+last.Span/2,640,ct);guide.Text=last.Label;}})))),
                Row(Btn("Schnitt übernehmen",()=>Apply19(Edit19.Cut(p,list.SelectedItems.Cast<Range19>(),remove),0),"Alle gewählten Stellen übernehmen. Betroffene Zusatzspuren werden mitgeschnitten.",true),Btn("Schnittassistent öffnen",()=>Back(()=>editor.OpenAssistant(this,new())))));
        }
        Subtitle[]? transcript;
        void Transcript(){
            subtitle.Text="Markiere eine oder mehrere Zeilen. Beim Entfernen rücken Bild, Ton und Untertitel gemeinsam auf.";
            var list=List19(294,true);var sum=Txt("Noch keine Auswahl");
            void Fill(){list.ItemsSource=(transcript??p.Subs).Select(s=>new Range19(s.From,s.To,s.Text)).ToArray();}
            Fill();list.SelectionChanged+=(_,_)=>sum.Text=$"Auswahl   ·   {list.SelectedItems.Count} Zeilen   ·   {list.SelectedItems.Cast<Range19>().Sum(x=>x.Span):0.00} s";
            var lang=Choice(new[]{"Deutsch","Englisch","Automatisch"},0,"Sprache von V1");
            Add19(Card(Stack(Label19("Text aus V1 oder vorhandenen Untertiteln"),Row(lang,AsyncBtn("V1 transkribieren",async ct=>{
                var r=await editor.Listen(p with{Captions=null},-1,lang.SelectedIndex,(_,t)=>Say(t),ct);transcript=r.Lines;Fill();Say($"{r.Lines.Length} Sprachsegmente erkannt. Zeitgrenzen vor dem Schnitt prüfen.");
            },"Whisper erkennt Sprache auf der Hauptspur lokal.",true),Btn("Projektuntertitel",()=>{transcript=null;Fill();})),list,sum)),
            Row(Btn("Zur Stelle",()=>{if(list.SelectedItem is Range19 x)Go(x.A);}),Btn("Auswahl herausschneiden",()=>Apply19(Edit19.Cut(p,list.SelectedItems.Cast<Range19>(),true),((Range19?)list.SelectedItem)?.A),"Markierte Zeitbereiche entfernen",true),
                Btn("Als Untertitel hinzufügen",()=>{var raw=transcript??throw new IOException("Zuerst V1 transkribieren.");var newSubs=Editor.Arrange(p,raw.ToList(),0,0).Lines;if(newSubs.Length==0)throw new IOException("Keine freien Zeitfenster.");Apply19(p with{Captions=p.Subs.Concat(newSubs).OrderBy(x=>x.From).ToArray()});})),Txt("Schnitte direkt in einer Überblendung oder einer laufenden Mehrkamera-Regie werden zum Schutz des Projekts blockiert.",13));
        }
        void Dub(){
            subtitle.Text="Stimme auf diesem PC erzeugen und als WAV anhören. Der Originalton bleibt als eigene Quelle erhalten.";
            var voices=Speaker19.Installed();var choice=Choice(voices,voices.Length==0?-1:0,"Lokale Windows-Stimme");
            var input=Field("Willkommen bei SaarOSS.","Text eingeben. Im Synchronmodus steht pro Untertitel eine Zeile.",6);
            var speed=Slide(-6,6,0,"Sprechgeschwindigkeit");var pitch=Slide(-6,6,0,"Tonhöhe");
            var timed=Check19("Zeiten der Untertitel übernehmen");var captions=Check19("Untertitel zur Stimme einfügen");
            Subtitle[] cues=p.Subs.OrderBy(x=>x.From).ToArray();Source? wav=null;Subtitle[] draft=[];double pos=At;
            string root=Path.Combine(home,"Vertonung");
            void Invalidate(){wav=null;}
            choice.SelectionChanged+=(_,_)=>Invalidate();input.TextChanged+=(_,_)=>Invalidate();speed.ValueChanged+=(_,_)=>Invalidate();pitch.ValueChanged+=(_,_)=>Invalidate();timed.Click+=(_,_)=>Invalidate();
            void Fill(Subtitle[] lines){
                if(lines.Length==0)throw new IOException("Keine Untertitel vorhanden oder keine Sprache erkannt.");
                cues=lines;input.Text=string.Join("\n",cues.Select(s=>Regex.Replace(s.Text,@"\s+"," ")));timed.IsChecked=true;Invalidate();
            }
            var generate=AsyncBtn("Stimme erzeugen",async ct=>{
                wav=null;var speaker=choice.SelectedItem as Speaker19??throw new IOException("Keine Windows-Stimme gefunden.");
                bool sync=timed.IsChecked==true;pos=sync?0:At;
                if(sync){
                    var lines=input.Text.Replace("\r","").Trim().Split('\n');
                    if(lines.Length!=cues.Length||lines.Any(l=>string.IsNullOrWhiteSpace(l)||l.Length>1000))throw new IOException("Bitte pro Untertitel genau eine Zeile bis 1000 Zeichen eingeben.");
                    draft=cues.Select((s,i)=>s with{Text=lines[i]}).ToArray();
                }else draft=[new(At,end,input.Text.Trim())];
                var sound=await speaker.Synthesize(draft,root,(int)speed.Value,(int)pitch.Value,sync,Say,ct);
                if(!sync)draft=[draft[0] with{To=Min(end,At+sound.Duration)}];wav=sound;
                Say($"{sound.Duration:0.00} s   ·   "+(pos+sound.Duration>end+.02?"Am Projektende gekürzt. ":"")+sound.Path);
            },"Eine lokale WAV-Datei erstellen. Sie bleibt auch nach dem Schließen erhalten.",true);
            Add19(Card(Stack(Label19("Sprechtext"),input,Row(Btn("Untertitel laden",()=>Fill(p.Subs.OrderBy(x=>x.From).ToArray())),AsyncBtn("V1 auf Englisch übersetzen",async ct=>{
                var r=await editor.Listen(p with{Captions=null},-1,2,(_,s)=>Say(s),ct,true);Fill(r.Lines);
                int n=Array.FindIndex(voices,v=>v.Name.Contains("English",StringComparison.OrdinalIgnoreCase));if(n>=0)choice.SelectedIndex=n;Say("Englischen Text prüfen und passende Stimme auswählen.");
            },"Übersetzt gesprochene Sprache mit Whisper direkt ins Englische.")),timed,captions)),
            Card(Stack(Label19("Windows-Stimme"),choice,Split19(Stack(Txt("Tempo"),speed),Stack(Txt("Tonhöhe"),pitch)),Row(generate,
            AsyncBtn("Vorhören",async ct=>{if(wav==null)throw new IOException("Erst die Stimme erzeugen.");await ListenBack(new([new(wav,0,wav.Duration)]),0,ct);Say("Hörprobe beendet.");},"Die ersten zehn Sekunden anhören."),
            Btn("Tonspur einfügen",()=>{
                if(wav==null||end-pos<.1)throw new IOException("Stimme erzeugen und Zeitzeiger prüfen.");
                var next=Edit19.Add(p,new Layer("Audio",wav.Path,pos,Min(wav.Duration,end-pos),Input:wav,Alias:"Synchronstimme"));
                if(captions.IsChecked==true){
                    if(draft.Any(s=>s.Text.Length>1000)||p.Subs.Length+draft.Length>10000)throw new IOException("Zu viele oder zu lange Untertitel.");
                    if(p.Subs.Any(s=>draft.Any(d=>s.From<d.To&&s.To>d.From)))throw new IOException("Untertitel überlappen sich. Zum Erhalt der bisherigen Texte den Haken für neue Untertitel entfernen.");
                    next=next with{Captions=p.Subs.Concat(draft).OrderBy(s=>s.From).ToArray()};
                }
                Apply19(next,pos);
            })))),Txt("Für weitere Sprachen eigene übersetzte Zeilen einfügen und eine passende installierte Stimme wählen. Im Synchronmodus wird das Tempo pro Zeile an die Zeitfenster angepasst.",13));
        }
    }
}
