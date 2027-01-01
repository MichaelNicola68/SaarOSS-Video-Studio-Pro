using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    static byte[] Raw21(BitmapSource src){
        var b=new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0);
        byte[] raw=new byte[b.PixelWidth*b.PixelHeight*4];b.CopyPixels(raw,b.PixelWidth*4,0);return raw;
    }
    static BitmapSource Pixels21(int w,int h,byte[] buf){
        var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,buf,w*4);result.Freeze();return result;
    }
    static int[] Balance21(byte[] a,byte[]? target=null){
        double[] Mean(byte[] x){
            var val=new double[3];int count=0;
            for(int i=0;i<x.Length;i+=4){if(x[i]+x[i+1]+x[i+2] is <24 or >744)continue;for(int j=0;j<3;j++)val[j]+=x[i+2-j];count++;}
            return val.Select(v=>v/Max(1,count)).ToArray();
        }
        var src=Mean(a);var to=target!=null?Mean(target):[src.Average(),src.Average(),src.Average()];
        return src.Select((v,i)=>(int)Clamp(Round(to[i]-v),-100,100)).ToArray();
    }
    async void Compare21(int id){
        if(id<=0||id>=Clips.Length)return;Pause();
        await Work("Schnittbilder laden …",async ct=>{
            var box=Sheet20("Schnittbilder   /   "+Time(CutPlanner.Times(state)[id]));
            var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
            foreach(var k in new[]{id-1,id}){
                var c=Clips[k];double t=k<id?Max(c.Start,c.End-1d/state.Fps):c.Start;
                var img=await Tracking.Still(c,t,660,false,ct);
                grid.Children.Add(new StackPanel{Margin=new(4),Children={Text20((k<id?"AUSGANG":"EINGANG")+"    ·    "+Time(t)+"   /   "+NameOf(c.Media)),new Image{Source=img,Height=284}}});
            }
            box.Children.Add(grid);box.Children.Add(Text20("Letztes und erstes Quellbild der beiden Clips mit Farbkorrektur, ohne Überblendung und Zusatzspuren."));
            var w=Modal20("Schnittbilder",box,(int)Min(1140,SystemParameters.WorkArea.Width-36));w.ShowDialog();
        });
    }
    async void ColorStudio21(){
        if(Current is not Clip c||MainLocked())return;
        Pause();ReturnToEdit();
        await Work("Farbstudio vorbereiten …",async ct=>{
            var frame=await Tracking.Still(c with{Grade=null},CursorTime,900,false,ct);
            byte[]? reference=index==0?null:Raw21(await Tracking.Still(Clips[index-1],Clips[index-1].End-.15,360,false,ct));
            Grade21? draft=c.Grade;
            var w=GradeWindow21(frame,draft,reference,v=>draft=v);
            if(w.ShowDialog()==true)ModifyAt(c with{Grade=draft});
        });
    }
    Window GradeWindow21(BitmapSource src,Grade21? orig,byte[]? reference,Action<Grade21?> accept){
        var root=Sheet20("Farbstudio");var w=Modal20("Farbstudio",root,(int)Min(1200,SystemParameters.WorkArea.Width-22));
        var work=new Grid();root.Children.Add(work);work.ColumnDefinitions.Add(new());work.ColumnDefinitions.Add(new(){Width=new(320)});
        var left=new StackPanel{Margin=new(0,0,20,0)};var right=new StackPanel();Grid.SetColumn(right,1);work.Children.Add(left);work.Children.Add(right);
        var grade=orig??Grade21.Flat();int[] p=grade.P.ToArray();byte[]? cube=grade.Cube;
        int sw=src.PixelWidth,sh=src.PixelHeight;var raw=Raw21(src);bool reset=false;
        var split=new Slider{Minimum=0,Maximum=100,Value=48,Margin=new(0,7,0,5),ToolTip="Trennlinie verschieben. Links siehst du das Ausgangsbild."};
        var top=new Image{Source=src,Stretch=Stretch.Fill};var line=new Border{Width=2,Background=ColorOf("#66EFDA"),HorizontalAlignment=HorizontalAlignment.Left};
        var stage=new Grid{Width=sw,Height=sh,Background=Brushes.Black,Children={new Image{Source=src},top,line},Cursor=Cursors.Cross,ToolTip="Klicke auf eine eigentlich graue oder weiße Stelle für den Weißabgleich."};
        left.Children.Add(new Viewbox{Child=stage,Height=Clamp(SystemParameters.WorkArea.Height*.36,195,390),Stretch=Stretch.Uniform});
        left.Children.Add(split);left.Children.Add(Text20("Links vorher    /    rechts nachher      ·      Für die Pipette auf neutrales Grau klicken.",13));
        void Split(){double x=sw*split.Value/100;top.Clip=new RectangleGeometry(new(x,0,sw-x,sh));line.Margin=new(x,0,0,0);}
        split.ValueChanged+=(_,_)=>Split();Split();
        var wheels=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        left.Children.Add(wheels);
        var syncers=new List<Action>();int serial=0;
        var info=Text20("",13,"#74EBD4");left.Children.Add(info);
        var curve=new System.Windows.Shapes.Polyline{Stroke=ColorOf("#76EAD2"),StrokeThickness=2};
        right.Children.Add(Text20("Gradationskurve",16,"#FFFFFF"));
        right.Children.Add(new Canvas{Height=90,Background=ColorOf("#192433"),Children={new System.Windows.Shapes.Line{X1=8,Y1=85,X2=306,Y2=5,Stroke=ColorOf("#4C6175")},curve}});
        void Paint(){
            if(reset)return;
            reset=true;foreach(var a in syncers)a();reset=false;
            curve.Points=new(){new(8,85),new(82,65-p[6]*.2),new(157,45-p[7]*.2),new(231,25-p[8]*.2),new(306,5)};
            info.Text=(cube==null?"Keine LUT":"3D-LUT im Projekt")+"   ·   Weißabgleich   "+string.Join("  /  ",p[9..12]);
            Update(++serial);
        }
        async void Update(int seq){
            try{
                await Task.Delay(65);if(seq!=serial)return;
                var job=new Grade21(p.ToArray(),cube);var output=await Task.Run(()=>job.Proof(raw));
                if(seq==serial)top.Source=Pixels21(sw,sh,output);
            }catch(Exception e){info.Text=e.Message;}
        }
        for(int i=0;i<3;i++){
            int n=2*i;byte[] image=new byte[128*128*4];
            for(int y=0;y<128;y++)for(int x=0;x<128;x++){
                int k=(y*128+x)*4;double a=(x-64)/63d,b=(y-64)/63d;
                if(a*a+b*b>1)continue;
                image[k]=(byte)Clamp(138-110*(a*.5+.866*b),0,255);image[k+1]=(byte)Clamp(138+110*(-a*.5+.866*b),0,255);image[k+2]=(byte)Clamp(138+110*a,0,255);image[k+3]=255;
            }
            var dot=new System.Windows.Shapes.Ellipse{Width=14,Height=14,Stroke=Brushes.White,StrokeThickness=2,Fill=ColorOf("#131C26")};
            var pad=new Canvas{Cursor=Cursors.Cross,Width=128,Height=128,Background=new ImageBrush(Pixels21(128,128,image)),Children={dot},ToolTip="Ziehen zum Färben. Rechtsklick setzt das Rad zurück."};
            syncers.Add(()=>{Canvas.SetLeft(dot,57+p[n]*.62);Canvas.SetTop(dot,57+p[n+1]*.62);});
            void Shift(Point pt){double a=pt.X-64,b=pt.Y-64,m=Max(62,Sqrt(a*a+b*b));p[n]=(int)Round(a*100/m);p[n+1]=(int)Round(b*100/m);Paint();}
            pad.MouseLeftButtonDown+=(_,e)=>{pad.CaptureMouse();Shift(e.GetPosition(pad));};pad.MouseMove+=(_,e)=>{if(pad.IsMouseCaptured)Shift(e.GetPosition(pad));};
            pad.MouseLeftButtonUp+=(_,_)=>pad.ReleaseMouseCapture();pad.MouseRightButtonUp+=(_,_)=>{p[n]=p[n+1]=0;Paint();};
            wheels.Children.Add(new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,Children={Text20(new[]{"Schatten","Mitteltöne","Lichter"}[i],14,"#EFF6FF"),pad}});
        }
        stage.MouseLeftButtonDown+=(_,e)=>{var q=e.GetPosition(stage);int offset=4*(Clamp((int)q.Y,0,sh-1)*sw+Clamp((int)q.X,0,sw-1));Balance21(raw[offset..(offset+4)]).CopyTo(p,9);Paint();};
        void Slide(int i,string title,string color="#CEE2F5"){
            var label=Text20(title,13,color);label.Width=110;
            var s=new Slider{Minimum=i==18?0:-100,Maximum=100,Width=194,ToolTip=title+" ändern. Doppelklick für Standard.",VerticalAlignment=VerticalAlignment.Center};
            syncers.Add(()=>{s.Value=p[i];label.Text=title+"   "+p[i];});
            s.ValueChanged+=(_,_)=>{if(!reset){p[i]=(int)Round(s.Value);Paint();}};s.MouseDoubleClick+=(_,_)=>{p[i]=i==18?100:0;Paint();};
            right.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Children={label,s}});
        }
        Slide(6,"Tiefen");Slide(7,"Mitten");Slide(8,"Höhen");right.Children.Add(Text20("Sättigung nach Farbton",16,"#FFFFFF"));
        for(int i=0;i<6;i++)Slide(12+i,new[]{"Rot","Gelb","Grün","Cyan","Blau","Magenta"}[i],new[]{"#FF9292","#FFE481","#94EDAC","#73E9EF","#9CBFFF","#FFACEB"}[i]);
        var row=new WrapPanel();right.Children.Add(row);
        void Add(Panel parent,string title,string tip,Action action,bool main=false,bool enabled=true){
            var btn=Action20(title,tip,main);btn.IsEnabled=enabled;btn.Click+=(_,_)=>{try{action();}catch(Exception e){info.Text=e.Message;}};parent.Children.Add(btn);
        }
        Add(row,"LUT laden","Lokale 3D-LUT aus einer .cube-Datei einbetten.",()=>{var d=new OpenFileDialog{Filter="3D LUT|*.cube"};if(d.ShowDialog(w)==true){cube=Grade21.Import(d.FileName);Paint();}});
        Add(row,"LUT entfernen","Eingebettete Farbtabelle entfernen.",()=>{cube=null;Paint();});Slide(18,"LUT-Anteil");
        var buttons=new WrapPanel();left.Children.Add(buttons);
        Add(buttons,"Automatik","Automatischer Weißabgleich nach Bildmittel.",()=>{Balance21(raw).CopyTo(p,9);Paint();});
        Add(buttons,"An Vorgänger angleichen","Farbmittel an das Ende des vorherigen Clips angleichen.",()=>{Balance21(raw,reference).CopyTo(p,9);Paint();},false,reference!=null);
        Add(buttons,"Zurücksetzen","Alle Korrekturen dieses Fensters zurücksetzen.",()=>{p=Grade21.Flat().P;cube=null;Paint();});
        var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};root.Children.Add(footer);
        Add(footer,"Abbrechen","Entwurf verwerfen.",()=>w.Close());
        Add(footer,"Übernehmen","Farbkorrektur auf den Clip anwenden.",()=>{accept(cube==null&&p.SequenceEqual(Grade21.Flat().P)?null:new Grade21(p.ToArray(),cube));w.DialogResult=true;},true);
        w.Closed+=(_,_)=>serial++;Paint();return w;
    }
}
