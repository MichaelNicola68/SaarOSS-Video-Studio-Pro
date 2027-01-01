using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Data;
using static System.Math;
namespace Studio;

internal static class Movie24 {
    // Prioritise by score, restore recording order and account for real transition overlap.
    internal static Project Build(Project original,IEnumerable<Scene23> selected,int limit,int transition,int format,int mode=0,int profile=0,bool audio=false){
        if(original.Switches.Length>0)throw new IOException("Mehrkamera-Regie vorher als MP4 ausgeben.");
        int fps=original.Fps;
        List<(double At,Clip C,Scene23 Scene)> list=[];
        Project Draft(bool finish=false){
            var clips=list.OrderBy(p=>p.At).Select((p,i)=>(finish?Game27.Frame(p.C,p.Scene,format,mode,profile,original.Format):p.C) with{Transition=i==0?0:transition,Fade=.4,Blend=null,Link=null,AudioId22=finish&&audio?p.C.AudioId22:null}).ToArray();
            var next=original with{Clips=clips,Format=format,Layers=null,Captions=null,Cuts=null,Notes=null,Rows=null};
            if(!finish||!audio)return next;
            var ids=clips.Where(c=>c.AudioId22.HasValue).Select(c=>c.AudioId22).ToHashSet();
            var linked=original.Lanes.Where(l=>l.Follow22.HasValue&&ids.Contains(l.Follow22)).ToArray();
            if(linked.Length==0)return next;
            var source=original with{Layers=linked};
            return Editor.Follow22(source,next with{Layers=linked});
        }
        foreach(var scene in selected.Where(s=>s.Highlight&&!s.Blocked).Distinct().OrderByDescending(x=>x.Score)){
            var g=scene.Gap;
            var c=original.Clips[g.Index];
            double a=Max(g.Start,c.Start),b=Min(g.End,c.End);
            if(b-a<.5)continue;
            list.Add((g.At,c with{Start=a,End=b},scene));
            if(limit>0&&Engine.Length(Draft())>limit){
                int lo=fps,hi=(int)Floor((b-a)*fps),best=0;
                while(lo<=hi){
                    int f=(lo+hi)/2;
                    double len=(double)f/fps,from=a+(b-a-len)/2;
                    list[^1]=(g.At,c with{Start=from,End=from+len},scene);
                    if(Engine.Length(Draft())<=limit+.00001){best=f;lo=f+1;}else hi=f-1;
                }
                if(best==0)list.RemoveAt(list.Count-1);
                else{
                    double len=(double)best/fps,from=a+(b-a-len)/2;
                    list[^1]=(g.At,c with{Start=from,End=from+len},scene);
                }
                break;
            }
        }
        if(list.Count==0)throw new IOException("Wähle mindestens ein Highlight.");
        return Draft(true);
    }
}

