using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
namespace Studio;

public partial class ExportGuide
{
    void BuildShortcuts(){
        static Brush Ink(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
        static TextBlock Label(string text,double size,string color,bool bold=false)=>new(){
            Text=text,FontSize=size,Foreground=Ink(color),TextWrapping=TextWrapping.Wrap,
            FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center
        };
        Border Key(string key,bool strong=false)=>new(){
            Background=Ink(strong?"#153C43":"#242F43"),BorderBrush=Ink(strong?"#397273":"#43536E"),
            BorderThickness=new Thickness(1,1,1,2),Padding=new Thickness(8,3,8,3),CornerRadius=new CornerRadius(5),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
            MinWidth=strong?44:0,Child=Label(((Editor)Owner).KeyName(key),13,strong?"#87F6DE":"#E3EDFF",true)
        };
        var tune=new Button{Content="Tasten anpassen …",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,6),ToolTip="Eigene Tasten festlegen oder auf die Standardbelegung zurücksetzen."};
        tune.Click+=(_,_)=>{((Editor)Owner).Customize(this);KeyRows.Children.Clear();BuildShortcuts();GuideLabels();};
        KeyRows.Children.Add(tune);
        var top=new StackPanel();
        KeyRows.Children.Add(new Border{Background=Ink("#1B2536"),Child=top,CornerRadius=new CornerRadius(9),Padding=new Thickness(14,7,14,7),Margin=new Thickness(0,4,0,8)});
        void Primary(string key,string title,string hint){
            var row=new DockPanel{Margin=new Thickness(0,6,0,6)};
            row.Children.Add(Key(key,true));
            var name=Label(title,14,"#F3F7FF",true);name.Width=155;name.Margin=new Thickness(14,0,6,0);row.Children.Add(name);
            row.Children.Add(Label(hint,13,"#C5D1E4"));top.Children.Add(row);
        }
        Primary("F1","Hilfe","Export und Bitrate verstehen oder Tastenkürzel nachschlagen.");
        Primary("F2","KI-Assistent","Schnitte, Übergänge und Ausgabe planen.");
        Primary("F3","Auto-Untertitel","Einen Clip oder die Hauptspur V1 mit Ton untertiteln.");
        var columns=new UniformGrid{Columns=2};
        KeyRows.Children.Add(columns);
        StackPanel Section(string title){
            var panel=new StackPanel{Margin=new Thickness(2,5,10,3)};
            var name=Label(title,16,"#F2F6FF",true);name.Margin=new Thickness(0,0,0,5);
            panel.Children.Add(name);columns.Children.Add(panel);return panel;
        }
        void Entry(StackPanel panel,string key,string text){
            var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
            row.Children.Add(new Border{Width=121,Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Child=Key(key)}});
            row.Children.Add(Label(text,13,"#C5D1E4"));panel.Children.Add(row);
        }
        var cut=Section("Schnitt");
        Entry(cut,"S","An der gelben Linie teilen");
        Entry(cut,"I","Clipanfang setzen");
        Entry(cut,"O","Clipende setzen");
        Entry(cut,"Entf","Auswahl entfernen");
        var play=Section("Wiedergabe");
        Entry(play,"Leertaste","Abspielen oder pausieren");
        Entry(play,"F11","Vollbild ein- oder ausschalten");
        Entry(play,"←  /  →","Im Vollbild ein Bild zurück oder vor");
        Entry(play,"Esc","Vollbild verlassen oder abbrechen");
        var project=Section("Projekt");
        Entry(project,"Strg + O","Projekt öffnen");
        Entry(project,"Strg + S","Projekt speichern");
        Entry(project,"Strg + Z","Rückgängig machen");
        Entry(project,"Strg + Y","Wiederholen");
        var director=Section("Im Mehrkamera-Schnitt");
        Entry(director,"1 / 2 / 3 / 4","Sichtbare Kamera wählen");
        Entry(director,"0","Bild im Bild wieder anzeigen");
        Entry(director,"Entf","Wechsel an der aktuellen Zeit entfernen");
        Entry(director,"←  /  →","Ein Bild vor oder zurück");
        var anim=Section("Im Animationseditor");
        Entry(anim,"K / Entf","Punkt setzen oder entfernen");
        Entry(anim,"Leertaste","Bewegung starten oder pausieren");
        Entry(anim,"← / →","Ein Bild vor oder zurück");
        Entry(anim,"Enter / Esc","Maske schließen oder abbrechen");
        Entry(anim,"Strg + Z / Y","Im Entwurf zurück oder vor");
        var pro=Section("Auswahl und Übertragen");
        Entry(pro,"Strg+C","Clips oder Zusatzspuren kopieren");
        Entry(pro,"Strg+V","An der gelben Linie einfügen");
        Entry(pro,"Strg+Umschalt+V","Einstellungen übertragen");
        Entry(pro,"Strg+A","Alle V1-Clips auswählen");
        Entry(pro,"Strg+D","Auswahl duplizieren");
        var desk=Section("Arbeitsbereich");
        Entry(desk,"F4","Auswahlrahmen aufziehen");
        Entry(desk,"F5","Mausvorschau umschalten");
        Entry(desk,"F6","Arbeitsbereiche verwalten");
        Entry(desk,"F7","Produktion öffnen");
        Entry(desk,"Alt + Ziehen","V1 an exakter Position einfügen");
        var mouse=Section("Zeitleiste und Bild");
        Entry(mouse,"Strg + Mausrad","Zeitleiste zoomen");
        Entry(mouse,"Mausrad","In der Clipvorschau den Bildausschnitt für den Export ändern");
        Entry(mouse,"K","Keyframe setzen oder entfernen");
        Entry(mouse,"Ziehen","Gelbe Linie verschieben");
    }
}
