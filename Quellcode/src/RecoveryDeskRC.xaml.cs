using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace Studio;
public partial class RecoveryDeskRC:Window {
    readonly List<Editor.RestorePointRC> points;
    internal string? Choice;
    internal bool Manual;
    internal RecoveryDeskRC(Editor host,List<Editor.RestorePointRC> source){
        points=source;InitializeComponent();Owner=host;
        Resources[typeof(Button)]=host.FindResource(typeof(Button));Open.Style=(Style)host.FindResource("Accent");
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-24);Height=Math.Min(Height,SystemParameters.WorkArea.Height-32);
        ShowPoints();
    }
    void ShowPoints(){
        string term=Search.Text.Trim();
        var rows=points.Where(r=>(r.Name+" "+r.Kind+" "+r.Stamp).Contains(term,StringComparison.OrdinalIgnoreCase)).ToArray();
        Entries.ItemsSource=rows;Entries.SelectedIndex=rows.Length==0?-1:0;Open.IsEnabled=rows.Length>0;
        Count.Text=rows.Length+" von "+points.Count+" Sicherungen";
        Empty.Text=rows.Length!=0?"":points.Count==0?"Hier erscheinen deine Projektstände nach der ersten Sicherung.":"Keine Treffer. Versuche ein anderes Datum oder einen Projektnamen.";
        Hint.Text="Das Studio öffnet den gewählten Stand in einem neuen Reiter. Die Originalmedien müssen weiterhin verfügbar sein.";
    }
    void Filter(object s,TextChangedEventArgs e){if(IsLoaded)ShowPoints();}
    void Selected(object s,SelectionChangedEventArgs e){if(Open!=null)Open.IsEnabled=Entries.SelectedIndex>=0;}
    void Keys(object s,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;Choose(s,e);}}
    void Choose(object s,RoutedEventArgs e){if(Entries.SelectedItem is Editor.RestorePointRC r){Choice=r.File;DialogResult=true;}}
    void SaveNow(object s,RoutedEventArgs e){Manual=true;DialogResult=true;}
}
