using System.Windows;
using System.Net.Http;
namespace Studio;

public partial class Guided {
    Battle4? battle,rated;
    readonly int[] margins=[..Enumerable.Range(0,31),35,40,45,50,55,60];
    void BattleInit(){
        var values=margins.Select(s=>s+" s").ToArray();
        Before.ItemsSource=After.ItemsSource=values;Before.SelectedIndex=15;After.SelectedIndex=8;
        Profile.SelectionChanged+=(_,_)=>BattleOptions();
        BattleMode.Click+=(_,_)=>BattleOptions();UseSound.Click+=(_,_)=>BattleOptions();
        GemmaBtn.Click+=async(_,_)=>await Rate();
    }
    void BattleOptions(){
        bool bf=Profile.SelectedIndex==2;
        BFOptions.Visibility=bf?Visibility.Visible:Visibility.Collapsed;
        UseSound.IsEnabled=bf&&BattleMode.IsChecked==true&&raw?.Clips[0].Media.Audio==true;
        SoundHelp.Text=raw?.Clips[0].Media.Audio!=true?"Diese Aufnahme hat keine Tonspur. Die Bildsuche funktioniert trotzdem.":
            UseSound.IsEnabled&&UseSound.IsChecked==true?
            "Die erste Tonspur liefert Hinweise auf Schüsse und Explosionen. Musik und Sprache können die Erkennung beeinflussen. Der Ton bleibt im Schnitt erhalten.":
            "Die Suche wertet nur das Bild aus. Die erste Tonspur bleibt im Schnitt erhalten.";
    }
    void BattleReset(){
        battle=rated=null;
        if(StyleChoice.Items.Count==3){
            StyleChoice.ItemsSource=new[]{"Mit Spielverlauf","Nur Highlights"};StyleChoice.SelectedIndex=0;
        }
    }
    internal void BattleResult(Battle4 result,Scene23[] scenes){
        battle=result;rated=null;
        StyleChoice.ItemsSource=new[]{"Mit Spielverlauf","Nur Highlights","Gefechte · Battlefield 6"};
        StyleChoice.SelectedIndex=2;
        ShowResult(scenes);
    }
    Project? FightPlan(Project input){
        var cuts=(rated??battle!).Cut(input.Clips[0].Length,input.Fps,limits[LengthChoice.SelectedIndex],starts[Intro.SelectedIndex],
            margins[Before.SelectedIndex],margins[After.SelectedIndex]);
        return cuts.Length==0?null:input with{Clips=cuts.Select(x=>input.Clips[0] with{Start=(double)x.A/input.Fps,End=(double)x.B/input.Fps}).ToArray()};
    }
    void FightText(){
        var data=rated??battle!;
        Found.Text=$"{data.Shots.Length} mögliche Ereignisse";
        GemmaBtn.IsEnabled=rated!=null||data.Shots.Any(x=>x.At>=starts[Intro.SelectedIndex]);
        GemmaBtn.Content=rated==null?"Mit Gemma prüfen …":"Gemma-Wertung zurücknehmen";
        var included=data.Shots.Where(x=>Draft?.Clips.Any(c=>c.Start<=x.At&&c.End>x.At)==true).ToArray();
        int Count(string key)=>included.Count(x=>x.Reason.StartsWith(key,StringComparison.Ordinal));
        var sound=data.Audio?"Bild + Spielton":"Nur Bild";
        BattleSummary.Text=$"{sound}   ·   Hinweise im Schnitt   ·   Rang {Count("Rang")}   ·   Abschuss {Count("Abschuss")}   ·   Punkte {Count("Punkte")}";
        Hint.Text=Draft==null?"Weniger Anfang auslassen oder „Mit Spielverlauf“ testen. Über „Zurück“ kannst du die Gefechtssuche ausschalten.":
            "Nahe Gefechte werden verbunden. Pausen können Vor- und Nachlauf kürzen. Zeige auf einen Balken für Details.";
        Notice.Text=rated!=null?"Gemma-Wertung aktiv. Das Ergebnis ist ein Vorschlag.":data.Audio||raw?.Clips[0].Media.Audio!=true||UseSound.IsChecked!=true?
            "Die Länge ist eine Obergrenze. Hinweise können falsch sein.":"Ton nicht lesbar. Die Auswahl beruht auf dem Bild.";
    }
    string FightTip(Clip c){
        string title=Channel30.Stamp(c.Start)+" – "+Channel30.Stamp(c.End);
        if(StyleChoice.SelectedIndex!=2||battle==null)return title;
        var evidence=(rated??battle).Shots.Where(x=>x.At>=c.Start&&x.At<c.End).OrderByDescending(x=>x.Weight).Take(5).OrderBy(x=>x.At);
        return title+string.Concat(evidence.Select(x=>"\n"+Channel30.Stamp(x.At)+"   "+x.Reason+
            (x.Bonus==0?"":x.Bonus>0?"   ·   Gemma ↑":"   ·   Gemma ↓")));
    }
    async Task Rate(){
        if(raw==null||battle==null||op!=null)return;
        if(rated!=null){rated=null;Plan();return;}
        var source=raw.Clips[0];var local=battle;
        int skip=starts[Intro.SelectedIndex],count=Math.Min(Gemma4.MaxImages,local.Shots.Count(x=>x.At>=skip));
        if(count==0)return;
        if(MessageBox.Show(this,$"Für die Bewertung werden {count} verkleinerte Einzelbilder an das geladene Gemma-Modell in LM Studio auf diesem PC gesendet (127.0.0.1:1234).\n\nSpielernamen oder Chat können sichtbar sein. Ton und Dateipfad bleiben außen vor. LM Studio kann Anfragen protokollieren.\n\nBilder jetzt lokal bewerten?", "Optionale Bildbewertung",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        await Run("Suche geladenes Gemma-Modell …",async ct=>{
            try{
                var result=await Gemma4.Rate(local,(at,token)=>BattlePipe4.Snapshot(source,at,token),skip,
                    i=>Notice.Text=$"Gemma bewertet Bild {i} von {count} …",ct);
                ct.ThrowIfCancellationRequested();rated=result;Plan();
            }catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
            catch(IOException){throw;}
            catch(Exception e) when(e is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException or InvalidDataException){
                throw new IOException("Keine gültige Gemma-Antwort. Lokalen Server und Bildmodell prüfen. Der Schnitt bleibt erhalten.");
            }
        });
    }
}
