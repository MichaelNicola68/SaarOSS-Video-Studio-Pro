namespace Studio;
public static partial class Engine{
    public static (int x,int y,int width,int height) FaceBox(int w,int h,CamStyle skin){
        int edge=skin.Shadow?(int)(Math.Min(w,h)*.03)*2:0;
        return (edge,edge,w-2*edge,h-2*edge);
    }
    static string Skin(Layer l,int w,int h,int id,string src,int fps,string graph,
        List<string> args,List<string> steps,List<(Layer item,string file)> assets,ref int slot){
        var s=l.Cam!;
        var (cw,ch)=CamSize(l,w,h);
        var box=FaceBox(cw,ch,s);
        string tag="cam"+id;
        string crop=s.Shape==2?"crop='min(iw,ih)':'min(iw,ih)',":"";
        string key=s.Key?$"colorkey=0x{s.Color[1..]}:{N(s.Tolerance/100d)}:{N(s.Soft/100d)},":"";
        steps.Add($"[{src}]setpts=PTS-STARTPTS,fps={fps},{crop}scale={box.width}:{box.height},setsar=1,format=rgba,{key}pad={cw}:{ch}:{box.x}:{box.y}:color=black@0,format=rgba[{tag}image]");
        string result=tag+"image";
        if(s.Shape!=0||s.Shadow||s.Border>0){
            int mask=slot++,border=slot++;
            foreach(var kind in new[]{"Mask","Rim"}){
                var path=graph+"."+tag+kind+".png";assets.Add((l with{Kind=kind},path));
                args.AddRange(["-protocol_whitelist","file","-framerate",fps.ToString(),"-i",path]);
            }
            steps.Add($"[{tag}image]split=2[{tag}base][{tag}copy]");
            steps.Add($"[{tag}copy]alphaextract,format=gray[{tag}alpha]");
            steps.Add($"[{mask}:v]format=gray[{tag}mask]");
            steps.Add($"[{tag}alpha][{tag}mask]blend=all_mode=multiply:eof_action=repeat[{tag}product]");
            steps.Add($"[{tag}base][{tag}product]alphamerge,format=rgba[{tag}face]");
            steps.Add($"[{tag}face][{border}:v]overlay=format=rgb:eof_action=repeat,format=rgba[{tag}styled]");
            result=tag+"styled";
        }
        return result;
    }
}
