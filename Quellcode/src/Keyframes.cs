using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Studio;

public partial class Editor
{
    static Clip CameraExample(Source source)=>new(source,0,6,Camera:[
        new(0,1,.5,.5),new(.45,1,.5,.5),new(2.4,2.1,.78,.12),new(3.35,2.1,.78,.12),new(5.65,1,.5,.5)]);
    async Task AddCameraExample(){
        await Work("Kamerabeispiel wird geladen …",async ct=>{
            var src=await Engine.Probe(SampleFiles[0],ct);
            if(!media.Contains(src))media.Add(src);
            Replace([..Clips,CameraExample(src)],Clips.Length);
            SwitchPage(0);await Thumbs(ct);Inspector.ScrollToTop();
            Note("Beispiel mit fünf Kamerapunkten angehängt. Leertaste zum Abspielen, Strg+Z zum Entfernen.");
        });
    }
    readonly List<Polygon> cameraMarks=[];
    double previousCameraTime=-1;
    double KeyTolerance=>.50001/state.Fps;
    static IEnumerable<CameraKey> ActiveKeys(Clip c)=>(c.Camera??[]).Where(k=>k.At>=c.Start&&k.At<=c.End);
    CameraKey? Here(Clip c)=>ActiveKeys(c).MinBy(k=>Math.Abs(k.At-Seek.Value)) is CameraKey key&&Math.Abs(key.At-Seek.Value)<=KeyTolerance?key:null;
    double CameraTime(Clip c)=>Here(c)?.At??Math.Clamp(Seek.Value,c.Start,c.End);

    void SyncCamera(){
        if(whole)return;
        var old=sync;sync=true;
        try{
            var c=Current;
            var view=c==null?null:Engine.AtTime(c,Seek.Value);
            VideoZoom.Value=view?.Zoom??1;ZoomAmount.Text=VideoZoom.Value.ToString("P0");
            var list=c==null?[]:ActiveKeys(c).ToArray();
            var at=c==null?null:Here(c);
            bool active=c?.Camera is {Length:>0};
            PreviousKey.IsEnabled=list.Any(k=>k.At<Seek.Value-KeyTolerance);
            NextKey.IsEnabled=list.Any(k=>k.At>Seek.Value+KeyTolerance);
            SetKey.Content=KeyText(at==null?"◇  Keyframe  [K]":"◆  Entfernen  [K]");
            CameraCount.Text=active?(list.Length==1?"1 Punkt":list.Length+" Punkte"):"Aus";
            CameraHint.Text=!active?"Mit K starten, gelbe Linie verschieben und zoomen.":
                list.Length==0?"Fahrt aus dem Schnitt übernommen. Mit K einen Punkt ergänzen.":
                list.Length==1?"Gelbe Linie verschieben und den Ausschnitt ändern. Der nächste Punkt entsteht automatisch.":
                "Zoom und Position setzen automatisch Punkte. Rechts ziehen zum Verschieben.";
            CameraHint.Text=KeyText(CameraHint.Text);Visible(CameraOptions,active);
            EaseKeys.IsChecked=c?.LinearCamera!=true;
            if(active&&c!.FocusX!=null)UpdateWide();
        }finally{sync=old;}
    }
    void ToggleKey(object s,RoutedEventArgs e){
        if(busy||Mouse.Captured!=null)return;
        if(Current==null){Note("Für eine Kamerafahrt zuerst einen Videoclip auf V1 wählen.");return;}
        ReturnToEdit();
        if(Item!=null){Note("Für eine Kamerafahrt den Videoclip auf V1 auswählen.");return;}
        if(Current is not Clip c)return;
        Pause();
        double t=CameraTime(c);
        if(Here(c) is CameraKey here){
            var rest=c.Camera!.Where(k=>k!=here).ToArray();
            ModifyAt(rest.Length==0?Engine.Freeze(c,t):c with{Camera=rest});
            Note(rest.Length==0?"Kamerafahrt beendet. Der Ausschnitt bleibt fest.":"Keyframe entfernt. Strg+Z macht das rückgängig.");
        }else{
            try{ModifyAt(Engine.PutKey(c,Engine.Pose(c,t),KeyTolerance));}
            catch(IOException ex){Note(ex.Message);return;}
            Note("Keyframe bei "+Time(ProjectTime)+" gesetzt. Verschiebe die gelbe Linie und ändere den Zoom oder den 16:9-Fokus.");
        }
    }
    void VisitKey(object s,RoutedEventArgs e){
        if(whole||Current is not Clip c)return;
        var list=ActiveKeys(c);
        var target=s==PreviousKey?list.LastOrDefault(k=>k.At<Seek.Value-KeyTolerance):list.FirstOrDefault(k=>k.At>Seek.Value+KeyTolerance);
        if(target!=null)GoKey(target);
    }
    void GoKey(CameraKey target){
        Pause();previousSlider=null;Seek.Value=target.At;Position();
        Note($"Keyframe   ·   {Time(ProjectTime)}   ·   Zoom {target.Zoom:P0}");
    }
    void EaseCamera(object s,RoutedEventArgs e){
        if(Current is Clip c&&!whole&&c.Camera!=null)ModifyAt(c with{LinearCamera=EaseKeys.IsChecked!=true});
    }
    void ClearCamera(object s,RoutedEventArgs e){
        if(Current is not Clip c||whole||c.Camera==null)return;
        ModifyAt(Engine.Freeze(c,Seek.Value));
        Note("Ausschnitt fixiert. Strg+Z stellt die Kamerafahrt wieder her.");
    }
    void DrawCamera(){
        foreach(var mark in cameraMarks)Track.Children.Remove(mark);
        cameraMarks.Clear();
        if(whole||Current is not Clip c||c.Camera==null||Duration<=0)return;
        double start=ClipStart(index);
        foreach(var k in ActiveKeys(c)){
            double at=start+k.At-c.Start;
            var diamond=new Polygon{Points=[new(7,0),new(14,7),new(7,14),new(0,7)],
                Fill=ColorOf("#74F8DE"),Stroke=ColorOf("#0A272D"),StrokeThickness=1.5,Tag=k,Cursor=Cursors.Hand};
            Help(diamond,$"Keyframe bei {Time(at)}   ·   Zoom {k.Zoom:P0}\nKlicken zum Bearbeiten. Mit K an dieser Stelle entfernen.");
            Place(Track,diamond,Math.Clamp(at/Duration*Track.Width-7,0,Track.Width-14),34);
            cameraMarks.Add(diamond);
        }
        Panel.SetZIndex(playhead,5);
    }
}
