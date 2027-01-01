using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using static System.Math;
namespace Studio;
public partial class Editor {
    sealed record CopySet20(Clip[] Clips,Layer[] Tracks);
    CopySet20? copied20;
    int[] Chosen20()=>group16.Count>0?group16.Order().ToArray():Current==null?[]:[index];
    int[] LayerIds20()=>groupLanes20.Count>0?groupLanes20.Order().ToArray():Item==null?[]:[selected];
    void Copy20(){
        if(Current==null){Note("Zuerst einen Clip oder eine Zusatzspur wählen.");return;}
        if(Item!=null&&!whole){
            var lanes=LayerIds20().Select(i=>Lanes[i]).ToArray();
            copied20=new([],lanes);
            Note($"{lanes.Length} Zusatzspur(en) intern kopiert. In diesem oder einem anderen Projekt mit {KeyName("Strg+V")} einfügen.");
        }else{
            var clips=Chosen20().Select(i=>Clips[i]).ToArray();
            copied20=new(clips,[]);
            Note($"{clips.Length} V1-Clip(s) intern kopiert. Mit {KeyName("Strg+V")} einfügen oder mit {KeyName("Strg+Umschalt+V")} Einstellungen übertragen.");
        }
    }
    // Time refers to the original timeline. Splitting happens before removal,
    // so the visual drop target always names a frame in existing footage.
    static (Clip[] clips,int at) Place20(Project p,Clip[] insert,double time,int[]? move=null){
        var a=p.Clips;var moving=(move??[]).ToHashSet();
        if(insert.Length==0||a.Length+insert.Length-moving.Count>5000)throw new IOException("Bis zu 5000 Clips möglich.");
        if(a.Length==0)return(insert,0);
        var times=CutPlanner.Times(p);var fps=p.Fps;
        time=Clamp(Round(time*fps)/fps,0,Engine.Length(p));
        int id=Array.FindLastIndex(times,t=>t<=time+.00001);id=Max(0,id);
        var clip=a[id];double offset=time-times[id],span=CutPlanner.Span(clip,fps);
        double incoming=Engine.Fade(a,id,fps),outgoing=id+1<a.Length?Engine.Fade(a,id+1,fps):0;
        int before=id;
        bool split=offset>=.1-1e-6&&span-offset>=.1-1e-6;
        if(!split&&offset>=span/2)before++;
        if(split&&moving.Contains(id))throw new IOException("Zum Verschieben außerhalb der eigenen Auswahl ablegen.");
        if(split&&(offset<incoming/.45-.00001||span-offset<outgoing/.45-.00001))
            throw new IOException("Zu nah an einer Blende. Den Clip an der Schnittkante ablegen oder die Blende vorher kürzen.");
        var list=a.Where((_,i)=>!moving.Contains(i)).ToList();
        var pos=before-moving.Count(i=>i<before);
        if(split){
            double cut=clip.Start+offset;
            if(clip.End-cut<.099||cut-clip.Start<.099||list.Count+insert.Length>=5000)throw new IOException("Der verbleibende Clip wäre zu kurz oder das Projekt zu groß.");
            list[pos]=clip with{End=cut};
            list.Insert(++pos,clip with{Start=cut,Transition=0,Blend=null});
        }
        list.InsertRange(pos,insert);
        return (list.ToArray(),pos);
    }
    void PutClips20(Clip[] a,int pos,int count){
        if(a.SequenceEqual(Clips))return;
        ClearGroup();selected=-1;Remember();state=state with{Clips=a};index=pos;
        if(count>1){group16.UnionWith(Enumerable.Range(pos,count));anchor16=pos;}
        foreach(var c in a)if(!media.Contains(c.Media))media.Add(c.Media);
        Refresh(a[pos].Start);Note($"{count} Clip(s) eingesetzt. V1 bleibt lückenlos. Zusatzspuren behalten ihre Projektzeit.");
    }
    async void Paste20(){
        if(busy)return;
        if(copied20==null){Note("Erst eine Auswahl im Studio kopieren.");return;}
        Pause();ReturnToEdit();
        var copy=copied20;var t=ProjectTime;
        if(copy.Clips.Length>0&&MainLocked())return;
        if(copy.Tracks.Length>0&&Current==null){Note("Zuerst das Hauptvideo laden.");return;}
        await Work("Kopierte Quellen prüfen …",ct=>PasteData20(copy,t,ct));
    }
    async Task PasteData20(CopySet20 data,double t,CancellationToken ct){
        if(data.Clips.Length>0){
            if(MainLocked())return;
            var checkedSet=await Vault19.Validate(new(data.Clips),ct);
            ct.ThrowIfCancellationRequested();
            var moved=Place20(state,checkedSet.Clips.Select(c=>c with{Dark=state.Rows?.Hide==true}).ToArray(),t);
            PutClips20(moved.clips,moved.at,data.Clips.Length);
            await Thumbs(ct);
        }else{
            double first=data.Tracks.Min(l=>l.At);
            var items=data.Tracks.Select(l=>l with{At=t+(l.At-first),Locked=false,CameraId=null}).ToArray();
            if(Lanes.Length+items.Length>500||items.Any(l=>l.At>=Duration-.049))throw new IOException("Zu wenig Platz für alle Spurstarts. Die gelbe Linie weiter nach links setzen oder das Projekt verlängern.");
            var q=await Vault19.Validate(new([Clips[0]],Layers:items),ct);
            foreach(var l in q.Lanes)await CacheVisual(l,ct);
            ct.ThrowIfCancellationRequested();int pos=Lanes.Length;
            Commit([..Lanes,..q.Lanes],pos);SelectExtras20(Enumerable.Range(pos,q.Lanes.Length));
            Note($"{items.Length} Spur(en) eingefügt."+(items.Any(l=>l.End>Duration+.001)?" Überstehender Ton oder Bildinhalt endet beim Export am Filmende.":""));
        }
    }
    void Dupe20(){
        if(Item!=null&&groupLanes20.Count>1){
            var copies=LayerIds20().Select(i=>Lanes[i] with{Locked=false,CameraId=null}).ToArray();
            if(Lanes.Length+copies.Length>500){Note("Maximal 500 Zusatzspuren.");return;}
            int at=Lanes.Length;Commit([..Lanes,..copies],at);SelectExtras20(Enumerable.Range(at,copies.Length));return;
        }
        if(Item==null&&group16.Count>1){
            if(MainLocked())return;int pos=group16.Max()+1;var a=Clips.ToList();
            var copies=Chosen20().Select(i=>Clips[i]).ToArray();
            if(a.Count+copies.Length>5000){Note("Maximal 5000 Clips.");return;}
            a.InsertRange(pos,copies);PutClips20(a.ToArray(),pos,copies.Length);
        }
    }
    static Automation? Fx20(Automation? from,Automation? to){
        var sound=(from?.Fx??new()) with{Dip=to?.Fx?.Dip};
        return new(to?.Muted??false,to?.Points,sound==new SoundProfile()?null:sound);
    }
    static Clip Settings20(Clip c,Clip source,bool look,bool crop,bool sound,bool title){
        if(look)c=c with{Look=source.Look,Light=source.Light,Area=source.Area,Grade=source.Grade};
        if(crop){
            var keys=source.Camera?.Where(k=>k.At>=source.Start&&k.At<=source.End).Select(k=>k with{At=c.Start+(k.At-source.Start)/source.Length*c.Length}).ToArray();
            c=c with{Zoom=source.Zoom,PanX=source.PanX,PanY=source.PanY,FocusX=source.FocusX,Camera=keys,LinearCamera=source.LinearCamera,Game=source.Game};
            Engine.CheckCamera(c);
        }
        if(sound)c=c with{Level=Fx20(source.Level,c.Level),Volume=source.Volume,Ramp=source.Ramp};
        return title?c with{Caption=source.Caption,Align=source.Align,Tint=source.Tint}:c;
    }
    void Transfer20(){
        if(busy||Current==null||copied20==null){Note("Zuerst die Quelle kopieren, dann den Zielclip markieren.");return;}
        Pause();ReturnToEdit();var copy=copied20;bool v=Item==null;
        if(v!= (copy.Clips.Length!=0)){Note("Bitte einen passenden Zieltyp wählen. V1 zu V1 oder Zusatzspur zu Zusatzspur.");return;}
        var targets=v?Chosen20():LayerIds20();
        if(v&&MainLocked())return;
        if(!v&&targets.Any(i=>Lanes[i].Locked||Lanes[i].Kind!=copy.Tracks[0].Kind)){Note("Alle Zielspuren müssen entsperrt und vom gleichen Typ wie die Quelle sein.");return;}
        var sheet=Sheet20("Einstellungen übertragen");var w=Modal20("Übertragen",sheet);
        sheet.Children.Add(Text20("Quelle    ·    "+(v?NameOf(copy.Clips[0].Media):copy.Tracks[0].Name)+"\nZiele       ·    "+targets.Length+" ausgewählt"));
        CheckBox Option(string label,bool on,bool enabled=true){
            var b=new CheckBox{Content=label,IsChecked=enabled&&on,Margin=new(0,6,0,7),Foreground=Brushes.White,IsEnabled=enabled,ToolTip=label};sheet.Children.Add(b);return b;
        }
        var look=Option(v?"Farbe, Helligkeit und Pixelbereich":"Schrift und Effektgestaltung",true,v||Item?.Kind=="Text");
        var crop=Option(v?"Ausschnitt, Gaming und Kamerapunkte":"Position, Größe, Deckkraft und Animation",!v,!(!v&&Item?.Kind=="Audio"));
        var sound=Option("Pegel, Einblendung und Klangfilter",!v&&Item?.Kind=="Audio",v||Item?.Moving==true);
        var label=Option(v?"Cliptitel einschließlich Text":"Farbe und Höhe der Spur",false);
        sheet.Children.Add(Text20("Die erste kopierte Quelle liefert die Werte. Originaldateien, Schnittzeiten, Lautstärkepunkte und Übergänge bleiben erhalten.",13));
        var apply=Action20("Übernehmen","Ändert nur ausgewählte Eigenschaften.",true);var cancel=Action20("Abbrechen","Projekt unverändert lassen.");cancel.IsCancel=true;
        apply.Click+=(_,_)=>w.DialogResult=true;sheet.Children.Add(new WrapPanel{Children={cancel,apply}});
        if(w.ShowDialog()!=true)return;
        try{
            if(v){
                var clips=Clips.ToArray();foreach(int i in targets)clips[i]=Settings20(clips[i],copy.Clips[0],look.IsChecked==true,crop.IsChecked==true,sound.IsChecked==true,label.IsChecked==true);
                if(clips.SequenceEqual(Clips))return;
                var t=Seek.Value;Remember();state=state with{Clips=clips};Refresh(t);
            }else{
                var a=Lanes.ToArray();var src=copy.Tracks[0];
                foreach(int i in targets){
                    var l=a[i];
                    if(look.IsChecked==true)l=l with{Style=src.Style,Art=src.Art,Design=src.Design,Title28=src.Title28};
                    if(crop.IsChecked==true)l=l with{X=src.X,Y=src.Y,Scale=src.Scale,Alpha=src.Alpha,Motion=src.Motion,PathFx=src.PathFx};
                    if(sound.IsChecked==true)l=l with{Gain=src.Gain,Ramp=src.Ramp,Level=Fx20(src.Level,l.Level)};
                    if(label.IsChecked==true)l=l with{Row=src.Row};
                    a[i]=l;
                }
                if(a.SequenceEqual(Lanes))return;Commit(a,targets[0]);SelectExtras20(targets);
            }
            Note("Einstellungen auf "+targets.Length+" Ziel(e) übertragen.");
        }catch(Exception e){Error(e);}
    }
}
