using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
using static System.Math;
namespace Studio;

public partial class Editor {
    void NewTitle28(object s,RoutedEventArgs e)=>OpenTitle28(-1);
    void ModifyTitle28(object s,RoutedEventArgs e)=>OpenTitle28(selected);
    void OpenTitle28(int lane){
        if(Current==null||busy)return;
        if(lane>=0&&(lane>=Lanes.Length||Lanes[lane].Art<45))return;
        if(lane>=0&&Lanes[lane].Locked){LockedNote();return;}
        if(lane<0&&Lanes.Length>=500){Note("Höchstens 500 zusätzliche Spuren möglich.");return;}
        Pause();ReturnToEdit();
        if(Duration<.05){Note("Für einen Titel muss das Projekt mindestens 0,05 Sekunden lang sein.");return;}
        var before=state;
        var dialog=new TitleDesk28(this,before,InsertionTime,lane<0?null:Lanes[lane]);
        if(dialog.ShowDialog()!=true||dialog.Result is not {} l||state!=before)return;
        ApplyTitle28(l,lane);
    }
    void ApplyTitle28(Layer l,int lane){
        if(lane<0)Insert(l);
        else{
            if(lane>=Lanes.Length||Lanes[lane].Locked){LockedNote();return;}
            var next=Lanes.ToArray();next[lane]=l;Commit(next,lane);
        }
        Note(Titles28.Name(l.Art)+"   ·   "+Time(l.At)+"   ·   "+l.Duration.ToString("0.##")+" s   ·   Strg+Z für Rückgängig");
    }
}
public partial class TitleDesk28:Window {
    readonly Project project;
    readonly Layer? existing;
    readonly double total,at;
    readonly int w,h;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(40)};
    readonly Stopwatch clock=new();
    readonly List<Button> colors=[];
    static readonly string[] palette=["#60E4D2","#7FBAFF","#BDACFF","#FC718B","#FFAF55","#FFCF81","#FFFFFF"];
    static readonly string[] names=["Türkis","Blau","Violett","Koralle","Orange","Gold","Weiß"];
    static Brush Ink(string s)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));
    static string Num(double n)=>n.ToString("0.###");
    BitmapSource? bg;
    CancellationTokenSource? still;
    Layer? model,draft;
    internal Layer? Result;
    bool sync=true,custom,retime,running=true;
    double cursor,lastAt=-1;
    string accent="";
    int idx;
    internal TitleDesk28(Editor host,Project p,double time,Layer? item){
        Owner=host;project=p;total=Engine.Length(p);at=time;existing=item;
        InitializeComponent();
        Width=Min(Width,SystemParameters.WorkArea.Width-18);Height=Min(Height,SystemParameters.WorkArea.Height-20);
        foreach(var type in new[]{typeof(Button),typeof(Slider),typeof(ComboBox),typeof(ComboBoxItem),typeof(ScrollBar)})
            Resources[type]=host.FindResource(type);
        Apply.Style=(Style)host.FindResource("Accent");
        if(item!=null){Apply.Content="Änderungen übernehmen";custom=retime=true;}
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        var (sw,sh)=Engine.Size(p);(w,h)=MotionCanvas.Size(sw,sh,960);
        Info.Text=$"{sw} × {sh}    ·    {p.Fps} Bilder/s";
        Group.ItemsSource=Titles28.Groups;Group.SelectedIndex=item==null?1:(item.Art-45)/3;
        Position.ItemsSource=new[]{"Wie im Entwurf","Unten links","Unten mittig","Unten rechts","Mitte","Oben links","Oben mittig","Oben rechts"};
        for(int i=0;i<palette.Length;i++){
            int n=i;
            var dot=new Button{Background=Ink(palette[n]),Padding=new(0),Margin=new(0,0,5,0),Foreground=Ink("#081321"),ToolTip=names[n]+" als Akzentfarbe verwenden."};
            dot.Click+=(_,_)=>{accent=palette[n];Update28();};Colors28.Children.Add(dot);colors.Add(dot);
        }
        Group.SelectionChanged+=(_,_)=>{if(!sync)Select28(Group.SelectedIndex*3);};
        Main.TextChanged+=(_,_)=>{if(!sync){custom=true;Update28();}};
        Sub.TextChanged+=(_,_)=>{if(!sync){custom=true;Update28();}};
        Reset.Click+=(_,_)=>{sync=true;custom=false;DefaultText();sync=false;Update28();};
        Start.TextChanged+=(_,_)=>{if(!sync){retime=true;Update28();}};
        Length.TextChanged+=(_,_)=>{if(!sync){retime=true;Update28();}};
        Breadth.ValueChanged+=(_,_)=>Update28();Ramp.ValueChanged+=(_,_)=>Update28();
        Position.SelectionChanged+=(_,_)=>Update28();
        First.Click+=(_,_)=>Place28(0);Here.Click+=(_,_)=>Place28(1);End.Click+=(_,_)=>Place28(2);
        Guides.Checked+=(_,_)=>Paint();Guides.Unchecked+=(_,_)=>Paint();
        Play.Click+=(_,_)=>Run(!running);Restart.Click+=(_,_)=>{cursor=0;Run(true);Paint();};
        Progress.ValueChanged+=(_,_)=>{if(!sync){Run(false);cursor=Progress.Value;Paint();}};
        Apply.Click+=(_,_)=>{if(draft!=null){Result=draft;DialogResult=true;}};
        timer.Tick+=(_,_)=>{
            double dt=clock.Elapsed.TotalSeconds;clock.Restart();
            if(running&&draft!=null){cursor=(cursor+dt)%draft.Duration;Paint();}
        };
        Loaded+=(_,_)=>{Select28(item?.Art-45??3,true);clock.Restart();timer.Start();};
        Closed+=(_,_)=>{timer.Stop();still?.Cancel();};
        host.GuideTips(this);
    }
    void Run(bool on){running=on;Play.Content=on?"Ⅱ":"▶";clock.Restart();}
    void DefaultText(){var s=Titles28.Styles[idx];Main.Text=s.Main;Sub.Text=s.Second;}
    internal void Select28(int id,bool initial=false){
        if(id<0||id>=Titles28.Styles.Length)return;
        if(!initial&&idx==id&&model!=null){cursor=0;Run(true);Paint();return;}
        sync=true;idx=id;
        Group.SelectedIndex=id/3;
        var s=Titles28.Styles[id];
        var basis=Titles28.New(id,0,Min(s.Seconds,total),h>w);
        model=initial&&existing!=null?existing:basis;
        if(initial&&existing!=null){
            var words=existing.Value.Replace("\r","").Split('\n',2);Main.Text=words[0];Sub.Text=words.Length==2?words[1]:"";
        }else if(!custom)DefaultText();
        if(!retime||initial){
            double t=existing?.At??(id>=9?Max(0,total-s.Seconds):id>=6?0:at);
            Start.Text=Num(t);Length.Text=Num(existing?.Duration??Min(s.Seconds,total-t));
        }
        SubLabel.Text=id==11?"Pro Zeile    ·    Rolle | Name":id==10?"Mitwirkende    ·    eine Zeile pro Eintrag":"Unterzeile";
        Heading.Text=s.Name;accent=model.Title28!.Accent;Ramp.Value=model.Title28.Ramp;
        Breadth.Value=model.Scale;Position.SelectedIndex=0;
        Position.IsEnabled=Breadth.IsEnabled=existing?.PathFx==null;
        Cards.Children.Clear();
        for(int i=id/3*3;i<id/3*3+3;i++){
            int n=i;var item=Titles28.Styles[i];var sample=Titles28.New(i,0,item.Seconds) with{Scale=100};
            var panel=new StackPanel{Width=153};
            var img=new Image{Source=ArtStudio.Paint(sample,640,360,item.Seconds*.42,360),Height=82,Stretch=Stretch.Uniform};
            panel.Children.Add(new Border{Background=Ink("#0A111F"),CornerRadius=new(5),Child=img});
            panel.Children.Add(new TextBlock{Text=(idx==i?"✓  ":"")+item.Name,Margin=new(3,5,0,1),FontWeight=FontWeights.SemiBold,Foreground=Ink(idx==i?"#81F4D6":"#E3E9F3")});
            var btn=new Button{Content=panel,Padding=new(6),Margin=new(0,0,0,9),Background=Ink(i==idx?"#19463F":"#263142"),ToolTip=item.Name+" wählen. Eigener Text bleibt erhalten."};
            btn.Click+=(_,_)=>Select28(n);Cards.Children.Add(btn);
        }
        sync=false;cursor=0;Run(true);Update28();
    }
    static bool Read(TextBox input,out double number)=>double.TryParse(input.Text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out number)&&double.IsFinite(number);
    void Place28(int mode){
        double duration=Read(Length,out var x)&&x>=.05?Min(total,x):Min(total,Titles28.Styles[idx].Seconds);
        double t=mode==0?0:mode==1?at:total-duration;
        retime=true;sync=true;Start.Text=Num(t);Length.Text=Num(Min(duration,total-t));sync=false;Update28();
    }
    void Update28(){
        if(sync||model==null)return;
        for(int i=0;i<colors.Count;i++)colors[i].Content=accent==palette[i]?"✓":"";
        SizeInfo.Text=Breadth.Value.ToString("0")+" %";SpeedInfo.Text=Num(Ramp.Value)+" s";
        string text=Main.Text.Trim()+(string.IsNullOrWhiteSpace(Sub.Text)?"":"\n"+Sub.Text.Replace("\r","").Trim());
        Apply.IsEnabled=false;Status.Foreground=Ink("#FFBF8A");draft=null;
        if(string.IsNullOrWhiteSpace(Main.Text)||text.Length>400){Status.Text="Bitte einen Titel eingeben. Titel und Unterzeile dürfen zusammen höchstens 400 Zeichen haben.";return;}
        if(!Read(Start,out double t)||!Read(Length,out double span)||span<.05||t+span>total+.001||t>=total||Min(span,total-t)<.049999){
            Status.Text=$"Bitte Start und Dauer prüfen. Das Projekt endet nach {Num(total)} Sekunden. Mit „Ende“ passt du den Titel ein.";return;
        }
        int pos=Position.SelectedIndex;
        double x=pos==0?model.X:pos is 1 or 5?.11:pos is 3 or 7?.89:.5;
        double y=pos==0?model.Y:pos<4?.87:pos==4?.5:.13;
        draft=(existing??model) with{At=t,Duration=Max(.05,Min(span,total-t)),X=x,Y=y,Scale=Breadth.Value,Value=text,
            Title28=new(accent,Ramp.Value),Art=idx+45,Style=model.Style};
        Apply.IsEnabled=true;Status.Foreground=Ink("#9FDCCD");
        Status.Text=$"{Num(t)} – {Num(t+draft.Duration)} s    ·    "+(existing!=null?"Ändert nur die gewählte Spur.":"Neue Textspur. Dein Video bleibt erhalten.");
        if(existing?.PathFx!=null)Status.Text="Der vorhandene Bewegungspfad bestimmt Position und Breite.";
        if(lastAt!=t){lastAt=t;_=Still28(t);}
        if(cursor>=draft.Duration)cursor=draft.Duration*.5;
        Paint();
    }

    async Task Still28(double t){
        still?.Cancel();using var op=still=new CancellationTokenSource();
        bg=null;Caption.Text="Standbild von V1 wird geladen …";
        try{
            await Task.Delay(170,op.Token);
            var starts=CutPlanner.Times(project);
            int i=Max(0,Array.FindLastIndex(starts,time=>time<=t));
            var clip=project.Clips[i];double local=clip.Start+Max(0,t-starts[i]);
            var image=await Task.Run(async ()=>{
                try{return await Tracking.Still(clip,local,1080,false,op.Token,true);}
                catch(IOException) when(clip.Media.Codec=="av1"&&!op.IsCancellationRequested){return await Tracking.Still(clip,local,1080,false,op.Token);}
            },op.Token);
            if(!op.IsCancellationRequested){
                bg=BlendPreview.Fit(image,w,h);
                Caption.Text="Animation auf dem V1-Standbild am Titelstart. Den gesamten Schnitt siehst du in der Projektvorschau.";
                Paint();
            }
        }catch(OperationCanceledException){}
        catch(Exception){if(!op.IsCancellationRequested)Caption.Text="V1-Standbild nicht verfügbar. Die Animation läuft auf dunklem Hintergrund.";}
        finally{if(still==op)still=null;}
    }
    void Paint(){
        if(draft is not {} l||sync)return;
        sync=true;Progress.Maximum=l.Duration;Progress.Value=cursor;sync=false;
        Stamp.Text=$"{cursor:0.00}  /  {l.Duration:0.00} s";
        var v=new DrawingVisual();
        using(var dc=v.RenderOpen()){
            if(bg!=null)dc.DrawImage(bg,new(0,0,w,h));
            if(l.PathFx is {} path){
                var layout=MotionCanvas.Place(l,w,h,cursor,null);
                dc.DrawImage(MotionCanvas.Render(layout,path,w,h),new(0,0,w,h));
            }else{
                var (a,b)=Engine.ArtSize(l,w,h);
                double x=(w-a)*l.X,y=(h-b)*l.Y,alpha=l.Alpha/100d,phase=Min(1,cursor/Engine.MotionTime(l));
                switch(l.Motion){
                    case 1:alpha*=Min(phase,(l.Duration-cursor)/Engine.MotionTime(l));break;
                    case 2:x=-a+(x+a)*phase;break;
                    case 3:y=h+(y-h)*phase;break;
                    case 4:x=w-(w+a)*cursor/l.Duration;break;
                }
                dc.PushOpacity(Clamp(alpha,0,1));
                dc.DrawImage(ArtStudio.Paint(l,w,h,cursor,960),new(x,y,a,b));dc.Pop();
            }
            if(Guides.IsChecked==true)dc.DrawRectangle(null,new Pen(Ink("#A5F1DC"),1){DashStyle=DashStyles.Dash},new(w*.05,h*.05,w*.9,h*.9));
        }
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(v);View.Source=bmp;
    }
    internal Layer? Draft28=>draft;
    internal bool Ready28=>bg!=null;
}
