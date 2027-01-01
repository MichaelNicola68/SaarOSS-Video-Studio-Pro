using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    bool wide22;
    double Side22(double width)=>wide22&&width>=1530?Clamp(width*.185,280,392):0;
    void Toggle22(){
        wide22=!wide22;
        if(wide22&&!Testing&&Workspace.ActualWidth<1530&&SystemParameters.WorkArea.Width>=1570)WindowState=WindowState.Maximized;
        Wide22();FitSides22(Workspace.ActualWidth);
        Note(!wide22?"Standardansicht":Side22(Workspace.ActualWidth)>0?"Ultrawide aktiv   ·   Studio → Arbeitsbereich speichern":"Ultrawide vorgemerkt. Bitte das Fenster vergrößern.");
    }
    void FitSides22(double width){
        if(WideColumn22==null)return;
        double side=Side22(width);WideColumn22.Width=new GridLength(side);Visible(WidePane22,side>0);
        double max=Max(225,(width-side-430)/2);
        LeftSide.MaxWidth=max;RightSide.MaxWidth=max;
    }
    void Wide22(){
        if(WideTools22==null)return;
        WideTools22.Children.Clear();if(!wide22)return;
        var tools=WideTools22.Children;
        void Title(string text)=>tools.Add(Text20(text,11,"#74EBD4"));
        void Btn(string caption,string tip,Action click,bool available=true,bool accent=false){
            var b=Action20(caption,tip);ToolTipService.SetShowOnDisabled(b,true);b.IsEnabled=available;b.Margin=new(0,0,0,6);
            if(accent){b.Foreground=ColorOf("#81EDDC");b.Background=ColorOf("#1F4046");}
            b.Click+=(_,_)=>{if(!busy)click();};tools.Add(b);
        }
        Title("ULTRAWIDE     /     GAMING");
        var c=Current;bool ok=c!=null;
        tools.Add(Text20(c==null?"Aufnahmen":$"{c.Media.Width} × {c.Media.Height}",21,"#EBF4FF"));
        Btn("NVIDIA-Aufnahmen …","Aufnahmeordner, Suche und Importoptionen öffnen.",()=>Folder22(this,new()),true,true);
        Btn("Gaming   ·   16:9 / Shorts","Den Bildausschnitt und wichtige Anzeigen im Spiel anpassen.",()=>OpenGame(this,new()),ok);
        Btn("Gaming-Assistent 2.0","Pausen und Highlights lokal im Spiel suchen.",Review23,ok,true);
        Btn("Highlights und Sprache","Die Regie für diesen Clip öffnen.",Director21,ok);
        Btn("Farbstudio","Vorher und nachher vergleichen.",()=>ColorStudio21(),ok);
        if(c!=null){
            Title("TON   /   AUSGEWÄHLTER CLIP");
            void Channel(int bus,string name){
                var f=LevelOf(state,bus);
                Btn(name+"     ·     "+(f.Muted?"Stumm":f.Percent+" %"),"Lautstärke ändern  ·  "+ChannelTitle(bus),()=>LevelDialog(bus));
            }
            Channel(ClipBus(index),"A1   Originalton");
            if(c.AudioId22.HasValue)for(int j=0;j<Lanes.Length;j++)if(Lanes[j].Follow22==c.AudioId22){
                string title=Lanes[j].Alias??"Tonspur";Channel(j,LaneId(j)+"   "+(title.Length>17?title[..16]+"…":title));
            }
            Channel(MasterBus,"Master");
        }
        Title("ARBEITSBEREICH");
        Btn("Standardansicht","Diese Zusatzleiste ausblenden. Die Fensteraufteilung bleibt erhalten.",Toggle22);
    }
}
