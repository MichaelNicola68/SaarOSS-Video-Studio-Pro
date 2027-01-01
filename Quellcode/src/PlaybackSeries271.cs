namespace Studio;
public partial class Editor {
    // At most two decoder groups are alive. Prime the next one before the current group
    // reaches its final transition so that the same audio mixer and clock can keep running.
    sealed class PlaybackSeries271:IAsyncDisposable {
        readonly Project? sequence;
        readonly int edge,bytes;
        readonly CancellationToken ct;
        readonly bool planar;
        readonly double origin;
        Engine.RunPreview? current,pending;
        PreviewBuffer222 decoder;
        PreviewBuffer222? warm;
        int local;
        public bool Accelerated=>decoder.Accelerated;
        public bool Buffered271=>decoder.Buffered271;
        public double Time {get;private set;}
        public int Last=>current?.Last??0;
        public PlaybackSeries271(Project? sequence,Engine.RunPreview? first,int edge,string[] args,int bytes,bool planar,CancellationToken ct){
            this.sequence=sequence;this.edge=edge;this.bytes=bytes;this.planar=planar;this.ct=ct;
            current=first;origin=first?.Start??0;
            decoder=new PreviewBuffer222(Pack(args),bytes,ct);
        }
        string[] Pack(string[] args){
            if(planar){
                int graph=Array.FindIndex(args,a=>a is "-vf" or "-filter_complex")+1;
                if(graph==0||!args[graph].EndsWith("format=bgra",StringComparison.Ordinal)&&!args[graph].EndsWith("format=bgra[out]",StringComparison.Ordinal))
                    throw new IOException("Unerwartetes Bildformat in der Vorschau.");
                args[graph]=args[graph].Replace("format=bgra","format=yuv420p");
            }
            return args;
        }
        public async ValueTask<byte[]?> Next(CancellationToken token){
            while(true){
                var frame=await decoder.Next(token);
                token.ThrowIfCancellationRequested();
                if(current!=null&&sequence!=null&&current.Last+1<sequence.Clips.Length&&warm==null&&
                    (frame==null||current.Start+local/30d+2.2>=current.Stop)){
                    pending=Engine.StreamPreview(sequence,current.Stop,edge,true);
                    if(pending.Last<=current.Last||pending.Width!=current.Width||pending.Height!=current.Height||pending.Phases.Length>0)
                        throw new IOException("Die nächste Vorschaugruppe konnte nicht vorbereitet werden.");
                    warm=new PreviewBuffer222(Pack(pending.Video),bytes,ct);
                }
                if(frame!=null){
                    Time=(current?.Start??0)-origin+local++/30d;
                    return frame;
                }
                if(warm==null)return null;
                await decoder.DisposeAsync();
                current=pending;decoder=warm;pending=null;warm=null;local=0;
            }
        }
        public async ValueTask DisposeAsync(){
            try{await decoder.DisposeAsync();}
            finally{if(warm!=null)await warm.DisposeAsync();}
        }
    }
}
