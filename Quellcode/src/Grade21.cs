using static System.Math;
namespace Studio;
public record Grade21(int[] P,byte[]? Cube=null){
    // 0..5 wheels, 6..8 curve, 9..11 white balance, 12..17 color bands, 18 mix
    public static Grade21 Flat()=>new([0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,100]);
    public bool Valid()=>P is {Length:19}&&P.All(n=>n is >=-100 and <=100)&&P[18]>=0&&(Cube==null||Cube.Length==17*17*17*3);
    static double Sat(double x)=>Clamp(x,0,1);
    static double Pick(byte[] bytes,int size,double r,double g,double b,int c){
        double x=Sat(r)*(size-1),y=Sat(g)*(size-1),z=Sat(b)*(size-1);
        int i=Min(size-2,(int)x),j=Min(size-2,(int)y),k=Min(size-2,(int)z);
        double value=0;
        for(int p=0;p<8;p++){
            int u=p&1,v=(p>>1)&1,w=p>>2;
            value+=bytes[3*(i+u+size*(j+v+size*(k+w)))+c]*(u==0?1-x+i:x-i)*(v==0?1-y+j:y-j)*(w==0?1-z+k:z-k);
        }
        return value/255;
    }
    static byte[] Map(Func<double,double,double,int,double> f){
        byte[] a=new byte[14739];int p=0;
        for(int b=0;b<=16;b++)for(int g=0;g<=16;g++)for(int r=0;r<=16;r++)for(int c=0;c<3;c++)a[p++]=(byte)Round(255*Sat(f(r/16d,g/16d,b/16d,c)));
        return a;
    }
    public static byte[] Import(string path){
        if(!Engine.Local(path)||new FileInfo(path).Length>24000000)throw new IOException("Bitte eine lokale .cube-Datei bis 24 MB auswählen.");
        int n=0;var data=new List<byte>();
        foreach(var line in File.ReadLines(path)){
            var a=line.Split('#')[0].Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            if(a.Length==0||a[0]=="TITLE")continue;
            if(a[0]=="LUT_3D_SIZE"&&a.Length==2&&n==0&&int.TryParse(a[1],out n)&&n is >=2 and <=65)continue;
            double Parse(string s)=>double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out double t)&&double.IsFinite(t)?t:throw new IOException("Ungültige Farbwerte.");
            if(a.Length==4&&(a[0]=="DOMAIN_MIN"||a[0]=="DOMAIN_MAX")&&a.Skip(1).All(s=>Parse(s)==(a[0]=="DOMAIN_MIN"?0:1)))continue;
            if(n<2||n>65||a.Length!=3||data.Count>=3*n*n*n)throw new IOException("Bitte eine 3D-LUT mit 2 bis 65 Stufen im Bereich 0 bis 1 wählen.");
            foreach(var s in a)data.Add((byte)Round(255*Sat(Parse(s))));
        }
        if(n<2||data.Count!=3*n*n*n)throw new IOException("LUT unvollständig.");
        var bytes=data.ToArray();return Map((r,g,b,c)=>Pick(bytes,n,r,g,b,c));
    }
    double Channel(double r,double g,double b,int c){
        double y=.2126*r+.7152*g+.0722*b,t=Pow(1-y,2),u=2*y*(1-y),v=y*y;
        double x=(P[0]*t+P[2]*u+P[4]*v)/320,z=(P[1]*t+P[3]*u+P[5]*v)/320;
        double col=c==0?r:c==1?g:b;
        double h=(Atan2(Sqrt(3)*(g-b),2*r-g-b)*3/PI+6)%6;
        int idx=(int)h;double band=P[12+idx]*(1-h+idx)+P[12+(idx+1)%6]*(h-idx);
        double a=col+(col-y)*band/100+(c==0?x:c==1?-.5*x+.866*z:-.5*x-.866*z)+P[9+c]/255d;
        for(int i=1;i<=3;i++)a+=P[i+5]*Max(0,1-Abs(4*col-i))/400;
        if(Cube!=null)a+=(Pick(Cube,17,r,g,b,c)-col)*P[18]/100;
        return Sat(a);
    }
    static readonly object gate=new();
    static readonly string dir=Path.Combine(Engine.Work25,"SaarOSS-LUT-"+Guid.NewGuid().ToString("N"));
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Grade21,string> filters=new();
    public static void Cleanup(){try{foreach(var f in Directory.GetFiles(dir,"*.cube"))File.Delete(f);Directory.Delete(dir);}catch{}}
    public string Filter()=>filters.GetValue(this,g=>g.Build());
    string Build(){
        if(!Valid())throw new IOException("Ungültige Farbkorrektur.");
        return LutFile(Map(Channel))+",format=yuv420p";
    }
    public static string LutFile(byte[] a){
        var path=Path.Combine(dir,Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(a))+".cube");
        lock(gate){
            Directory.CreateDirectory(dir);
            if(!File.Exists(path)){
                var sw=new System.Text.StringBuilder("LUT_3D_SIZE 17\n");
                for(int i=0;i<a.Length;i++)sw.Append(Engine.N(a[i]/255d)).Append(i%3==2?'\n':' ');
                File.WriteAllText(path,sw.ToString());
            }
        }
        return "lut3d=file='"+path.Replace('\\','/').Replace(":","\\:").Replace("'","'\\''")+"':interp=trilinear";
    }
    public byte[] Proof(byte[] bgra){
        var a=Map(Channel);var dst=(byte[])bgra.Clone();
        Parallel.For(0,bgra.Length/4,k=>{
            int i=k*4;
            for(int j=0;j<3;j++)dst[i+2-j]=(byte)Clamp((int)Round(Pick(a,17,bgra[i+2]/255d,bgra[i+1]/255d,bgra[i]/255d,j)*255),0,255);
        });
        return dst;
    }
}
