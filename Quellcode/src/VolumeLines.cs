using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
namespace Studio;
public partial class Editor
{
    sealed record LevelHit(int Bus,double X,double Width,double Top,double Height,int Point=-1){
        public int Value(double y)=>(int)Math.Clamp(Math.Round((1-(y-Top)/Height)*200),0,200);
        public double Y(double value)=>(1-value/200)*Height;
    }
    sealed record LevelDrag(LevelHit Hit,Point Start,Fader Before,Fader Value);
    LevelDrag? levelDrag;
    volatile Project? audition;
    readonly Dictionary<int,(Canvas overlay,LevelHit hit)> lines=[];
    void LevelLine(Grid host,int bus,double x,double width,double top,double height){
        if(width<12)return;
        var strip=new Canvas{Width=width,Height=height+10,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true};
        host.Children.Add(strip);
        lines[bus]=(strip,new(bus,x,width,top+5,height));
        DrawLevel(bus);
    }
    void RedrawLevels(int bus){
        if(bus<0&&bus!=MasterBus)PaintAudio();
        if(bus>=0)DrawLevel(bus);
        if(bus==MasterBus||bus==MainBus)foreach(int id in lines.Keys.ToArray())DrawLevel(id);
    }
    void DrawLevel(int bus){
        if(!lines.TryGetValue(bus,out var data))return;
        var (overlay,hit)=data;
        overlay.Children.Clear();
        var (start,length,_)=LevelSpan(bus);
        var f=LevelOf(audition??state,bus);
        var keys=f.Points;
        bool active=keys is {Length:>0};
        var ink=ColorOf(f.Muted?"#FFA3A0":active?"#FFCF73":"#77F1D7");
        double Y(double v)=>5+hit.Y(v);
        double X(double t)=>Math.Clamp((t-start)/length,0,1)*hit.Width;
        var pos=new PointCollection{new(0,Y(active?Engine.Curve(keys,start):f.Percent))};
        if(active)foreach(var k in keys!)if(k.Time>=start&&k.Time<=start+length)pos.Add(new(X(k.Time),Y(k.Percent)));
        pos.Add(new(hit.Width,Y(active?Engine.Curve(keys,start+length):f.Percent)));
        var profile=bus<0?Clips[-1-bus].Level?.Fx:Lanes[bus].Level?.Fx;
        if(profile?.Dip is {Length:>0} dip){
            double Auto(double t)=>Y((active?Engine.Curve(keys,t):f.Percent)*Engine.Curve(dip,t)/100);
            var lowered=new PointCollection{new(0,Auto(start))};
            foreach(var t in dip.Concat(keys??[]).Select(k=>k.Time).Where(t=>t>start&&t<start+length).Distinct().Order())
                lowered.Add(new(X(t),Auto(t)));
            lowered.Add(new(hit.Width,Auto(start+length)));
            overlay.Children.Add(new Polyline{Points=lowered,Stroke=ColorOf("#B6C7FF"),StrokeThickness=1.6,StrokeDashArray=new DoubleCollection{3,2},IsHitTestVisible=false});
        }
        var area=new Polyline{Points=pos,Stroke=Brushes.Transparent,StrokeThickness=10,Cursor=Cursors.SizeNS,Tag=hit};
        Help(area,"Lautstärke ziehen oder per Rechtsklick eingeben. Strg + Klick setzt einen Punkt. Doppelklick setzt auf 100 %. Gold zeigt die manuelle Kurve, die gestrichelte Linie die automatische Absenkung.");
        area.PreviewMouseRightButtonUp+=RightLevel;
        overlay.Children.Add(area);
        overlay.Children.Add(new Polyline{Points=pos,Stroke=ColorOf("#A0081625"),StrokeThickness=4,IsHitTestVisible=false});
        overlay.Children.Add(new Polyline{Points=pos,Stroke=ink,StrokeThickness=2,IsHitTestVisible=false});
        if(active)for(int i=0;i<keys!.Length;i++){
            var k=keys[i];if(k.Time<start||k.Time>start+length)continue;
            var dot=new Ellipse{Width=10,Height=10,Fill=ink,Stroke=ColorOf("#172234"),StrokeThickness=1.5,Tag=hit with{Point=i},Cursor=Cursors.SizeAll};
            Help(dot,$"{k.Percent} %   ·   {Time(k.Time-start)}\nZiehen ändert Zeit und Pegel. Rechtsklick zum Bearbeiten oder Entfernen. Doppelklick setzt 100 %.");
            dot.PreviewMouseRightButtonUp+=RightLevel;
            Place(overlay,dot,Math.Clamp(X(k.Time)-5,0,hit.Width-10),Y(k.Percent)-5);
        }
        if(hit.Width>70){
            string label=f.Muted?"Stumm":active?"◆  × "+f.Percent+" %":f.Percent+" %";
            if(profile!=null&&hit.Width>100)label="FX  "+label;
            var badge=new TextBlock{Text=label,FontWeight=FontWeights.SemiBold,FontSize=10.5,Foreground=ink,Background=ColorOf("#C3182030"),Padding=new Thickness(4,0,4,0),IsHitTestVisible=false};
            Place(overlay,badge,Math.Max(0,hit.Width-(active?69:51)-(profile!=null&&hit.Width>100?22:0)),pos[^1].Y<14?hit.Height-4:0);
        }
    }
    double PointTime(LevelHit hit,double x){
        var (start,length,_)=LevelSpan(hit.Bus);
        return start+Math.Clamp((x-hit.X)/hit.Width,0,1)*length;
    }
    static Fader ChangePoint(Fader f,int pt,double time,int percent,double lo,double hi){
        var keys=f.Points!.ToArray();
        double min=pt==0?lo:Math.Max(lo,keys[pt-1].Time+.0001);
        double max=pt==keys.Length-1?hi:Math.Min(hi,keys[pt+1].Time-.0001);
        keys[pt]=new(min<=max?Math.Clamp(time,min,max):keys[pt].Time,percent);
        return f with{Points=keys};
    }
    static Fader AddPoint(Fader f,double t,double lo,double hi,int percent){
        var list=f.Points?.ToList()??[];
        if(list.Count==0){
            list.Add(new(lo,f.Percent));list.Add(new(hi,f.Percent));
            f=f with{Percent=100};
        }
        int index=list.FindIndex(k=>Math.Abs(k.Time-t)<.0001);
        if(index>=0)list[index]=list[index] with{Percent=percent};
        else if(list.Count<Engine.LevelLimit)list.Add(new(t,percent));
        else return f;
        return f with{Points=list.OrderBy(k=>k.Time).ToArray()};
    }
    void BeginLevel(LevelHit h,MouseButtonEventArgs e){
        e.Handled=true;
        var f=LevelOf(state,h.Bus);
        var pos=e.GetPosition(Track);
        var (start,length,_)=LevelSpan(h.Bus);
        var time=PointTime(h,pos.X);
        if(e.ClickCount==2){
            if(h.Point>=0)SetLevel(h.Bus,ChangePoint(f,h.Point,f.Points![h.Point].Time,100,start,start+length));
            else if(f.Points is {Length:>0})SetLevel(h.Bus,AddPoint(f,time,start,start+length,100));
            else SetLevel(h.Bus,f with{Percent=100});
            return;
        }
        if(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)&&h.Point<0){
            int value=f.Points is {Length:>0}?(int)Math.Round(Engine.Curve(f.Points,time)):f.Percent;
            var next=AddPoint(f,time,start,start+length,value);
            SetLevel(h.Bus,next);
            Note(next==f?"Maximal 256 Punkte pro Kurve.":"Lautstärkepunkt gesetzt. Ziehen zum Ändern, Rechtsklick zum Entfernen.");
            return;
        }
        if(Track.CaptureMouse())levelDrag=new(h,pos,f,f);
    }
    void MoveLevel(Point pos){
        if(levelDrag is not {} drag)return;
        if((drag.Start-pos).Length<2&&drag.Value==drag.Before)return;
        var h=drag.Hit;var f=drag.Before;
        var (lo,len,_)=LevelSpan(h.Bus);
        int delta=(int)Math.Round((drag.Start.Y-pos.Y)*(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?1:2));
        Fader value;int percent;
        if(h.Point>=0){
            var original=f.Points![h.Point];
            percent=Math.Clamp(original.Percent+delta,0,200);
            value=ChangePoint(f,h.Point,original.Time+(pos.X-drag.Start.X)*len/h.Width,percent,lo,lo+len);
        }else if(f.Points is {Length:>0}){
            double t=PointTime(h,drag.Start.X);percent=Math.Clamp((int)Math.Round(Engine.Curve(f.Points,t))+delta,0,200);
            value=AddPoint(f,t,lo,lo+len,percent);
        }else{
            percent=Math.Clamp(f.Percent+delta,0,200);
            value=f with{Percent=percent};
        }
        levelDrag=drag with{Value=value};
        audition=WithLevel(state,h.Bus,value);
        DrawLevel(h.Bus);
        Note(ChannelTitle(h.Bus)+"   ·   "+percent+" %"+(h.Point>=0?"   ·   "+Time(value.Points![h.Point].Time-lo):"")+"   ·   Esc bricht ab");
    }
    void FinishLevel(bool commit){
        if(levelDrag is not {} d)return;
        levelDrag=null;audition=null;
        if(Track.IsMouseCaptured)Track.ReleaseMouseCapture();
        if(commit&&d.Value!=d.Before){
            SetLevel(d.Hit.Bus,d.Value);
            Note(ChannelTitle(d.Hit.Bus)+"   ·   Änderung übernommen. Strg + Klick setzt einen Lautstärkepunkt.");
        }else{
            DrawLevel(d.Hit.Bus);
            if(!commit)Note("Änderung der Lautstärke abgebrochen.");
        }
    }
    void RightLevel(object sender,MouseButtonEventArgs e){
        if(busy||sync||e.OriginalSource is not FrameworkElement{Tag:LevelHit h})return;
        e.Handled=true;LevelDialog(h.Bus,h.Point,PointTime(h,e.GetPosition(Track).X));
    }
}
