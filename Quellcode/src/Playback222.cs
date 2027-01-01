using System.Threading.Channels;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace Studio;
public static partial class Engine {
    // Only the interactive video preview opts in. Leave exports and audio input unchanged.
    internal static List<string> PreviewInput222(Clip clip,bool accelerated){
        var input=Input(clip);
        if(!UseGpu25&&(Route251==null||Route251.Soft(clip.Media.Codec))){
            int index=input.FindIndex(s=>s is "hevc_cuvid" or "h264_cuvid");
            if(index>0)input.RemoveRange(index-1,2);
        }
        if(UseGpu25&&accelerated&&clip.Media.Codec=="av1")
            input.InsertRange(0,["-hwaccel","d3d11va","-c:v","av1"]);
        return input;
    }
}
public partial class Editor {
    static NAudio.Wave.IWavePlayer? OpenPreviewSound222(NAudio.Wave.IWaveProvider sound){
        // Use the shared endpoint and leave Windows device levels untouched.
        for(int i=0;i<2;i++){
            NAudio.Wave.IWavePlayer? player=null;
            try{
                player=i==0?new NAudio.Wave.WasapiOut(NAudio.CoreAudioApi.AudioClientShareMode.Shared,true,65):
                    new NAudio.Wave.WaveOutEvent{DesiredLatency=75,NumberOfBuffers=3};
                player.Init(sound);
                return player;
            }catch(Exception){player?.Dispose();}
        }
        return null;
    }
    // A private high-resolution wait avoids changing Windows' system-wide timer settings.
    sealed class PreviewClock222:WaitHandle {
        [DllImport("kernel32.dll",EntryPoint="CreateWaitableTimerExW",ExactSpelling=true)]
        static extern SafeWaitHandle NewTimer(IntPtr attributes,IntPtr name,uint flags,uint access);
        [DllImport("kernel32.dll",EntryPoint="SetWaitableTimer",ExactSpelling=true)]
        static extern bool Arm(SafeWaitHandle timer,ref long time,int period,IntPtr callback,IntPtr context,bool resume);
        public PreviewClock222()=>SafeWaitHandle=NewTimer(IntPtr.Zero,IntPtr.Zero,2,0x100002);
        public bool Wait(double seconds){
            long ticks=-(long)(seconds*TimeSpan.TicksPerSecond);
            return !SafeWaitHandle.IsInvalid&&Arm(SafeWaitHandle,ref ticks,0,IntPtr.Zero,IntPtr.Zero,false)&&WaitOne(80);
        }
    }
    // Each array belongs either to the decoder, the ready list or the UI consumer.
    // The consumer releases a frame only after WritePixels has finished.
    sealed class PreviewBuffer222:IAsyncDisposable {
        readonly CancellationTokenSource stop;
        readonly Channel<byte[]> available,ready;
        readonly TaskCompletionSource primed=new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly Task reader;
        byte[]? displayed;
        public bool Buffered271=>ready.Reader.TryPeek(out _);
        public bool Accelerated {get;private set;}
        public PreviewBuffer222(string[] args,int bytes,CancellationToken cancel){
            stop=CancellationTokenSource.CreateLinkedTokenSource(cancel);
            int count=Math.Clamp(Engine.QueueMB251*1024*1024/bytes,2,8);
            ready=System.Threading.Channels.Channel.CreateBounded<byte[]>(count);available=System.Threading.Channels.Channel.CreateBounded<byte[]>(count);
            for(int i=0;i<count;i++)available.Writer.TryWrite(GC.AllocateUninitializedArray<byte>(bytes));
            reader=Task.Run(()=>Read(args,Math.Min(args.Contains("-filter_complex")?7:4,count)));
        }
        static string[] Standard(string[] args){
            var plain=new List<string>();
            for(int i=0;i<args.Length;i++){
                if(args[i]=="-hwaccel"&&i+3<args.Length&&args[i+2]=="-c:v"&&args[i+3]=="av1"){i+=3;continue;}
                plain.Add(args[i]);
            }
            return plain.ToArray();
        }
        async Task Read(string[] args,int depth){
            var ct=stop.Token;
            try{
                for(int attempt=0;attempt<2;attempt++){
                    int frames=0;
                    Accelerated=attempt==0&&args.Contains("-hwaccel");
                    using var pipe=new Pipe(Accelerated?args:Standard(args),ct);
                    while(true){
                        var b=await available.Reader.ReadAsync(ct);
                        // Process pipes on Windows are synchronous. One blocking read loop on this
                        // producer avoids a thread-pool handoff for each pipe fragment. Cancellation kills the writer.
                        int n=pipe.Stream.ReadAtLeast(b,b.Length,false);
                        if(n!=b.Length){available.Writer.TryWrite(b);break;}
                        await ready.Writer.WriteAsync(b,ct);
                        if(++frames>=depth)primed.TrySetResult();
                    }
                    await pipe.Process.WaitForExitAsync(ct);
                    ct.ThrowIfCancellationRequested();
                    if(frames==0&&Accelerated)continue;
                    if(frames==0||pipe.Process.ExitCode!=0)
                        throw new IOException("Videovorschau konnte nicht gelesen werden. "+await pipe.Errors);
                    break;
                }
                ready.Writer.TryComplete();
            }catch(Exception e){ready.Writer.TryComplete(e);}
            finally{primed.TrySetResult();}
        }
        public async ValueTask<byte[]?> Next(CancellationToken ct){
            if(displayed!=null){available.Writer.TryWrite(displayed);displayed=null;}
            await primed.Task.WaitAsync(ct);
            if(!await ready.Reader.WaitToReadAsync(ct))return null;
            return displayed=await ready.Reader.ReadAsync(ct);
        }
        public async ValueTask DisposeAsync(){
            stop.Cancel();await reader;stop.Dispose();
        }
    }
}
