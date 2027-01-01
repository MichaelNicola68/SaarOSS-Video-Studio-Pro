using Microsoft.Win32;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace Studio;
public partial class Editor
{
    Subtitle[]? shownSubs;
    bool subSync;
    void DrawSubs(){
        var time=ProjectTime;
        var cue=Current==null?null:state.Subs.FirstOrDefault(c=>c.From<=time+.000001&&time<c.To);
        Visible(SubDisplay,cue!=null);
        if(cue==null)return;
        SubDisplay.FontSize=Math.Max(8,Frame.Height*.045);
        SubDisplay.MaxWidth=Frame.Width*.9;
        SubDisplay.Padding=new Thickness(Frame.Height*.018,Frame.Height*.006,Frame.Height*.018,Frame.Height*.006);
        SubDisplay.Margin=new Thickness(0,0,0,Frame.Height*.055);
        SubDisplay.Text=cue.Text;
    }
    void UpdateSubs(){
        SubPane.IsEnabled=Current!=null&&!whole;
        Transcribe.IsEnabled=Clips.Any(c=>c.Media.Audio);
        SaveSubsBtn.IsEnabled=state.Subs.Length>0;
        if(shownSubs==state.Subs)return;
        shownSubs=state.Subs;subSync=true;
        SubCount.Text=$"Einträge   ·   {shownSubs.Length}";
        SubList.ItemsSource=shownSubs.Select(x=>Time(x.From)+"   "+x.Text.ReplaceLineEndings(" ")).ToArray();
        FillSub(null);subSync=false;
    }
    void FillSub(Subtitle? cue){
        double start=cue?.From??Math.Min(ProjectTime,Math.Max(0,Duration-.1));
        SubFrom.Text=Short(start);SubTo.Text=Short(cue?.To??Math.Min(Duration,start+3));
        SubWords.Text=cue?.Text??"";DropSubBtn.IsEnabled=cue!=null;
    }
    void NewSub(object s,RoutedEventArgs e){
        Pause();SubList.SelectedIndex=-1;FillSub(null);SubWords.Focus();
    }
    void SelectSub(object s,SelectionChangedEventArgs e){
        int i=SubList.SelectedIndex;
        if(subSync||i<0||i>=state.Subs.Length)return;
        var c=state.Subs[i];Jump(c.From);FillSub(c);
    }
    void ReplaceSubs(Subtitle[] all,Subtitle? focus,string? language=null){
        var sorted=all.OrderBy(c=>c.From).ToArray();
        if(sorted.Length>10000)throw new IOException("Höchstens 10.000 Untertitel pro Projekt.");
        double end=0;
        foreach(var c in sorted){
            if(c.From<end)throw new IOException("Untertitel überschneiden sich bei "+Time(c.From)+". Bitte die Zeiten prüfen. Die bisherigen Einträge bleiben erhalten.");
            if(c.From<0||c.To>8640000||c.To-c.From<.00099||string.IsNullOrWhiteSpace(c.Text)||c.Text.Length>1000||c.Text.Contains('\0'))
                throw new IOException("Bitte Start, Ende und Text prüfen. Höchstens 1.000 Zeichen pro Eintrag.");
            end=c.To;
        }
        Pause();Remember();state=state with{Captions=sorted,SubLanguage=sorted.Length==0?"deu":language??state.SubLanguage};
        UpdateSubs();DrawSubs();
        if(focus!=null)SubList.SelectedIndex=Array.IndexOf(sorted,focus);
        Note($"{sorted.Length} Untertitel im Projekt. Strg+Z macht die Änderung rückgängig.");
    }
    void ApplySub(object s,RoutedEventArgs e){
        try{
            if(!Seconds(SubFrom.Text,out var from)||!Seconds(SubTo.Text,out var to)||to>Duration+.00051||from>=to)
                throw new IOException("Start und Ende in Sekunden innerhalb der Projektlaufzeit angeben.");
            var cue=new Subtitle(Math.Round(from,3),Math.Round(to,3),SubWords.Text.Trim().ReplaceLineEndings("\n"));
            ReplaceSubs([..state.Subs.Where((c,i)=>i!=SubList.SelectedIndex),cue],cue);
        }catch(Exception ex){Error(ex);}
    }
    void DropSub(object s,RoutedEventArgs e){
        if(SubList.SelectedIndex>=0)ReplaceSubs(state.Subs.Where((c,i)=>i!=SubList.SelectedIndex).ToArray(),null);
    }
    static Subtitle[] ReadSrt(string file){
        if(!Engine.Local(file)||new FileInfo(file).Length>4000000)throw new IOException("Lokale SRT-Datei bis 4 MB wählen.");
        string data=File.ReadAllText(file,new UTF8Encoding(false,true)).ReplaceLineEndings("\n").Trim();
        if(data.Length==0)return [];
        static double Stamp(string text){
            var v=text.Replace('.',',').Split(':',',');
            return int.Parse(v[0])*3600+int.Parse(v[1])*60+int.Parse(v[2])+int.Parse(v[3])/1000d;
        }
        const string stamp=@"([0-9]{1,4}:[0-5][0-9]:[0-5][0-9][,.][0-9]{3})";
        List<Subtitle> cues=[];
        foreach(var block in Regex.Split(data,@"\n[ \t]*\n+",RegexOptions.NonBacktracking)){
            var lines=block.Trim().Split('\n');int first=int.TryParse(lines[0],out _)?1:0;
            if(lines.Length<first+2)throw new IOException($"Text oder Zeit fehlt bei Eintrag {cues.Count+1}.");
            var match=Regex.Match(lines[first].Trim(),"^"+stamp+@"\s*-->\s*"+stamp+@"(\s+.*)?$",RegexOptions.NonBacktracking);
            if(!match.Success)throw new IOException($"Ungültige SRT-Zeiten bei Eintrag {cues.Count+1}.");
            cues.Add(new(Stamp(match.Groups[1].Value),Stamp(match.Groups[2].Value),string.Join("\n",lines.Skip(first+1)).Trim()));
            if(cues.Count>10000)throw new IOException("Zu viele Untertitel.");
        }
        return cues.ToArray();
    }
    void ImportSubs(object s,RoutedEventArgs e){
        var dlg=new OpenFileDialog{Filter="Untertitel (UTF-8)|*.srt"};
        if(dlg.ShowDialog(this)!=true)return;
        try{
            var input=ReadSrt(dlg.FileName);
            if(input.Length==0||input.All(c=>c.From>=Duration))throw new IOException("Keine Untertitel im Projektbereich gefunden.");
            ReplaceSubs([..state.Subs,..input],input[0]);
            if(input.Any(c=>c.To>Duration))Note("Untertitel außerhalb der Projektzeit bleiben im Projekt. Der Export endet mit dem Video.");
        }catch(Exception ex){Error(ex);}
    }
    void SaveSubs(object s,RoutedEventArgs e){
        var dlg=new SaveFileDialog{InitialDirectory=Options25.StartPath(Setup25.Export),Filter="Untertitel (UTF-8)|*.srt",DefaultExt=".srt",FileName="Untertitel.srt",OverwritePrompt=false};
        if(dlg.ShowDialog(this)!=true)return;
        try{
            string text=Engine.SubRip(state);
            if(!Engine.Local(dlg.FileName)||!dlg.FileName.EndsWith(".srt",StringComparison.OrdinalIgnoreCase)||File.Exists(dlg.FileName))throw new IOException("Bitte einen neuen lokalen SRT-Dateinamen wählen.");
            if(text.Length==0)throw new IOException("Keine Untertitel innerhalb der Projektzeit.");
            using(var file=new FileStream(dlg.FileName,FileMode.CreateNew,FileAccess.Write))file.Write(Encoding.UTF8.GetBytes(text));
            Note("Untertitel gespeichert   ·   "+dlg.FileName);
        }catch(Exception ex){Error(ex);}
    }
    static async Task<string> SpeechProcess(string program,string[] args,CancellationToken ct){
        var start=new ProcessStartInfo(program){CreateNoWindow=true,UseShellExecute=false,RedirectStandardError=true,RedirectStandardOutput=true,StandardErrorEncoding=Encoding.UTF8,StandardOutputEncoding=Encoding.UTF8,WorkingDirectory=Path.GetDirectoryName(program)!};
        foreach(string arg in args)start.ArgumentList.Add(arg);
        ct.ThrowIfCancellationRequested();
        using var proc=Process.Start(start)??throw new IOException("Sprachmodul startet nicht.");
        using var stop=ct.Register(()=>{try{proc.Kill(true);}catch{}});
        var output=proc.StandardOutput.ReadToEndAsync();var errors=proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();ct.ThrowIfCancellationRequested();
        string error=(await errors).Trim();var result=await output;
        if(proc.ExitCode!=0)throw new IOException((error.Length==0?"Das lokale Sprachmodul ist nicht verfügbar.":error[..Math.Min(error.Length,480)])+"\nBitte das vollständige Paket mit dem Ordner Werkzeuge entpacken. Siehe Liesmich.txt.");
        return result;
    }
    static Subtitle[] SpeechLines(string text){
        return text.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(line=>{
            var parts=line.Split('|');double start=long.Parse(parts[0])/1000d;
            return new Subtitle(start,start+long.Parse(parts[1])/1000d,Encoding.UTF8.GetString(Convert.FromBase64String(parts[2])).Trim());
        }).ToArray();
    }

    void AutoSubs(object s,RoutedEventArgs e){
        if(busy||System.Windows.Input.Mouse.Captured!=null)return;
        if(Current==null||!Clips.Any(c=>c.Media.Audio)){Note("Für automatische Untertitel mindestens einen Clip mit Ton auf V1 einfügen.");return;}
        Pause();OpenTool(7);
        var dialog=new SpeechDialog(this,state,index);
        if(dialog.ShowDialog()!=true||dialog.Chosen.Length==0)return;
        try{
            ReplaceSubs([..state.Subs,..dialog.Chosen],dialog.Chosen[0],state.Subs.Length==0||state.SubLanguage==dialog.TrackLanguage?dialog.TrackLanguage:"und");
            Note($"{dialog.Chosen.Length} Untertitel ergänzt. Strg+Z macht die gesamte Übernahme rückgängig.");
        }catch(Exception ex){Error(ex);}
    }
}
