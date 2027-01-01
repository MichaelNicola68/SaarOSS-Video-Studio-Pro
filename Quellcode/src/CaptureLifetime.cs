using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using System.Diagnostics;
namespace Studio;

// Clip the lifetime of a capture worker to the editor even if the UI crashes.
// Each job owns exactly one child started for the current foreground action.
internal static class CaptureLifetime
{
    [StructLayout(LayoutKind.Sequential)]
    struct Limits{
        internal long PerProcess,PerJob;
        internal uint Flags;
        internal nuint MinWorkingSet,MaxWorkingSet;
        internal uint MaxChildren;
        internal nuint Affinity;
        internal uint Priority,Schedule;
        internal ulong ReadOps,WriteOps,OtherOps,ReadBytes,WriteBytes,OtherBytes;
        internal nuint ProcessBytes,JobBytes,PeakProcessBytes,PeakJobBytes;
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateJobObject(nint attrs,string? name);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetInformationJobObject(SafeFileHandle h,int type,ref Limits info,uint size);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool AssignProcessToJobObject(SafeFileHandle h,SafeProcessHandle process);
    internal static SafeFileHandle? Attach(Process worker){
        var job=CreateJobObject(0,null);
        var limits=new Limits{Flags=0x2000};
        try{
            if(!job.IsInvalid&&SetInformationJobObject(job,9,ref limits,(uint)Marshal.SizeOf<Limits>())&&AssignProcessToJobObject(job,worker.SafeHandle))return job;
        }catch(InvalidOperationException){}
        // A host may already manage the process in a non-nestable job.
        // The live pipe is always drained and the child is also stopped explicitly.
        job.Dispose();return null;
    }
}
