using System.Windows;
namespace Studio;

internal record TimedSource(Source Media,double Start);
internal sealed class RecordingPart
{
    readonly TakeClock clock=new();
    readonly int fps;
    internal readonly RecordingVideo[] Video;
    internal readonly RecordingSound[] Audio;
    internal double Elapsed=>clock.Now;
    internal string? Error=>Video.Select(v=>v.Problem).Concat(Audio.Select(a=>a.Error)).FirstOrDefault(s=>s!=null);
    internal RecordingPart(CaptureSetup setup,string? folder,int part){
        fps=setup.Fps;
        Video=setup.Videos.Select((v,i)=>new RecordingVideo(v,setup,clock,folder==null?null:Path.Combine(folder,$"Teil-{part:000}-V{i+1}-{(v.Kind is "Kamera" or "Testkamera" or "Handy"?"Kamera":"Bild")}.mkv"))).ToArray();
        Audio=folder==null?[]:setup.Sound.Select(d=>new RecordingSound(d,clock,Path.Combine(folder,$"Teil-{part:000}-{(d.Loop?"Systemton":"Mikrofon")}.wav"))).ToArray();
    }
    internal async Task Start(CancellationToken ct){
        if(Video.Length==0)throw new IOException("Mindestens eine Bildquelle auswählen.");
        foreach(var a in Audio){ct.ThrowIfCancellationRequested();a.Start();}
        await Task.WhenAll(Video.Select(v=>v.Start(ct))).ConfigureAwait(false);
        if(Error is {} err)throw new IOException(err);
    }
    internal async Task Stop(){
        double time=clock.Now;
        await Task.WhenAll(Video.Select(v=>v.Stop()).Concat(Audio.Select(a=>a.Stop(time)))).ConfigureAwait(false);
    }
    internal async Task<Project> ReadFiles(){
        var inputs=await Task.WhenAll(Video.Select(async v=>new TimedSource(await Engine.Probe(v.FileName!),v.StartTime)));
        var audio=await Task.WhenAll(Audio.Select(a=>Engine.AudioSource(a.FileName,default)));
        return RecordingSession.Assemble(inputs,audio,fps);
    }
}
internal sealed class RecordingSession
{
    public readonly string Folder;
    public string ProjectFile=>Path.Combine(Folder,"Aufnahme.svs");
    public Project? Saved{get;private set;}
    int sequence;
    public RecordingSession(string parent){
        if(!Engine.Local(parent)||!Directory.Exists(parent))throw new IOException("Bitte einen vorhandenen lokalen Aufnahmeordner wählen.");
        Folder=Path.Combine(parent,"SaarOSS-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..8]);
        if(Folder.Length>206)throw new IOException("Der Pfad ist zu lang. Bitte einen kürzeren Aufnahmeordner wählen.");
        Directory.CreateDirectory(Folder);
    }
    public RecordingPart Create(CaptureSetup setup)=>new(setup,Folder,++sequence);
    public void Add(Project part){
        var next=Saved==null?part:Append(Saved,part);
        Engine.Save(next,ProjectFile,Saved!=null);Saved=next;
    }
    internal static Project Assemble(TimedSource[] files,Source[] audio,int fps){
        var main=files[0];
        double length=Math.Floor(main.Media.Duration*fps+.05)/fps;
        if(length<.1)throw new IOException("Aufnahme zu kurz. Dateien im Aufnahmeordner prüfen.");
        var lanes=new List<Layer>();
        void Add(Source m,double start,int cam){
            double delta=start-main.Start;
            double offset=Math.Max(0,-delta),at=Math.Max(0,delta);
            double span=Math.Min(length-at,m.Duration-offset);
            if(span<.05)throw new IOException($"Die Aufnahme von {Path.GetFileName(m.Path)} überlappt sich nicht mit dem Hauptbild.");
            double x=cam%2==1?.84:.16,y=cam<=2?.80:.20;
            lanes.Add(new(cam==0?"Audio":"Video",m.Path,at,span,x,y,24,Offset:offset,Input:m));
        }
        for(int i=1;i<files.Length;i++)Add(files[i].Media,files[i].Start,i);
        foreach(var m in audio)Add(m,0,0);
        return new([new Clip(main.Media,0,Math.Min(main.Media.Duration,length))],Fps:fps,Layers:lanes.ToArray());
    }
    internal static Project Append(Project current,Project added){
        if(current.Lanes.Length+added.Lanes.Length>500||current.Clips.Length+added.Clips.Length>5000)
            throw new IOException("Das Projekt ist voll. Bitte die Aufnahme als eigenes Projekt öffnen.");
        var next=current with{Clips=[..current.Clips,..added.Clips]};
        List<Layer> extra=[];
        double from=0,to=Engine.Length(current);
        foreach(var clip in added.Clips){
            double prev=from;
            double len=CutPlanner.Span(clip,current.Fps);
            from+=CutPlanner.Span(clip,added.Fps);
            foreach(var l in added.Lanes.Where(l=>l.At>=prev-.0000001&&l.At<from-.0000001)){
                double d=Math.Min(l.Duration,len-(l.At-prev));
                if(d<.05)throw new IOException("Die Bildraten passen nicht zusammen. Bitte die Aufnahme separat öffnen.");
                extra.Add(l with{At=to+l.At-prev,Duration=d});
            }
            to+=len;
        }
        return next with{Layers=[..current.Lanes,..extra]};
    }
}
public partial class Editor
{
    async void OpenCapture(object sender,RoutedEventArgs args){
        if(busy||System.Windows.Input.Mouse.Captured!=null)return;
        Pause();StopDemo();
        var dialog=new CaptureDesk(this,Clips.Length>0);
        if(dialog.ShowDialog()!=true||dialog.Completed?.Saved is not Project take)return;
        await Work("Aufnahmespuren werden übernommen …",async ct=>{
            await ImportTake(take,ct);
            Note("Aufnahme eingefügt   ·   "+dialog.Completed.ProjectFile+"   ·   Rückgängig mit "+KeyName("Strg+Z"));
        });
    }
    internal async Task ImportTake(Project take,CancellationToken ct){
        int first=Clips.Length;
        var original=state;
        var next=first==0?RecordingSession.Append(state with{Fps=take.Fps},take):RecordingSession.Append(state,take);
        foreach(var l in take.Lanes)await CacheVisual(l,ct);
        ct.ThrowIfCancellationRequested();
        if(state!=original)throw new IOException("Projekt wurde während des Imports geändert. Bitte Aufnahme separat öffnen.");
        Remember();selected=-1;state=next;index=first;
        foreach(var c in take.Clips)if(!media.Contains(c.Media))media.Add(c.Media);
        Refresh();SwitchPage(0);await Thumbs(default);
    }
}
