using System.Windows;
using System.Windows.Media;
using static System.Math;
namespace Studio;

internal static class Titles28 {
    internal record Template(string Name,string Main,string Second,string Accent,double Width,double X,double Y,double Seconds);
    internal static readonly string[] Groups=["Titel","Bauchbinden","Gaming-Intros","Abspann"];
    internal static readonly Template[] Styles=[
        new("Horizont","Im ersten Licht","EINE REISE DURCH DIE NACHT","#FFCF81",76,.5,.5,4),
        new("Schreibkopf","Der nächste Zug","KAPITEL  01","#60E4D2",74,.5,.5,5),
        new("Aufklappen","Die Rückkehr","FOLGE  03","#BDACFF",80,.5,.5,4),
        new("Studioband","Michael Nicola","SaarOSS.de","#60E4D2",53,.115,.87,5),
        new("Spielerkarte","Saarland-Gamer","LIVE  /  RUNDE 01","#FFAF55",56,.115,.87,5),
        new("Signatur","Michael Nicola","Idee und Schnitt","#7FBAFF",51,.12,.87,5),
        new("Arena","BOSSFIGHT","SAARLAND-GAMER   /   01","#FFAF55",88,.5,.5,4),
        new("Neonportal","LEVEL UP","HIGHLIGHTS   /   2026","#60E4D2",86,.5,.5,4),
        new("Signal","SPIELSTART","SAAROSS   /   GAMING","#FC718B",84,.5,.5,4),
        new("Schlusskarte","Danke fürs Zuschauen!","Mehr auf saarland-gamer.de","#60E4D2",100,.5,.5,5),
        new("Rolltitel","Mitwirkende","Idee und Schnitt\nMichael Nicola\n\nProduktion\nSaarOSS.de\n\nDanke fürs Zuschauen!","#FFCF81",100,.5,.5,10),
        new("Abspann in Spalten","Hinter den Kulissen","Schnitt | Michael Nicola\nKanal | Saarland-Gamer\nProduktion | SaarOSS.de","#BDACFF",100,.5,.5,7)
    ];
    internal static string Name(int id)=>id>=45?Styles[id-45].Name:ArtStudio.Names[id-1];
    internal static Layer New(int idx,double start,double duration,bool portrait=false){
        var s=Styles[idx];
        return new Layer("Text",s.Main+"\n"+s.Second,start,duration,s.X,s.Y,portrait?Max(s.Width,88):s.Width,
            Style:new Lettering(Family:idx==0?"Georgia":idx==1?"Consolas":"Segoe UI",Size:80,
                Back:idx>=9,Paper:"#091221",BackAlpha:idx>=9?87:74),Art:idx+45){Title28=new(s.Accent,.6)};
    }
    static double Unit(double x)=>Clamp(x,0,1);
    static double Ease(double x)=>1-Pow(1-Unit(x),3);
    static Color ColorOf(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
    internal static void Draw(DrawingContext d,Layer l,double t,double w,double h){
        var s=l.Style!;var cfg=l.Title28!;
        int id=l.Art-45;
        var lines=l.Value.Replace("\r","").Split('\n',2);
        string title=lines[0],sub=lines.Length>1?lines[1]:"";
        var ink=new SolidColorBrush(ColorOf(s.Ink));var ac=new SolidColorBrush(ColorOf(cfg.Accent));
        var dark=new SolidColorBrush(ColorOf("#091321"));var sky=new SolidColorBrush(ColorOf("#9B82FF"));
        double p=Unit(t/Max(.01,l.Duration)),r=Min(l.Duration*.36,cfg.Ramp);
        double enter=Ease(t/r),leave=Ease((l.Duration-t)/r),f=enter*leave;
        double pop=1-enter,cy=h/2,x=w/2;
        void Box(Brush brush,double xx,double yy,double width,double height,double round=0){
            if(width>0&&height>0)d.DrawRoundedRectangle(brush,null,new(xx,yy,width,height),round,round);
        }
        void Line(Brush brush,double x1,double y1,double x2,double y2,double size=3)=>d.DrawLine(new Pen(brush,size),new(x1,y1),new(x2,y2));
        void Path(Brush brush,params Point[] pts){
            var g=new StreamGeometry();using(var dc=g.Open()){dc.BeginFigure(pts[0],true,true);dc.PolyLineTo(pts[1..],true,false);}g.Freeze();d.DrawGeometry(brush,null,g);
        }
        void Print(string value,double xx,double yy,double em,double maxW,double maxH,Brush brush,int align=0,bool small=false){
            if(string.IsNullOrWhiteSpace(value))return;
            var face=new Typeface(new FontFamily(s.Family),s.Italic?FontStyles.Italic:FontStyles.Normal,small?FontWeights.Medium:s.Bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
            var ft=new FormattedText(value,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,Max(3,em*s.Size/80),brush,1);
            if(s.Underline&&!small)ft.SetTextDecorations(TextDecorations.Underline);
            double scale=Min(1,Min(maxW/Max(1,ft.WidthIncludingTrailingWhitespace),maxH/Max(1,ft.Height)));
            if(align==0)ft.TextAlignment=TextAlignment.Center;
            if(align>0)ft.TextAlignment=TextAlignment.Right;
            d.PushTransform(new TranslateTransform(xx,yy));d.PushTransform(new ScaleTransform(scale,scale));
            var pos=new Point(0,-ft.Height/2);
            if(s.Shadow){d.PushOpacity(.62);d.PushTransform(new TranslateTransform(1.6,3));ft.SetForegroundBrush(Brushes.Black);d.DrawText(ft,pos);d.Pop();d.Pop();ft.SetForegroundBrush(brush);}
            if(s.Outline)d.DrawGeometry(null,new Pen(Brushes.Black,Max(1,em*.05)){LineJoin=PenLineJoin.Round},ft.BuildGeometry(pos));
            d.DrawText(ft,pos);d.Pop();d.Pop();
        }
        d.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
        d.PushOpacity(f);
        if(s.Back){d.PushOpacity(s.BackAlpha/100d);Box(new SolidColorBrush(ColorOf(s.Paper)),0,0,w,h);d.Pop();}
        double factor=Min(1,h/(id is >=6 and <=8?470:id is >=9?370:260));
        if(id==10)factor=1;
        d.PushTransform(new ScaleTransform(factor,factor,x,cy));
        double y=cy;
        switch(id){
            case 0:
                Line(ac,x-290*f,y+40,x+290*f,y+40,2);
                Path(ac,new(x,y+33),new(x+7,y+40),new(x,y+47),new(x-7,y+40));
                Print(title,x,y-28+pop*45,94,880,110,ink);
                Print(sub,x,y+80-pop*24,27,830,72,ac,0,true);break;
            case 1:
                Box(dark,30,y-104,900*f,208,9);Box(ac,30,y-104,9,208);
                Print(sub,72,y-54,31,820,63,ac,-1,true);
                var letters=StringInfo.ParseCombiningCharacters(title);
                int n=(int)Ceiling(letters.Length*Unit(t/Min(l.Duration*.58,2.4*r)));
                Print(n>=letters.Length?title:title[..letters[n]]+"▏",70,y+31,82,815,100,ink,-1);break;
            case 2:
                d.PushClip(new RectangleGeometry(new Rect(x-460*f,y-128,920*f,256)));
                Box(ac,344,y-99+pop*55,272,48,3);Print(sub,x,y-75+pop*55,25,253,42,dark,0,true);
                Print(title,x,y+25-pop*75,106,866,123,ink);
                Line(ac,x-350,y+100,x+350,y+100);d.Pop();break;
            case 3:
                d.PushTransform(new TranslateTransform(-820*pop+720*(1-leave),0));
                Box(dark,10,y-99,917,194,12);Box(ac,10,y-99,12,194,5);
                Line(ac,55,y+13,55+800*enter,y+13,2);
                Print(title,55,y-42,75,823,88,ink,-1);Print(sub,57,y+51,38,820,63,ac,-1,true);
                d.Pop();break;
            case 4:
                d.PushClip(new RectangleGeometry(new Rect(0,0,w*f,h)));
                Path(dark,new(12,y-87),new(950,y-87),new(886,y+79),new(12,y+79));
                Path(ac,new(12,y-87),new(161,y-87),new(97,y+79),new(12,y+79));
                for(int i=0;i<3;i++)Line(dark,46+23*i,y-29,23+23*i,y+26,10);
                Print(title,182,y-28,72,680,90,ink,-1);Print(sub,182,y+41,30,674,49,ac,-1,true);
                Line(ac,140,y+78,886,y+78,6);d.Pop();break;
            case 5:
                d.PushTransform(new TranslateTransform(0,70*(1-f)));
                var shade=new LinearGradientBrush(ColorOf("#0A1526"),Colors.Transparent,0);
                Box(shade,0,y-100,w,204);Print(title,38,y-37,76,860,99,ink,-1);
                Line(ac,40,y+21,40+595*enter,y+21,5);
                Print(sub,42,y+63,37,850,60,ac,-1,true);d.Pop();break;
            case 6:
                for(int i=0;i<28;i++){
                    double a=i*2.39996;double dist=135+((47*i+145*t)%298);
                    d.PushOpacity(.62*Unit((428-dist)/110));Line(ac,x+Cos(a)*dist,y+Sin(a)*dist*.57,x+Cos(a)*(dist+22),y+Sin(a)*(dist+22)*.57,2+i%3);d.Pop();
                }
                d.PushTransform(new ScaleTransform(1+.26*pop,1+.26*pop,x,y));
                Path(dark,new(52,y-83),new(951,y-83),new(904,y+68),new(7,y+68));
                Line(ac,55,y-83,55+895*f,y-83,5);Line(ac,904,y+68,904-895*f,y+68,5);
                Print(title,x,y-13,112,797,144,ink);Print(sub,x,y+116,33,795,75,ac,0,true);d.Pop();break;
            case 7:
                var glow=new RadialGradientBrush(ac.Color,Colors.Transparent);
                d.PushOpacity(.24);d.DrawEllipse(glow,null,new(x,y),421,225);d.Pop();
                d.PushTransform(new RotateTransform(22*t,x,y));
                for(int i=0;i<60;i++){
                    double a=PI*i/30,rad=187*f;
                    double dist=rad+(i%5==0?22:7);
                    Line(i%3==0?sky:ac,x+rad*Cos(a),y+rad*Sin(a),x+dist*Cos(a),y+dist*Sin(a),i%5==0?5:2);
                }
                d.Pop();Box(dark,64,y-76,832,155,15);
                Print(title,x,y-14+30*pop,96,763,113,ink);Print(sub,x,y+50,23,734,39,ac,0,true);break;
            case 8:
                for(int i=0;i<5;i++){
                    double a=Unit((t-.05*i)/(.74*r));
                    Box(i%2==0?ac:ink,37+10*i,y-130+12*i,(193-i*25)*a,4);
                    Box(ac,680+23*i,y+102+7*i,(210-24*i)*a,3);
                }
                Box(dark,43,y-63,872,139);Box(ac,33,y-63,10,139);Box(ac,915,y-63,10,139);
                d.PushClip(new RectangleGeometry(new Rect(0,y-76,w*f,166)));
                Print(title,x+pop*144,y+2,104,816,127,ink);d.Pop();
                Print(sub,50,y+121,29,583,68,ac,-1,true);break;
            case 9:
                for(int i=-1;i<=1;i+=2){
                    Line(ac,x+i*365,y-113,x+i*365*(1-f),y-113,2);
                    Line(ac,x+i*365,y+113,x+i*365*(1-f),y+113,2);
                }
                Print(title,x,y-35+32*pop,75,868,98,ink);
                Print(sub,x,y+53,37,840,74,ac,0,true);break;
            case 10:
                var entries=sub.Split('\n');
                double pitch=Min(68,h*.14),total=135+entries.Length*pitch;
                double cursor=h+50-(h+total+60)*p;
                Print(title,x,cursor,71,864,96,ac);
                Line(ac,x-114,cursor+64,x+114,cursor+64);
                cursor+=120;
                for(int i=0;i<entries.Length;i++,cursor+=pitch){
                    if(cursor< -pitch||cursor>h+pitch)continue;
                    bool label=(i==0||entries[i-1].Trim()=="")&&i+1<entries.Length&&entries[i+1].Trim()!="";
                    Print(entries[i],x,cursor,label?28:48,849,pitch*.98,label?ac:ink,0,label);
                }
                break;
            case 11:
                var rows=sub.Split('\n');double line=Min(68,(h/factor-148)/rows.Length);
                double first=cy-rows.Length*line/2+57;
                Print(title,x,first-99,62,847,82,ink);
                Line(ac,x-335*f,first-46,x+335*f,first-46,3);
                for(int i=0;i<rows.Length;i++){
                    var row=rows[i].Split('|',2);double yy=first+i*line,u=Ease(t/r-.5*i/rows.Length);
                    d.PushOpacity(u);
                    if(row.Length==1)Print(row[0],x,yy,40,820,line*.97,ink);
                    else{
                        Print(row[0].Trim(),x-22-80*(1-u),yy,32,398,line*.93,ac,1,true);
                        Print(row[1].Trim(),x+22+80*(1-u),yy,40,398,line*.93,ink,-1);
                    }
                    d.Pop();
                }
                break;
        }
        d.Pop();d.Pop();d.Pop();
    }
}
