using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using static System.Math;
namespace Studio;

internal static partial class ArtStudio {
    public static readonly string[] Names=[
        "Trefferblitz","Glitch · RGB","Tempo-Linien","Zielvisier","Scanner",
        "Flammen","Funken","Brennender Rand","Glutregen",
        "Regen","Schnee","Nebel","Gewitter","Sternschnuppen",
        "Lichtstrahlen","Neonrahmen","Blendenflecken","Bokeh","Polarlichter",
        "Filmkorn","Kinobalken","Vintage-Vignette","Filmkratzer","Lichtleck",
        "Magische Partikel","Portal","Energieblitze","Sternenflug","Runenkreis","Kristalle",
        "Schreibmaschine","Leuchtschrift","Bauchbinde","Buchstabenflug","Abspann","Laufschrift",
        "Abonnieren","Like","Kommentar","Saarland-Gamer","Countdown","Kapitel","Intro","Outro"];
    public static readonly string[] Groups=["Alle Kategorien","Clip-Looks","Gaming","Feuer","Wetter","Licht","Kino","Fantasy","Textanimationen","Kanal & Vorlagen"];
    public static int Group(int id)=>id switch{<=0=>1,<=5=>2,<=9=>3,<=14=>4,<=19=>5,<=24=>6,<=30=>7,<=36=>8,_=>9};
    public static Layer Create(int id,double at,double duration){
        var name=id switch{31=>"Es war einmal …",32=>"NACHTLICHT",33=>"Michael   /   SaarOSS",34=>"BEREIT?",35=>"Danke fürs Zuschauen!\n\nSchnitt & Regie\nMichael Nicola\n\nSaarOSS.de",36=>"Weitere Videos findest du auf saarland-gamer.de",38=>"Gefällt mir",39=>"Schreib einen Kommentar",41=>"3",42=>"01    /    Der Anfang",43=>"SAARLAND-GAMER",44=>"Danke fürs Zuschauen!",_=>Names[id-1]};
        return new("Text",name,at,duration,X:id==33?.07:id is 37 or 38 or 39?.92:.5,Y:id is 33 or 36 or 37 or 38 or 39?.92:.5,
            Scale:id switch{33 or 40=>60,37 or 38=>36,39=>53,31 or 32 or 34 or 42=>80,_=>100},Alpha:id<=30?85:100,
            Style:new Lettering(Size:id==41?230:id is 37 or 38 or 39?100:83),Art:id);
    }
    static double Sat(double v)=>Clamp(v,0,1);
    static double Ease(double v)=>1-Pow(1-Sat(v),3);
    static Color C(uint rgb,double opacity=1)=>Color.FromArgb((byte)Round(255*Sat(opacity)),(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
    static SolidColorBrush B(uint rgb,double opacity=1)=>new(C(rgb,opacity));
    static Brush Glow(uint rgb,double alpha)=>new RadialGradientBrush(C(rgb,alpha),C(rgb,0));
    static void Poly(DrawingContext d,Brush? b,Pen? pen,bool closed,params Point[] pts){
        var path=new StreamGeometry();using(var f=path.Open()){f.BeginFigure(pts[0],b!=null,closed);for(int i=1;i<pts.Length;i++)f.LineTo(pts[i],true,false);}
        path.Freeze();d.DrawGeometry(b,pen,path);
    }
    public static BitmapSource Paint(Layer l,int width,int height,double time,int limit){
        var (w,h)=Engine.ArtSize(l,width,height);double r=Min(1,limit/(double)Max(w,h));
        int a=Max(2,2*(int)Round(w*r/2)),b=Max(2,2*(int)Round(h*r/2));
        var v=new DrawingVisual();
        using(var d=v.RenderOpen()){
            double scale=Min(a/960d,b/270d);
            d.PushTransform(new ScaleTransform(scale,scale));
            double W=a/scale,H=b/scale;
            if(l.Design is {} recipe)Designed(d,l,recipe,Max(0,time),W,H);
            else if(l.Art>=45)Titles28.Draw(d,l,Max(0,time),W,H);
            else if(l.Art<=30)Effects(d,l.Art,Max(0,time),W,H);
            else Text(d,l,Max(0,time),W,H);
            d.Pop();
        }
        var bmp=new RenderTargetBitmap(a,b,96,96,PixelFormats.Pbgra32);
        bmp.Render(v);bmp.Freeze();return bmp;
    }
    static void Effects(DrawingContext d,int id,double t,double w,double h){
        const uint cyan=0x44fff0,blue=0x529eff,gold=0xffc14b,red=0xff421d,white=0xffffff,violet=0xa778ff;
        double x=w/2,y=h/2,m=Min(x,y),pulse=.5+.5*Sin(t*4);
        var random=new Random(id*463+(id is 2 or 13 or 20 or 23 or 27?(int)(t*15):0));
        double R()=>random.NextDouble();
        void Box(double a,double b,double width,double height,uint color,double opacity)=>d.DrawRectangle(B(color,opacity),null,new(a,b,width,height));
        void Ring(double a,double b,double rad,uint color,double pen,double opacity=1)=>d.DrawEllipse(null,new Pen(B(color,opacity),pen),new(a,b),rad,rad);
        void Light(double a,double b,double rx,double ry,uint color,double opacity)=>d.DrawEllipse(Glow(color,opacity),null,new(a,b),rx,ry);
        void Line(double a,double b,double c,double e,uint color,double pen,double opacity=1)=>d.DrawLine(new Pen(B(color,opacity),pen),new(a,b),new(c,e));
        void Bolt(double a,double b,double c,double e){
            var points=Enumerable.Range(0,21).Select(i=>new Point(a+(c-a)*i/20+(i%20==0?0:R()*55-27),b+(e-b)*i/20+(i%20==0?0:R()*30-15))).ToArray();
            foreach(int n in new[]{18,7,2})Poly(d,null,new Pen(B(n==2?white:blue,2d/n),n){LineJoin=PenLineJoin.Round},false,points);
        }
        void Fire(double width,double height){
            for(int i=0;i<80;i++){
                double a=R()*width,s=15+R()*28,b=height-(.3+.7*R())*(50+40*Sin(t*7+a)+40),j=18*Sin(t*4+a);
                Light(a,height-8,2*s,(height-b)*1.3,red,.8);
                Poly(d,new LinearGradientBrush(C(gold,.95),C(red,0),270),null,true,new(a-s,height),new(a+j,b),new(a+s,height));
                Light(a,height,s,(height-b)*.66,0xffdb46,.92);
            }
        }
        switch(id){
            case 1:
                double hit=Exp(-5*(t%1.35));
                Box(0,0,w,h,white,.42*hit);Light(x,y,w,h,red,.36*hit);
                Ring(x,y,m*(.28+1.5*(1-hit)),gold,14,hit);Ring(x,y,m*1.35,red,140,hit*.6);
                break;
            case 2:
                for(int i=0;i<22;i++){
                    var a=R()*w;var b=R()*h;var len=R()*x;var thick=R()*12;
                    Box(a,b,len,thick,cyan,.32);Box(a+15,b+4,len,thick,0xff206f,.35);
                }
                for(int i=0;i<h;i+=6)Box(0,i,w,1,white,.13);break;
            case 3:case 28:
                for(int i=0;i<130;i++){
                    double a=R()*Tau,f=(R()+t*(id==3?1.7:.6))%1,u=Cos(a)*x*1.55,v=Sin(a)*y*1.55;
                    double k=id==3?.48+.52*f:f*f;
                    Line(x+u*k,y+v*k,x+u*k*(id==3?1.25:1.07),y+v*k*(id==3?1.25:1.07),i%4==0?cyan:white,k*2,.68*k);
                }break;
            case 4:case 26:case 29:
                double q=m*(id==4?.33:.7)+pulse*6;uint col=id==4?cyan:id==26?violet:gold;
                Ring(x,y,q,col,2);Ring(x,y,q+13,col,1);
                if(id==26){Ring(x,y,q,col,24,.23);Ring(x,y,q,white,4,.9);}
                for(int i=0;i<(id==26?160:60);i++){
                    double a=i*Tau/60+t*(id==26?2:.4),u=Cos(a),v=Sin(a),len=i%5==0?24:7;
                    if(id==26){double dist=q+Sin(t*6+i)*22;Light(x+u*dist,y+v*dist,24,24,i%3==0?cyan:violet,.7);}
                    else Line(x+u*q,y+v*q,x+u*(q+len),y+v*(q+len),col,2);
                }
                if(id==4){Line(x-14,y,x+14,y,cyan,2);Line(x,y-14,x,y+14,cyan,2);}
                if(id==29)for(int i=0;i<3;i++){d.PushTransform(new RotateTransform(i*40-t*28,x,y));Poly(d,null,new Pen(B(gold,.76),2),true,new(x,y-q),new(x+.866*q,y+.5*q),new(x-.866*q,y+.5*q));d.Pop();}
                break;
            case 5:
                double scan=(t*.48%1)*(h+120)-60;
                Box(0,scan,w,2,cyan,.95);d.DrawRectangle(new LinearGradientBrush(C(cyan,0),C(cyan,.3),90),null,new(0,scan-62,w,62));
                for(int i=0;i<w;i+=40)Line(i,0,i,h,cyan,1,.13);for(int i=0;i<h;i+=40)Line(0,i,w,i,cyan,1,.13);break;
            case 6:case 8:
                Fire(w,h);if(id==8)for(int i=1;i<=3;i++){
                    d.PushTransform(new TranslateTransform(i==1?w:i==2?w:0,i==1?0:h));d.PushTransform(new RotateTransform(90*i));
                    Fire(i==2?w:h,i==2?h:w);d.Pop();d.Pop();
                }break;
            case 7:case 9:case 10:case 11:case 14:case 18:case 25:case 30:
                for(int i=0;i<(id==10?290:id==14?9:id==18?36:116);i++){
                    double f=(R()+t*(.1+R()*.19)*(id==10?6:id==14?2.4:1))%1;
                    double a=R()*w+Sin(i+t*2)*17,b=f*(h+80)-40,sz=R()*3+1;
                    if(id is 7 or 18 or 25)b=h-b;
                    switch(id){
                        case 10:Line(a,b,a+9,b-26,0xc0e7ff,1,.48);break;
                        case 14:a+=x-f*w;Line(a,b,a+95,b-50,white,1.5,.75);Light(a,b,11,11,blue,1);break;
                        case 11:d.DrawEllipse(B(white,sz*.24),null,new(a,b),sz,sz);break;
                        case 18:Light(a,b,sz*24,sz*24,i%2==0?gold:blue,.45);Ring(a,b,sz*20,white,1,.2);break;
                        case 30:sz*=4;Poly(d,B(cyan,.3),new Pen(B(white,.8),1),true,new(a,b-sz*2),new(a+sz,b),new(a,b+sz*2),new(a-sz,b));break;
                        case 25:Light(a,b,sz*6,sz*6,i%2==0?violet:cyan,.8);Line(a-5,b,a+5,b,white,1);Line(a,b-5,a,b+5,white,1);break;
                        default:Light(a,b,sz*4,sz*4,red,.9);Line(a,b,a+3,b+(id==7?8:-5),gold,1.7);break;
                    }
                }break;

            case 12:
                for(int i=0;i<30;i++)Light((R()+t*.04)%1*w,R()*h+Sin(i+t)*18,x*.8,y*.44,0xd1e4ed,.24);break;
            case 13:
                double flash=Exp(-7*(t%1.8));Box(0,0,w,h,blue,.45*flash);
                d.PushOpacity(flash);Bolt(x,0,x*.6,h);Bolt(x*.78,y,x*1.25,h*.8);d.Pop();break;
            case 15:
                for(int i=0;i<14;i++){
                    double a=R()*w+w*.2*Sin(t+i);
                    Poly(d,new LinearGradientBrush(C(0xffecc9,.35),C(gold,0),90),null,true,new(x*.55,0),new(a-55,h),new(a+78,h));
                }Light(x*.55,0,180,120,white,.84);break;
            case 16:
                for(int i=15;i>0;i-=2)d.DrawRoundedRectangle(null,new Pen(new LinearGradientBrush(C(cyan,1d/i),C(0xff4bce,1d/i),t*84),i*1.5),new(14,14,w-28,h-28),14,14);break;
            case 17:
                double dx=Cos(t)*x*.75,dy=Sin(t)*y*.7;
                Light(x+dx,y+dy,155,155,gold,1);Light(x+dx,y+dy,360,7,white,.97);
                for(int i=-4;i<=4;i++)Ring(x+i*dx/4,y+i*dy/4,R()*42+10,i%2==0?blue:gold,6,.24);break;
            case 19:
                for(int i=0;i<130;i++){double a=i*w/129,b=y*.8+Sin(t+a*.009)*y*.3;Light(a,b,24,y*.65,i<60?cyan:violet,.16);}break;
            case 20:
                for(int i=0;i<7200;i++)Box(R()*w,R()*h,2.4,2.4,i%2==0?white:0,.28);break;
            case 21:
                var bar=h*.123*Ease(t*2.7);Box(0,0,w,bar,0,1);Box(0,h-bar,w,bar,0,1);break;
            case 22:
                d.DrawRectangle(new RadialGradientBrush(C(0,0),C(0,.96)){RadiusX=.66+pulse*.05,RadiusY=.7},null,new(0,0,w,h));break;
            case 23:
                for(int i=0;i<6;i++){double a=R()*w;Line(a,0,a+2,h,white,.8,R()*.5);}
                for(int i=0;i<110;i++)Box(R()*w,R()*h,2,4,0xffeed3,.52);
                Box(0,0,w,h,gold,R()*.14);break;
            case 24:Light(0,y,x*(1+pulse),h,red,.86);Light(w,h,x*.65,h*pulse,gold,.8);break;
            case 27:for(int i=0;i<5;i++)Bolt(x,y,x+x*Cos(i*Tau/5+t),y+y*Sin(i*Tau/5+t));Light(x,y,122,122,cyan,1);break;
        }
    }
    static void Text(DrawingContext d,Layer l,double t,double w,double h){
        var s=l.Style!;var id=l.Art;
        double x=w/2,y=h/2,p=Sat(t/l.Duration),k=Ease(p*4),a=Min(k,Ease((1-p)*6));
        const uint mint=0x5ef2d4,white=0xffffff,navy=0x081329;
        var face=new Typeface(new FontFamily(s.Family),s.Italic?FontStyles.Italic:FontStyles.Normal,s.Bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
        var ink=B(Convert.ToUInt32(s.Ink.Substring(1),16));
        string word=l.Value.Replace("\r","").Trim();
        if(id!=35)word=word.Replace('\n',' ');
        if(id==41)word=Max(1,(int)Ceiling(l.Duration-t)).ToString();
        FormattedText Measure(string value,double size){
            var txt=new FormattedText(value.Length==0?" ":value,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,size,ink,1);
            if(s.Underline)txt.SetTextDecorations(TextDecorations.Underline);return txt;
        }
        var txt=Measure(word,s.Size);
        double maxW=w*(id is 38 or 39 or 40?.66:.87);
        double em=s.Size*Min(1,Min(id==36?1:maxW/Max(1,txt.Width),id==35?1:h*.72/txt.Height));
        txt=Measure(word,em);
        double tw=txt.Width,th=txt.Height,px=x-tw/2,py=y-th/2;
        void PaintText(FormattedText f,double left,double top){
            if(s.Shadow||s.Outline){
                var path=f.BuildGeometry(new(left+em*.028,top+em*.046));
                d.DrawGeometry(B(0,.62),s.Outline?new Pen(Brushes.Black,em*.07):null,path);
            }
            d.DrawText(f,new(left,top));
        }
        void Box(double left,double top,double width,double height,uint color,double r=0)=>d.DrawRoundedRectangle(B(color),null,new(left,top,width,height),r,r);
        d.PushOpacity(id is 35 or 36 or 41?1:a);
        if(s.Back)d.DrawRoundedRectangle(B(Convert.ToUInt32(s.Paper[1..],16),s.BackAlpha/100d),null,new(px-12,py-5,tw+24,th+10),12,12);
        switch(id){
            case 31:
                int[] chars=StringInfo.ParseCombiningCharacters(word);
                int n=(int)(Sat(p*1.4)*chars.Length);
                txt=Measure(n<chars.Length?word[..chars[n]]:word,em);
                if(t%1<.6)Box(px+txt.WidthIncludingTrailingWhitespace+4,py+th*.1,5,th*.8,mint);break;
            case 32:
                var letters=txt.BuildGeometry(new(px,py));
                for(int i=7;i>0;i--)d.DrawGeometry(null,new Pen(B(mint,.035+.15/i),i*em*(.04+.013*Sin(t*6))){LineJoin=PenLineJoin.Round},letters);break;
            case 33:
                d.PushTransform(new TranslateTransform((k-1)*w,0));Box(16,y-90,w-32,180,navy,14);Box(16,y-90,12,180,mint,5);Box(28,y+82,(w-54)*k,8,mint);
                PaintText(txt,px,py);d.Pop();d.Pop();return;
            case 34:
                var indexes=StringInfo.ParseCombiningCharacters(word);
                double cur=px;
                for(int i=0;i<indexes.Length;i++){
                    double f=Ease((p-.52*i/indexes.Length)*5);
                    var ch=Measure(word[indexes[i]..(i+1==indexes.Length?word.Length:indexes[i+1])],em);
                    d.PushOpacity(f);PaintText(ch,cur,py-(1-f)*h);d.Pop();cur+=ch.WidthIncludingTrailingWhitespace;
                }d.Pop();return;
            case 35:txt.MaxTextWidth=w;txt.TextAlignment=TextAlignment.Center;px=0;py=h-(h+th)*p;break;
            case 36:px=w-(w+tw)*p;break;
            case 37:case 38:case 39:case 40:
                double z=.68+.32*k+.038*Sin(p*Tau*2);
                d.PushTransform(new ScaleTransform(z,z,x,y));
                Box(30,y-99,w-60,198,id==37?0xe3293d:navy,45);
                if(id!=37){
                    px+=68;
                    if(id==38)Poly(d,B(mint),null,true,new(137,y+55),new(78,y-2),new(76,y-35),new(107,y-50),new(137,y-25),new(167,y-50),new(198,y-35),new(196,y-2));
                    if(id==39){Box(74,y-50,128,86,mint,18);Poly(d,B(mint),null,true,new(101,y+25),new(101,y+63),new(146,y+25));for(int i=0;i<3;i++)d.DrawEllipse(B(navy),null,new(104+i*34,y-7),7,7);}
                    if(id==40){
                        Point[] pts=Enumerable.Range(0,6).Select(i=>new Point(137+69*Sin(i*PI/3),y+69*Cos(i*PI/3))).ToArray();
                        d.PushTransform(new RotateTransform((1-k)*120,137,y));Poly(d,null,new Pen(B(mint),7),true,pts);d.Pop();
                        PaintText(Measure("S",64),116,y-44);
                    }
                }
                PaintText(txt,px,py);d.Pop();d.Pop();return;
            case 41:
                double r=Min(x,y)*.78;
                d.DrawEllipse(B(navy,.8),new Pen(B(white,.16),8),new(x,y),r,r);
                for(int i=0;i<120*(1-p);i++){
                    double ang=i*Tau/120;
                    d.DrawLine(new Pen(B(mint),6),new(x+r*Sin(ang),y-r*Cos(ang)),new(x+(r+12)*Sin(ang),y-(r+12)*Cos(ang)));
                }break;
            case 42:Box(x-k*w*.46,y+th*.61,k*w*.92,7,mint);py+=(1-k)*100;break;
            case 43:case 44:
                double z2=id==43?.82+.18*k:1-.1*p;
                d.PushTransform(new ScaleTransform(z2,z2,x,y));
                d.DrawEllipse(Glow(navy,.95),null,new(x,y),w*.75,h*.62);
                for(int i=-1;i<=1;i+=2)Box(x-.44*w*k,y+i*th*.84,.88*w*k,5,id==43?mint:0xffc463);
                PaintText(txt,px,py);d.Pop();d.Pop();return;
        }
        PaintText(txt,px,py);d.Pop();
    }

    public static Task Write(Layer layer,int w,int h,int fps,string path,double seconds,Action<double> report,CancellationToken ct){
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>{
            try{
                ct.ThrowIfCancellationRequested();
                int rate=Min(30,fps);
                using var stage=layer.PathFx==null?null:new MotionCanvas.SourceFrames(layer,w,h,rate,seconds,ct);
                BitmapSource Frame(double t)=>stage==null?Paint(layer,w,h,t,1920):stage.Next(t);
                var first=Frame(0);
                var spec=new ProcessStartInfo(Engine.Tool("ffmpeg")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true};
                foreach(string arg in new[]{"-nostdin","-v","error","-n","-f","rawvideo","-pixel_format","bgra","-video_size",$"{first.PixelWidth}x{first.PixelHeight}","-framerate",rate.ToString(),"-i","pipe:0","-an","-threads","3","-c:v","ffv1","-pix_fmt","bgra",path})spec.ArgumentList.Add(arg);
                using var proc=Process.Start(spec)!;var errors=proc.StandardError.ReadToEndAsync();
                void Kill(){try{if(!proc.HasExited)proc.Kill(true);}catch{}}
                using var stop=ct.Register(Kill);
                try{
                    int stride=first.PixelWidth*4;
                    var pixels=new byte[stride*first.PixelHeight];
                    using(var pipe=proc.StandardInput.BaseStream){
                        for(int i=0;i<Ceiling(seconds*rate);i++){
                            ct.ThrowIfCancellationRequested();
                            var bmp=i==0?first:Frame(i/(double)rate);
                            var straight=new FormatConvertedBitmap(bmp,PixelFormats.Bgra32,null,0);
                            straight.CopyPixels(pixels,stride,0);pipe.Write(pixels);if(i%6==0)report(i/(seconds*rate));
                        }
                    }
                    proc.WaitForExit();ct.ThrowIfCancellationRequested();
                    if(proc.ExitCode!=0)throw new IOException(errors.Result);
                }catch{Kill();proc.WaitForExit();ct.ThrowIfCancellationRequested();throw;}
                done.SetResult();
            }catch(OperationCanceledException){done.TrySetCanceled(ct);}
            catch(Exception e){done.TrySetException(e);}
            finally{System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();}
        }){IsBackground=true,Name="SaarOSS Animation"};
        thread.SetApartmentState(ApartmentState.STA);thread.Start();return done.Task;
    }
}
