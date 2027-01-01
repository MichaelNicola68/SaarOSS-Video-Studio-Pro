using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Diagnostics;
namespace Studio;
internal sealed record Adapter251(string Name,string Vendor,long Vram);
internal sealed record Computer251(string Processor,int Cores,int Threads,double Memory,Adapter251[] Cards,string Screen){
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct AdapterInfo{
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Name;
        public uint Vendor,Device,SubSys,Revision;
        public ulong Vram,SystemRam,Shared;
        public long Luid;
        public uint Flags;
    }
    [DllImport("dxgi.dll")]static extern int CreateDXGIFactory1(ref Guid guid,out IntPtr factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int Next(IntPtr self,uint idx,out IntPtr card);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate int Describe(IntPtr self,out AdapterInfo info);
    static T Method<T>(IntPtr obj,int slot) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),slot*IntPtr.Size));
    static Adapter251[] Adapters(){
        var cards=new List<Adapter251>();
        try{
            Guid id=new("770aae78-f26f-4dba-a829-253c83d1b387");
            if(CreateDXGIFactory1(ref id,out var factory)!=0)return [];
            try{
                var next=Method<Next>(factory,12);
                for(uint i=0;i<32&&next(factory,i,out var gpu)==0;i++){
                    try{
                        if(Method<Describe>(gpu,10)(gpu,out var item)==0&&(item.Flags&2)==0)
                            cards.Add(new(item.Name,item.Vendor switch{0x10de=>"NVIDIA",0x8086=>"Intel",0x1002=>"AMD",_=>"Andere"},(long)item.Vram));
                    }finally{Marshal.Release(gpu);}
                }
            }finally{Marshal.Release(factory);}
        }catch{}
        return cards.ToArray();
    }
    [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx([In,Out]byte[] status);
    [DllImport("kernel32.dll")]static extern bool GetLogicalProcessorInformationEx(int rel,[Out]byte[]? buf,ref uint bytes);
    [DllImport("kernel32.dll")]internal static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool EnumDisplaySettingsW(string? device,int mode,[In,Out]byte[] data);
    internal static (double total,double used) Ram(){
        var m=new byte[64];m[0]=64;
        if(!GlobalMemoryStatusEx(m))return (0,0);
        double total=BitConverter.ToUInt64(m,8)/1073741824d;
        return (total,total-BitConverter.ToUInt64(m,16)/1073741824d);
    }
    internal static Computer251 Read(){
        int cores=0;string cpu="Prozessor",screen="Keine Monitordaten";
        try{cpu=(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString",null) as string)?.Trim()??cpu;}catch{}
        try{
            uint n=0;GetLogicalProcessorInformationEx(0,null,ref n);
            if(n>0&&n<1_000_000){
                byte[] info=new byte[n];
                if(GetLogicalProcessorInformationEx(0,info,ref n))
                    for(int i=0;i+8<=n;){int len=BitConverter.ToInt32(info,i+4);if(len<8)break;cores++;i+=len;}
            }
        }catch{}
        var dm=new byte[220];dm[68]=220;
        if(EnumDisplaySettingsW(null,-1,dm))screen=$"{BitConverter.ToUInt32(dm,172)} × {BitConverter.ToUInt32(dm,176)}   ·   {BitConverter.ToUInt32(dm,184)} Hz";
        return new(cpu,cores,Environment.ProcessorCount,Ram().total,Adapters(),screen);
    }
    internal int AutoLimit=>Memory<8||Threads<=4?720:Memory<16||Threads<=8||Cards.All(x=>x.Vram<3L*1024*1024*1024)?1280:1920;
    internal int Limit(int profile,int manual)=>profile switch{1=>2560,2=>1280,3=>720,4=>manual,_=>AutoLimit};
    internal int Budget(int profile)=>Math.Min(Memory<8?16:Memory<16?32:64,profile switch{1=>64,2=>32,3=>16,_=>Memory>=24?48:32});
    internal static async Task<double> WriteTest(string cache,CancellationToken cancel){
        if(Options25.Free(cache)<200_000_000)return 0;
        var path=Path.Combine(cache,Guid.NewGuid().ToString("N")+".bench");
        byte[] chunk=new byte[1024*1024];Random.Shared.NextBytes(chunk);
        using var s=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous|FileOptions.WriteThrough|FileOptions.DeleteOnClose);
        var t=Stopwatch.StartNew();
        for(int i=0;i<16;i++)await s.WriteAsync(chunk,cancel);
        s.Flush(true);
        return 16*1.048576/Math.Max(.001,t.Elapsed.TotalSeconds);
    }
}
internal sealed class Load251:IDisposable{
    long idle,sum;
    IntPtr query,counter,nv;
    bool nvActive;
    [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlInit_v2();
    [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr dev);
    [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlDeviceGetUtilizationRates(IntPtr dev,out ulong rates);
    [DllImport("nvml.dll"),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int nvmlShutdown();
    [DllImport("pdh.dll")]static extern uint PdhOpenQueryW(IntPtr source,IntPtr user,out IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)]static extern uint PdhAddEnglishCounterW(IntPtr query,string path,IntPtr user,out IntPtr counter);
    [DllImport("pdh.dll")]static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]static extern uint PdhCloseQuery(IntPtr query);
    [DllImport("pdh.dll")]static extern uint PdhGetFormattedCounterArrayW(IntPtr counter,uint flags,ref uint size,ref uint n,IntPtr items);
    internal Load251(){
        try{
            if(nvmlInit_v2()==0){
                nvActive=true;
                if(nvmlDeviceGetHandleByIndex_v2(0,out nv)==0&&nv!=IntPtr.Zero&&nvmlDeviceGetUtilizationRates(nv,out _)==0)return;
            }
        }catch{}
        try{
            if(PdhOpenQueryW(IntPtr.Zero,IntPtr.Zero,out query)==0&&PdhAddEnglishCounterW(query,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out counter)==0)PdhCollectQueryData(query);
        }catch{}
    }
    string Gpu(){
        if(nv!=IntPtr.Zero&&nvmlDeviceGetUtilizationRates(nv,out var rates)==0&&(uint)rates<=100)return $"{(uint)rates} %";
        if(counter==IntPtr.Zero||PdhCollectQueryData(query)!=0)return "–";
        uint size=0,count=0;
        PdhGetFormattedCounterArrayW(counter,0x200,ref size,ref count,IntPtr.Zero);
        if(size is 0 or >8388608)return "–";
        IntPtr buf=Marshal.AllocHGlobal((int)size);
        try{
            if(PdhGetFormattedCounterArrayW(counter,0x200,ref size,ref count,buf)!=0||count>size/24)return "–";
            var totals=new Dictionary<string,double>();
            for(int i=0;i<count;i++){
                var item=buf+i*24;
                if(Marshal.ReadInt32(item,8) is not (0 or 1))continue;
                string name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(item))??"";
                int pos=name.IndexOf("luid_",StringComparison.OrdinalIgnoreCase);if(pos<0)continue;
                double usage=BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item,16));
                if(double.IsFinite(usage))totals[name[pos..]]=totals.GetValueOrDefault(name[pos..])+usage;
            }
            return totals.Count==0?"–":$"{Math.Clamp(totals.Values.Max(),0,100):0} %";
        }finally{Marshal.FreeHGlobal(buf);}
    }
    internal string Read(){
        string cpu="–",gpu="–";
        if(Computer251.GetSystemTimes(out long a,out long b,out long c)){
            if(sum>0&&b+c>sum)cpu=$"{Math.Clamp(100d*(1-(a-idle)/(double)(b+c-sum)),0,100):0} %";
            idle=a;sum=b+c;
        }
        try{gpu=Gpu();}catch{}
        var (total,used)=Computer251.Ram();
        return $"CPU  {cpu}     ·     GPU  {gpu}     ·     RAM  {used:0.0} / {total:0.0} GB";
    }
    public void Dispose(){if(nvActive){nvActive=false;nv=IntPtr.Zero;try{nvmlShutdown();}catch{}}if(query!=IntPtr.Zero)PdhCloseQuery(query);query=counter=IntPtr.Zero;}
}
