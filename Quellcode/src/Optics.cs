namespace Studio;

public record Mosaic(int X=35,int Y=35,int Width=30,int Height=30,int Block=3){
    public bool Valid()=>X is >=0 and <=95 && Y is >=0 and <=95 && Width is >=5 and <=100 && Height is >=5 and <=100 && X+Width<=100&&Y+Height<=100&&Block is >=1 and <=10;
}

public static partial class Engine
{
    // P goes from 1 to 0. Procedural transitions operate in YUV444.
    static string ReadFace(char src,string x,string y){
        string Sample(int p)=>$"{src}{p}(ld(6),ld(7))";
        return $"(st(6,clip({x},0,W-1));st(7,clip({y},0,H-1));if(eq(PLANE,0),{Sample(0)},if(eq(PLANE,1),{Sample(1)},{Sample(2)})))";
    }
    static string Expression(int id){
        const string white="if(eq(PLANE,0),235,128)",dark="if(eq(PLANE,0),16,128)",orange="if(eq(PLANE,0),185,if(eq(PLANE,1),46,211))";
        static string Mix(string a,string b,string f)=>$"lerp(({a}),({b}),clip({f},0,1))";
        string coord="st(0,1-P);st(1,X/W);st(2,Y/H);st(3,hypot(ld(1)-.5,ld(2)-.5));st(4,4*P*ld(0));";
        string core=id switch{
            21=>"st(5,ld(3)-.82*ld(0)+.035*ld(4)*sin(23*atan2(Y-H/2,X-W/2)+45*P));"+
                Mix("if(lt(ld(5),0),B,A)",Mix(orange,white,"1-abs(ld(5))*22"),"ld(4)*(1.7-abs(ld(5))*12)"),
            22=>"st(5,abs(ld(1)-ld(0)-ld(4)*(.04*sin(39*ld(2)+P*19)+.016*sin(127*ld(2))+.008*sin(Y*.8))));"+
                Mix("if(gt(ld(1),ld(0)),A,B)",white,"ld(4)*(.18+.28*pow(cos(P*10),8)+1.2/(1+ld(5)*110))"),
            23=>Mix("A*P+B*ld(0)",white,"ld(4)*(.25+.7*pow(abs(cos(15*atan2(ld(2)-.22,ld(1)-.5)+P*5)),12))*(1-ld(3))"),
            24=>"st(5,sin(16*ld(1)+4*P+3*sin(ld(2)*9))+sin(19*ld(2)+11*P+sin(25*ld(1)))+.4*cos(41*ld(1)+33*ld(2)));"+
                Mix(Mix("A","B","ld(0)+ld(4)*(.23*ld(5)+.6*ld(2)-.3)"),"if(eq(PLANE,0),168+22*ld(5),128)","ld(4)*(.47+.13*ld(5))"),
            25=>"st(5,ld(2)-P-ld(4)*(.1*sin(27*ld(1)+18*P)+.06*cos(49*ld(1)-11*P)+.02*sin(91*ld(1))));"+
                Mix("if(gt(ld(5),0),B,A)",Mix(orange,white,".93-abs(ld(5))*13"),"ld(4)*(2-abs(ld(5))*12)"),
            26=>"st(5,sin(78*floor(ld(2)*23)+13*floor(P*14)));"+
                $"if(lt(ld(5),P*2-1),{ReadFace('a',"X+.11*W*ld(4)*ld(5)","Y")},{ReadFace('b',"X-.08*W*ld(4)*ld(5)","Y")})",
            27=>"st(5,P*P/(P*P+ld(0)*ld(0)));st(8,if(lt(ld(1),ld(5)),ld(1)/max(.0001,ld(5)),(1-ld(1))/max(.0001,1-ld(5))));"+
                "st(3,(ld(2)-.5)*(1+.38*ld(4)*(1-ld(8)))+.5);"+
                $"if(between(ld(3),0,1),"+Mix($"if(lt(ld(1),ld(5)),{ReadFace('a',"W*ld(8)","H*ld(3)")},{ReadFace('b',"W*(1-ld(8))","H*ld(3)")})",dark,"ld(4)*(.35-.32*ld(8))")+$",{dark})",
            28=>"st(5,ld(1)-P+ld(4)*.26*(ld(2)-.5));"+
                $"if(lt(ld(5),0),A,if(lt(ld(5),.15*ld(4)),{Mix(ReadFace('a',"X-2*ld(5)*W","Y-ld(5)*H*.3"),white,".35+.55*sin(21*ld(5)/max(.001,ld(4)) )")},{Mix("B",dark,".45*ld(4)*(1-12*(ld(5)-.15*ld(4)))")}))",
            29 or 30=>"st(5,1+"+(id==29?"1.8*ld(4)*ld(4)":"1.3*ld(4)") +");"+
                Mix(ReadFace('a',id==29?"W/2+(X-W/2)/ld(5)":"X/ld(5)",id==29?"H/2+(Y-H/2)/ld(5)":"Y/ld(5)"),
                    ReadFace('b',id==29?"W/2+(X-W/2)/ld(5)":"W-(W-X)/ld(5)",id==29?"H/2+(Y-H/2)/ld(5)":"H-(H-Y)/ld(5)"),"5*ld(0)-2"),
            _=>throw new ArgumentOutOfRangeException(nameof(id))
        };
        if(id is not (21 or 23))coord=coord.Replace("st(3,hypot(ld(1)-.5,ld(2)-.5));","");
        return coord+"if(gte(P,1),A,if(lte(P,0),B,("+core+")))";
    }
    static string JoinFilter(int mode,double duration,double offset){
        string transition=mode>=31?ExtraJoins[mode-31]:mode<Joins.Length?Joins[mode]:"custom:expr='"+Expression(mode)+"'";
        return $"xfade=transition={transition}:duration={N(duration)}:offset={N(offset)}";
    }
    public static string PixelArea(Clip c,int id,int width){
        if(c.Area is not Mosaic m)return "";
        if(!m.Valid())throw new IOException("Ungültiger Pixelbereich.");
        int block=Math.Clamp((int)Math.Round(width*m.Block/100d),2,1024);
        var look=BaseLook(c);
        return (look==""?"":look+",")+$"split[bg{id}][det{id}];[det{id}]pixelize={block}:{block},crop=max(2\\,2*trunc(iw*{m.Width}/200)):max(2\\,2*trunc(ih*{m.Height}/200)):2*trunc(iw*{m.X}/200):2*trunc(ih*{m.Y}/200)[px{id}];[bg{id}][px{id}]overlay=2*trunc(W*{m.X}/200):2*trunc(H*{m.Y}/200),";
    }
    // Generate the local 6 x 4 preview sheets during development.
    public static async Task Sheets(string root){
        var a=await Probe(Path.Combine(root,"Polarlicht.mp4"));
        var b=await Probe(Path.Combine(root,"Morgenrot.mp4"));
        for(int i=21;i<Transitions.Length+Looks.Length;i++){
            if(i>=51&&i<Transitions.Length)continue;
            int look=i-Transitions.Length;
            bool fx=look>=0;
            int id=fx?100+look:i;
            string file=Path.Combine(root,$"Blende{id:00}.jpg");
            if(File.Exists(file))continue;
            const string prep="fps=15,scale=192:108,setsar=1,format=yuv444p,settb=AVTB,setpts=PTS-STARTPTS";
            string graph=fx?$"[0:v]{prep},"+(look==0?"null":Effects[look]):$"[0:v]{prep}[x];[1:v]{prep}[y];[x][y]"+JoinFilter(i,1.6,0);
            List<string> args=["-nostdin","-v","error","-n","-filter_complex_threads","1",..Input(new Clip(a,0,2))];
            if(!fx)args.AddRange(Input(new Clip(b,0,2)));
            await Run("ffmpeg",[..args,"-filter_complex",graph+",tile=6x4","-frames:v","1","-q:v","3","-update","1",file],default);
            Console.WriteLine(id);
        }
    }
}
