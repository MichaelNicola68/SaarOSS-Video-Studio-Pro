using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    static bool Same22(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    static string TrackName22(string? text,int i){
        var name=new string((text??"").Where(c=>!char.IsControl(c)).Take(32).ToArray()).Trim();
        if(name is "" or "SoundHandler" or "Audio" or "Stereo" or "Mono" or "Core Media Audio")return "Tonspur "+(i+1);
        return name;
    }
    static async Task<string[]> Labels22(Source m,CancellationToken ct){
        if(!m.Audio)return [];
        if(m.Tracks22>64)throw new IOException("Mehr als 64 Tonspuren in einer Datei.");
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);limit.CancelAfter(20000);
        var json=await Engine.Run("ffprobe",["-v","error",..Engine.AudioSafe,"-select_streams","a","-show_entries","stream=codec_name:stream_tags=title,handler_name","-of","json",m.Path],limit.Token);
        using var doc=JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("streams").EnumerateArray().Select((s,i)=>{
            string? name=null;
            if(s.TryGetProperty("tags",out var tags)&&(tags.TryGetProperty("title",out var t)||tags.TryGetProperty("handler_name",out t)))name=t.GetString();
            return TrackName22(name,i);
        }).ToArray();
    }
    // A linked secondary feed follows the matching video until its timing is edited separately.
    internal static Project Follow22(Project old,Project next){
        if(!next.Lanes.Any(l=>l.Follow22.HasValue))return next;
        var times=CutPlanner.Times(next);var clips=next.Clips.ToArray();
        bool recut=!ReferenceEquals(old.Clips,next.Clips)&&ReferenceEquals(old.Layers,next.Layers);
        Dictionary<Guid,List<int>> ids=new();
        for(int i=0;i<clips.Length;i++)if(clips[i].AudioId22 is Guid id){
            if(!ids.TryGetValue(id,out var indices))ids[id]=indices=[];
            if(indices.Count>0)clips[i]=clips[i] with{AudioId22=Guid.NewGuid()};indices.Add(i);
        }
        List<Layer> result=[];HashSet<(Guid,int)> used=[];
        foreach(var l in next.Lanes){
            if(l.Follow22 is not Guid key||l.Input==null){result.Add(l);continue;}
            if(!ids.TryGetValue(key,out var indices)){
                if(!recut||!old.Clips.Any(c=>c.AudioId22==key))result.Add(l with{Follow22=null});continue;
            }
            bool hit=false;
            foreach(int i in indices){
                var c=clips[i];if(!Same22(c.Media.Path,l.Value))continue;
                if(!recut&&(Abs(l.At-times[i])>.001||Abs(l.Offset-c.Start)>.001||Abs(l.Duration-c.Length)>.001))continue;
                if(!used.Add((c.AudioId22!.Value,l.Input.Stream22)))continue;
                result.Add(l with{Follow22=c.AudioId22,At=times[i],Duration=c.Length,Offset=c.Start});hit=true;
            }
            if(!hit)result.Add(l with{Follow22=null});
        }
        if(result.Count>500)throw new IOException("Der Schnitt erzeugt mehr als 500 Zusatzspuren. Bitte das Projekt aufteilen.");
        return next with{Clips=clips,Layers=result.ToArray()};
    }
    static async Task<Project> Append22(Project p,IReadOnlyList<Clip> newItems,bool all,bool youtube,CancellationToken ct){
        if(p.Clips.Length+newItems.Count>5000)throw new IOException("Höchstens 5000 Clips möglich.");
        var list=p.Clips.ToList();var lanes=p.Lanes.ToList();
        bool first=p.Clips.Length==0;
        if(first&&youtube&&newItems.Count>0){
            var m=newItems[0].Media;
            if(Engine.Wide(m))p=p with{Format=6,Fps=m.Rate22>=49?60:30};
        }
        var tags=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
        foreach(var item in newItems){
            var c=item;
            if(youtube&&p.Format==6&&Engine.Wide(c.Media))c=c with{FocusX=500};
            if(all&&c.Media.Tracks22>1){
                if(!tags.TryGetValue(c.Media.Path,out var names))tags[c.Media.Path]=names=await Labels22(c.Media,ct);
                if(c.Media.Tracks22!=names.Length)throw new IOException("Die Datei hat sich während des Imports verändert.");
                c=c with{AudioId22=Guid.NewGuid()};
                double start=Engine.Length(p with{Clips=list.ToArray()});
                for(int stream=1;stream<names.Length;stream++){
                    if(lanes.Count>=500)throw new IOException("Mehr als 500 Zusatzspuren. Auswahl verkleinern.");
                    var track=await Engine.AudioSource(c.Media.Path,ct,stream);
                    lanes.Add(new Layer("Audio",track.Path,start,c.Length,Input:track,Offset:c.Start,Alias:names[stream],Follow22:c.AudioId22,Row:new(60,stream%2==1?3:2)));
                }
            }
            list.Add(c);
        }
        return p with{Clips=list.ToArray(),Layers=lanes.Count==p.Lanes.Length?p.Layers:lanes.ToArray()};
    }
    async Task Import22(List<Clip> clips,bool all,bool youtube,bool example,CancellationToken ct){
        if(MainLocked())return;
        int n=Clips.Length,k=Lanes.Length;
        var p=await Append22(state,clips,all,youtube,ct);
        ct.ThrowIfCancellationRequested();
        foreach(var c in clips)if(!media.Contains(c.Media))media.Add(c.Media);
        ClearGroup();selected=-1;Remember();state=p;index=n+(example?1:0);Refresh();
        await Thumbs(ct);
        Note(example?"Beide Testclips eingefügt. Mit „Projektvorschau“ siehst du die Überblendung.":Lanes.Length>k?$"Import abgeschlossen   ·   A1 enthält die erste Tonspur. {Lanes.Length-k} weitere Tonspur(en) separat im Mixer.":"Import abgeschlossen   ·   Klick in die Zeitleiste, dann "+KeyName("S")+" zum Teilen.");
    }
    async void Extras22(int clipIndex){
        if(busy||MainLocked())return;
        Pause();ReturnToEdit();
        var c=Clips[clipIndex];
        await Work("Eingebettete Tonspuren prüfen …",async ct=>{
            var p=await Append22(new Project([],Fps:state.Fps),[c],true,false,ct);
            var id=c.AudioId22??p.Clips[0].AudioId22;
            var more=p.Lanes.Where(l=>!Lanes.Any(x=>x.Follow22==id&&x.Input?.Stream22==l.Input?.Stream22)).Select(l=>l with{At=ClipStart(clipIndex),Follow22=id}).ToArray();
            if(more.Length==0){Note("Keine weiteren Tonspuren verfügbar.");return;}
            if(Lanes.Length+more.Length>500)throw new IOException("Höchstens 500 zusätzliche Spuren möglich.");
            var clips=Clips.ToArray();clips[clipIndex]=c with{AudioId22=id};Remember();state=state with{Clips=clips,Layers=[..Lanes,..more]};Refresh(Seek.Value);
            Note("Zusätzliche Tonspuren im Mixer verfügbar.");
        });
    }
}
