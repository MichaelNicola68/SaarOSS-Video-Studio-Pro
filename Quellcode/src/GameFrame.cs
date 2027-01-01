namespace Studio;
public record Bookmark(double At,string Text,int Color);
public record RowStyle20(int Height,int Color){
    public bool Valid(int min)=>Height>=min&&Height<=180&&Color is >=0 and <=8;
}
public record TrackOptions(string Video="Video",string Audio="Ton",bool LockVideo=false,bool LockAudio=false,bool Hide=false,RowStyle20? VStyle=null,RowStyle20? AStyle=null);
public record GameFrame(bool Vertical,HudPart[] Parts,int? PreviousFocus=null,int PreviousFormat=0);
public record HudPart(string Label,double X,double Y,double W,double H,double U,double V,double Size){
    public (int x,int y,int w,int h,int left,int top,int width,int height) Box(int sw,int sh,int tw,int th){
        int Even(double n)=>Math.Max(2,2*(int)Math.Round(n/2));
        int w=Math.Min(sw/2*2,Even(W*sw)),h=Math.Min(sh/2*2,Even(H*sh));
        int x=Math.Clamp(2*(int)Math.Round(X*sw/2),0,(sw-w)/2*2),y=Math.Clamp(2*(int)Math.Round(Y*sh/2),0,(sh-h)/2*2);
        double factor=Math.Min(tw*Size/w,th*.94/h);
        int width=Even(w*factor),height=Even(h*factor);
        return (x,y,w,h,2*(int)Math.Round((tw-width)*U/2),2*(int)Math.Round((th-height)*V/2),width,height);
    }
}
public static partial class Engine {
    static bool UsesStudio(Project p)=>p.Rows!=null||p.Notes is {Length:>0}||p.Clips.Any(c=>c.Game!=null||c.Dark)||p.Lanes.Any(l=>l.Locked||l.Alias!="");
    static bool UsesRows20(Project p)=>p.Rows?.VStyle!=null||p.Rows?.AStyle!=null||p.Lanes.Any(l=>l.Row!=null);
    static bool Uses22(Project p)=>p.Clips.Any(c=>c.AudioId22.HasValue)||p.Lanes.Any(l=>l.Input?.Stream22>0||l.Follow22.HasValue);
    static bool Uses21(Project p)=>p.Clips.Any(c=>c.Grade!=null||c.Link!=null||c.Nested!=null)||p.Lanes.Any(l=>l.Link!=null||l.Compact||l.Pin);
    static void ValidateStudio(Project p){
        if(p.Clips.Any(c=>c.Media.Stream22!=0)||p.Lanes.Any(l=>l.Input?.Stream22 is <0 or >63||l.Kind!="Audio"&&(l.Follow22.HasValue||l.Input?.Stream22>0)))throw new IOException("Eingebettete Tonspur ungültig.");
        if(p.Clips.Any(c=>c.Link?.Length>32||c.Nested is {} child&&(!Local(child)||!child.EndsWith(".svs",StringComparison.OrdinalIgnoreCase)||child.Length>1024)||c.Grade?.Valid()==false)||p.Lanes.Any(l=>l.Link?.Length>32))throw new IOException("Ungültige Gruppe oder Farbwerte.");
        if(p.Rows?.VStyle?.Valid(54)==false||p.Rows?.AStyle?.Valid(30)==false||p.Lanes.Any(l=>l.Row?.Valid(48)==false))throw new IOException("Ungültige Spurhöhe oder Spurfarbe.");
        if(p.Rows is {} r&&(r.Video is not {Length:>0 and <=40}||r.Audio is not {Length:>0 and <=40})||
           p.Lanes.Any(l=>l.Alias is not {Length:<=40})||p.Notes is {Length:>2000}||
           p.Notes?.Any(m=>m==null||m.At is <0 or >864000000||m.Color is <0 or >4||m.Text is not {Length:>0 and <=160})==true)
            throw new IOException("Spurname oder Markierung ungültig.");
        foreach(var c in p.Clips)if(c.Game is {} g){
            if(g.PreviousFocus is <0 or >1000||g.PreviousFormat<0||g.PreviousFormat>=Formats.Length||g.Parts is not {Length:<=6}||
               g.Parts.Any(a=>a==null||a.Label is not {Length:>0 and <=40}||a.X<0||a.Y<0||a.W<.005||a.H<.005||a.X+a.W>1.00001||a.Y+a.H>1.00001||a.U is <0 or >1||a.V is <0 or >1||a.Size is <.04 or >.95))
                throw new IOException("Der Spielausschnitt liegt außerhalb des Bildes.");
        }
    }
    public static string Motion(Clip c,int fps,int previewHeight=0,int slot=0)=>Compose(c,RawMotion(c,fps,previewHeight),previewHeight,slot);
    public static string Crop(Clip c)=>Compose(c,RawCrop(c),0,0);
    static string Compose(Clip c,string main,int limit,int slot){
        if(c.Dark)return main+"drawbox=x=0:y=0:w=iw:h=ih:color=black:t=fill,";
        if(c.Game?.Parts is not {Length:>0} parts)return main;
        int sw=c.Media.Width,sh=c.Media.Height,th=(limit>0?Math.Min(limit,sh):sh)/2*2,tw=Math.Max(2,2*(int)Math.Round(ViewWidth(c)*th/(2d*sh)));
        string id="hud"+slot+"z";
        var f=new System.Text.StringBuilder($"split={parts.Length+1}[{id}base]");
        for(int i=0;i<parts.Length;i++)f.Append($"[{id}s{i}]");
        f.Append($";[{id}base]{main}scale={tw}:{th},setsar=1[{id}m0];");
        for(int i=0;i<parts.Length;i++){
            var b=parts[i].Box(sw,sh,tw,th);
            f.Append($"[{id}s{i}]crop={b.w}:{b.h}:{b.x}:{b.y},scale={b.width}:{b.height},setsar=1[{id}p{i}];[{id}m{i}][{id}p{i}]overlay={b.left}:{b.top}:shortest=1");
            f.Append(i==parts.Length-1?",":$"[{id}m{i+1}];");
        }
        return f.ToString();
    }
}
public static partial class Engine {
    public static async Task<Source> Proxy(Source m,string path,CancellationToken ct){
        double ratio=1280d/Math.Max(m.Width,m.Height);
        int w=Math.Max(2,2*(int)Math.Round(m.Width*ratio/2)),h=Math.Max(2,2*(int)Math.Round(m.Height*ratio/2));
        await Run("ffmpeg",["-nostdin","-v","error","-n",..Input(new Clip(m,0,m.Duration)),"-an","-map","0:v:0","-vf",$"scale={w}:{h},format=yuv420p","-c:v","h264_nvenc","-preset","p2","-g","15","-b:v","5M",path],ct);
        return await Probe(path,ct);
    }
}
