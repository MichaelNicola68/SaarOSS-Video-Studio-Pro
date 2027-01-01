using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Studio;
public partial class Editor
{
    static IEnumerable<FrameworkElement> Controls(DependencyObject root){
        foreach(var obj in LogicalTreeHelper.GetChildren(root)){
            if(obj is not FrameworkElement el)continue;
            yield return el;
            foreach(var child in Controls(el))yield return child;
        }
    }
    static readonly string[] pageTips=[
        "Videodateien importieren, Testclips laden oder einen Clip erneut anhängen.",
        "Audiomixer öffnen. Master, Originalton, Video- und Tonspuren live regeln.",
        "Texte, Schriftarten und Animationen bearbeiten oder eine Textspur anlegen.",
        "Zwei benachbarte Clips verbinden. Ziehe den linken Clip nach rechts, um die Dauer festzulegen.",
        "Farben und Bildwirkung des gewählten Clips verändern.",
        "Szenenwechsel lokal erkennen und mögliche Schnittstellen prüfen.",
        "Text, Bilder, Videos und Tonspuren einfügen oder zum Bearbeiten auswählen.","Untertitel bearbeiten und als SRT speichern. F3 öffnet die automatische Spracherkennung."];
    static readonly string[] transitionTips=[
        "Ohne Überlappung direkt zum zweiten Clip wechseln.",
        "Das erste Bild langsam durch das zweite ersetzen.",
        "Ins Schwarze ausblenden und dann den nächsten Clip einblenden.",
        "Über eine weiße Fläche zum nächsten Clip wechseln.",
        "Das nächste Bild von rechts nach links aufdecken.",
        "Das nächste Bild schiebt das bisherige Bild nach links heraus.",
        "Den neuen Clip durch einen größer werdenden Kreis zeigen.",
        "Das Bild in kleinen Punkten in den nächsten Clip auflösen.",
        "Beide Clips beim Wechsel kurz in grobe Pixel zerlegen.",
        "Das nächste Bild entlang einer diagonalen Kante aufdecken.",
        "Mit einer weichen Wischkante zum nächsten Clip übergehen.",
        "Das nächste Bild wie einen umlaufenden Uhrzeiger aufdecken.",
        "In das Bild hineinzoomen und den nächsten Clip zeigen.","Das erste Bild kreisförmig schließen.","Von unten nach oben aufdecken.","Von oben nach unten aufdecken.","Den nächsten Clip von links einschieben.","Das Bild nach oben schieben.","Die Schnittkante horizontal verwischen.","Das Bild seitlich zusammenziehen.","Mit einer weichen Kante nach oben wechseln.",
        "Eine gezackte, glühende Druckwelle öffnet das zweite Bild.","Ein heller, gezackter Blitz wandert über das Bild. Enthält Lichtimpulse.","Strahlen fächern sich vom oberen Bildrand auf.","Bewegte Nebelschwaden mischen die beiden Clips.","Eine stilisierte Flammenkante steigt von unten auf.","Versetzte Bildzeilen erzeugen eine digitale Störung.","Zwei perspektivische Würfelseiten drehen sich um eine gemeinsame Kante.","Die Seite klappt mit heller Rückseite und Schatten um.","Beide Bilder zoomen schnell zur Mitte und zurück.","Ein Zoom wechselt von oben links nach unten rechts.","Eine harte Kante schiebt sich nach rechts.", "Beide Bilder gleiten nach unten.", "Eine runde Blende schließt und öffnet sich.", "Rechteckige Blende zur Bildmitte.", "Ähnliche Farbtöne wechseln gemeinsam.", "Sanft nach links wischen.", "Sanft nach unten wischen.", "Zwei senkrechte Hälften nach außen öffnen.", "Senkrechte Hälften schieben sich zusammen.", "Waagerechte Hälften nach außen öffnen.", "Waagerechte Hälften schließen.", "Schräg von rechts oben aufdecken.", "Schräg von links unten aufdecken.", "Schräg von rechts unten aufdecken.", "Streifen nach links auflösen.", "Streifen nach rechts auflösen.", "Streifen nach oben auflösen.", "Streifen nach unten auflösen.", "Beim Übergang die Farbe ausblenden.", "Beide Bilder in der Höhe zusammendrücken.","Eine leuchtende Welle wandert über das Bild.","Ein mehrzackiger Stern öffnet sich aus der Mitte.","Versetzte Lichtbänder wechseln zum nächsten Bild.","Sechseckige Zellen öffnen sich in einer Welle.","Zwei schräge Kanten laufen nach außen.","Lichtsegmente drehen sich um die Mitte."];
    static readonly string[] lookTips=[
        "Den Farbeffekt dieses Clips entfernen.","Kontrast anheben und Farben für einen kühleren Kinolook abstimmen.",
        "Farben entfernen und das Bild in Graustufen zeigen.","Die Farben kräftiger wirken lassen.",
        "Die Farben wärmer und etwas blasser wirken lassen.","Das Bild abdunkeln und bläulich tönen.",
        "Die Bildränder abdunkeln, um den Blick in die Mitte zu lenken.","Das Bild horizontal spiegeln. Auch Schrift im Video wird umgedreht.",
        "Warme Brauntöne für einen älteren Foto-Look.","Alle Farben umkehren.","Feine Bilddetails stärker betonen.","Das gesamte Bild sanft weichzeichnen.","Helle und dunkle Flächen stärker trennen.","Konturen auf dunklem Hintergrund herausarbeiten.","Das Bild vertikal spiegeln.","Farbtöne in Richtung Türkis verschieben.",
        "Kino-Look mit warmen Lichtern und kühlen Schatten.","Kontrast und Details betonen. Das Ergebnis bleibt SDR, kein echtes HDR.","Kamerawackeln mit leichtem Randbeschnitt. In der Wiedergabe sichtbar.","Bewegungsunschärfe durch Überlagern von fünf Bildern. Zum Prüfen abspielen.","Das gesamte Bild in ein grobes Pixelraster zerlegen. Für Teilflächen den Pixelbereich verwenden."];
    static readonly string[] motionTips=[
        "Die Einblendung ohne Bewegung zeigen.","Die Einblendung weich erscheinen und verschwinden lassen.",
        "Von links zur eingestellten Position fahren.","Von unten zur eingestellten Position fahren.",
        "Von rechts nach links über das Bild laufen. Eine längere Dauer macht die Bewegung langsamer."];
    void OptionReady(object sender,RoutedEventArgs e){
        if(sender is not ComboBoxItem item||ItemsControl.ItemsControlFromItemContainer(item) is not ComboBox box)return;
        int n=box.ItemContainerGenerator.IndexFromContainer(item);
        if(n<0||n>=box.Items.Count||item.ToolTip is ToolTip)return;
        string title=box.Items[n]?.ToString()??"";
        string text=box!=Ramp&&ReferenceEquals(box.ItemsSource,Ramp.ItemsSource)?"Ton am Anfang und Ende der Spur weich ein- und ausblenden. "+title:box==FxGroup?"Diese Kategorie anzeigen. "+title:box==Speed?(n==5?"Bild und aktiven Originalton rückwärts in eine neue Datei schreiben.":"Die Geschwindigkeit der Kopie ändern. "+title):box==MyStyles?"Vorlage wählen und dann auf Anwenden klicken.":box==SubList?"Zum Untertitel springen und den Text bearbeiten.":box==RateMode?(n==0?"Qualität festlegen. Je niedriger die Zahl, desto höher das Ziel. Bei viel Bewegung darf die Datei größer werden.":"Mittlere Videobitrate angeben, um die Dateigröße zu planen. Der tatsächliche Wert kann abweichen."):box==Join?transitionTips[n]:box==Look?lookTips[n]:box==Animate?motionTips[n]:
            box==FontsBox?$"„{title}“ als Schriftart für diesen Text verwenden.":
            box==Styles?$"„{title}“ auswählen. Danach mit „Laden“ auf die Textspur anwenden.":
            box==Format?$"Ausgabe für das gesamte Projekt wählen. {title}":
            box==Frames?$"Das Video mit {title} exportieren.":
            box==Quality?(n==3?"Ultra bis 3840 Pixel. Hohe Grafiklast.":n==4?"Clip bis 5120 Pixel. Berechnete Projektvorschau bis 3840 Pixel.":n==2?"Automatisch wählt je nach Quellgröße, Bildrate und Spuren 720 bis 1920 Pixel Kantenlänge.":n==0?"Vorschau bis 960 Pixel Kantenlänge für weniger Rechenaufwand.":"Mehr Details in der Vorschau mit bis zu 1920 Pixeln Kantenlänge."):
            box==Ramp?(n==0?"Den Originalton ohne Lautstärkeblende abspielen.":$"Den Ton am Anfang und Ende jeweils über {title} ein- oder ausblenden."):
            box==AlignBox?$"Den Cliptitel hier platzieren. {title}":
            box==TintBox?$"Als Farbe für den Cliptitel verwenden. {title}":
            "Zu diesem erkannten Bildwechsel springen.";
        Help(item,text);
    }
    void InitHints(){
        foreach(var el in Controls(this)){
            if(el.ToolTip is string text)Help(el,text);
        }
    }
    void Help(FrameworkElement el,string info,Func<string>? live=null){
        var label=new TextBlock{Text=info,TextWrapping=TextWrapping.Wrap,MaxWidth=304,FontSize=13,FontFamily=new FontFamily("Segoe UI")};
        var tip=new ToolTip{Content=label,Background=ColorOf("#192333"),Foreground=ColorOf("#F2F9FF"),BorderBrush=ColorOf("#468B88"),BorderThickness=new Thickness(1),Padding=new Thickness(12,9,12,9),HasDropShadow=true};
        el.ToolTip=tip;
        ToolTipService.SetShowOnDisabled(el,true);
        ToolTipService.SetInitialShowDelay(el,520);
        ToolTipService.SetShowDuration(el,11000);
        ToolTipService.SetBetweenShowDelay(el,150);
        el.ToolTipOpening+=(_,e)=>{
            if(Mouse.Captured!=null&&el is not ComboBoxItem||scrubbing||sizing!=null||playing&&el is Image){e.Handled=true;return;}
            label.Text=KeyText(live?.Invoke()??HintFor(el,info));
        };
    }
    string HintFor(FrameworkElement el,string text){
        if((el==SpeechKey||el==Transcribe)&&!Clips.Any(c=>c.Media.Audio))
            return "F3 öffnet die automatischen Untertitel. Füge zuerst einen Videoclip mit Ton auf V1 ein. Die Testclips sind stumm.";
        if(el==DetachBtn&&Current?.Detached==true)return "Originalton im Video wieder einschalten. Die separate Spur bleibt unverändert.";
        if(el==DetachBtn&&Current?.Media.Audio==false)return "Dieser Clip enthält keine Tonspur zum Trennen.";
        if(group16.Count>1&&Item==null&&!HasJoin&&el==RemoveBtn)return $"Alle {group16.Count} markierten Clips entfernen. Die Originaldateien bleiben erhalten.";
        if(el==RemoveBtn&&HasJoin)return "Nur den markierten Übergang entfernen. Beide Clips bleiben erhalten.  ·  Entf";
        if(el==PlayBtn)return (playing?"Wiedergabe pausieren.":"Ab hier über Schnitte und Übergänge hinweg abspielen.")+"  ·  Leertaste";
        if(el==PreviewBtn&&whole)return "An der gelben Linie zur Bearbeitung zurückkehren.";
        if(el==UndoBtn&&!el.IsEnabled)return "Es gibt noch keine Änderung zum Rückgängigmachen.";
        if(el==RedoBtn&&!el.IsEnabled)return "Wiederholen ist nach dem Rückgängigmachen einer Änderung möglich.";
        if(Current==null&&!el.IsEnabled)return "Zuerst ein Video importieren oder die Testclips öffnen.\n"+text;
        if(!el.IsEnabled&&whole)return "Zum Bearbeiten auf einen Werkzeugreiter oder „Zurück zum Clip“ klicken.\n"+text;
        if(el==Join&&index==0)return TransitionHint();
        if((el==MoveLeftBtn||el==MoveRightBtn)&&!el.IsEnabled)return "Auf dieser Seite gibt es keinen benachbarten Clip zum Tauschen.";
        if(el==Fade&&!el.IsEnabled)return index==0?TransitionHint():"Zuerst einen Übergang statt „Harter Schnitt“ auswählen.";
        if(el==PosX&&!el.IsEnabled)return "Bei Laufschrift bewegt sich das Element automatisch von rechts nach links. Über die Dauer bestimmst du die Geschwindigkeit.";
        if((el==BackLevel||el==PaperBtn)&&!el.IsEnabled)return "Zuerst „Hintergrund“ aktivieren. "+text;
        if((el==Vol||el==Ramp||SoundControls.IsAncestorOf(el))&&Current?.Media.Audio==false)return "Dieser Clip enthält keine Tonspur. Über „+ Tonspur“ kannst du eine Tondatei ergänzen.";
        if(el==HideBtn&&Item?.Hidden==true)return "Die ausgeblendete Spur wieder in Vorschau und Export verwenden.";
        if(el==SplitBtn&&Current!=null){
            string target=whole||Item==null?"V1 mit dem zugehörigen Originalton":LaneId(selected);
            return $"{target} an der gelben Linie teilen. Die anderen Spuren bleiben erhalten.  ·  S";
        }
        if(!whole&&Item!=null){
            if(el==DuplicateBtn)return "Die gewählte Zusatzspur zur gleichen Zeit noch einmal einfügen.";
            if(el==RemoveBtn)return "Nur die gewählte Zusatzspur entfernen. Die Quelldatei bleibt erhalten.  ·  Entf";
            if(el==MoveLeftBtn||el==MoveRightBtn)return "Die Reihenfolge der Zusatzspuren ändern. Das verschiebt die Spur nicht in der Zeit.";
        }
        return text;
    }
    string TransitionHint()=>Clips.Length<2?"Für einen Übergang brauchst du zwei Clips. Mit S teilen oder ein weiteres Video hinzufügen.":"Wähle den zweiten oder einen späteren Clip. Der Übergang verbindet ihn mit seinem Vorgänger.";
}