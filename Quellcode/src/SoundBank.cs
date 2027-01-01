using NAudio.Wave;
using static System.Math;
namespace Studio;

internal sealed record Cue(string Name,string Category,int Id=-1,string? Path=null){
    public override string ToString()=>Name;
}
internal static class SoundBank {
    public static readonly Cue[] Stock=[
        new("Luftzug","Bewegung",0),new("Vorbeiflug","Bewegung",1),new("Rückwärtssog","Bewegung",2),
        new("Kameraverschluss","Geräte",3),new("Tastenklick","Geräte",4),new("Kippschalter","Geräte",5),
        new("Tiefe Druckwelle","Gaming",6),new("Energieimpuls","Gaming",7),new("Funkstörung","Gaming",8),
        new("Tropfen","Natur",9),new("Donnergrollen","Natur",10),new("Meeresrauschen","Natur",11)];
    static readonly double[] lengths=[.81,1.22,1.1,.49,.24,.34,1.45,.84,.68,.67,3.8,4.2];
    // Deterministic noise, decaying mechanical resonances and single transient sweeps.
    // These are rendered locally on first use and remain independent of updates.
    public static string Render(int id,string folder){
        if(id<0||id>=Stock.Length)throw new IOException("Unbekanntes Geräusch.");
        Directory.CreateDirectory(folder);
        string file=System.IO.Path.Combine(folder,$"SaarOSS-{id+1:00}-{Stock[id].Name}-v1.wav");
        if(File.Exists(file))return file;
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            const int rate=48000;
            double seconds=lengths[id];int samples=(int)Round(rate*seconds);
            var data=new float[samples];var r=new Random(19371+id);
            double a=0,b=0,c=0,d=0,peak=.001,angle=0;
            for(int i=0;i<samples;i++){
                double t=i/(double)rate,p=t/seconds;
                double n=2*r.NextDouble()-1;
                a+=.36*(n-a);b+=.05*(a-b);c+=.015*(b-c);d+=.008*(c-d);
                double S(double hz)=>Sin(Tau*t*hz);
                double Hit(double at,double frequency,double decay){
                    double x=t-at;
                    return x<0?0:Exp(-x*decay)*(.45*n+.35*Sin(Tau*x*frequency)+.2*Sin(Tau*x*frequency*1.78));
                }
                double env=Sin(PI*p);
                angle+=Tau/rate*(id switch{1=>115+250*(1-p),6=>43+105*Exp(-t*26),7=>95+2140*Exp(-t*8),_=>545+690*(1-Exp(-t*22))});
                double v=id switch{
                    0=>Pow(env,3)*((a-b)*.44+b*2),
                    1=>Pow(env,5)*(.17*Sin(angle)+a*.45+b*1.8),
                    2=>Pow(p,4)*(.4*a+2*b)*Min(1,(1-p)*42),
                    3=>Hit(.005,1250,45)+.7*Hit(.044,3260,68)+Hit(.151,530,48)+.45*Hit(.21,1590,70),
                    4=>Hit(.003,824,88)+.47*Hit(.067,620,114),
                    5=>Hit(.006,470,53)+.8*Hit(.042,2140,73)+.25*Hit(.123,950,99),
                    6=>Sin(angle)*Exp(-t*4)*.68+Exp(-t*9)*(a*.18+b*2)+c*Exp(-t*2),
                    7=>Exp(-t*6.8)*(.44*Sin(angle+.4*S(83))+.26*a),
                    8=>(i/1171%4==0?.05:1)*(n*.18+.6*(a-b))*env*(.2+.8*Abs(S(6.7))),
                    9=>Exp(-t*15)*Sin(angle)*Min(1,t*120)+.12*a*Exp(-t*32),
                    10=>(c-d*.55)*(.8+1.3*Abs(S(.89)))*Exp(-t*.61)+b*Exp(-t*5)*.8+Hit(.16,80,10)*.13,
                    _=>env*env*(a*.09+b*.73+c*.55)*(.75+.25*S(.58))
                };
                v*=Min(1,Min(t*500,(seconds-t)*48));
                data[i]=(float)v;peak=Max(peak,Abs(v));
            }
            using(var wave=new WaveFileWriter(tmp,new WaveFormat(rate,16,1))){
                for(int i=0;i<data.Length;i++)wave.WriteSample((float)(data[i]*.54/peak));
            }
            File.Move(tmp,file);return file;
        }finally{Engine.Clean(tmp);}
    }
}
