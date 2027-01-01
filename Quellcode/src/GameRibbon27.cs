using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static System.Math;
namespace Studio;

public partial class GameReview23 {
    readonly HashSet<Scene23> manual27=[];
    int profile27;
    internal bool MarkersOnly27;
    void Setup27(){
        Profile27.ItemsSource=Game27.Profiles.Select(p=>p.Name).ToArray();
        Profile27.SelectedIndex=Game27.Guess(original);
        Profile27.SelectionChanged+=(_,_)=>Changed27();
        Minimum.SelectionChanged+=(_,_)=>Changed27();
        void Changed27(){
            if(scenes.Length>0)Status.Text="Die Treffer stammen noch aus der letzten Analyse. Für neue Einstellungen „Erneut prüfen“ wählen.";
        }
        string[] labels=["Menü / Laden","Highlight","Kürzung","Geschützt","Eigene Marke"];
        foreach(int i in new[]{1,2,0,3,4})Legend27.Children.Add(new TextBlock{Text="●  "+labels[i],FontSize=12,
            Margin=new(0,0,15,0),Foreground=Ink(Game27.Colors[i])});
        Ribbon27.SizeChanged+=(_,_)=>Draw27();
    }
    void MarkClick27(object sender,RoutedEventArgs e){
        if(job!=null||scenes.Length==0)return;
        try{Montage24=Game27.Mark(original,scenes);MarkersOnly27=true;DialogResult=true;}
        catch(IOException ex){Instruction.Text=ex.Message;}
    }
    void GuardClick27(object sender,RoutedEventArgs e){
        if(current is not {} x||x.Highlight||job!=null||x.Blocked&&!manual27.Contains(x))return;
        int idx=Array.IndexOf(scenes,x);
        var y=x with{Blocked=!x.Blocked};
        chosen.Remove(x);manual27.Remove(x);
        if(y.Blocked)manual27.Add(y);
        scenes[idx]=y;
        Status.Text=$"{Game27.Profiles[profile27].Name}    ·    {scenes.Count(s=>s.Highlight)} Highlights    ·    {scenes.Count(s=>s.Blocked)} geschützt    ·    {scenes.Count(s=>!s.Highlight&&!s.Blocked)} mögliche Kürzungen";
        Reveal27(y);
    }
    void Reveal27(Scene23 x){
        if(!cards.ContainsKey(x)){if(Filter.SelectedIndex!=0)Filter.SelectedIndex=0;else Fill();}
        if(cards.TryGetValue(x,out var tag)){Pick(x);tag.box.BringIntoView();}
    }
    void Draw27(){
        Overview27.Visibility=scenes.Length>0?Visibility.Visible:Visibility.Collapsed;
        Ribbon27.Children.Clear();
        if(scenes.Length==0||Ribbon27.ActualWidth<1)return;
        double scale=Ribbon27.ActualWidth/Max(.01,Engine.Length(original));
        foreach(var x in scenes){
            var band=new Border{Background=Ink(Game27.Colors[x.Color27]),Cursor=Cursors.Hand,
                Width=Max(2,scale*(x.Gap.End-x.Gap.Start)-1),Height=14,CornerRadius=new(2),
                ToolTip=Span(x)+"  ·  "+x.Name+(x.Blocked?" (geschützt)":"")+"\nKlicken für die Vorschau."};
            Canvas.SetLeft(band,scale*x.Gap.At);Canvas.SetTop(band,4);
            band.MouseLeftButtonDown+=(_,e)=>{e.Handled=true;Reveal27(x);};
            Ribbon27.Children.Add(band);
        }
        foreach(var m in original.Notes??[]){
            var mark=new Border{Background=Ink(Game27.Colors[4]),Width=4,Height=22,ToolTip=Time(m.At)+"  ·  "+m.Text};
            Canvas.SetLeft(mark,Clamp(scale*m.At,0,Max(0,Ribbon27.ActualWidth-4)));
            Ribbon27.Children.Add(mark);
        }
    }
}
