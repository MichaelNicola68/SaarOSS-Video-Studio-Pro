using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace Studio;
internal static class Vault19 {
    internal static string[] Paths(Project p)=>p.Clips.Select(c=>c.Media.Path).Concat(p.Lanes.Where(l=>l.Kind!="Text").Select(l=>l.Value)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    internal static Project Map(Project p,Func<string,string> path)=>p with{
        Clips=p.Clips.Select(c=>c with{Media=c.Media with{Path=path(c.Media.Path)}}).ToArray(),
        Layers=p.Lanes.Select(l=>l.Kind=="Text"?l:l with{Value=path(l.Value),Input=l.Input is {} m?m with{Path=path(l.Value)}:null}).ToArray()};
    internal static string Folder(string parent,string name){
        if(!Engine.Local(parent))throw new IOException("Bitte ein lokales Laufwerk auswählen.");
        var dir=Path.Combine(parent,name+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")[..6]);Directory.CreateDirectory(dir);return dir;
    }
    internal static async Task<string> Archive(Project p,string parent,int[] formats,Action<string> info,CancellationToken ct){
        var dir=Folder(parent,formats.Length==0?"Sicherung":"Renderpaket");var media=Path.Combine(dir,"Medien");
        Directory.CreateDirectory(media);
        var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var hashes=new List<string>();
        var paths=Paths(p);
        foreach(var f in paths){
            ct.ThrowIfCancellationRequested();
            if(!Engine.Local(f)||!File.Exists(f))throw new IOException("Quelle fehlt. Sicherung unvollständig. "+f);
            string file=(map.Count+1).ToString("0000")+Path.GetExtension(f).ToLowerInvariant();
            info($"Medien sichern   ·   {map.Count+1} / {paths.Length}   ·   "+Path.GetFileName(f));
            var dest=Path.Combine(media,file);
            await using(var source=File.OpenRead(f)){
                await using(var target=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None,131072,true))await source.CopyToAsync(target,ct);
                source.Position=0;
                var hash=await SHA256.HashDataAsync(source,ct);
                await using var saved=File.OpenRead(dest);
                var other=await SHA256.HashDataAsync(saved,ct);if(!hash.SequenceEqual(other))throw new IOException("Prüfsumme abweichend. "+f);
                hashes.Add(Convert.ToHexString(hash)+"  Medien/"+file);
            }
            map.Add(f,dest);
        }
        foreach(int format in formats.Distinct().Prepend(-1)){
            var project=Map(p,f=>map[f]);
            if(format>=0)project=project with{Format=format};
            var file=format<0?"Archiv.svs":$"Auftrag-{format}.svs";
            Engine.Save(project,Path.Combine(dir,file),false);
            hashes.Add(Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(dir,file),ct)))+"  "+file);
        }
        await File.WriteAllTextAsync(Path.Combine(dir,"Hinweise.txt"),"Ordner vollständig auf das lokale Laufwerk kopieren. In Produktion → Projekte das Archiv oder einen Auftrag mit „Paket prüfen und öffnen“ laden. Pro Rechner eine andere Auftragsnummer öffnen und lokal exportieren. Nur eigene, vertrauenswürdige Pakete verwenden. Vorhandene Aufträge unverändert lassen.",ct);
        await File.WriteAllLinesAsync(Path.Combine(dir,"SHA256SUMS.txt"),hashes,ct);
        return dir;
    }
    internal static async Task<Project> Restore(string file,CancellationToken ct){
        if(!Engine.Local(file)||!Regex.IsMatch(Path.GetFileName(file),@"^(Archiv|Auftrag-[0-6])\.svs$"))throw new IOException("Wähle Archiv.svs oder einen Auftrag aus einem Renderpaket.");
        var dir=Path.GetDirectoryName(file)!;
        var manifest=Path.Combine(dir,"SHA256SUMS.txt");
        if(new FileInfo(manifest).Length>2000000)throw new IOException("Prüfliste zu groß.");
        var hashes=new Dictionary<string,string>();
        foreach(var line in await File.ReadAllLinesAsync(manifest,ct)){
            if(line.Length<67||line[64..66]!="  ")throw new IOException("Prüfliste unvollständig.");
            hashes.Add(line[66..],line[..64]);
        }
        async Task Verify(string path,string key){
            if(!hashes.TryGetValue(key,out var expected)||File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new IOException("Paket unvollständig. "+key);
            await using var stream=File.OpenRead(path);
            if(Convert.ToHexString(await SHA256.HashDataAsync(stream,ct))!=expected)throw new IOException("Prüfsumme abweichend. "+key);
        }
        await Verify(file,Path.GetFileName(file));
        if(new FileInfo(file).Length>16000000||File.GetAttributes(Path.Combine(dir,"Medien")).HasFlag(FileAttributes.ReparsePoint))throw new IOException("Ungültiges Archiv.");
        var raw=JsonSerializer.Deserialize<Project>(await File.ReadAllBytesAsync(file,ct))!;
        var p=Map(raw,f=>{
            string name=Path.GetFileName(f);
            if(!Regex.IsMatch(name,@"^\d{4}\.[A-Za-z0-9]{1,8}$"))throw new IOException("Ungültiger Medienpfad.");
            return Path.Combine(dir,"Medien",name);
        });
        foreach(var f in Paths(p))await Verify(f,"Medien/"+Path.GetFileName(f));
        return await Validate(p,ct);
    }
    internal static async Task<Project> Validate(Project p,CancellationToken ct){
        var tmp=Path.Combine(Engine.Work25,Guid.NewGuid()+".svs");
        try{Engine.Save(p,tmp,false);return await Engine.Load(tmp,ct);}finally{Engine.Clean(tmp);}
    }
    internal static Project Fill(Project p,Dictionary<string,string> replace,string title,string number,string channel){
        string Fill(string s)=>s.Replace("{Titel}",title).Replace("{Folge}",number).Replace("{Kanal}",channel);
        var changed=Map(p,f=>replace.GetValueOrDefault(f,f));
        return changed with{Clips=changed.Clips.Select(c=>c with{Caption=Fill(c.Caption)}).ToArray(),Layers=changed.Lanes.Select(l=>l.Kind=="Text"?l with{Value=Fill(l.Value)}:l).ToArray(),Notes=changed.Notes?.Select(b=>b with{Text=Fill(b.Text)}).ToArray(),Captions=changed.Subs.Select(s=>s with{Text=Fill(s.Text)}).ToArray()};
    }
    internal static string Compare(Project a,Project b){
        string Describe(Project p)=>$"{p.Clips.Length} Clips   ·   {p.Lanes.Length} Spuren   ·   {p.Subs.Length} Untertitel   ·   {SoundRoom.Stamp(Engine.Length(p))}   ·   {Engine.Formats[p.Format]}";
        var lines=new List<string>{"Aktuell     "+Describe(a),"Vergleich   "+Describe(b),""};
        void Diff<T>(T[] l,T[] r,string name) where T:class{
            for(int i=0;i<Math.Max(l.Length,r.Length)&&lines.Count<100;i++){
                if(JsonSerializer.Serialize(l.ElementAtOrDefault(i))==JsonSerializer.Serialize(r.ElementAtOrDefault(i)))continue;
                lines.Add(name+" "+(i+1)+(i>=l.Length?" nur im Vergleich":i>=r.Length?" nur aktuell":" geändert"));
            }
        }
        Diff(a.Clips,b.Clips,"Clip");Diff(a.Lanes,b.Lanes,"Zusatzspur");Diff(a.Subs,b.Subs,"Untertitel");Diff(a.Notes??[],b.Notes??[],"Marke");
        Project Meta(Project p)=>p with{Clips=[],Layers=null,Captions=null,Notes=null,Version=0};
        if(JsonSerializer.Serialize(Meta(a))!=JsonSerializer.Serialize(Meta(b)))lines.Add("Ausgabe, Regie oder Mixer unterschiedlich");
        return string.Join("\n",lines)+(lines.Count==3?"Keine Unterschiede gefunden.":lines.Count>=100?"\nWeitere Einträge gekürzt.":"");
    }
}
