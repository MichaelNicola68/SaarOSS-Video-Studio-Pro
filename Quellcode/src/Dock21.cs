using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    double height21,drag21,history21=30;
    bool big21;
    record RailState21(double Height,double Interval);
    string RailFile21=>Path.Combine(Home16,"Zeitleiste21.json");
    void Init21(){
        try{
            if(File.Exists(RailFile21)&&new FileInfo(RailFile21).Length<1000&&JsonSerializer.Deserialize<RailState21>(File.ReadAllText(RailFile21)) is {} s){
                height21=s.Height is >=160 and <=10000?s.Height:0;
                history21=s.Interval is >=10 and <=1800?s.Interval:30;
            }
        }catch{}
        SizeChanged+=(_,_)=>Height21();
        Rail21.PreviewMouseLeftButtonDown+=(_,e)=>{if(e.ClickCount==2){e.Handled=true;Max21();}};
        Rail21.DragStarted+=(_,_)=>{drag21=Mouse.GetPosition(this).Y+EditDock.ActualHeight;};
        Rail21.DragDelta+=(_,_)=>{if(floats[3]==null){big21=false;height21=Clamp(drag21-Mouse.GetPosition(this).Y,166,Max(166,ActualHeight-360));Height21();}};
        Rail21.DragCompleted+=(_,_)=>StoreHeight21();
        Rail21.MouseRightButtonUp+=(_,e)=>{var m=Pop16();RailMenu21(m);Display16(m,Rail21);e.Handled=true;};
        ProjectName.MouseLeftButtonUp+=(_,_)=>NewTab21();
        ProjectName.ToolTip="Neuen Projektreiter öffnen. Über Studio + kannst du ein weiteres Projekt laden.";
        ProjectName.Cursor=Cursors.Hand;
    }
    void StoreHeight21(){
        try{Directory.CreateDirectory(Home16);var f=RailFile21;var tmp=f+Guid.NewGuid().ToString("N");File.WriteAllText(tmp,JsonSerializer.Serialize(new RailState21(height21,history21)));File.Move(tmp,f,true);}
        catch(Exception e){Note("Anzeige konnte nicht gespeichert werden. "+e.Message);}
    }
    void Height21(){
        if(EditDock==null||Body.Parent is not Grid root||ActualHeight<300)return;
        var h=floats[3]!=null?0:big21?Max(166,ActualHeight-191):Clamp(height21>0?height21:Lanes.Length>=2&&ActualHeight>=900?352:308,166,Max(166,ActualHeight-360));
        if(Abs(Body.RowDefinitions[2].Height.Value-h)>.1)root.RowDefinitions[2].Height=Body.RowDefinitions[2].Height=new GridLength(h);
    }
    void Max21(){
        if(floats[3] is {} w){w.WindowState=w.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;return;}
        big21=!big21;Height21();
    }
    void RailMenu21(ContextMenu menu){
        Entry16(menu,floats[3]!=null?"Zeitleiste andocken":"Zeitleiste abdocken",()=>FloatTimeline21());
        Entry16(menu,big21?"Vorschau wieder einblenden":"Zeitleiste vergrößern / zurück",Max21);
        Entry16(menu,"Automatische Höhe",()=>{big21=false;height21=0;Height21();StoreHeight21();},floats[3]==null);
    }
    void FloatTimeline21(Dock16? pos=null){
        if(floats[3] is {} previous){previous.Close();return;}
        var w=new Window{Title="SaarOSS   ·   Zeitleiste   /   Zum Andocken schließen",Owner=this,MinWidth=860,Width=Max(880,ActualWidth*.85),Height=490,MinHeight=265,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,FontFamily=FontFamily,FontSize=FontSize};
        foreach(var k in Resources.Keys)w.Resources[k]=Resources[k];
        if(pos is {} d&&d.W is >=860 and <=16384&&d.H is >=265 and <=10000&&d.X>=SystemParameters.VirtualScreenLeft&&d.X+120<SystemParameters.VirtualScreenLeft+SystemParameters.VirtualScreenWidth&&d.Y>=SystemParameters.VirtualScreenTop&&d.Y+40<SystemParameters.VirtualScreenTop+SystemParameters.VirtualScreenHeight){
            w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=d.X;w.Top=d.Y;w.Width=d.W;w.Height=d.H;if(d.Max)w.WindowState=WindowState.Maximized;
        }
        big21=false;floats[3]=w;Body.Children.Remove(EditDock);w.Content=EditDock;
        Rail21.Visibility=Visibility.Collapsed;Height21();w.PreviewKeyDown+=Keyed;w.SourceInitialized+=(_,_)=>DarkTitle(w);
        w.Closed+=(_,_)=>{floats[3]=null;w.Content=null;Body.Children.Add(EditDock);Rail21.Visibility=Visibility.Visible;Height21();if(!quitting)Draw();};
        w.Show();
    }
    void Link21(int? lane,bool detach=false){
        if(lane is int i){
            var a=Lanes.ToArray();var ids=detach?Enumerable.Range(0,a.Length).Where(k=>a[k].Link==a[i].Link).ToArray():LayerIds20();
            if(ids.Any(k=>a[k].Locked)){LockedNote();return;}
            var link=detach?null:Guid.NewGuid().ToString("N");
            foreach(int k in ids)a[k]=a[k] with{Link=link};Commit(a,i);SelectExtras20(ids);
        }else{
            if(MainLocked())return;var a=Clips.ToArray();var name=detach?null:Guid.NewGuid().ToString("N");
            var ids=detach?Enumerable.Range(0,a.Length).Where(k=>a[k].Link==a[index].Link).ToArray():Chosen20();
            foreach(int k in ids)a[k]=a[k] with{Link=name};Remember();state=state with{Clips=a};Refresh(Seek.Value);
        }
    }
    void TrackOps21(ContextMenu menu,int i){
        var l=Lanes[i];int[] ids=l.Link==null?[i]:Enumerable.Range(0,Lanes.Length).Where(k=>Lanes[k].Link==l.Link).ToArray();
        void Change(bool compact){
            var rows=Lanes.ToArray();
            foreach(int k in compact?ids:[i])rows[k]=compact?rows[k] with{Compact=!l.Compact}:rows[k] with{Pin=!l.Pin};
            Commit(rows,i);Draw();TrackScroll.ScrollToVerticalOffset(0);
        }
        if(l.Follow22!=null)Entry16(menu,"Ton vom V1-Schnitt lösen",()=>{var a=Lanes.ToArray();a[i]=l with{Follow22=null};Commit(a,i);},!l.Locked);
        Entry16(menu,l.Pin?"Obere Position lösen":"Oben anheften",()=>Change(false),!l.Locked);
        Entry16(menu,(l.Link==null?"Spur":"Gruppe")+(l.Compact?" aufklappen":" einklappen"),()=>Change(true),!ids.Any(k=>Lanes[k].Locked));
        if(groupLanes20.Count>1&&groupLanes20.Contains(i))Entry16(menu,"Auswahl dauerhaft gruppieren",()=>Link21(i));
        if(l.Link!=null){Entry16(menu,"Gruppe auswählen",()=>SelectExtras20(ids));Entry16(menu,"Gruppe auflösen",()=>Link21(i,true));}
        Entry16(menu,"Lücke zur vorherigen Ebene schließen",()=>{
            double t=Lanes.Where((x,k)=>k!=i&&x.Kind==l.Kind&&x.End<=l.At).Select(x=>x.End).DefaultIfEmpty().Max();
            var a=Lanes.ToArray();a[i]=l with{At=t};Commit(a,i);
        },!l.Locked&&l.Link==null&&l.At>0);
    }
}
