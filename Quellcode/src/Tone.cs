using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Media;
using static System.Math;
namespace Studio;

public partial class AudioDesk {
    static readonly (string Name,Equalizer Eq)[] curves=[
        ("Neutral",new()),("Sprache  ·  klar",new(-4,-2,1,3,1)),("Sprache  ·  warm",new(2,2,0,1,-1)),
        ("Podcast  ·  präsent",new(-3,-1,2,3,2)),("Spielton  ·  weniger Wucht",new(-6,-3,0,1,0)),
        ("Hintergrund  ·  Platz für Stimme",new(0,0,-3,-5,-1)),("Höhen mildern",new(0,0,0,-2,-5)),("Bass betonen",new(4,2,0,-1,0)),
        ("Headset  ·  weniger Zischen",new(-3,-1,1,1,-4)),("Gaming  ·  Dialog im Fokus",new(-4,-2,2,3,-1)),("Kommentar  ·  Rumpeln mindern",new(-8,-3,1,1,0))
    ];
    readonly List<(Slider input,TextBlock tag)> eq=[];
    static readonly string[] labels=["90 Hz","300 Hz","1 kHz","3,2 kHz","10 kHz"];
    static readonly string[] meanings=["Tiefer Bass. Bei Rumpeln absenken.","Wärme. Bei dumpfer Stimme leicht absenken.","Mitten. Betont den Kern der Stimme.","Präsenz. Hebt Sprachverständlichkeit und Anschläge hervor.","Brillanz. Bei scharfen Zischlauten zurücknehmen."];
    int dragBand=-1;
    Equalizer CurrentEq()=>new((int)eq[0].input.Value,(int)eq[1].input.Value,(int)eq[2].input.Value,(int)eq[3].input.Value,(int)eq[4].input.Value);
    SoundProfile Settings(AudioTrack t){
        var v=CurrentEq();
        return t.Profile with{Noise=Noise.SelectedIndex,Clarity=Voice.IsChecked==true,Eq=v==new Equalizer()?null:v};
    }
    void InitEq(){
        Preset.ItemsSource=curves.Select(p=>p.Name).Append("Benutzerdefiniert").ToArray();
        for(int i=0;i<5;i++){
            int n=i;
            var row=new DockPanel{Height=30};
            var label=new TextBlock{Text=labels[i],Width=65,VerticalAlignment=VerticalAlignment.Center,ToolTip=meanings[i]};
            var value=new TextBlock{Width=62,VerticalAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Right,Foreground=Ink("#74E9D1")};
            DockPanel.SetDock(value,Dock.Right);
            var slider=new Slider{Minimum=-12,Maximum=12,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,ToolTip=meanings[i]+" Doppelklick setzt dieses Band auf 0 dB."};
            slider.MouseDoubleClick+=(_,e)=>{slider.Value=0;e.Handled=true;};
            slider.ValueChanged+=(_,_)=>{if(filling||job!=null)return;LoadBands(CurrentEq());ClearReview();};
            row.Children.Add(label);row.Children.Add(value);row.Children.Add(slider);eq.Add((slider,value));Bands.Children.Add(row);
        }
        Preset.SelectionChanged+=(_,_)=>{
            if(filling||job!=null||Preset.SelectedIndex<0||Preset.SelectedIndex>=curves.Length)return;
            LoadBands(curves[Preset.SelectedIndex].Eq);ClearReview();
        };
    }
    void LoadBands(Equalizer next){
        bool old=filling;filling=true;
        var values=next.Values();
        int match=Array.FindIndex(curves,c=>c.Eq==next);Preset.SelectedIndex=match<0?curves.Length:match;
        for(int i=0;i<5;i++){
            eq[i].input.Value=values[i];
            eq[i].tag.Text=values[i].ToString("+0;-0;0")+" dB";
        }
        filling=old;
        CurveBoard.Children.Clear();
        void Add(UIElement el,double x,double y){CurveBoard.Children.Add(el);Canvas.SetLeft(el,x);Canvas.SetTop(el,y);}
        for(int j=-12;j<=12;j+=6){
            double y=71-j*4.8;
            Add(new Line{X2=408,Stroke=Ink(j==0?"#64778C":"#26354A"),StrokeThickness=1},36,y);
            Add(new TextBlock{Text=j.ToString("+0;-0;0"),FontSize=11,Foreground=Ink("#A4B5CB")},3,y-8);
        }
        var curve=new Polyline{Stroke=Ink("#64EAD0"),StrokeThickness=2.6,StrokeLineJoin=PenLineJoin.Round};
        var shape=new Polygon{Fill=new LinearGradientBrush(Color.FromArgb(110,55,215,199),Color.FromArgb(5,55,215,199),90)};
        shape.Points.Add(new(43,133));
        for(int i=0;i<5;i++){
            double x=43+i*97;
            shape.Points.Add(new(x,71-values[i]*4.8));curve.Points.Add(new(x,71-values[i]*4.8));
            Add(new Line{Y2=122,Stroke=Ink("#25364C")},x,11);
            Add(new TextBlock{Text=labels[i],FontSize=12,Width=64,TextAlignment=TextAlignment.Center},x-32,140);
        }
        shape.Points.Add(new(431,133));Add(shape,0,0);Add(curve,0,0);
        for(int i=0;i<5;i++)Add(new Ellipse{Width=12,Height=12,Fill=Ink("#DFFFFA"),Stroke=Ink("#4AE2C9"),StrokeThickness=2,ToolTip=meanings[i]},37+i*97,65-values[i]*4.8);
    }
    void BeginBand(object s,MouseButtonEventArgs e){
        if(job!=null||!CurveBoard.CaptureMouse())return;
        dragBand=Clamp((int)Round((e.GetPosition(CurveBoard).X-43)/97),0,4);MoveBand(s,e);e.Handled=true;
    }
    void MoveBand(object s,MouseEventArgs e){
        if(CurveBoard.IsMouseCaptured&&dragBand>=0&&job==null)
            eq[dragBand].input.Value=Clamp(Round((71-e.GetPosition(CurveBoard).Y)/4.8),-12,12);
    }
    void EndBand(object s,MouseButtonEventArgs e){dragBand=-1;CurveBoard.ReleaseMouseCapture();}
    void DirectProposal(){
        if(mode!=0||Target is not {} t||Aim.SelectedIndex!=0||job!=null||t.Silent)return;
        var fx=Settings(t);if(fx==t.Profile)return;
        Propose(t.Apply(original,fx),cursor>=t.At&&cursor<t.End-.1?cursor:t.At);
        Summary.Text="Klang vergleichen";Detail.Text="Die Pegelkorrektur bleibt erhalten. Zum Prüfen der Lautheit mit diesen Filtern auf „Spur analysieren“ klicken.";
    }
}
