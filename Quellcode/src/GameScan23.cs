using static System.Math;
using System.Numerics;
namespace Studio;

internal enum GameKind23 { Load, Menu, Respawn, Idle, Repeat, Action, Travel }
internal record Scene23(GameKind23 Kind,Gap Gap,double Score,bool Blocked=false) {
    internal double[] Focus27 {get;init;}=[];
    internal int Points27=>(int)Clamp(Round(Score*100/56),1,100);
    internal int Color27=>Blocked?3:Highlight?1:Kind is GameKind23.Load or GameKind23.Menu?0:2;
    public bool Highlight=>Kind==GameKind23.Action;
    public string Name=>Kind switch{
        GameKind23.Load=>"Ladebild",GameKind23.Menu=>"Menü / Inventar",GameKind23.Respawn=>"Wiederbelebung / Warten",
        GameKind23.Travel=>"Möglicher Laufweg",GameKind23.Repeat=>"Wiederholung",GameKind23.Action=>"Action-Highlight",_=>"Spielpause"
    };
    public string Reason=>Kind switch{
        GameKind23.Load=>"Überwiegend dunkles, ruhiges Bild",
        GameKind23.Menu=>"Ruhige Bildbereiche mit vielen festen Kanten",
        GameKind23.Respawn=>"Ruhiger Abschnitt mit Rot- oder Grauschleier nach Bewegung",
        GameKind23.Travel=>"Gleichmäßige Bewegung über längere Zeit, eventuell auch eine Kamerafahrt",GameKind23.Repeat=>"Eine sehr ähnliche Bildfolge kam zuvor im Clip vor",
        GameKind23.Action=>"Starke Bewegung über mehrere Bilder",_=>"Länger kaum Bewegung im Spiel"
    };
}
internal readonly record struct Sample23(double Motion,double Light,double Dark,double Edges,double Red,double Gray,ulong Hash,double Center=.5);
internal record GameReport23(Scene23[] Scenes,int Skipped,int Protected,int Hidden);
internal static class GameScan23 {
    internal const int W=96,H=54;
    internal static Sample23 Inspect(byte[] rgb,byte[] last,byte[] current,bool first){
        long sum=0,diff=0,weight=0,moment=0;int dark=0,edge=0,red=0,gray=0,changed=0;
        for(int i=0;i<current.Length;i++){
            int r=rgb[i*3],g=rgb[i*3+1],b=rgb[i*3+2],v=(r*54+g*183+b*19)>>8;
            current[i]=(byte)v;sum+=v;
            if(v<34)dark++;
            if(r>58&&r>g*1.6&&r>b*1.5)red++;
            if(Max(r,Max(g,b))-Min(r,Min(g,b))<14)gray++;
            int delta=Abs(v-last[i]);diff+=delta;
            if(delta>=17)changed++;
            // Ignore the outer HUD, attenuate very bright flashes.
            int x=i%W,y=i/W;
            if(!first&&x>=6&&x<W-6&&y>=6&&y<H-10&&delta>18){
                int w=Min(90,delta-18);weight+=w;moment+=w*x;
            }
            if(i%W!=0&&Abs(v-current[i-1])>32||i>=W&&Abs(v-current[i-W])>32)edge++;
        }
        ulong hash=0;
        for(int y=0;y<8;y++)for(int x=0;x<8;x++){
            int p=(y*6+5)*W+x*11+3;
            if(current[p]+current[p+1]>current[p+6]+current[p+7])hash|=1UL<<(y*8+x);
        }
        double n=current.Length;
        return new(first?0:(diff+changed*22)/n,sum/n,dark/n,edge/n,red/n,gray/n,hash,weight<500?.5:(moment/(double)weight+.5)/W);
    }
    internal static List<Scene23> Detect(Project project,int index,double at,List<Sample23> s,int seconds,CancellationToken ct,int profile=0){
        var tuning=Game27.Profiles[Clamp(profile,0,Game27.Profiles.Length-1)];
        var c=project.Clips[index];int n=s.Count;
        var list=new List<Scene23>();if(n<5)return list;
        var occupied=new bool[n];
        double head=Max(.5,Engine.Fade(project.Clips,index,project.Fps)/.45+.12);
        double tail=index+1<project.Clips.Length?Max(.5,Engine.Fade(project.Clips,index+1,project.Fps)/.45+.12):.5;
        void Add(GameKind23 kind,int a,int b,double score){
            a=Max(a,0);b=Min(b,n);
            bool highlight=kind==GameKind23.Action;
            double lo=Max(a*.5,highlight?0:head),hi=Min(b*.5,c.Length-(highlight?0:tail));
            if(hi-lo<1||a>=b)return;
            var gap=new Gap(index,c.Start+lo,c.Start+hi,at+lo,false);
            var blocked=!highlight&&CutPlanner.Protected(project,at+lo-.05,at+hi+.05);
            list.Add(new(kind,gap,score,blocked){Focus27=highlight?s.GetRange(a,b-a).Select(f=>f.Center).ToArray():[]});
            for(int j=Max(0,a-1);j<Min(n,b+1);j++)occupied[j]=true;
        }
        // Classify sustained low-motion intervals. Isolated fades and single flashes never qualify.
        int minimum=Max(4,seconds*2);
        for(int i=1;i<n;){
            ct.ThrowIfCancellationRequested();
            bool Calm(int j)=>s[j].Motion<tuning.Still||s[j].Dark>.91&&s[j].Motion<7;
            if(!Calm(i)){i++;continue;}
            int a=i-1;
            double dark=0,red=0,gray=0,edges=0,mean=0;
            while(i<n&&Calm(i)){
                var f=s[i++];dark+=f.Dark;red+=f.Red;gray+=f.Gray;edges+=f.Edges;mean+=f.Light;
            }
            int len=i-a-1;
            if(len+1<minimum)continue;
            bool prior=false;
            for(int k=Max(1,a-7);k<=a;k++)if(s[k].Motion>14)prior=true;
            var type=dark/len>.88&&mean/len<31?GameKind23.Load:
                prior&&(red/len>.22||gray/len>.84&&mean/len>35)?GameKind23.Respawn:
                edges/len>tuning.Menu?GameKind23.Menu:GameKind23.Idle;
            Add(type,a+1,i-1,len);
        }
        // Require six consecutive matching samples in a moving sequence, not a single similar frame.
        var seen=new Dictionary<ulong,int>();
        bool Match(int i,int k)=>BitOperations.PopCount(s[i].Hash^s[k].Hash)<=7&&Abs(s[i].Light-s[k].Light)<6&&Abs(s[i].Motion-s[k].Motion)<10;
        for(int i=1;i+6<=n;i++){
            if(occupied[i]||s[i].Motion<5)continue;
            ulong key=s[i].Hash;
            if(!seen.TryGetValue(key,out int a)){seen[key]=i;continue;}
            if(i-a<7)continue;
            int k=0;
            while(i+k<n&&a+k<i&&!occupied[i+k]&&Match(i+k,a+k))k++;
            if(k>=6){Add(GameKind23.Repeat,i,i+k,k);i+=k-1;}
            else seen[key]=i;
        }
        // Constant, moderate motion. Leave bursts and very dark scenes alone.
        for(int i=1;i<n;){
            ct.ThrowIfCancellationRequested();
            bool Steady(int j)=>!occupied[j]&&s[j].Motion>=tuning.Still&&s[j].Motion<tuning.Action&&s[j].Dark<.8;
            if(!Steady(i)){i++;continue;}
            int a=i;double sum=0,square=0;
            while(i<n&&Steady(i)){
                double m=s[i++].Motion;sum+=m;square+=m*m;
            }
            int len=i-a;
            if(len>=2*Max(seconds,tuning.Walk)&&square*len<=sum*sum*1.065)
                Add(GameKind23.Travel,a+1,i-1,len);
        }
        var peaks=new List<(int Center,double Score)>();
        for(int i=3;i<n-3;i++){
            double score=0;int hits=0;
            for(int k=i-2;k<=i+2;k++){score+=Min(56,s[k].Motion);if(s[k].Motion>=tuning.Action*.77)hits++;}
            if(hits>=3&&score/5>tuning.Action&&!occupied[i])peaks.Add((i,score/5));
        }
        int count=0;
        foreach(var hit in peaks.OrderByDescending(x=>x.Score)){
            ct.ThrowIfCancellationRequested();int i=hit.Center;
            if(occupied[i])continue;
            int a=i,b=i+1;
            while(a>0&&i-a<6&&!occupied[a-1])a--;
            while(b<n&&b-i<=6&&!occupied[b])b++;
            if(b-a<5)continue;
            Add(GameKind23.Action,a,b,hit.Score);
            if(++count>=Min(360,Max(1,(int)Ceiling(c.Length/10))))break;
        }
        return list.OrderBy(x=>x.Gap.At).ToList();
    }
    static async Task<List<Sample23>> Read(Clip c,bool hw,Action<double> report,CancellationToken ct,Action<byte[]>? show){
        var result=new List<Sample23>();byte[] rgb=new byte[W*H*3],last=new byte[W*H],current=new byte[W*H];
        var input=Engine.PreviewInput222(c,hw);
        int cuvid=input.FindIndex(s=>s is "hevc_cuvid" or "h264_cuvid");
        if(cuvid>=1&&c.Media.Width>=1920&&c.Media.Height>=720){
            if(hw)input.InsertRange(cuvid+1,["-resize","768x432"]);
            else if(Engine.Route251?.Soft(c.Media.Codec)!=false)input.RemoveRange(cuvid-1,2);
        }
        long shown=-1000;
        using var pipe=new Editor.Pipe(["-v","error","-nostdin",..input,"-an","-sn","-map","0:v:0","-vf","fps=2,scale=96:54:flags=area,format=rgb24","-f","rawvideo","pipe:1"],ct);
        long prev=0;
        while(true){
            int n=await pipe.Stream.ReadAtLeastAsync(rgb,rgb.Length,false,ct).ConfigureAwait(false);
            if(n!=rgb.Length)break;
            result.Add(Inspect(rgb,last,current,result.Count==0));(last,current)=(current,last);
            long now=Environment.TickCount64;
            if(show!=null&&now-shown>=450){show((byte[])rgb.Clone());shown=now;}
            if(now-prev>=130){report(Min(c.Length,result.Count*.5));prev=now;}
        }
        await pipe.Process.WaitForExitAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if(pipe.Process.ExitCode!=0||result.Count==0)throw new IOException("Bildanalyse fehlgeschlagen. Prüfe den Clip in der Vorschau.");
        return result;
    }
    internal static async Task<GameReport23> Scan(Project p,int seconds,IProgress<(int Clip,double Position,double Fraction)>? progress,CancellationToken ct,IProgress<(int Clip,byte[] Rgb)>? live=null,int profile=0){
        double total=p.Clips.Sum(c=>c.Length),done=0;var times=CutPlanner.Times(p);
        int skipped=0,blocked=0,hidden=0;
        var edits=new List<Scene23>();var highlights=new List<Scene23>();
        for(int i=0;i<p.Clips.Length;i++){
            ct.ThrowIfCancellationRequested();
            var c=p.Clips[i];double reported=0;
            void Update(double t){reported=Max(reported,t);progress?.Report((i,reported,(done+reported)/total));}
            Update(0);
            if(c.Length<2.5||c.Dark)skipped++;
            else {
                List<Sample23> data;
                int index=i;
                Action<byte[]>? frame=live==null?null:rgb=>live.Report((index,rgb));
                try{data=await Read(c,true,Update,ct,frame).ConfigureAwait(false);}
                catch(IOException) when((c.Media.Codec is "av1" or "hevc" or "h264")&&!ct.IsCancellationRequested){data=await Read(c,false,Update,ct,frame).ConfigureAwait(false);}
                foreach(var scene in Detect(p,i,times[i],data,seconds,ct,profile)){
                    if(scene.Blocked)blocked++;
                    if(scene.Highlight)highlights.Add(scene);
                    else if(edits.Count<100)edits.Add(scene);
                    else hidden++;
                }
                if(highlights.Count>360){
                    hidden+=highlights.Count-360;highlights=highlights.OrderByDescending(h=>h.Score).Take(360).ToList();
                }
            }
            Update(c.Length);done+=c.Length;
        }
        return new(edits.Concat(highlights).OrderBy(x=>x.Gap.At).ToArray(),skipped,blocked,hidden);
    }
    internal static (Project Next,int Cuts,int Marks) Apply(Project original,IEnumerable<Scene23> selection){
        var selected=selection.OrderBy(g=>g.Gap.At).ToArray();
        var remove=selected.Where(x=>!x.Highlight&&!x.Blocked).Select(x=>x.Gap).ToArray();
        if(remove.Length>0&&(original.Rows is {LockAudio:true} or {LockVideo:true}||original.Lanes.Any(l=>l.Locked)))
            throw new IOException("Vor dem Kürzen gesperrte Spuren prüfen und entsperren.");
        var plan=CutPlanner.Make(original,new Request(),remove,false);
        if(plan.Cuts!=remove.Length||plan.Next.Clips.Length>5000)throw new IOException("Diese Auswahl würde geschützte Bereiche oder zu viele Clips erzeugen. Bitte weniger Stellen auswählen.");
        double Remap(double t){
            double shift=0;
            foreach(var r in remove){
                if(t<=r.At)break;
                shift+=Min(t-r.At,r.End-r.Start);
            }
            return Max(0,t-shift);
        }
        var notes=(original.Notes??[]).Select(m=>m with{At=Remap(m.At)}).ToList();
        int added=0;
        foreach(var h in selected.Where(x=>x.Highlight)){
            double t=Remap(h.Gap.At);
            if(notes.Any(m=>Abs(t-m.At)<.01&&m.Text==h.Name))continue;
            notes.Add(new(t,h.Name,1));added++;
        }
        if(notes.Count>2000)throw new IOException("Zu viele Markierungen. Bitte weniger Highlights auswählen.");
        var next=plan.Next with{Notes=notes.Count>0?notes.OrderBy(m=>m.At).ToArray():original.Notes};
        return (next,plan.Cuts,added);
    }
}
