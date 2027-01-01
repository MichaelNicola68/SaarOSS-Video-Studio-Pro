using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using static System.Math;
namespace Studio;
public partial class Editor {
    readonly HashSet<int> groupLanes20=[];
    readonly Dictionary<int,Border> extraCards20=[];
    bool armed20;
    Border? rect20;
    Point start20;
    sealed record Multi20(double Origin,int[] Items);
    Multi20? multiMove20;
    void All20(){
        if(Current==null)return;
        Pause();ReturnToEdit();ClearGroup();ClearJoin();selected=-1;anchor16=index;group16.UnionWith(Enumerable.Range(0,Clips.Length));Refresh(Seek.Value);
        Note($"{group16.Count} Clips auf V1 ausgewählt.");
    }
    void Arm20(){
        if(Current==null){Note("Lade zuerst ein Video.");return;}
        Pause();ReturnToEdit();HidePeek20();armed20=!armed20;Track.Cursor=armed20?Cursors.Cross:null;Track.ForceCursor=armed20;
        Note(armed20?"Rahmen auf V1 oder über Zusatzspuren aufziehen. Esc bricht ab.":"Auswahlrahmen aus.");
    }
    void BeginBox20(Point p){
        if(!Track.CaptureMouse())return;
        armed20=false;Pause();start20=p;
        rect20=new Border{BorderBrush=ColorOf("#6EF5DB"),Background=ColorOf("#3948DABC"),BorderThickness=new(2),IsHitTestVisible=false};
        Place(Track,rect20,p.X,p.Y);Track.Cursor=Cursors.Cross;Track.ForceCursor=true;
    }
    void MoveBox20(Point p){
        if(rect20==null)return;var r=new Rect(start20,p);
        Canvas.SetLeft(rect20,r.X);Canvas.SetTop(rect20,r.Y);rect20.Width=r.Width;rect20.Height=r.Height;
        int count=start20.Y<RowY?spans.Count(x=>r.Right>=x.x&&r.Left<=x.x+x.w):BoxLanes20(r).Length;
        Note((start20.Y<RowY?"V1 und A1":"Zusatzspuren")+"   ·   "+count+" im Rahmen");
    }
    int[] BoxLanes20(Rect r)=>extraCards20.Where(k=>new Rect(Canvas.GetLeft(k.Value),ExtraTop(k.Key)+Shift21(k.Key),k.Value.Width,k.Value.Height).IntersectsWith(r)).Select(k=>k.Key).Order().ToArray();
    void FinishBox20(Point? p){
        if(rect20==null)return;Track.Children.Remove(rect20);rect20=null;Track.ForceCursor=false;Track.Cursor=null;
        if(Track.IsMouseCaptured)Track.ReleaseMouseCapture();
        if(p==null)return;
        var r=new Rect(start20,p.Value);
        if(start20.Y<RowY){
            var list=Enumerable.Range(0,spans.Count).Where(i=>r.Right>=spans[i].x&&r.Left<=spans[i].x+spans[i].w).ToArray();
            if(list.Length==0)return;
            ClearGroup();ClearJoin();selected=-1;group16.UnionWith(list);index=anchor16=list[0];Refresh();
            Note($"{list.Length} V1-Clip(s) ausgewählt. Am Namen sortieren oder mit Alt präzise platzieren.");
        }else SelectExtras20(BoxLanes20(r));
    }
    void MarkCard20(Border card,int id){
        extraCards20[id]=card;
        if(groupLanes20.Contains(id)){card.BorderThickness=new(2);card.BorderBrush=ColorOf("#FFBF64");}
    }
    void SelectExtras20(IEnumerable<int> ids){
        var items=ids.Distinct().Where(i=>i>=0&&i<Lanes.Length).Order().ToArray();
        ClearGroup();
        if(items.Length==0){Deselect(this,new());return;}
        ChooseLayer(items[0],false);
        if(items.Length>1)groupLanes20.UnionWith(items);
        DrawRowsOnly();Note($"{items.Length} Zusatzspur(en) ausgewählt. Gemeinsam ziehen, kopieren oder duplizieren.");
    }
    bool StartMulti20(int i,Point p){
        if(Keyboard.Modifiers==ModifierKeys.Control){
            var ids=LayerIds20().ToHashSet();if(!ids.Add(i))ids.Remove(i);SelectExtras20(ids);return true;
        }
        if(Lanes[i].Link is {} id&&!groupLanes20.Contains(i)){
            SelectExtras20(Enumerable.Range(0,Lanes.Length).Where(k=>Lanes[k].Link==id));
        }
        if(!groupLanes20.Contains(i)||groupLanes20.Count<2)return false;
        if(groupLanes20.Any(n=>Lanes[n].Locked)){LockedNote();return true;}
        if(!Track.CaptureMouse())return true;
        multiMove20=new(p.X,LayerIds20());Track.Cursor=Cursors.SizeAll;Track.ForceCursor=true;return true;
    }
    double Delta20(Multi20 move,double x){
        double unit=Track.Width/Duration;
        double delta=Round((x-move.Origin)/unit*state.Fps)/state.Fps;
        var a=move.Items.Select(i=>Lanes[i]).ToArray();
        if(Magnet.IsChecked==true&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){
            var targets=CutPlanner.Times(state).Append(ProjectTime).Append(Duration).Concat(Lanes.Where((_,i)=>!groupLanes20.Contains(i)).SelectMany(l=>new[]{l.At,l.End})).Order().ToArray();
            double best=7/unit,adjust=0;double? mark=null;
            foreach(double edge in a.SelectMany(l=>new[]{l.At,l.End})){
                double t=edge+delta;int j=Array.BinarySearch(targets,t);if(j<0)j=~j;
                for(int k=Max(0,j-1);k<Min(targets.Length,j+1);k++)if(Abs(targets[k]-t)<best){best=Abs(targets[k]-t);adjust=targets[k]-t;mark=targets[k];}
            }
            if(multiMove20!=null)SnapMark21(mark);delta+=adjust;
        }
        return Clamp(delta,-a.Min(l=>l.At),Max(0,Duration-a.Max(l=>l.End)));
    }
    void MoveMulti20(double x){
        if(multiMove20 is not {} move)return;SnapMark21();double dt=Delta20(move,x);
        foreach(int i in move.Items)if(extraCards20.TryGetValue(i,out var card))Canvas.SetLeft(card,(Lanes[i].At+dt)*Track.Width/Duration);
        Note($"Gruppe   ·   {move.Items.Length} Spuren   ·   {dt:+0.000;-0.000;0.000} s");
    }
    void FinishMulti20(double? x){
        if(multiMove20 is not {} m)return;multiMove20=null;SnapMark21();Track.ForceCursor=false;Track.Cursor=null;
        if(Track.IsMouseCaptured)Track.ReleaseMouseCapture();
        if(x==null||Abs(x.Value-m.Origin)<3){DrawRowsOnly();return;}
        var a=Lanes.ToArray();double dt=Delta20(m,x.Value);
        foreach(int i in m.Items)a[i]=a[i] with{At=Max(0,a[i].At+dt)};
        if(Abs(dt)>.00001){Commit(a,m.Items[0]);SelectExtras20(m.Items);}else DrawRowsOnly();
    }
    double DropTime20(double x){
        double t=Clamp(x/Track.Width,0,1)*Duration;
        if(Magnet.IsChecked==true&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)){
            double target=CutPlanner.Times(state).Append(ProjectTime).Append(Duration).MinBy(v=>Abs(t-v));
            if(Abs(t-target)*Track.Width/Duration<7)return target;
        }
        return Round(t*state.Fps)/state.Fps;
    }
    void MoveExact20(int id,double time){
        if(MainLocked())return;
        var ids=group16.Contains(id)?Chosen20():[id];
        try{
            var result=Place20(state,ids.Select(i=>Clips[i]).ToArray(),time,ids);
            PutClips20(result.clips,result.at,ids.Length);
        }catch(IOException e){Note(e.Message);}
    }
    void EditMenu20(FrameworkElement element){
        var menu=Pop16();bool has=Current!=null;
        Entry16(menu,"Spurzentrale   ·   Gruppen und Lücken …",()=>Tracks26(),has);
        if(group16.Count>1)Entry16(menu,"Markierte V1-Clips gruppieren",()=>Link21(null),has);
        if(Current?.Link!=null)Entry16(menu,"V1-Gruppe lösen",()=>Link21(null,true));
        if(groupLanes20.Count>1)Entry16(menu,"Markierte Zusatzspuren gruppieren",()=>Link21(groupLanes20.First()));
        if(Item?.Link!=null)Entry16(menu,"Spurgruppe lösen",()=>Link21(selected,true));
        Entry16(menu,"Auswahlrahmen ziehen    "+KeyName("F4"),Arm20,has);
        Entry16(menu,"Alle V1-Clips auswählen    "+KeyName("Strg+A"),All20,has);
        Entry16(menu,"Auswahl aufheben",()=>{ClearGroup();Deselect(this,new());},has);
        menu.Items.Add(new Separator());
        Entry16(menu,"Kopieren    "+KeyName("Strg+C"),Copy20,has);
        Entry16(menu,"An gelber Linie einfügen    "+KeyName("Strg+V"),Paste20,copied20!=null);
        Entry16(menu,"Einstellungen übertragen …    "+KeyName("Strg+Umschalt+V"),Transfer20,has&&copied20!=null);
        Entry16(menu,"Duplizieren    "+KeyName("Strg+D"),()=>Duplicate(this,new()),has);
        menu.Items.Add(new Separator());
        Entry16(menu,"V1 gestalten …",()=>RowDialog20(-2),has);
        Entry16(menu,"A1 gestalten …",()=>RowDialog20(-1),has);
        if(Item!=null){int id=selected;Entry16(menu,"Zusatzspur gestalten …",()=>RowDialog20(id));}
        Entry16(menu,(hoverEnabled20?"Mausvorschau ausschalten":"Mausvorschau einschalten")+"    "+KeyName("F5"),()=>SetHover20(!hoverEnabled20));
        Entry16(menu,"Arbeitsbereiche …    "+KeyName("F6"),Desks20);
        Entry16(menu,"Tasten anpassen …",()=>Customize(this));
        Display16(menu,element);
    }
    void Menu20(object sender,RoutedEventArgs e){if(!busy)EditMenu20((FrameworkElement)sender);}
}
