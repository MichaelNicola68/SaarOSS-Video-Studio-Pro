namespace Studio;
public static partial class Engine
{
    public record Phase(double At,double Duration,int Mode,FxDesign? Design=null);
    // BGRA preview. Output uses the same geometry in the YUV expression renderer.
    public static byte[] Frame(byte[] pair,byte[] dest,int w,int h,double t,Phase[] phases){
        var ph=phases.FirstOrDefault(p=>t>=p.At-.000001&&t<p.At+p.Duration-.000001);
        if(ph==null)return pair;
        float u=Math.Clamp((float)((t-ph.At)/ph.Duration),0,1),p=1-u,d=4*p*u;
        int mode=ph.Mode,plane=w*h*4;
        if(mode>=51)return AtelierFrame(pair,dest,w,h,u,mode,ph.Design);
        float cube=p*p/(p*p+u*u),zoom=1+(mode==29?1.8f*d*d:1.3f*d);
        static float Unit(float a)=>Math.Clamp(a,0,1);
        int At(float x,float y)=>4*(Math.Clamp((int)(y*h),0,h-1)*w+Math.Clamp((int)(x*w),0,w-1));
        Parallel.For(0,h,row=>{
            float y=row/(float)h;
            float glitch=MathF.Sin(78*MathF.Floor(y*23)+13*MathF.Floor(p*14));
            float flash=.04f*MathF.Sin(39*y+p*19)+.016f*MathF.Sin(127*y)+.008f*MathF.Sin(row*.8f);
            for(int col=0;col<w;col++){
                float x=col/(float)w,mix=u,light=0,r=255,g=255,b=255;
                int j=4*(row*w+col),a=j+plane,z=j;
                switch(mode){
                    case 21: case 25:
                        float edge=mode==21?MathF.Sqrt((x-.5f)*(x-.5f)+(y-.5f)*(y-.5f))-.82f*u+.035f*d*MathF.Sin(23*MathF.Atan2(row-h*.5f,col-w*.5f)+45*p):
                            p-y+d*(.1f*MathF.Sin(27*x+18*p)+.06f*MathF.Cos(49*x-11*p)+.02f*MathF.Sin(91*x));
                        mix=edge<0?1:0;edge=MathF.Abs(edge);
                        float heat=Unit(mode==21?1-edge*22:.93f-edge*13);
                        g=158+97*heat;b=32+223*heat;light=d*(mode==21?1.7f-edge*12:2-edge*12);break;
                    case 22:
                        mix=x>u?0:1;light=d*(.18f+.28f*MathF.Pow(MathF.Cos(p*10),8)+1.2f/(1+MathF.Abs(x-u-d*flash)*110));break;
                    case 23:
                        light=d*(.25f+.7f*MathF.Pow(MathF.Abs(MathF.Cos(15*MathF.Atan2(y-.22f,x-.5f)+p*5)),12))*(1-MathF.Sqrt((x-.5f)*(x-.5f)+(y-.5f)*(y-.5f)));break;
                    case 24:
                        float noise=MathF.Sin(16*x+4*p+3*MathF.Sin(y*9))+MathF.Sin(19*y+11*p+MathF.Sin(25*x))+.4f*MathF.Cos(41*x+33*y);
                        mix=Unit(u+d*(.23f*noise+.6f*y-.3f));r=g=b=177+25*noise;light=d*(.47f+.13f*noise);break;
                    case 26:
                        mix=glitch<p*2-1?0:1;a=plane+At(x+.11f*d*glitch,y);z=At(x-.08f*d*glitch,y);break;
                    case 27:
                        bool left=x<cube;float q=left?x/Math.Max(.0001f,cube):(1-x)/Math.Max(.0001f,1-cube);
                        float v=(y-.5f)*(1+.38f*d*(1-q))+.5f;
                        if(left)a=plane+At(q,v);else z=At(1-q,v);
                        mix=left?0:1;r=g=b=0;light=v<0||v>1?1:d*(.35f-.32f*q);break;
                    case 28:
                        float fold=x-p+d*.26f*(y-.5f);
                        if(fold<0)mix=0;
                        else if(fold<.15f*d){mix=0;a=plane+At(x-2*fold,y-fold*.3f);light=.35f+.55f*MathF.Sin(21*fold/Math.Max(.001f,d));}
                        else{mix=1;r=g=b=0;light=.45f*d*(1-12*(fold-.15f*d));}break;
                    case 29: case 30:
                        a=plane+(mode==29?At(.5f+(x-.5f)/zoom,.5f+(y-.5f)/zoom):At(x/zoom,y/zoom));
                        z=mode==29?a-plane:At(1-(1-x)/zoom,1-(1-y)/zoom);mix=Unit(5*u-2);break;
                }
                light=Unit(light);float la=(1-light)*(1-mix),lb=(1-light)*mix;
                dest[j]=(byte)(pair[a]*la+pair[z]*lb+b*light);
                dest[j+1]=(byte)(pair[a+1]*la+pair[z+1]*lb+g*light);
                dest[j+2]=(byte)(pair[a+2]*la+pair[z+2]*lb+r*light);dest[j+3]=255;
            }
        });
        return dest;
    }
}
