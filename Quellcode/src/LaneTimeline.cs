using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
namespace Studio;
public partial class Editor
{
    readonly Canvas bars=new(){Background=ColorOf("#101520")};
    int VideoH=>state.Rows?.VStyle?.Height??59;
    int AudioH=>state.Rows?.AStyle?.Height??43;
    int AudioTop=>32+VideoH;
    int RowY=>AudioTop+AudioH+3;
    int RowH=>Lanes.LastOrDefault()?.Row?.Height??54;
    int ExtraH(int i)=>Lanes[i].Compact?31:Lanes[i].Row?.Height??54;
    int[] tops21=[];
    int ExtraTop(int i)=>i<tops21.Length?tops21[i]:RowY;
    readonly List<(int id,FrameworkElement visual)> pins21=[];
    double Shift21(int id)=>Lanes[id].Pin?Math.Max(0,TrackScroll.VerticalOffset-RowY):0;
    void Pin21(int id,FrameworkElement element,int z){
        if(!Lanes[id].Pin)return;
        Panel.SetZIndex(element,z);pins21.Add((id,element));element.RenderTransform=new TranslateTransform(0,Shift21(id));
    }
    readonly Button openLanes=new(){Content="+ Spuren",FontSize=12,Padding=new Thickness(5,4,5,4),Width=75,Background=ColorOf("#20484A"),Foreground=ColorOf("#76F1D9")};
    readonly StackPanel quickLanes=new(){Orientation=Orientation.Horizontal};
    void InitLaneButtons(){
        Help(openLanes,"Links die Auswahl für neue Text-, Bild-, Video- und Tonspuren öffnen.");
        Help(mainLane,"Hauptvideo",()=>(state.Rows?.Video??"V1")+" · Rechtsklick zum Sperren, Ausblenden oder Umbenennen. V1 und A1 bleiben beim Schnitt gekoppelt.");
        Help(playhead,"Die gelbe Linie mit der linken Maustaste ziehen, um die Abspielposition zu ändern.");
        mainLane.MouseRightButtonUp+=(_,e)=>{e.Handled=true;OpenRow16(mainLane,-2);};mainLane.Click+=SelectMain;openLanes.Click+=OpenLaneTools;
        foreach(var (label,kind) in new[]{("+ Text","Text"),("+ Bild / Logo","Bild"),("+ Video im Bild","Video"),("+ Ton","Audio")}){
            var b=new Button{Content=label,Tag=kind,FontSize=12,Padding=new Thickness(9,4,9,4)};
            Help(b,kind switch{"Text"=>"Hier eine neue Textspur an der gelben Linie beginnen.","Bild"=>"Ein Bild oder Logo einfügen und direkt an den Ecken skalieren.","Video"=>"Ein Video als Bild im Bild einfügen. Sein Ton ist im Mixer regelbar.",_=>"Eine zusätzliche Tonspur ab der gelben Linie einfügen."});
            if(kind=="Text")b.Click+=NewTitle;else b.Click+=AddFileLayer;
            quickLanes.Children.Add(b);
        }
    }
    void OpenLaneTools(object s,RoutedEventArgs e){
        if(busy)return;
        if(Current==null){SwitchPage(0);Note("Zuerst ein Video importieren oder die Testclips öffnen.");return;}
        Pause();
        OpenTool(6);
        Note("Links die gewünschte Spur wählen. Sie beginnt an der gelben Linie.");
    }
    void LaneScrolled(object s,ScrollChangedEventArgs e){
        foreach(var (i,v) in pins21)if(i<Lanes.Length)v.RenderTransform=new TranslateTransform(0,Shift21(i));
        LaneNames.RenderTransform=new TranslateTransform(0,-TrackScroll.VerticalOffset);
        Canvas.SetLeft(quickLanes,TrackScroll.HorizontalOffset+12);
    }
    readonly Button mainLane=new(){Content="V1   Video",FontSize=12,Width=75,Padding=new Thickness(3,4,3,4),Foreground=ColorOf("#6AEACF"),ToolTip="Hauptvideo an der gelben Linie auswählen"};
    void SelectMain(object sender,RoutedEventArgs e){
        ClearJoin();Pause();ReturnToEdit();Deselect(sender,e);
        Note("V1 ausgewählt. Mit S das Video an der gelben Linie teilen.");
    }
    void RowLabel(string name,string hex,double y,int id=-1){
        if(id<0){
            var sound=new Button{Width=75,Padding=new Thickness(2,4,2,4),FontSize=12,Foreground=ColorOf(hex),Background=ColorOf(RowDark(-1,"#141926"))};sound.Click+=(_,_)=>OpenTool(1);Row16(sound,-1);Place(LaneNames,sound,1,y-4);return;
        }
        var b=new Button{Content=name,FontSize=12,Width=75,Padding=new Thickness(2,4,2,4),Foreground=ColorOf(hex),Background=ColorOf(RowDark(id,id==selected&&!whole?"#293A53":"#101520")),ToolTip=Lanes[id].Name};
        Help(b,Lanes[id].Name+"\nDiese Spur auswählen und zu ihrem Inhalt springen.");
        Row16(b,id);b.Click+=(_,_)=>{ReturnToEdit();ChooseLayer(id,true);};Place(LaneNames,b,1,y-4);Pin21(id,b,5);
    }
    void DrawRowsOnly(){
        if(Item==null||!groupLanes20.Contains(selected))groupLanes20.Clear();
        if(Current==null||Track.Width<=0)return;
        extraCards20.Clear();bars.Children.Clear();LaneNames.Children.Clear();foreach(int bus in lines.Keys.Where(id=>id>=0).ToArray())lines.Remove(bus);
        mainLane.Background=ColorOf(RowDark(-2,Item==null?"#1D4144":"#101520"));mainLane.Foreground=ColorOf(RowInk(-2,"#6AEACF"));
        var opts=state.Rows??new();mainLane.Content=new TextBlock{Text=(opts.LockVideo?"▣ ":"")+(opts.Hide?"– ":"")+"V1 "+opts.Video,MaxWidth=69,TextTrimming=TextTrimming.CharacterEllipsis};Place(LaneNames,mainLane,1,30+(VideoH-29)/2);RowLabel("A1   Ton",RowInk(-1,"#BDACFF"),AudioTop+(AudioH-28)/2+4);
        double width=Track.Width,duration=Duration;
        pins21.Clear();tops21=new int[Lanes.Length];
        int stackHeight=Lanes.Length==0?54:0;
        foreach(var j in Enumerable.Range(0,Lanes.Length).OrderByDescending(k=>Lanes[k].Pin).ThenByDescending(k=>k)){
            tops21[j]=RowY+stackHeight;stackHeight+=ExtraH(j);
        }
        Track.Height=LaneNames.Height=RowY+stackHeight+3;
        playhead.Height=Lanes.Length==0?RowY:Track.Height;
        bars.Width=width;bars.Height=stackHeight;
        if(Lanes.Length==0){
            Place(LaneNames,openLanes,1,RowY+3);
            Place(bars,quickLanes,TrackScroll.HorizontalOffset+12,3);
            return;
        }
        for(int i=0;i<Lanes.Length;i++){
            int n=i;var item=Lanes[i];
            var (dark,light)=item.Art is >0 and <=30?("#37305B","#C3ADFF"):item.Kind switch{"Audio"=>("#352E55","#CBB4FF"),"Bild"=>("#483421","#FFC886"),"Video"=>("#143E40","#65E2D6"),_=>("#203A60","#8DCBFF")};
            int rh=ExtraH(i),y=ExtraTop(i)-RowY;
            dark=RowDark(i,dark);light=RowInk(i,light);
            RowLabel(LaneId(i)+"   "+(item.Art is >0 and <=30?"Effekt":item.Kind),light,RowY+y+(rh-28)/2+4,i);
            var rail=new Border{Width=width,Height=rh-2,Background=ColorOf("#171F30")};Place(bars,rail,0,y);Pin21(i,rail,3);
            double x=Math.Min(item.At/duration*width,Math.Max(0,width-5));
            double w=Math.Max(5,Math.Min(width-x,width*item.Duration/duration));
            string name=(item.Follow22!=null?"V1  ·  ":"")+(item.Pin?"◆  ":"")+(item.Link!=null?"∞  ":"")+(item.PathFx==null?"":$"◇ {item.PathFx.Keys.Length}  ·  ")+$"{item.Name}   ·   {Short(item.Duration)} s";
            var caption=new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12,Foreground=ColorOf("#F2F6FC"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,9,0)};
            var grid=new Grid{ClipToBounds=true};
            grid.Children.Add(caption);
            foreach(var side in new[]{HorizontalAlignment.Left,HorizontalAlignment.Right})grid.Children.Add(new Border{Width=3,CornerRadius=new CornerRadius(1),Margin=new Thickness(2,5,2,5),HorizontalAlignment=side,Background=ColorOf(light)});
            var card=new Border{Width=w,Height=rh-3,Background=ColorOf(dark),BorderBrush=ColorOf(i==selected?"#F4F7FF":light),BorderThickness=new Thickness(i==selected?2:1),Child=grid,CornerRadius=new CornerRadius(4),Opacity=item.Hidden?.45:1,ToolTip=name+"\nVerschieben oder an den Kanten kürzen",Cursor=Cursors.SizeAll};
            MarkCard20(card,n);
            Help(card,name+(whole?"\nZum Bearbeiten auf den Spurnamen links klicken.":"\nWaagerecht verschieben oder an der Kante kürzen. Senkrecht auf eine andere Zusatzspur ziehen, um die Inhalte zu tauschen. Strg + Klick markiert mehrere Spuren."));
            card.MouseRightButtonUp+=(_,e)=>{e.Handled=true;OpenRow16(card,n);};Place(bars,card,x,y);Pin21(i,card,4);
            if(Engine.HasSound(item)&&w>28&&!item.Compact){
                caption.VerticalAlignment=VerticalAlignment.Top;
                var band=new Grid{Width=w-20,Height=rh-25,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,Background=ColorOf("#41101727"),Margin=new Thickness(0,0,0,1)};
                grid.Children.Add(band);
                LevelLine(band,n,x+10,w-20,RowY+y+19+Shift21(n),rh-35);
            }
            if(whole||item.Locked)continue;
            int edge=0;double start=0;
            Layer change=item;
            card.MouseLeftButtonDown+=(_,e)=>{
                e.Handled=true;Pause();if(StartMulti20(n,e.GetPosition(Track)))return;item=change=Lanes[n];start=e.GetPosition(Track).X;
                edge=w<18?0:start-x<8?-1:start-x>w-8?1:0;
                card.CaptureMouse();
            };
            card.MouseMove+=(_,e)=>{
                var point=e.GetPosition(Track).X;
                if(!card.IsMouseCaptured){card.Cursor=w>=18&&(point-x<8||point-x>w-8)?Cursors.SizeWE:Cursors.SizeAll;return;}
                if(edge==0&&DragRow26(n,e.GetPosition(Track))){
                    SnapMark21();change=item;Canvas.SetLeft(card,x);caption.Text=name;return;
                }
                double diff=Math.Round((point-start)/width*duration*state.Fps)/state.Fps;
                diff=SnapDelta(item,n,edge,diff,width/duration,Magnet.IsChecked!=true||Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                if(edge==0)change=item with{At=Math.Clamp(item.At+diff,0,Math.Max(0,duration-item.Duration))};
                else if(edge<0){
                    double delta=Math.Clamp(diff,-Math.Min(item.At,item.Moving?item.Offset:item.At),Math.Max(0,item.Duration-.05));
                    change=item with{PathFx=item.PathFx?.Shift(delta),At=item.At+delta,Duration=Math.Max(.05,item.Duration-delta),Offset=item.Moving?Math.Max(0,item.Offset+delta):0};
                }else change=item with{Duration=Math.Clamp(item.Duration+diff,.05,Math.Max(.05,Math.Min(duration-item.At,(item.Input?.Duration??1e9)-item.Offset)))};
                Canvas.SetLeft(card,change.At/duration*width);card.Width=Math.Max(5,change.Duration/duration*width);
                caption.Text=$"{Short(change.At)} s  ·  {Short(change.Duration)} s";
            };
            card.LostMouseCapture+=(_,_)=>{SnapMark21();ClearTarget26();};
            card.MouseLeftButtonUp+=(_,e)=>{
                if(!card.IsMouseCaptured)return;e.Handled=true;
                int destination=drop26;card.ReleaseMouseCapture();ClearTarget26();
                if(destination>=0){Swap26(n,destination);return;}
                if(change!=item){selected=n;Revise(change);}
                ChooseLayer(n,true);
            };
        }
    }
}
