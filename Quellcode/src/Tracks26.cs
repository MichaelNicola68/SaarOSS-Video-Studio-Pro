using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;

namespace Studio;
public partial class Editor {
    void TracksClick26(object s,RoutedEventArgs e)=>Tracks26();
    void Tracks26(int? clicked=null){
        if(busy||Current==null)return;
        Pause();ReturnToEdit();
        int[] picked=clicked is int i&&i>=0&&!groupLanes20.Contains(i)?[i]:LayerIds20();
        var sheet=new TrackDesk26(this,state,picked,ProjectTime);
        if(sheet.ShowDialog()!=true)return;
        AcceptTracks26(sheet.Draft);
    }
    void AcceptTracks26(Project draft){
        if(draft==state)return;
        double time=Seek.Value;
        ClearGroup();ClearJoin();selected=-1;Remember();
        stored=draft;lastControl=null;Refresh(time);Stage(true);Draw();
        Note("Spuren übernommen. Strg + Z macht die Änderungen gemeinsam rückgängig.");
    }
    internal static Layer[] Exchange26(Layer[] source,int from,int to){
        var a=source[from];var b=source[to];
        if(a.Locked||b.Locked)throw new IOException("Eine der beiden Spuren ist gesperrt.");
        if(a.Link!=null||b.Link!=null)throw new IOException("Vor einem Einzeltausch die Gruppe auflösen.");
        if((a.Kind=="Audio")!=(b.Kind=="Audio"))throw new IOException("Ton mit Ton oder Bildinhalte untereinander tauschen.");
        var result=source.ToArray();
        Layer Fit(Layer item,Layer row)=>item with{Row=row.Row,Pin=row.Pin,Compact=row.Compact};
        result[from]=Fit(b,a);result[to]=Fit(a,b);
        return result;
    }
    Border? target26;
    int drop26=-1;
    void ClearTarget26(){
        if(target26!=null)Track.Children.Remove(target26);
        target26=null;drop26=-1;
    }
    bool DragRow26(int id,Point pos){
        int next=-1;
        if(pos.X>=0&&pos.X<=Track.Width&&pos.Y>=RowY){
            foreach(int i in Enumerable.Range(0,Lanes.Length).OrderByDescending(i=>Lanes[i].Pin)){
                double top=ExtraTop(i)+Shift21(i);
                if(pos.Y>=top&&pos.Y<top+ExtraH(i)){next=i;break;}
            }
        }
        if(next==id||next<0){if(drop26>=0)Note("Waagerecht ziehen, um die Zeit zu ändern.");ClearTarget26();return false;}
        if(next==drop26)return true;
        ClearTarget26();drop26=next;
        string label="Inhalt mit "+LaneId(next)+" tauschen   ·   Zeiten bleiben erhalten";bool ready=true;
        try{Exchange26(Lanes,id,next);}catch(IOException ex){ready=false;label=ex.Message;}
        var color=ColorOf(ready?"#72EED6":"#FFA28E");
        target26=new Border{IsHitTestVisible=false,Width=Track.Width-1,Height=ExtraH(next)-2,BorderBrush=color,BorderThickness=new(2),CornerRadius=new(5),Background=ColorOf("#80101A25"),
            Child=new TextBlock{Text=label,Foreground=color,VerticalAlignment=VerticalAlignment.Center,Margin=new(TrackScroll.HorizontalOffset+12,0,0,0),FontWeight=FontWeights.SemiBold}};
        Place(Track,target26,0,ExtraTop(next)+Shift21(next));Panel.SetZIndex(target26,105);Note(label);return true;
    }
    void Swap26(int i,int to){
        try{
            var result=Exchange26(Lanes,i,to);
            Commit(result,to);Note("Spurinhalte getauscht. Zeiten, Gruppen der übrigen Spuren und Tonzuordnung bleiben erhalten.");
        }catch(IOException ex){DrawRowsOnly();Note(ex.Message);}
    }
}

internal static class Batch26 {
    internal static int[] Expand(Layer[] a,IEnumerable<int> ids){
        var chosen=ids.ToHashSet();
        var groups=chosen.Select(i=>a[i].Link).Where(g=>g!=null).ToHashSet();
        return Enumerable.Range(0,a.Length).Where(i=>chosen.Contains(i)||groups.Contains(a[i].Link)).ToArray();
    }
    internal static Layer[] Arrange(Layer[] source,int[] selection,string action,double cursor,double end){
        var a=source.ToArray();
        var ids=Expand(a,selection);
        if(ids.Length==0)throw new IOException("Markiere zuerst mindestens eine Zusatzspur.");
        if(ids.Any(i=>a[i].Locked))throw new IOException("Die Auswahl enthält eine gesperrte Spur. Bitte zuerst entsperren.");
        if(action is "link" or "free"){
            if(ids.Length<2&&action=="link")throw new IOException("Zum Gruppieren mindestens zwei Zusatzspuren auswählen.");
            string? link=action=="link"?Guid.NewGuid().ToString("N"):null;
            foreach(int i in ids)a[i]=a[i] with{Link=link};
            return a;
        }
        if(ids.Any(i=>a[i].Follow22!=null||a[i].CameraId!=null))throw new IOException("Gekoppelter Ton und Regiekameras bleiben synchron. Wähle freie Ebenen.");
        if(action=="pack"){
            var blocks=ids.GroupBy(i=>a[i].Link==null?"clip-"+i:"link-"+a[i].Link)
                .Select(g=>(items:g.ToArray(),begin:g.Min(i=>a[i].At),finish:g.Max(i=>a[i].End))).OrderBy(x=>x.begin).ToArray();
            if(blocks.Length<2)throw new IOException("Zum Schließen mindestens zwei freie Spuren oder Gruppen markieren.");
            double last=blocks[0].finish,shift=0;
            foreach(var b in blocks.Skip(1)){
                shift+=Math.Max(0,b.begin-last);last=Math.Max(last,b.finish);
                foreach(int i in b.items)a[i]=a[i] with{At=Math.Max(0,a[i].At-shift)};
            }
        }else{
            double delta=cursor-ids.Min(i=>a[i].At);
            if(ids.Max(i=>a[i].End)+delta>end+.00001)throw new IOException("Die Auswahl reicht über das Projektende. Setze die gelbe Linie weiter nach links.");
            foreach(int i in ids)a[i]=a[i] with{At=Math.Max(0,a[i].At+delta)};
        }
        return a;
    }
}
