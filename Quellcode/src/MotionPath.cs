namespace Studio;
public record PoseKey(double T,double X,double Y,double Scale,int Alpha,double Turn=0);
public record MaskPoint(double X,double Y);
public record MotionPath(PoseKey[] Keys,MaskPoint[] Mask,bool Smooth=true,bool Shadow=false,bool Mirror=false,bool Glow=false,string Ink="#57EAD1",double Origin=0){
    public void Validate(){
        if(Keys is not {Length:>0 and <=128}||Mask==null||Mask.Length is 1 or 2 or >128||Mask.Any(p=>p is not {X:>=0 and <=1,Y:>=0 and <=1})||
           !Engine.Colour(Ink)||!double.IsFinite(Origin)||Math.Abs(Origin)>8640000)throw new IOException("Ungültige Animation oder Maske.");
        double prev=double.NegativeInfinity;
        foreach(var k in Keys){
            if(k is not {T:>=-8640000 and <=8640000,X:>=0 and <=1,Y:>=0 and <=1,Scale:>=1 and <=100,Alpha:>=0 and <=100,Turn:>=-720 and <=720}||k.T-prev<.00001)
                throw new IOException("Ungültiger Animationspunkt.");
            prev=k.T;
        }
    }
    public static MotionPath Init(Layer l)=>l.PathFx??new([new(0,l.X,l.Y,l.Scale,l.Alpha)],[]);
    public PoseKey At(double seconds){
        double t=seconds+Origin;
        int n=Array.FindIndex(Keys,k=>k.T>=t);
        if(n<=0)return Keys[n==0?0:^1] with{T=t};
        var a=Keys[n-1];var b=Keys[n];double u=(t-a.T)/(b.T-a.T);
        if(Smooth)u=u*u*(3-2*u);
        double Mix(double v,double w)=>v+u*(w-v);
        return new(t,Mix(a.X,b.X),Mix(a.Y,b.Y),Mix(a.Scale,b.Scale),(int)Math.Round(Mix(a.Alpha,b.Alpha)),Mix(a.Turn,b.Turn));
    }
    public MotionPath Put(PoseKey k,double tolerance=.0001){
        var old=Keys.MinBy(x=>Math.Abs(x.T-k.T));
        if(old!=null&&Math.Abs(k.T-old.T)<=tolerance)k=k with{T=old.T};else old=null;
        if(Keys.Length>=128&&old==null)throw new IOException("128 Punkte erreicht. Zuerst einen Punkt entfernen.");
        var result=this with{Keys=Keys.Where(v=>v!=old).Append(k).OrderBy(v=>v.T).ToArray()};
        result.Validate();return result;
    }
    public MotionPath Shift(double delta)=>this with{Origin=Origin+delta};
}

