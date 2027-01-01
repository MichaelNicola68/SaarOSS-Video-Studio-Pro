using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    static Range19[] SpeechCuts21(Subtitle[] lines){
        List<Range19> r=[];Subtitle? prev=null;
        foreach(var l in lines.OrderBy(l=>l.From)){
            if(prev!=null&&l.From-prev.To>1.3)r.Add(new(prev.To+.15,l.From-.15,"Sprechpause"));
            bool repeated=prev!=null&&l.From-prev.To<2&&prev.Text.Trim().Equals(l.Text.Trim(),StringComparison.OrdinalIgnoreCase);
            if(repeated||System.Text.RegularExpressions.Regex.IsMatch(l.Text,@"(?i)\b(ähm+|äh+|nochmal|noch mal|versprochen|quatsch)\b"))r.Add(new(l.From,l.To,"Bitte prüfen   ·   "+l.Text));
            prev=l;
        }
        return r.ToArray();
    }
    static Project Highlights21(Project p,Scan19 scan,string request,string title,bool fade,bool words){
        var m=System.Text.RegularExpressions.Regex.Match(request,@"(?i)(\d{1,4}(?:[.,]\d+)?)\s*(min|sek|s\b)");
        double target=m.Success?double.Parse(m.Groups[1].Value.Replace(',','.'),CultureInfo.InvariantCulture)*(m.Groups[2].Value.StartsWith("min",StringComparison.OrdinalIgnoreCase)?60:1):60;
        var remaining=Clamp(target,1,Engine.Length(p)<1?1:Engine.Length(p));
        List<Range19> selected=[];
        foreach(var h in scan.Hits.OrderByDescending(x=>x.Score)){
            if(remaining<.11)break;
            if(scan.Idle.Any(x=>x.A<=h.A&&x.B>=h.B))continue;
            double length=Min(h.Span,remaining);if(length<.1)continue;
            selected.Add(h with{B=h.A+length});remaining-=length;
        }
        if(selected.Count==0)throw new IOException("Keine bewegten Abschnitte gefunden. Unter Produktion → Highlights kannst du selbst auswählen.");
        var q=Edit19.Cut(p,selected,false);
        if(fade&&q.Clips.Length>1){
            var clips=q.Clips.Select((c,i)=>i==0||c.Transition>0?c:c with{Transition=1,Fade=.4}).ToArray();
            var before=CutPlanner.Times(q);var draft=q with{Clips=clips};var after=CutPlanner.Times(draft);
            double At(double t){int i=Max(0,Array.FindLastIndex(before,v=>v<=t));return Max(0,t-before[i]+after[i]);}
            q=draft with{Layers=q.Lanes.Select(l=>l with{At=At(l.At)}).ToArray(),Notes=q.Notes?.Select(n=>n with{At=At(n.At)}).ToArray(),Captions=q.Subs.Select(s=>s with{From=At(s.From),To=Max(At(s.From)+.05,At(s.To))}).ToArray()};
        }
        if(words&&title.Trim()!="")q=Edit19.Add(q,ArtStudio.Create(32,0,Min(3,Engine.Length(q))) with{Value=title.Trim()});
        return q;
    }
    async void Director21(){
        if(Current is not Clip cur)return;Pause();ReturnToEdit();
        var box=Sheet20("Lokale Regie");var w=Modal20("Regie",box,660);
        var command=new TextBox{Text="5 Minuten Highlights mit sanften Übergängen und Titel",Padding=new(9),MaxLength=220,ToolTip="Zieldauer z. B. 45 Sekunden oder 5 Minuten. Die Wörter Übergang und Titel aktivieren die Gestaltung."};
        var title=new TextBox{Text="Meine Highlights",MaxLength=90,Padding=new(9),ToolTip="Text der animierten Einblendung"};
        box.Children.Add(Text20("Highlights nach Bildbewegung und Originalton. Die Dauer ist ein Ziel vor den Blenden. Bestimmte Gegner und Siege werden nicht erkannt."));
        box.Children.Add(command);box.Children.Add(Text20("Einblendung"));box.Children.Add(title);
        int mode=-1;
        void Option(int id,string t,string desc,bool enabled=true){
            var b=Action20(t,desc,id==0);b.IsEnabled=enabled;box.Children.Add(b);b.Click+=(_,_)=>{mode=id;w.DialogResult=true;};
        }
        Option(0,"Highlight-Entwurf erstellen","Zieldauer und Schlüsselwörter auswerten. Ergebnis in neuem Reiter.");
        Option(1,"Sprechpausen und Wiederholungen prüfen","Untertitel oder lokales Whisper verwenden. Markierungen zur Prüfung setzen.");
        Option(2,"Sprachton auf V1 verbessern","Rauschfilter und Sprachklarheit für den gewählten Clip aktivieren.",cur.Media.Audio);
        Option(3,"Bewegung folgen und zoomen","Lokale Bildverfolgung mit 135 % Zoom im gewählten Clip.");
        Option(4,"Shorts-Entwurf mit Bewegung","Hochformat für den ausgewählten Clip. Die Kamera folgt der Bewegung.");
        box.Children.Add(Text20("Jeder Vorschlag öffnet eine Arbeitskopie in einem neuen Reiter. Speichere sie unter einem eigenen Namen.",13,"#77E1D2"));
        if(w.ShowDialog()!=true)return;
        await Work("Analysiere lokal …",async ct=>{
            var p=state;var at=ProjectTime;
            if(mode==0){
                string text=command.Text.ToLowerInvariant();
                var scan=await Analyze19(p,Note,ct);
                p=Highlights21(p,scan,text,title.Text,(text.Contains("überg")||text.Contains("blende"))&&!text.Contains("ohne über"),text.Contains("titel")&&!text.Contains("ohne titel"));at=0;
            }else if(mode==1){
                var subs=p.Subs.Length>0?p.Subs:(await Listen(p,-1,0,(_,text)=>Note(text),ct)).Lines;
                var r=SpeechCuts21(subs);if(r.Length==0)throw new IOException("Keine auffälligen Sprachsegmente erkannt.");
                p=p with{Captions=subs,Notes=(p.Notes??[]).Concat(r.Select(s=>new Bookmark(s.A,(s.Label+"  ·  bis "+Time(s.B))[..Min(160,(s.Label+"  ·  bis "+Time(s.B)).Length)],3))).Take(2000).ToArray()};at=r[0].A;
            }else{
                var a=p.Clips.ToArray();
                if(mode==2){
                    var level=cur.Level??new Automation();a[index]=cur with{Level=level with{Fx=(level.Fx??new SoundProfile()) with{Noise=2,Clarity=true}}};
                }else{
                    var c=mode==4?cur with{Game=new GameFrame(true,[]),FocusX=500,Transition=0,Blend=null}:cur;
                    var motion=await Tracking.Track(c,null,new Progress<double>(v=>Note($"Bewegung verfolgen   ·   {v:P0}")),ct);
                    a[index]=Tracking.Follow(c,motion,c.Start,mode==4?1:1.35,Engine.Wide(c.Media));
                    if(mode==4){p=new Project([a[index]],3,p.Fps);a=p.Clips;at=0;}
                }
                p=p with{Clips=a};
            }
            p=await Vault19.Validate(p,ct);
            await Swap21(-1,new(p,null,true,at,[],[],[],Guid.NewGuid().ToString("N")[..10]),false,ct);
            Note("Regieentwurf   ·   "+Time(Duration)+"   ·   Bitte Schnitt, Ton und Einblendungen prüfen.");
        });
    }
    static Layer Overlay21(double at,double len,string text,double x,double y,int type){
        string ink=type==0?"#62F2D8":type==1?"#FFD06C":"#FFFFFF";
        double size=type==0?130:type==1?98:62;
        var keys=new[]{new PoseKey(0,x,y,69,65),new PoseKey(len*.17,x,Max(0,y-.029),100,100),new PoseKey(len*.78,x,Max(0,y-.05),96,100),new PoseKey(len,x,Max(0,y-.1),90,0)};
        return new Layer("Text",text,at,len,X:x,Y:y,Scale:100,Style:new Lettering(Size:size,Ink:ink,Outline:true,Back:type==2),PathFx:new MotionPath(keys,[],Glow:true,Ink:ink));
    }
    static Layer[] Events21(string file,double offset,double duration){
        if(!Engine.Local(file)||new FileInfo(file).Length>256000)throw new IOException("Bitte eine lokale Ereignisdatei bis 256 KB wählen.");
        List<Layer> result=[];int n=0;
        foreach(string line in File.ReadLines(file)){
            n++;if(line.Trim()==""||line.StartsWith('#'))continue;
            string[] a=line.Split(';');
            double Num(int i,double def)=>a.Length<=i?def:double.TryParse(a[i].Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double t)&&double.IsFinite(t)?t:double.NaN;
            double t=Num(0,-1),x=Num(2,.5),y=Num(3,.85);
            if(a.Length is <2 or >4||a[1].Trim().Length is 0 or >48||!(t>=0&&t+offset<=duration-.1&&x>=0&&x<=1&&y>=0&&y<=1))throw new IOException("Zeit, Text oder Position in Zeile "+n+" prüfen.");
            bool click=a.Length==4;
            result.Add(Overlay21(offset+t,Min(.9,duration-offset-t),click?"◎ "+a[1]:a[1],x,y,click?0:2));
            if(result.Count>500)throw new IOException("Höchstens 500 Einblendungen.");
        }
        return result.ToArray();
    }
    void Title21(){
        if(Current==null)return;Pause();ReturnToEdit();
        double t=ProjectTime;if(t>Duration-.1){Note("Die gelbe Linie etwas vor dem Ende setzen.");return;}
        var box=Sheet20("Gaming und Titel");var w=Modal20("Einblendungen",box,590);
        var text=new TextBox{Text="12 870",MaxLength=72,Padding=new(8),ToolTip="Schadenszahl, Hinweis oder eigener Titel."};box.Children.Add(text);
        var row=new WrapPanel();box.Children.Add(row);Layer[]? add=null;
        void Add(string name,Func<Layer[]> make){
            var b=Action20(name,"An der gelben Linie als bearbeitbare Spur einfügen.");row.Children.Add(b);
            b.Click+=(_,_)=>{try{add=make();if(add.Length>0&&add.All(l=>!string.IsNullOrWhiteSpace(l.Value))){Edit19.Add(state,add);w.DialogResult=true;}}catch(Exception e){MessageBox.Show(w,e.Message);}};
        }
        var span=Min(1.5,Duration-t);
        Add("Schadenszahl",()=>[Overlay21(t,span,text.Text,.5,.5,1)]);
        Add("Hinweispfeil",()=>[Overlay21(t,span,"➜",.5,.5,0)]);
        Add("Maus hervorheben",()=>[Overlay21(t,span,"◎",.5,.5,0)]);
        foreach(var id in new[]{32,43,44,6,12,27})Add(ArtStudio.Names[id-1],()=>[ArtStudio.Create(id,t,Min(3,Duration-t)) with{Value=id>30?text.Text:ArtStudio.Names[id-1]}]);
        box.Children.Add(Text20("Für Maus und Tasten kannst du eigene Ereignisse importieren. Jede Zeile beginnt mit Sekunden ab der gelben Linie. Für Klicks ergänze X und Y von 0 bis 1. Es werden keine Eingaben mitgeschnitten."));
        box.Children.Add(Text20("0.5;Leertaste\n2.2;Klick;0.45;0.6",15,"#75E9D7"));
        var bottom=new WrapPanel();box.Children.Add(bottom);row=bottom;
        Add("Ereignisse laden …",()=>{var d=new OpenFileDialog{Filter="Ereignisse|*.csv;*.txt"};return d.ShowDialog(w)==true?Events21(d.FileName,t,Duration):[];});
        if(w.ShowDialog()==true&&add!=null)Commit([..Lanes,..add],Lanes.Length);
    }
}
