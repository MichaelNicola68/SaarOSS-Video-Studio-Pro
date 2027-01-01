using System.Runtime.InteropServices;
namespace Studio;

public partial class Editor
{
    const int MasterBus=int.MinValue,MainBus=int.MinValue+1;
    static int ClipBus(int id)=>-id-1;
    readonly record struct Fader(int Percent,bool Muted=false,double Ramp=0,LevelPoint[]? Points=null);
    static Fader LevelOf(Project p,int bus){
        if(bus==MasterBus)return new(p.Master,p.MasterMuted);
        if(bus==MainBus)return new(p.MainGain,p.MainMuted);
        if(bus<0){
            var c=p.Clips[-bus-1];return new(c.Volume,c.Level?.Muted==true,c.Ramp,c.Level?.Points);
        }
        var l=p.Lanes[bus];return new(l.Gain,l.Level?.Muted==true,l.Ramp,l.Level?.Points);
    }
    static double Effective(Fader level,double offset,double t,double length){
        if(level.Muted)return 0;
        double ramp=Math.Min(level.Ramp,length/2);
        double fade=ramp>0?Math.Clamp(Math.Min(t,length-t)/ramp,0,1):1;
        return level.Percent*.0001*Engine.Curve(level.Points,offset+t)*fade;
    }
    // Read each source only while it overlaps the playback head. The buffered
    // output stays short so a fader changes the next audible blocks.
    sealed class LiveMix:IDisposable
    {
        const int Hz=48000;
        const int Chunk=960;
        static long Sample(double seconds)=>(long)Math.Round(seconds*Hz);
        sealed class Feed(int bus,string path,double offset,double length,double at,double fadeIn,double fadeOut,SoundProfile? fx,int track=0):IDisposable
        {
            public readonly int Bus=bus;
            public readonly long Start=Sample(at),End=Sample(at+length);
            public Pipe? Decoder;
            readonly byte[] raw=new byte[Chunk*8];
            bool finished;
            double previous=-1;
            public void StartReading(long time,long stop,CancellationToken cancel){
                if(Decoder!=null||finished)return;
                double from=Math.Max(0,time-Start)/(double)Hz;
                double len=(Math.Min(End,stop)-Math.Max(time,Start))/(double)Hz;
                if(len>0)Decoder=new Pipe(Engine.MonitorInput(path,offset+from,len,fx,track),cancel);
            }
            public async Task<float> Add(float[] sum,long time,int count,Fader level,CancellationToken cancel){
                if(finished||Decoder==null)return 0;
                long begin=Math.Max(Start,time);
                int n=(int)(Math.Min(time+count,End)-begin);
                if(n<=0)return 0;
                int bytes=await Decoder.Stream.ReadAtLeastAsync(raw.AsMemory(0,n*8),n*8,false,cancel);
                if(bytes<n*8){
                    await Decoder.Process.WaitForExitAsync(cancel);finished=true;
                    if(Decoder.Process.ExitCode!=0)throw new IOException(await Decoder.Errors);
                }
                int j=(int)(begin-time)*2;
                var floats=MemoryMarshal.Cast<byte,float>(raw.AsSpan(0,bytes));
                float peak=0;
                for(int i=0;i<bytes/8;i++){
                    double t=(begin-Start+i)/(double)Hz;
                    double target=Effective(level,offset,t,length);
                    if(fadeIn>0)target*=Math.Min(1,t/fadeIn);
                    if(fadeOut>0)target*=Math.Clamp((length-t)/fadeOut,0,1);
                    if(previous<0)previous=target;
                    previous+=Math.Clamp(target-previous,-.015,.015);
                    for(int ch=0;ch<2;ch++){
                        float value=floats[2*i+ch]*(float)previous;
                        if(!float.IsFinite(value))value=0;
                        peak=Math.Max(peak,Math.Abs(value));sum[j++]+=value;
                    }
                }
                return peak;
            }
            public void Dispose(){Decoder?.Dispose();Decoder=null;finished=true;}
        }
        readonly List<Feed> queued=[],active=[];
        readonly float[] sum=new float[Chunk*2],primary=new float[Chunk*2];
        readonly long stop;
        long cursor;
        int next;
        double reduction=1,masterValue=-1,mainValue=-1;
        public bool Available=>queued.Count!=0;
        public readonly Dictionary<int,float> Peaks=[];
        public LiveMix(Project p,double from,double to){
            cursor=Sample(from);stop=Sample(to);
            double at=0;
            void Register(Feed f){if(f.End>cursor&&f.Start<stop)queued.Add(f);}
            for(int i=0;i<p.Clips.Length;i++){
                var c=p.Clips[i];double fade=Engine.Fade(p.Clips,i,p.Fps);
                at-=fade;
                double length=Math.Round(c.Length*p.Fps)/p.Fps;
                if(c.Media.Audio&&!c.Detached)Register(new(ClipBus(i),c.Media.Path,c.Start,length,at,fade,i+1<p.Clips.Length?Engine.Fade(p.Clips,i+1,p.Fps):0,c.Level?.Fx));
                at+=length;
            }
            for(int i=0;i<p.Lanes.Length;i++){
                var l=p.Lanes[i];
                if(Engine.HasSound(l)&&!l.Hidden)Register(new(i,l.Value,l.Offset,Math.Min(l.Duration,at-l.At),l.At,0,0,l.Level?.Fx,l.Input!.Stream22));
            }
            queued.Sort((x,y)=>x.Start.CompareTo(y.Start));
        }
        void Peak(int bus,float value)=>Peaks[bus]=Math.Max(value,Peaks.GetValueOrDefault(bus));
        public async Task<int> Read(Project p,byte[] buffer,CancellationToken cancel,float[]? rawMix=null){
            cancel.ThrowIfCancellationRequested();
            int n=(int)Math.Min(Math.Min(Chunk,buffer.Length/4),stop-cursor);
            if(n<=0)return 0;
            while(next<queued.Count&&queued[next].Start<cursor+Hz/3){
                var f=queued[next++];active.Add(f);f.StartReading(cursor,stop,cancel);
            }
            Array.Clear(primary);Array.Clear(sum);
            for(int i=active.Count-1;i>=0;i--){
                var f=active[i];
                if(f.End<=cursor){active.RemoveAt(i);f.Dispose();continue;}
                if(f.Start>=cursor+n)continue;
                Peak(f.Bus,await f.Add(f.Bus<0?primary:sum,cursor,n,LevelOf(p,f.Bus),cancel));
            }
            var output=MemoryMarshal.Cast<byte,short>(buffer.AsSpan());
            double master=Engine.Finish(p),main=p.MainMuted?0:p.MainGain/100d;
            if(mainValue<0){mainValue=main;masterValue=master;}
            float peak=0,v1=0;
            for(int i=0;i<n;i++){
                masterValue+=Math.Clamp(master-masterValue,-.01,.01);
                mainValue+=Math.Clamp(main-mainValue,-.01,.01);
                int j=i*2;
                double l=primary[j]*mainValue,r=primary[j+1]*mainValue;
                v1=Math.Max(v1,(float)Math.Max(Math.Abs(l),Math.Abs(r)));
                l=(l+sum[j])*masterValue;r=(r+sum[j+1])*masterValue;
                if(rawMix!=null){rawMix[j]=(float)l;rawMix[j+1]=(float)r;}
                double high=Math.Max(Math.Abs(l),Math.Abs(r));
                peak=Math.Max(peak,(float)high);
                reduction=Math.Min(Math.Min(1,reduction+1d/2400),.97/Math.Max(.000001,high));
                output[j]=(short)Math.Round(l*reduction*32767);output[j+1]=(short)Math.Round(r*reduction*32767);
            }
            Peak(MainBus,v1);Peak(MasterBus,peak);
            cursor+=n;return n*4;
        }
        public void Dispose(){foreach(var f in active)f.Dispose();}
    }
}
