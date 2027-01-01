using static System.Math;
namespace Studio;
internal record Range19(double A,double B,string Label="",double Score=0){
    public double Span=>B-A;
    public override string ToString()=>SoundRoom.Stamp(A)+"  –  "+SoundRoom.Stamp(B)+"     "+Label;
}
internal static class Edit19 {
    static void Check(bool ok,string msg){if(!ok)throw new IOException(msg);}
    internal static Project Cut(Project p,IEnumerable<Range19> chosen,bool remove){
        double end=Engine.Length(p),cursor=0;
        var list=new List<Range19>();
        double Grid(double t)=>Clamp(Round(t*p.Fps)/p.Fps,0,end);
        foreach(var x in chosen.OrderBy(x=>x.A)){
            double a=Grid(x.A),b=Grid(x.B);
            if(b<=a)continue;
            if(list.Count>0&&a-list[^1].B<.099)list[^1]=list[^1] with{B=Max(b,list[^1].B)};
            else list.Add(new(a,b));
        }
        Check(list.Count>0,"Wähle mindestens eine Stelle.");
        if(remove){
            var keep=new List<Range19>();double pos=0;
            foreach(var x in list){if(x.A-pos>=.099)keep.Add(new(pos,x.A));pos=x.B;}
            if(end-pos>=.099)keep.Add(new(pos,end));list=keep;
        }
        Check(list.Count>0,"Mindestens 0,1 Sekunden müssen übrig bleiben.");
        Check(p.Switches.Length==0,"Bei aktiver Mehrkamera-Regie bitte erst eine Arbeitskopie als MP4 erzeugen.");
        var times=CutPlanner.Times(p);List<Clip> clips=[];List<Layer> layers=[];List<Subtitle> subs=[];List<Bookmark> notes=[];
        foreach(var x in list){
            int first=clips.Count;
            for(int i=0;i<times.Length;i++){
                var c=p.Clips[i];double t=times[i],last=t+CutPlanner.Span(c,p.Fps);
                var a=Max(t,x.A);var b=Min(last,x.B);
                if(b-a<.0001)continue;
                Check(b-a>=.099,"Ein Clip würde kürzer als 0,1 s. Auswahl anpassen.");
                var part=c with{Start=c.Start+a-t,End=b>=last-.0001?c.End:c.Start+b-t};
                if(clips.Count==first)part=part with{Transition=0,Blend=null};
                clips.Add(part);
            }
            foreach(var l in p.Lanes){
                double a=Max(l.At,x.A),b=Min(l.End,x.B);
                if(b-a<.05)continue;
                var dt=a-l.At;
                layers.Add(l with{At=Max(0,cursor+(a-x.A)),Duration=b-a,Offset=l.Moving?l.Offset+dt:l.Offset,PathFx=l.PathFx?.Shift(dt)});
            }
            foreach(var s in p.Subs){
                double a=Max(s.From,x.A),b=Min(s.To,x.B);
                if(b-a>.001)subs.Add(s with{From=Max(0,cursor+(a-x.A)),To=cursor+(b-x.A)});
            }
            foreach(var m in p.Notes??[])if(m.At>=x.A&&m.At<x.B)notes.Add(m with{At=cursor+(m.At-x.A)});
            cursor+=x.Span;
        }
        Check(clips.Count is >0 and <=5000&&layers.Count<=500&&subs.Count<=10000,"Zu viele Segmente. Bitte Auswahl verkleinern.");
        var result=p with{Clips=clips.ToArray(),Layers=layers.ToArray(),Notes=notes.ToArray(),Captions=subs.ToArray()};
        Check(Abs(Engine.Length(result)-cursor)<.001,"Schnitt liegt zu nah an einer Blende. Auswahl ändern oder Blende zuerst entfernen.");
        return result;
    }
    internal static Project Add(Project p,params Layer[] more){
        Check(more.Length>0&&more.Length+p.Lanes.Length<=500,"Maximal 500 Zusatzspuren. Bitte Auswahl prüfen.");
        return p with{Layers=[..p.Lanes,..more]};
    }
    internal static Project Beats(Project p,double[] beats,int step,bool fades){
        Check(beats.Length>0,"Kein verlässlicher Takt. Andere Tonspur oder längeren Bereich wählen.");
        var clips=new List<Clip>();var times=CutPlanner.Times(p);
        for(int i=0;i<p.Clips.Length;i++){
            Clip c=p.Clips[i];double t=times[i],end=t+CutPlanner.Span(c,p.Fps);
            var incoming=Engine.Fade(p.Clips,i,p.Fps);var outgoing=i+1<times.Length?Engine.Fade(p.Clips,i+1,p.Fps):0;
            double start=0;
            foreach(var beat in beats.Where((_,n)=>n%step==0)){
                double b=Round((beat-t)*p.Fps)/p.Fps;
                if(b-start<.4||b<incoming/.45+.1||end-t-b<Max(.4,outgoing/.45+.1))continue;
                double overlap=fades?Round(.12*p.Fps)/p.Fps:0;
                clips.Add(c with{End=p.Clips[i].Start+b+overlap});
                start=b;c=c with{Start=p.Clips[i].Start+b,Transition=fades?22:0,Fade=Max(.1,overlap),Blend=null};
            }
            clips.Add(c);
        }
        Check(clips.Count>p.Clips.Length&&clips.Count<=5000,"Keine passenden Taktstellen oder zu viele Schnitte. Abstand ändern.");
        var result=p with{Clips=clips.ToArray()};
        Check(Abs(Engine.Length(result)-Engine.Length(p))<.001,"Bestehende Blenden verhindern diesen Taktschnitt.");
        return result;
    }
    internal static Project Align(Project p,double[] beats){
        Check(beats.Length>0&&p.Clips.Length>=2,"Zwei Clips und ein Taktraster werden benötigt.");
        var clips=p.Clips.ToArray();var times=CutPlanner.Times(p);int count=0;
        for(int i=1;i<clips.Length;i++){
            double fade=Engine.Fade(clips,i,p.Fps),where=times[i]+fade/2;
            double shift=Round((beats.MinBy(b=>Abs(b-where))-where)*p.Fps)/p.Fps;
            if(Abs(shift)<.001||Abs(shift)>.4)continue;
            var a=clips[i-1];var b=clips[i];
            if(a.End+shift>a.Media.Duration||b.Start+shift<0||a.Length+shift<.1||b.Length-shift<.1)continue;
            clips[i-1]=a with{End=a.End+shift};clips[i]=b with{Start=b.Start+shift};
            bool valid=true;
            for(int j=Max(1,i-1);j<=Min(clips.Length-1,i+1);j++)
                if(Abs(Engine.Fade(clips,j,p.Fps)-Engine.Fade(p.Clips,j,p.Fps))>.001)valid=false;
            if(!valid){clips[i-1]=a;clips[i]=b;continue;}
            count++;
        }
        var result=p with{Clips=clips};
        Check(count>0&&Abs(Engine.Length(result)-Engine.Length(p))<.001,"Kein verschiebbarer Schnitt. Bereits passend oder zu wenig Material vor und nach dem Schnitt.");
        return result;
    }
    internal static Project Channel(Project p,string title,string channel){
        double d=Engine.Length(p);Check(d>=1,"Für Intro und Outro mindestens eine Sekunde laden.");
        double span=Min(3,d/2);
        return Add(p,ArtStudio.Create(43,0,span) with{Value=title},ArtStudio.Create(44,d-span,span) with{Value=channel});
    }
}
public partial class Editor {
    internal record Scan19(List<Range19> Hits,List<Range19> Idle,List<Range19> Black,List<Range19> Peaks);
    internal static async Task<Scan19> Analyze19(Project p,Action<string> info,CancellationToken ct){
        List<Range19> hits=[],idle=[],black=[],peaks=[];var times=CutPlanner.Times(p);
        for(int i=0;i<times.Length;i++){
            var c=p.Clips[i];info($"Bildbewegung und Originalton   ·   {i+1} / {times.Length}");
            var tone=c.Media.Audio?await Measure(c,true,ct):[];
            int n=0;double start=times[i],end=start+c.Length;
            var move=new List<double>();var dark=new List<bool>();
            using var pipe=new Pipe(["-nostdin","-v","error",..Engine.Input(c),"-an","-vf","fps=4,scale=64:36:flags=area,format=gray","-f","rawvideo","pipe:1"],ct);
            byte[] cur=new byte[2304],last=new byte[2304];
            while(await pipe.Stream.ReadAtLeastAsync(cur,cur.Length,false,ct)==cur.Length){
                int sum=0,light=0;for(int k=0;k<cur.Length;k++){sum+=Abs(cur[k]-last[k]);if(cur[k]>22)light++;}
                move.Add(n==0?0:sum/2304d);dark.Add(light<32||c.Dark);
                n++;(last,cur)=(cur,last);
            }
            await pipe.Process.WaitForExitAsync(ct);
            CheckExit19(pipe.Process.ExitCode);
            void Runs(Func<int,bool> match,int min,string label,List<Range19> to){
                int a=-1;
                for(int j=0;j<=n;j++){
                    if(j<n&&match(j)){if(a<0)a=j;continue;}
                    if(a>=0&&j-a>=min)to.Add(new(start+a/4d,Min(end,start+j/4d),label+"   ·   V1-"+(i+1)));
                    a=-1;
                }
            }
            Runs(j=>dark[j],1,"Schwarzbild",black);
            Runs(j=>dark[j]||move[j]<1.1&&tone.ElementAtOrDefault(j)<850,10,"Standbild oder Ladepause?",idle);
            for(int a=0;a<n;a+=24){
                int b=Min(n,a+24);if(b-a<2)continue;
                double action=0,sound=0;int visible=0;
                for(int j=a;j<b;j++){if(!dark[j]){action+=Min(45,move[j]);visible++;}sound+=tone.ElementAtOrDefault(j);}
                if(visible<(b-a)/2d)continue;
                action/=(b-a);sound/=b-a;
                hits.Add(new(start+a/4d,Min(start+b/4d,end),$"Bewegung {action:0.0}   ·   Ton {sound/327.68:0} %",action+Min(15,sound/400)));
            }
        }
        info("Pegel im Gesamtmix prüfen …");
        await Task.Run(async ()=>{
            using var mix=new LiveMix(p,0,Engine.Length(p));if(!mix.Available)return;
            var buf=new byte[3840];var pcm=new float[1920];long total=0;int n;double last=-2;
            while((n=await mix.Read(p,buf,ct,pcm))>0){
                double t=total/192000d;total+=n;
                for(int k=0;k<n/2;k++)if(Abs(pcm[k])>=1){
                    if(t-last>1)peaks.Add(new(t,t+.01,"Übersteuerung im Mix prüfen"));
                    last=t;break;
                }
            }
        },ct);
        return new(hits,idle,black,peaks);
    }
    static void CheckExit19(int code){if(code!=0)throw new IOException("Die Quelle konnte nicht vollständig gelesen werden.");}
    internal static async Task<(int bpm,double[] beats)> Rhythm19(Source src,double offset,double at,double duration,CancellationToken ct){
        using var pipe=new Pipe(["-nostdin","-v","error",..Engine.AudioSafe,"-ss",Engine.N(offset),"-t",Engine.N(Min(duration,180)),"-i",src.Path,"-vn","-map",$"0:a:{src.Stream22}","-ac","1","-ar","8000","-f","s16le","pipe:1"],ct);
        List<double> onset=[];byte[] data=new byte[160];double prev=0;
        while(await pipe.Stream.ReadAtLeastAsync(data,160,false,ct)==160){
            double e=0;for(int i=0;i<160;i+=2)e+=Abs((int)BitConverter.ToInt16(data,i));e=Log(1+e/80);
            onset.Add(Max(0,e-prev));prev=e;
        }
        await pipe.Process.WaitForExitAsync(ct);CheckExit19(pipe.Process.ExitCode);
        if(onset.Count<200||onset.Max()<.1)return(0,[]);
        double Corr(int n){double s=0;for(int j=n;j<onset.Count;j++)s+=onset[j]*onset[j-n];return s/Max(1,onset.Count-n);}
        int lag=Enumerable.Range(33,54).MaxBy(k=>Corr(k)+Corr(k*2)*.35);
        if(Corr(lag)<Corr(0)*.055)return(0,[]);
        double period=Enumerable.Range(-10,21).Select(k=>lag+k*.05).MaxBy(x=>{
            double score=0;for(int j=1;j<=16;j++)score+=Corr((int)Round(j*x))/Sqrt(j);return score;});
        double Phase(int k){double s=0;for(double j=k;j<onset.Count-1;j+=period)s+=onset[(int)Round(j)];return s;}
        int phase=Enumerable.Range(0,(int)Ceiling(period)).MaxBy(Phase);
        var beats=new List<double>();for(double t=phase/100d;t<duration&&beats.Count<30000;t+=period/100)beats.Add(at+t);
        return ((int)Round(6000d/period),beats.ToArray());
    }
}