public partial class GameReview23 {
    internal Project? Montage24;
    void AllHitsClick(object sender,RoutedEventArgs e)=>Bulk(GameKind23.Action);
    void AllPausesClick(object sender,RoutedEventArgs e)=>Bulk(GameKind23.Idle);
    void ClearClick(object sender,RoutedEventArgs e)=>Bulk(null);
    void Bulk(GameKind23? kind){
        if(job!=null)return;
        if(kind==null)chosen.Clear();
        else foreach(var s in scenes.Where(x=>!x.Blocked&&x.Kind==kind))chosen.Add(s);
        if(Filter.SelectedIndex!=0)Filter.SelectedIndex=0;else Fill();
    }
    void Buttons24(){
        AllHits.IsEnabled=scenes.Any(x=>x.Highlight&&!chosen.Contains(x));
        AllPauses.IsEnabled=scenes.Any(x=>x.Kind==GameKind23.Idle&&!x.Blocked&&!chosen.Contains(x));
        ClearPicks.IsEnabled=chosen.Count>0;
        Movie.IsEnabled=chosen.Any(x=>x.Highlight);
        Auto27.IsEnabled=scenes.Any(x=>x.Highlight);
        Marks27.IsEnabled=scenes.Length>0;
        Guard27.IsEnabled=current!=null&&!current.Highlight&&(!current.Blocked||manual27.Contains(current));
        Guard27.Content=current!=null&&manual27.Contains(current)?"Freigeben":"Schützen";
        Expand.IsEnabled=current!=null;
    }
    internal Window Full24(){
        var view=new Image{Stretch=Stretch.Uniform};
        view.SetBinding(Image.SourceProperty,new Binding("Source"){Source=Still});
        var grid=new Grid();grid.Children.Add(view);
        var full=new Window{Owner=this,ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brushes.Black,Content=grid,Title="Vollbild   ·   Gaming-Analyse"};
        var row=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(12,12,12,22),Orientation=Orientation.Horizontal};
        grid.Children.Add(row);
        var play=new Button{Style=(Style)editor.FindResource("Accent"),Padding=new(16,8,16,8),ToolTip="Leertaste für Start und Stopp"};
        play.SetBinding(ContentControl.ContentProperty,new Binding("Content"){Source=Watch});
        var leave=new Button{Style=(Style)editor.FindResource(typeof(Button)),Margin=new(10,0,0,0),Content="Zurück   [Esc]",ToolTip="Vollbild verlassen"};
        row.Children.Add(play);row.Children.Add(leave);
        play.Click+=(_,e)=>WatchClick(play,e);leave.Click+=(_,_)=>full.Close();
        view.MouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2)full.Close();};
        full.PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape){e.Handled=true;full.Close();}
            else if(e.Key==Key.Space){e.Handled=true;if(!e.IsRepeat)WatchClick(play,new());}
        };
        full.Loaded+=(_,_)=>full.WindowState=WindowState.Maximized;
        return full;
    }
    void ExpandClick(object sender,RoutedEventArgs e){if(current!=null)Full24().ShowDialog();}
    void MovieClick(object sender,RoutedEventArgs e){
        if(job!=null||!scenes.Any(s=>s.Highlight))return;
        Scene23[] picked=sender==Auto27?[]:chosen.Where(s=>s.Highlight).ToArray();
        var pool=picked.Length==0?scenes.Where(s=>s.Highlight).ToArray():picked;
        if(watching)Stop();
        var box=new StackPanel{Margin=new(24)};
        var panel=new Window{Owner=this,ShowInTaskbar=false,Title="SaarOSS   ·   Highlight-Video",Width=606,SizeToContent=SizeToContent.Height,
            MaxHeight=SystemParameters.WorkArea.Height-20,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#111826"),Foreground=Brushes.White,
            Content=new ScrollViewer{Content=box,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},ResizeMode=ResizeMode.NoResize,FontSize=14};
        foreach(var t in new[]{typeof(Button),typeof(ComboBox),typeof(ComboBoxItem)})panel.Resources[t]=editor.FindResource(t);
        panel.SourceInitialized+=(_,_)=>Editor.DarkTitle(panel);
        TextBlock Text(string text,string color="#C3D0E3",int size=14){
            var v=new TextBlock{Text=text,Foreground=Ink(color),FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new(0,0,0,9)};
            box.Children.Add(v);return v;
        }
        ComboBox PickOption(string caption,string[] options,int index,string tip){
            Text(caption);var combo=new ComboBox{ItemsSource=options,SelectedIndex=index,Margin=new(0,0,0,16),ToolTip=tip};box.Children.Add(combo);return combo;
        }
        Text("Highlight-Video","#FAFCFF",24);
        Text($"{Game27.Profiles[profile27].Name}    ·    {pool.Length} Highlights    ·    "+(picked.Length==0?"Automatische Auswahl":"Deine Auswahl"),"#80E7D7");
        var length=PickOption("Zieldauer",["Alle Highlights","30 Sekunden","60 Sekunden","120 Sekunden","Short   ·   60 Sekunden   ·   9:16","3 Minuten","5 Minuten","10 Minuten","Eigene Dauer in Sekunden"],0,"Bewegungsreiche Stellen zuerst auswählen, dann chronologisch anordnen. Ohne Wiederholungen kann der Entwurf kürzer ausfallen.");
        var custom=new TextBox{Text="90",Name="Seconds27",Foreground=Brushes.White,Background=Ink("#0C1422"),Padding=new(6),Margin=new(0,0,0,12),ToolTip="Ganze Sekunden von 1 bis 3.600 eingeben."};
        box.Children.Add(custom);
        int[] joins=[0,1,4,2,7,5];
        var fade=PickOption("Übergang",joins.Select(i=>Engine.Transitions[i]+(i==0?"":"   ·   bis 0,4 s")).ToArray(),1,"Übergänge verkürzen die Gesamtdauer.");
        int standard=original.Format==0&&original.Clips.Any(c=>c.Media.Width>4096)?6:original.Format;
        var format=PickOption("Ausgabe",Engine.Formats,standard,"Hochformat passt das Bild in 9:16 ein. Prüfe den Bildausschnitt vor dem Export.");
        var camera=PickOption("Bildausschnitt",["Bisherigen Ausschnitt behalten","Mitte fest","Bewegung folgen","Bewegung folgen + HUD-Vorlage"],0,"Folgt dem horizontalen Bewegungsschwerpunkt. Die HUD-Vorlage kopiert feste Bildbereiche. Unter Gaming und Animation im neuen Reiter prüfen und anpassen.");
        var mic=new CheckBox{Content="Mit V1 gekoppelte Tonspuren mitnehmen",Foreground=Brushes.White,Margin=new(0,0,0,12),ToolTip="Kopiert z. B. das gekoppelte Mikrofon einer NVIDIA-Aufnahme pro Ausschnitt.",Visibility=original.Lanes.Any(l=>l.Follow22.HasValue)?Visibility.Visible:Visibility.Collapsed};
        box.Children.Add(mic);
        Text("Neuer Reiter mit V1 und aktivem Clipton. Freie Spuren, Untertitel und Kürzungshaken bleiben außen vor. Das Ausgangsprojekt bleibt erhalten.","#F4D398");
        var hint=Text("","#B9C9DF",13);
        var detail=Text("","#7FF2D7",16);
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        box.Children.Add(row);
        var cancel=new Button{Content="Zurück",IsCancel=true,Margin=new(0,0,8,0),ToolTip="Zur Auswahl zurückkehren."};
        var apply=new Button{Content="Als Projekt öffnen",Style=(Style)editor.FindResource("Accent"),Padding=new(15,9,15,9),ToolTip="Erstellt einen neuen Reiter. Dort kannst du nachbearbeiten und exportieren."};
        row.Children.Add(cancel);row.Children.Add(apply);Project? next=null;
        void Calculate(){
            try{
                custom.Visibility=length.SelectedIndex==8?Visibility.Visible:Visibility.Collapsed;
                int seconds=new[]{0,30,60,120,60,180,300,600,0}[length.SelectedIndex];
                if(length.SelectedIndex==8&&(!int.TryParse(custom.Text,out seconds)||seconds<1||seconds>3600))
                    throw new IOException("Bitte 1 bis 3.600 ganze Sekunden eingeben.");
                bool crop=format.SelectedIndex is 1 or 2 or 3 or 5 or 6;
                camera.IsEnabled=crop;
                next=Movie24.Build(original,pool,seconds,joins[fade.SelectedIndex],format.SelectedIndex,camera.SelectedIndex,profile27,mic.IsChecked==true);
                hint.Text=(!crop?"Für automatische Ausschnitte 16:9 oder 9:16 wählen.":camera.SelectedIndex==3?"HUD aus festen Bildbereichen. Karte und Status im Entwurf prüfen.":camera.SelectedIndex>0?"Ausschnitt unter „Animation“ im Entwurf nachjustieren.":"");
                if(crop&&camera.SelectedIndex>0&&next.Clips.Any(c=>c.Area!=null))hint.Text+=" Verpixelte Clips behalten ihren Ausschnitt.";
                if(seconds>0&&Engine.Length(next)<seconds-1)hint.Text+=" Weniger Material als gewünscht. Keine Wiederholungen.";
                detail.Text=$"Clips   {next.Clips.Length}     ·     Länge   {Time(Engine.Length(next))}     ·     {next.Fps} Bilder/s";
                apply.IsEnabled=true;
            }catch(IOException ex){next=null;apply.IsEnabled=false;hint.Text="";detail.Text=ex.Message;}
        }
        int previousFormat=standard,previousCamera=0;
        length.SelectionChanged+=(_,_)=>{
            if(length.SelectedIndex==4){
                previousFormat=format.SelectedIndex;previousCamera=camera.SelectedIndex;
                format.IsEnabled=false;format.SelectedIndex=3;camera.SelectedIndex=2;
            }else if(!format.IsEnabled){
                format.IsEnabled=true;format.SelectedIndex=previousFormat;camera.SelectedIndex=previousCamera;
            }
            Calculate();
        };
        foreach(var option in new[]{fade,format,camera})option.SelectionChanged+=(_,_)=>Calculate();
        custom.TextChanged+=(_,_)=>Calculate();mic.Click+=(_,_)=>Calculate();
        apply.Click+=(_,_)=>panel.DialogResult=true;Calculate();
        if(panel.ShowDialog()==true&&next!=null){Montage24=next;DialogResult=true;}
    }
}
