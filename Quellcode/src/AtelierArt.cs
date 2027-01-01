using System.Windows;
using System.Windows.Media;
using static System.Math;
namespace Studio;
internal static partial class ArtStudio {
    public static Layer Build(FxDesign style,string text,double at,double duration,int alpha,int scale,double y,Lettering? face=null){
        bool title=style.Id>=12;
        return new Layer("Text",title?text:FxDesign.Names[style.Id],at,duration,Y:y,Alpha:alpha,Scale:scale,
            Style:face??new Lettering(Size:84),Art:title?32:25,Design:style);
    }
    static void Designed(DrawingContext d,Layer l,FxDesign f,double time,double w,double h){
        if(f.Id>=12){Headline(d,l,f,time,w,h);return;}
        var rng=new Random(f.Seed);double R()=>rng.NextDouble();
        double t=time*f.Tempo*.01*(f.Reverse?-1:1);
        double Frac(double x)=>x-Floor(x);
        d.PushOpacity(Min(Ease(time/.3),Ease((l.Duration-time)/.3)));
        for(int i=0;i<2*f.Density;i++){
            double a=R(),b=R(),c=R(),z=R(),speed=.09+c*.25;
            double radius=(1.2+z*3.6)*f.Size/100d;
            double age=Frac(t*speed+a),x=b*w,y=(1-age)*h;
            double alpha=Sin(age*PI)*(.45+.55*z);
            uint color=i%5==1?0xFFFFFF:f.Accent;
            void Orb(double span){
                d.DrawEllipse(Glow(color,.68*alpha),null,new(x,y),span,span);
                d.DrawEllipse(B(color,alpha),null,new(x,y),radius,radius);
            }
            switch(f.Id){
                case 6:
                    x+=30*Sin(3*t*speed+a*Tau);y=h*(.25+.75*(1-age))+.04*h*Sin(x/70+t);
                    alpha*=.72+.28*Sin(t*3+9*c);Orb(radius*6);break;
                case 7:
                    x=w*Frac(b+.024*t);y=h*c;
                    radius*=.35+1.6*Pow(alpha,5);Orb(radius*4);
                    var pen=new Pen(B(color,alpha),radius*.42);
                    d.DrawLine(pen,new(x-radius*2.7,y),new(x+radius*2.7,y));
                    d.DrawLine(pen,new(x,y-radius*3.5),new(x,y+radius*3.5));break;
                case 8:
                    x+=24*Sin(t*2+c*14);y=age*h;
                    d.PushTransform(new RotateTransform(t*132+z*350,x,y));
                    d.DrawRectangle(B(i%3==0?0xFBD476:color,alpha),null,new(x-radius,y-radius*2,radius*2*Abs(Cos(t*4+b*20)),radius*4));d.Pop();break;
                case 9:
                    x=w*(.5+(b-.5)*age*1.5);y=h*(1-age*(1+c*.85)+.68*age*age);
                    d.DrawLine(new Pen(B(color,alpha),radius*.48),new(x,y),new(x-(b-.5)*radius*9,y+radius*6*(1+c*.85-1.36*age)));
                    radius*=.45;Orb(radius*7);break;
                case 10:
                    double phi=Tau*b+age*3.6,dist=.64*age;
                    x=w*(.5+Cos(phi)*dist);y=h*(.5+Sin(phi)*dist);
                    radius*=.3+age;Orb(radius*4);break;
                case 11:
                    x=w*Frac(b+.032*t);y=h*(.5+.49*Sin(a*Tau+t*speed));
                    radius*=3.7;d.DrawEllipse(B(color,alpha*.10),new Pen(B(color,alpha*.58),1.2),new(x,y),radius,radius);
                    d.DrawEllipse(B(0xffffff,.48*alpha),null,new(x-radius*.35,y-radius*.46),radius*.18,radius*.1);break;
            }
        }
        d.Pop();
    }
    static void Headline(DrawingContext d,Layer l,FxDesign f,double t,double w,double h){
        var s=l.Style!;
        var face=new Typeface(new FontFamily(s.Family),s.Italic?FontStyles.Italic:FontStyles.Normal,s.Bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
        var ink=B(Convert.ToUInt32(s.Ink.Substring(1),16));
        string word=l.Value.Replace("\r","").Trim();
        FormattedText Measure(double size){
            var txt=new FormattedText(word.Length==0?" ":word,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,size,ink,1);
            if(s.Underline)txt.SetTextDecorations(TextDecorations.Underline);
            return txt;
        }
        double size=s.Size*f.Size/100d;
        var title=Measure(size);
        title=Measure(size*Min(1,Min(w*.86/Max(1,title.Width),h*.63/Max(1,title.Height))));
        double x=w/2,y=h/2,tw=title.Width,th=title.Height;
        double p=Sat(t/l.Duration),tempo=f.Tempo*.01;
        double open=Ease(p*(2.5+2.5*tempo)),close=Ease((1-p)*(3+3*tempo));
        double k=Min(open,close),sign=f.Reverse?-1:1;
        double left=x-tw/2,top=y-th/2;
        uint accent=f.Accent;
        d.PushOpacity(k);
        void Rect(double a,double b,double width,double height,uint color,double opacity=1)=>d.DrawRoundedRectangle(B(color,opacity),null,new(a,b,width,height),2,2);
        if(s.Back)Rect(left-15,top-5,tw+30,th+10,Convert.ToUInt32(s.Paper.Substring(1),16),s.BackAlpha*.01);
        void Write(double a,double b){
            if(s.Shadow||s.Outline){
                var geo=title.BuildGeometry(new(a,b));
                if(s.Shadow){d.PushTransform(new TranslateTransform(2,4));d.DrawGeometry(B(0x020817,.7),null,geo);d.Pop();}
                if(s.Outline)d.DrawGeometry(null,new Pen(B(0x020818),5),geo);
            }
            d.DrawText(title,new(a,b));
        }
        switch(f.Id){
            case 12:
                double pos=x+sign*(k-.5)*(tw+36);
                d.PushClip(new RectangleGeometry(new(f.Reverse?pos:left-18,0,(tw+36)*k,h)));
                Write(left,top);d.Pop();
                Rect(left-18,top+th+4,(tw+36)*k,4,accent);
                d.DrawEllipse(Glow(accent,.95),null,new(pos,y),38,h*.46);Rect(pos-2,top,4,th,accent);break;
            case 13:
                double zoom=.87+.13*k+.05*p;
                d.PushTransform(new ScaleTransform(zoom,zoom,x,y));
                d.DrawEllipse(Glow(0x050E20,.85),null,new(x,y),tw*.85,h*.58);
                foreach(int dir in new[]{-1,1})Rect(x-(tw*.5+22)*k,y+dir*(th*.55+7),k*(tw+44),3,accent);
                Write(left,top);d.Pop();break;
            case 14:
                double delta=(1-k)*120*sign;
                Rect(left-30+delta,top-10,tw+60,th+20,0x0C1426,.9);
                Rect(left-30+delta,top-10,8,th+20,accent);
                for(int i=0;i<8;i++)Rect(left-8+i*12+delta,top+th+8,7,5,accent,.5+.48*Sin(6*t*tempo-i));
                Write(left+delta,top);break;
            case 15:
                double q=Max(.001,k);
                d.PushTransform(new ScaleTransform(1,q,x,y));Rect(left-22,top-10,tw+44,th+20,accent,.89);
                Write(left,top);d.Pop();break;
            case 16:
                Rect(x-w*.47,y-3,w*.94*k,6,accent);
                d.PushClip(new RectangleGeometry(new(0,0,w,h)));
                Rect(left-12,top-6,tw+24,th+12,0x101C29);
                Write(left,top+(1-k)*sign*h*.6);d.Pop();break;
            case 17:
                for(int i=4;i>0;i--){
                    double off=i*(1-k)*22+i*3*Sin(t*tempo*4);
                    d.DrawGeometry(null,new Pen(B(accent,.46/i),2),title.BuildGeometry(new(left+sign*off,top+i*3)));
                }
                Write(left,top);break;
        }
        d.Pop();
    }
}
