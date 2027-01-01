namespace Studio;

// 0..5 transitions, 6..11 particles, 12..17 animated lettering.
public record FxDesign(int Id,uint Accent,int Tempo=100,int Density=60,int Size=100,bool Reverse=false,int Seed=17) {
    public static readonly string[] Names=["Neonwelle","Sternentor","Splitterband","Wabenfeld","Doppelkeil","Fächerlicht",
        "Glühwürmchen","Sternenstaub","Konfetti","Funkenflug","Lichtwirbel","Schwerelos",
        "Lichtspur","Kinotitel","Signal","Aufklappen","Schlagzeile","Echoschrift"];
    public static FxDesign Default(int id)=>new(id,id switch{0 or 4 or 6 or 14 or 17=>0x58F1CD,1 or 5 or 10 or 15=>0xB497FF,2 or 9 or 16=>0xFF924D,3 or 7 or 13=>0xFBD279,8 or 12=>0xFF7098,_=>0x73C6FF});
    public bool Valid=>Id is >=0 and <18&&Accent<=0xffffff&&Tempo is >=25 and <=250&&Density is >=5 and <=100&&Size is >=25 and <=220&&Seed is >=1 and <=9999;
}
public static partial class Engine {
    static bool UsesAtelier(Project p)=>p.Clips.Any(v=>v.Transition>=51||v.Blend!=null)||p.Lanes.Any(l=>l.Design!=null);
    static void ValidateAtelier(Project p){
        if(p.Clips.Any(v=>v.Blend is {} a&&(!a.Valid||a.Id>=6))||
           p.Lanes.Any(l=>l.Design is {} a&&(!a.Valid||a.Id<6||l.Kind!="Text"||l.Art!=(a.Id>=12?32:25))))
            throw new IOException("Ungültige Einstellungen im Effektstudio.");
    }
    static byte[] AtelierFrame(byte[] pair,byte[] dest,int w,int h,float u,int mode,FxDesign? config){
        var f=config?.Id==mode-51?config:FxDesign.Default(mode-51);
        int plane=w*h*4;
        float red=f.Accent>>16,green=(f.Accent>>8)&255,blue=f.Accent&255;
        float k=f.Tempo/100f;
        float phase=u<=0?0:u>=1?1:MathF.Pow(u,k)/(MathF.Pow(u,k)+MathF.Pow(1-u,k));
        float thickness=.032f*f.Size/100f;
        int n=3+f.Density/10;
        float shine=4*phase*(1-phase);
        Parallel.For(0,h,row=>{
            float y=(row+.5f)/h,dy=y-.5f;
            float line=MathF.Sin(y*n+phase*6.28f)*.09f;
            float jitter=MathF.Sin(MathF.Floor(y*n*2)*73.13f+f.Seed)*.17f;
            for(int col=0;col<w;col++){
                float x=(col+.5f)/w;if(f.Reverse)x=1-x;
                float dx=x-.5f,value;
                switch(mode){
                    case 51:value=x+line*shine;break;
                    case 52:value=MathF.Sqrt(dx*dx+dy*dy)*1.414214f+shine*.105f*MathF.Cos(n*MathF.Atan2(dy,dx));break;
                    case 53:value=x+jitter*shine;break;
                    case 54:{
                        float sx=x*n*1.72f,sy=y*n/1.73205f;
                        float ax=MathF.Round(sx),ay=MathF.Round(sy);
                        float bx=MathF.Floor(sx)+.5f,by=MathF.Floor(sy)+.5f;
                        bool first=(sx-ax)*(sx-ax)+3*(sy-ay)*(sy-ay)<(sx-bx)*(sx-bx)+3*(sy-by)*(sy-by);
                        float cx=first?ax:bx,cy=first?ay:by;
                        value=.08f+.76f*(.65f*cx/(n*1.72f)+.35f*cy*1.73205f/n)+.12f*MathF.Abs(MathF.Sin(cx*41+cy*73+f.Seed));break;
                    }
                    case 55:value=MathF.Abs(dx*1.55f+dy*.45f);break;
                    default:float angle=MathF.Atan2(dy,dx)*n/6.283185f;value=angle-MathF.Floor(angle);break;
                }
                float edge=phase-value;
                float mix=phase==0?0:phase==1?1:Math.Clamp(.5f+edge/(thickness*.7f),0,1);
                float glow=Math.Max(0,1-MathF.Abs(edge)/thickness)*shine;
                float a=(1-mix)*(1-glow),b=mix*(1-glow);
                int j=4*(row*w+col),l=j+plane;
                dest[j]=(byte)(a*pair[l]+b*pair[j]+blue*glow);
                dest[j+1]=(byte)(a*pair[l+1]+b*pair[j+1]+green*glow);
                dest[j+2]=(byte)(a*pair[l+2]+b*pair[j+2]+red*glow);dest[j+3]=255;
            }
        });
        return dest;
    }
}
