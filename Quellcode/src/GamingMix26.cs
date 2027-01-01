using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using static System.Math;
namespace Studio;

public partial class Editor {
    // Separate mic signal. This detector finds sustained activity, not words.
    internal static async Task<List<Passage>> Activity26(AudioTrack voice,double db,Action<double> report,CancellationToken ct){
        var c=voice.Source;
        using var pipe=new Pipe(Engine.MonitorInput(c.Media.Path,c.Start,c.Length,track:c.Media.Stream22),ct);
        byte[] raw=new byte[7680];var pcm=new float[1920];
        double limit=Pow(10,db/10),start=-1,last=0;
        List<Passage> spans=[];long frames=0;int blocks=0;
        void End(){
            if(start>=0&&last-start>=.10-1e-6)spans.Add(new(voice.At+start,Min(voice.End,voice.At+last)));
            start=-1;
        }
        while(true){
            int n=await pipe.Stream.ReadAtLeastAsync(raw,raw.Length,false,ct).ConfigureAwait(false);
            if(n<8)break;
            Buffer.BlockCopy(raw,0,pcm,0,n);
            double sum=0;for(int i=0;i<n/4;i++)sum+=pcm[i]*pcm[i];
            double time=frames/48000d;frames+=n/8;
            if(sum/(n/4)>=limit){
                if(start<0)start=time;
                last=frames/48000d;
            }else if(start>=0&&time-last>.14)End();
            if(++blocks%35==0)report(Min(1,time/c.Length));
        }
        End();await pipe.Process.WaitForExitAsync(ct).ConfigureAwait(false);
        if(pipe.Process.ExitCode!=0)throw new IOException("Die Kommentarspur konnte nicht gelesen werden.");
        return spans;
    }
    internal async Task<List<Passage>> Words26(AudioTrack voice,Action<double,string> update,CancellationToken ct){
        var words=await Listen(new([voice.Source]),0,0,update,ct);
        return words.Lines.Where(x=>x.Text.Any(char.IsLetterOrDigit)).Select(x=>new Passage(voice.At+x.From,Min(voice.End,voice.At+x.To))).ToList();
    }
    internal static List<Passage> Join26(IEnumerable<Passage> spans,double attack,double release){
        var result=new List<Passage>();
        foreach(var p in spans.OrderBy(s=>s.Start)){
            if(p.End<=p.Start)continue;
            if(result.Count>0&&p.Start-result[^1].End<=attack+release+.04)result[^1]=result[^1] with{End=Max(p.End,result[^1].End)};
            else result.Add(p);
        }
        return result;
    }
    // Compute ramps in project time before clipping them into source time, also across dissolves.
    internal static LevelPoint[] Duck26(AudioTrack bed,IEnumerable<Passage> ranges,int depth,double attack,double release){
        var keys=new List<LevelPoint>();
        void Add(double time,double v){
            var t=Round(Clamp(time-bed.At+bed.Source.Start,bed.Source.Start,bed.Source.End),6);
            var point=new LevelPoint(t,(int)Round(Clamp(v,depth,100)));
            if(keys.Count!=0&&t-keys[^1].Time<.00005)keys[^1]=point;else keys.Add(point);
        }
        foreach(var span in ranges){
            double a=span.Start-attack,b=span.End+release;
            if(a>=bed.End||b<=bed.At)continue;
            double first=Max(a,bed.At),last=Min(b,bed.End);
            double Value(double t)=>t<span.Start?depth+(100-depth)*(span.Start-t)/attack:t>span.End?depth+(100-depth)*(t-span.End)/release:depth;
            Add(first,Value(first));
            if(span.Start>first&&span.Start<last)Add(span.Start,depth);
            if(span.End>first&&span.End<last)Add(span.End,depth);
            Add(last,Value(last));
        }
        if(keys.Count>Engine.LevelLimit)throw new IOException("Zu viele Sprachabschnitte in einem Clip. Wähle eine längere Rückkehrzeit oder teile V1.");
        return keys.ToArray();
    }
}
public partial class AudioDesk {
    static readonly double[] fades26=[.25,.45,.8,1.2];
    static readonly int[] dips26=[15,25,40,55,70];
    void Init26(){
        Detection26.ItemsSource=new[]{"Mikrofonpegel   ·   −38 dBFS","Mikrofonpegel   ·   −46 dBFS","Mikrofonpegel   ·   −30 dBFS","Spracherkennung   ·   Deutsch"};
        Detection26.SelectedIndex=0;
        Volume26.ItemsSource=dips26.Select(i=>i+" %").ToArray();Volume26.SelectedIndex=1;
        Return26.ItemsSource=fades26.Select(d=>$"{d*1000:0} ms").ToArray();Return26.SelectedIndex=1;
        foreach(var c in new[]{Detection26,Volume26,Return26})c.SelectionChanged+=Edited;
        foreach(var c in new[]{Polish26,Match26,Protect26,Include26})c.Click+=Edited;
    }
    AudioTrack[] Voices26(){
        if(Target is not {} mic||mic.Id<0)return [];
        if(Include26.IsChecked!=true||original.Lanes[mic.Id].Follow22==null)return [mic];
        return tracks.Where(a=>a.Id>=0&&original.Lanes[a.Id].Follow22.HasValue&&!a.Silent&&
             a.Source.Media.Stream22==mic.Source.Media.Stream22&&string.Equals(a.Source.Media.Path,mic.Source.Media.Path,StringComparison.OrdinalIgnoreCase)).OrderBy(v=>v.At).ToArray();
    }
    AudioTrack[] Beds26()=>tracks.Where(t=>t.Id<0&&!t.Silent).OrderBy(t=>t.At).ToArray();
    void Ready26(){
        bool linked=Target is {Id:>=0} mic&&original.Lanes[mic.Id].Follow22!=null;
        Include26.IsEnabled=linked;
        var voices=Voices26();var beds=Beds26();
        bool valid=voices.Length>0&&Target?.Silent==false&&beds.Length>0&&!original.MainMuted&&original.MainGain>0&&!original.MasterMuted&&original.Master>0;
        Analyze.IsEnabled=valid;Show(Reset,false);
        Summary.Text=valid?$"Kommentar   ·   {voices.Length}   /   Spielclips   ·   {beds.Length}":"Getrennte Tonquellen benötigt";
        Detail.Text=valid?"Die Absenkung folgt dem Kommentar über die Schnitte auf V1. Vorhandene automatische Absenkungen werden in betroffenen Clips ersetzt. Deine Lautstärkepunkte bleiben erhalten.\n\nDie Pegelerkennung reagiert auch auf andere Geräusche. Bei einer lauten Umgebung kannst du die lokale Spracherkennung wählen.":"Wähle eine hörbare Kommentarspur und aktiviere den Originalton auf V1 / A1. Auch der Master muss hörbar sein. Bei nur einer gemischten Tonspur ist keine getrennte Absenkung möglich.";
        Status.Text=valid?"Erst „Mix prüfen“, dann vergleichen und übernehmen.":"Projekt unverändert.";
    }
    async Task Mix26(Action<double,string> update,CancellationToken ct){
        var voices=Voices26();var beds=Beds26();
        if(original.Rows is {LockAudio:true} or {LockVideo:true})throw new IOException("Entsperre V1 und A1 vor der Bearbeitung.");
        if((Polish26.IsChecked==true||Match26.IsChecked==true)&&voices.Any(v=>original.Lanes[v.Id].Locked))
            throw new IOException("Kommentarspur gesperrt. Entsperre sie oder schalte die beiden Stimmoptionen aus.");
        int algorithm=Detection26.SelectedIndex,depth=dips26[Volume26.SelectedIndex];
        double release=fades26[Return26.SelectedIndex];const double attack=.18;
        var next=original;var events=new List<Passage>();int processed=0;
        for(int i=0;i<voices.Length;i++){
            var mic=voices[i];int number=i;
            ct.ThrowIfCancellationRequested();
            void Report(double fraction,string text)=>update(.52*(number+fraction)/voices.Length,$"Kommentar {number+1} von {voices.Length}   ·   {text}");
            Report(.001,"Aktivität messen …");
            var activity=new Progress<double>(p=>Report(p*.65,"Pegel messen …"));
            var spans=algorithm==3?await editor.Words26(mic,(p,s)=>Report(.65*p,s),ct):
                await Task.Run(()=>Editor.Activity26(mic,algorithm==0?-38:algorithm==1?-46:-30,p=>((IProgress<double>)activity).Report(p),ct),ct);
            ct.ThrowIfCancellationRequested();
            if(spans.Count==0)continue;
            events.AddRange(spans);
            var fx=mic.Profile;
            if(Polish26.IsChecked==true)fx=fx with{Noise=Max(1,fx.Noise),Clarity=true};
            if(Match26.IsChecked==true&&mic.Source.Length>=.4){
                var solo=mic.Solo(mic.Apply(next,fx));
                var progress=new Progress<double>(p=>Report(.65+.35*p,"Stimme angleichen …"));
                var voice=await Task.Run(()=>Editor.ScanMix(solo,progress,ct),ct);
                fx=fx with{TrimDb=Round(Clamp(fx.TrimDb+voice.Adjust(-16,-2),-48,18),1)};
            }
            if(fx!=mic.Profile)next=mic.Apply(next,fx);
            processed++;
        }
        var ranges=Editor.Join26(events,attack,release);
        if(!ranges.Any(r=>beds.Any(b=>b.At<r.End&&b.End>r.Start)))throw new IOException("Keine überlappende Aktivität erkannt. Prüfe das Mikrofon oder wähle eine empfindlichere Schwelle.");
        int n=0;
        foreach(var bed in beds){
            var keys=Editor.Duck26(bed,ranges,depth,attack,release);
            if(keys.Length==0)continue;
            next=bed.Apply(next,bed.Profile with{Dip=keys});n++;
        }
        double change=0;
        if(Protect26.IsChecked==true){
            var prog=new Progress<double>(p=>update(.52+.47*p,"Spitzen der neuen Mischung prüfen …"));
            update(.52,"Spitzen der neuen Mischung prüfen …");
            var level=await Task.Run(()=>Editor.ScanMix(next,prog,ct),ct);
            ct.ThrowIfCancellationRequested();
            change=Min(0,Floor((-2-level.Peak)*10)/10);
            if(next.FinishDb+change< -48)throw new IOException("Die Mischung ist zu laut. Bitte senke den Master manuell ab.");
            next=next with{FinishDb=next.FinishDb+change};
        }
        ct.ThrowIfCancellationRequested();
        Summary.Text=$"{n} {(n==1?"Spielclip":"Spielclips")}   ·   {ranges.Count} {(ranges.Count==1?"Abschnitt":"Abschnitte")}   ·   {depth} % Restpegel";
        Detail.Text=$"Kommentar in {processed} von {voices.Length} Teilen erkannt. Der Spielton sinkt in 180 ms und kehrt in {release*1000:0} ms zurück."+
            (Protect26.IsChecked==true?$"\nSpitzen geprüft   ·   Master-Korrektur {change:0.0} dB":"\nSpitzenprüfung aus.")+
            "\n\nKlicke zum Vergleichen auf eine Stelle. Der Hörvergleich beginnt kurz vor dem Kommentar.";
        DrawMix26(ranges,depth,release);
        double first=ranges.First(r=>beds.Any(b=>b.At<r.End&&b.End>r.Start)).Start;
        Propose(next,Max(0,first-.8));
        Bar.Value=100;
    }
    void DrawMix26(List<Passage> spans,int depth,double release){
        var graph=new Canvas{Width=460,Height=106,Background=Ink("#101725"),ClipToBounds=true};
        double length=Engine.Length(original);
        double X(double t)=>Clamp(460*t/length,0,460);
        var curve=new Polyline{Stroke=Ink("#73E7D1"),StrokeThickness=2.3};
        curve.Points.Add(new(0,40));
        foreach(var bed in Beds26()){
            double x=X(bed.At);
            graph.Children.Add(new Line{X1=x,X2=x,Y1=0,Y2=106,Stroke=Ink("#425266")});
        }
        foreach(var span in spans){
            double x=X(span.Start),y=X(span.End),low=40+(100-depth)*.54;
            var mark=new Rectangle{Width=Max(2,y-x),Height=12,Fill=Ink("#B9A1FF"),RadiusX=2,RadiusY=2};
            Canvas.SetLeft(mark,x);Canvas.SetTop(mark,12);graph.Children.Add(mark);
            curve.Points.Add(new(X(span.Start-.18),40));curve.Points.Add(new(x,low));curve.Points.Add(new(y,low));curve.Points.Add(new(X(span.End+release),40));
        }
        curve.Points.Add(new(460,40));graph.Children.Add(curve);
        Findings.Children.Add(new TextBlock{Text="Kommentar   /   Absenkung auf V1",Foreground=Ink("#CDBFFD"),Margin=new(0,2,0,8)});
        Findings.Children.Add(new Viewbox{Child=graph,Margin=new(0,0,0,10)});
        foreach(var p in spans.Take(120)){
            var b=new Button{Content=$"◷    {Stamp(p.Start)}   –   {Stamp(p.End)}       ·       {p.End-p.Start:0.0} s",HorizontalContentAlignment=HorizontalAlignment.Left,Margin=new(0,0,0,4),ToolTip="Hörvergleich auf diese Stelle setzen."};
            b.Click+=(_,_)=>{Position=Max(0,p.Start-.8);ListenAt.Text="Hörvergleich ab "+Stamp(Position)+"   ·   bis zu 10 Sekunden";};
            Findings.Children.Add(b);
        }
        if(spans.Count>120)Findings.Children.Add(new TextBlock{Text="Die Liste zeigt die ersten 120 Abschnitte. Der Mix umfasst alle."});
    }
}
