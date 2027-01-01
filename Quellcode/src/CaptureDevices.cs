using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using NAudio.CoreAudioApi;
namespace Studio;

internal record FrameBox(int X,int Y,int Width,int Height){
    public FrameBox Even()=>this with{Width=Width&~1,Height=Height&~1};
    public FrameBox Center16x9(){
        int unit=Math.Min(Width/32,Height/18);
        return new(X+(Width-32*unit)/2,Y+(Height-18*unit)/2,32*unit,18*unit);
    }
    public string Size=>$"{Width} × {Height}";
    public bool Contains(FrameBox area)=>area.X>=X&&area.Y>=Y&&area.X+area.Width<=X+Width&&area.Y+area.Height<=Y+Height;
}
internal record CaptureSource(string Kind,string Name,FrameBox? Box=null,nint Handle=0,int Instance=0,PhoneLink? Phone=null,bool Rotate=false){
    public override string ToString()=>Kind=="Kamera"&&Instance>0?$"{Name} ({Instance+1})":Name;
    public string[] Input(int fps,bool pointer,string cameraSize){
        if(Phone!=null)return ["-threads","2","-probesize","32","-analyzeduration","1","-f","mjpeg","-framerate",fps.ToString(),"-i","pipe:0"];
        if(Kind=="Testkamera")return ["-re","-stream_loop","-1","-c:v","h264_cuvid","-i",Path.Combine(AppContext.BaseDirectory,"Beispiele",Instance==1?"Polarlicht.mp4":"Morgenrot.mp4")];
        if(Kind=="Kamera"){
            var input=new List<string>{"-f","dshow","-rtbufsize","192M","-video_device_number",Instance.ToString()};
            if(cameraSize.Length>0)input.AddRange(["-video_size",cameraSize]);
            input.AddRange(["-use_wallclock_as_timestamps","1","-i","video="+Name]);return input.ToArray();
        }
        if(Kind=="Test")return ["-re","-f","lavfi","-i",$"testsrc2=size={Box!.Width}x{Box.Height}:rate={fps}"];
        string[] grab=["-f","gdigrab","-draw_mouse",pointer?"1":"0","-framerate",fps.ToString(),"-use_wallclock_as_timestamps","1"];
        if(Kind=="Fenster"){
            if(!CaptureDevices.Matches(this))throw new IOException("Fenster nicht eindeutig, minimiert oder umbenannt. Bitte aktualisieren und neu wählen.");
            return [..grab,"-i","title="+Name];
        }
        var r=Box!.Even();
        if(r.Width<64||r.Height<64||r.Width>8192||r.Height>8192||!CaptureDevices.Monitors().Any(m=>m.Box!.Contains(r)))
            throw new IOException("Aufnahmebereich auf einem Monitor wählen, zwischen 64 und 8192 Pixel pro Seite.");
        return [..grab,"-offset_x",r.X.ToString(),"-offset_y",r.Y.ToString(),"-video_size",$"{r.Width}x{r.Height}","-i","desktop"];
    }
}
internal record SoundDevice(string Id,string Name,bool Loop,bool TestSilence=false){
    public override string ToString()=>Name;
}
internal record CaptureSetup(CaptureSource[] Videos,SoundDevice[] Sound,int Fps,bool Pointer,string CameraSize);
internal static class CaptureDevices
{
    [StructLayout(LayoutKind.Sequential)]struct Rect{public int Left,Top,Right,Bottom;}
    delegate bool DisplayProc(nint m,nint dc,ref Rect rect,nint extra);
    delegate bool WindowProc(nint h,nint arg);
    [DllImport("user32.dll")]static extern bool EnumDisplayMonitors(nint h,nint r,DisplayProc callback,nint extra);
    [DllImport("user32.dll")]static extern bool EnumWindows(WindowProc callback,nint arg);
    [DllImport("user32.dll")]static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")]static extern bool IsIconic(nint window);
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(nint window,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(nint window,StringBuilder title,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern nint FindWindow(string? cls,string name);
    [DllImport("user32.dll")]static extern bool GetClientRect(nint h,out Rect r);
    [DllImport("user32.dll")]static extern nint SetThreadDpiAwarenessContext(nint context);
    internal static CaptureSource[] Monitors(){
        var list=new List<CaptureSource>();
        var old=SetThreadDpiAwarenessContext(-4);
        try{
            EnumDisplayMonitors(0,0,(nint m,nint dc,ref Rect r,nint arg)=>{
                var box=new FrameBox(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);
                list.Add(new("Monitor",$"Monitor {list.Count+1}   ·   {box.Size}",box,m));return true;
            },0);
        }finally{if(old!=0)SetThreadDpiAwarenessContext(old);}
        return list.ToArray();
    }
    static string WindowName(nint h){
        var b=new StringBuilder(1024);
        return GetWindowText(h,b,b.Capacity)>0?b.ToString():"";
    }
    internal static bool Matches(CaptureSource s)=>IsWindowVisible(s.Handle)&&!IsIconic(s.Handle)&&WindowName(s.Handle)==s.Name&&FindWindow(null,s.Name)==s.Handle;
    internal static CaptureSource[] Windows(){
        List<CaptureSource> windows=[];
        EnumWindows((h,arg)=>{
            if(!IsWindowVisible(h)||IsIconic(h))return true;
            GetWindowThreadProcessId(h,out var pid);if(pid==Environment.ProcessId)return true;
            var text=WindowName(h);
            if(!string.IsNullOrWhiteSpace(text)&&GetClientRect(h,out var r)&&r.Right>=64&&r.Bottom>=64)
                windows.Add(new("Fenster",text,new(0,0,r.Right,r.Bottom),h));
            return true;
        },0);
        return windows.GroupBy(w=>w.Name,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1).Select(g=>g.First()).OrderBy(w=>w.Name).ToArray();
    }
    internal static string[] CameraNames(string log)=>Regex.Matches(log,@"(?m)^\[dshow [^\]]*\]\s+""(.+)""\s+\(video\)\s*$").Select(m=>m.Groups[1].Value).ToArray();
    internal static async Task<CaptureSource[]> Cameras(){
        var psi=new ProcessStartInfo(Engine.Tool("ffmpeg")){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,
            ArgumentList={"-hide_banner","-nostdin","-list_devices","true","-f","dshow","-i","dummy"}};
        using var proc=Process.Start(psi)!;
        var errors=proc.StandardError.ReadToEndAsync();
        try{await proc.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(8)).ConfigureAwait(false);}
        catch{try{proc.Kill();}catch{}throw new IOException("Die Kamerasuche hat zu lange gedauert.");}
        string[] devices=CameraNames(await errors.ConfigureAwait(false));
        return devices.Select((name,i)=>new CaptureSource("Kamera",name,Instance:devices.Take(i).Count(x=>x==name))).ToArray();
    }
    internal static SoundDevice[] Audio(bool loop){
        var data=loop?DataFlow.Render:DataFlow.Capture;
        using var access=new MMDeviceEnumerator();
        string? primary=null;
        try{using var d=access.GetDefaultAudioEndpoint(data,Role.Multimedia);primary=d.ID;}catch{}
        List<SoundDevice> all=[];
        foreach(var device in access.EnumerateAudioEndPoints(data,DeviceState.Active)){
            using(device)all.Add(new(device.ID,(device.ID==primary?"Standard  ·  ":"")+device.FriendlyName,loop));
        }
        return all.OrderBy(a=>a.Id==primary?0:1).ToArray();
    }
}
