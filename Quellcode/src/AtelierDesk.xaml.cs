using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Diagnostics;
using static System.Math;
namespace Studio;

internal sealed record FxPreset(string Name,FxDesign Design,string Text,double Seconds,int Strength,int Scale,double Y,Lettering? Style=null){
    public bool Valid=>Name is {Length:>0 and <=40}&&Design is {Valid:true}&&Text is {Length:>0 and <=400}&&Seconds is >=.05 and <=8640000&&Strength is >=0 and <=100&&Scale is >=1 and <=100&&Y is >=0 and <=1&&(Style==null||Engine.ValidStyle(Style));
    internal static FxPreset Make(int id)=>new(FxDesign.Names[id],FxDesign.Default(id),id switch{13=>"POLARLICHT",14=>"KAPITEL  01",15=>"SPIELSTART",16=>"DIE HIGHLIGHTS",17=>"NACHTFLUG",_=>"SaarOSS Video Studio"},id<6?1:4,100,id<12?100:80,id==14?.85:.5);
    public Layer Build(double at)=>ArtStudio.Build(Design,Text,at,Seconds,Strength,Scale,Y,Style);
}
internal sealed class BlendPreview{
    readonly byte[] both,output;readonly int w,h;
    public static BitmapSource Fit(BitmapSource source,int w,int h){
        var visual=new DrawingVisual();
        double k=Min(w/(double)source.PixelWidth,h/(double)source.PixelHeight),a=k*source.PixelWidth,b=k*source.PixelHeight;
        using(var dc=visual.RenderOpen()){dc.DrawRectangle(Brushes.Black,null,new(0,0,w,h));dc.DrawImage(source,new((w-a)*.5,(h-b)*.5,a,b));}
        var image=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }
    public BlendPreview(BitmapSource a,BitmapSource b,int width,int height){
        w=width;h=height;
        int n=w*h*4;both=new byte[n*2];output=new byte[n];
        Fit(b,w,h).CopyPixels(both,w*4,0);Fit(a,w,h).CopyPixels(both,w*4,n);
    }
    public BitmapSource Frame(FxDesign style,double phase){
        Engine.Frame(both,output,w,h,Min(.99998,phase),[new(0,1,51+style.Id,style)]);
        var img=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,output,w*4);img.Freeze();return img;
    }
}
public partial class Editor {
    string FxPath=>Path.Combine(Home16,"Effektstudio.json");
    async void Atelier(object sender,RoutedEventArgs e){
        if(busy||Current==null){Note("Lade zuerst einen V1-Clip oder die Testclips.");return;}
        Pause();ReturnToEdit();StopDemo();
        int right=HasJoin?markedJoin:Max(1,index);
        var edit=sender==EditDesign?Item:null;
        if(edit?.Locked==true){LockedNote();return;}
        var p=state;double time=Seek.Value;int lane=selected;
        double at=edit?.At??InsertionTime;
        var current=Current!;
        BitmapSource? still=null,a=null,b=null;
        await Work("Vorschau für das Effektstudio laden …",async ct=>{
            still=await Tracking.Still(OfflineView(current),time,960,false,ct);
            if(right>=Clips.Length||edit!=null)return;
            var l=OfflineView(Clips[right-1]);var r=OfflineView(Clips[right]);
            a=await Tracking.Still(l,l.End-.08,720,false,ct);
            b=await Tracking.Still(r,r.Start,720,false,ct);
        });
        if(still==null||state!=p)return;
        try{
            var d=new AtelierDesk(this,p,at,right,edit,still,a,b,FxPath,page==3||HasJoin);
            if(d.ShowDialog()!=true||state!=p)return;
            ApplyAtelier(d.Result,at,right,edit==null?-1:lane);
        }catch(Exception ex){Error(ex);}
    }
    void ApplyAtelier(FxPreset item,double at,int right,int edit){
        if(!item.Valid)return;
        ClearGroup();
        if(item.Design.Id<6){
            if(right<1||right>=Clips.Length||MainLocked())return;
            var a=Clips.ToArray();
            int max=Engine.MaxFadeFrames(a,right,state.Fps);
            if(max<state.Fps/10)return;
            a[right]=a[right] with{Transition=51+item.Design.Id,Blend=item.Design,Fade=Clamp(Round(item.Seconds*state.Fps),state.Fps/10,max)/state.Fps};
            Replace(a,right);ReplayJoin();
            Note(item.Name+"   ·   Übergang vor Clip "+(right+1)+" übernommen.");
        }else{
            Layer next=item.Build(at);
            if(edit>=0){
                if(edit>=Lanes.Length||Lanes[edit].Locked){LockedNote();return;}
                var layers=Lanes.ToArray();var prior=layers[edit];
                layers[edit]=prior with{Value=next.Value,Design=next.Design,Style=next.Style,Art=next.Art,Title28=next.Title28,Scale=next.Scale,Alpha=next.Alpha,Y=next.Y,Duration=next.Duration};
                Commit(layers,edit);
            }else{
                if(Lanes.Length>=500){Note("Maximal 500 Zusatzspuren.");return;}
                Insert(next);
            }
            Note(item.Name+"   ·   "+(edit>=0?"Spur geändert.":"Neue Spur an der gelben Linie eingefügt.")+" Strg+Z macht den Schritt rückgängig.");
        }
    }
}

public partial class AtelierDesk:Window {
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(42)};
    readonly Stopwatch watch=new();
    readonly Dictionary<string,(Slider input,TextBlock label,StackPanel row)> controls=[];
    readonly string file;
    readonly List<FxPreset> library=[];
    readonly BitmapSource still;
    readonly BlendPreview? blend;
    readonly int w,h,right,fps,maxFrames;
    readonly double available,at;
    readonly Layer? edit;
    readonly Button[] tabs;
    bool sync=true,blocked,ticking=true;
    int tab;double progress=.4;
    FxPreset basis=FxPreset.Make(6);
    internal FxPreset Result{get;private set;}=FxPreset.Make(6);
    internal int Count=>library.Count;
    static Brush Ink(uint rgb)=>new SolidColorBrush(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
    internal AtelierDesk(Editor owner,Project p,double start,int target,Layer? existing,BitmapSource source,BitmapSource? a,BitmapSource? b,string path,bool joins){
        Owner=owner;InitializeComponent();edit=existing;file=path;right=target;fps=p.Fps;at=start;
        Width=Min(Width,SystemParameters.WorkArea.Width-18);Height=Min(Height,SystemParameters.WorkArea.Height-20);
        foreach(var type in new[]{typeof(Button),typeof(Slider),typeof(CheckBox),typeof(TextBox),typeof(ScrollBar)})Resources[type]=owner.FindResource(type);
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        available=Max(.05,Engine.Length(p)-start);
        var size=Engine.Size(p);(w,h)=MotionCanvas.Size(size.w,size.h,800);
        still=BlendPreview.Fit(source,w,h);
        if(a!=null&&b!=null&&target>0&&target<p.Clips.Length){
            blend=new(a,b,w,h);maxFrames=Engine.MaxFadeFrames(p.Clips,target,fps);
        }
        foreach(uint color in new uint[]{0x58F1CD,0x73C6FF,0xB497FF,0xFF7098,0xFF924D,0xFBD279}){
            var box=new Button{Background=Ink(color),Height=25,Margin=new Thickness(2),ToolTip=$"Akzentfarbe #{color:X6} verwenden."};
            box.Click+=(_,_)=>Hex.Text=$"#{color:X6}";Inks.Children.Add(box);
        }
        Add("Dauer",.1,30,.1,"Länge in Sekunden. Bei Blenden begrenzen die benachbarten Clips die Dauer.");
        Add("Tempo",25,250,1,"Bewegung beschleunigen oder verlangsamen. Bei Übergängen ändert sich der Verlauf der Blende.");
        Add("Größe",25,220,1,"Größe der Partikel oder Schrift. Bei Blenden ändert sich die Breite der Lichtkante.");
        Add("Dichte",5,100,1,"Zahl der Partikel oder der Segmente im Übergang.");
        Add("Deckkraft",0,100,1,"Stärke der eingefügten Ebene.");
        Add("Breite",1,100,1,"Breite der Ebene relativ zum Projektbild.");
        Add("Höhe",0,100,1,"Vertikale Position der Ebene. Bei voller Bildhöhe bleibt sie mittig.");
        tabs=[Tab0,Tab1,Tab2,Tab3];
        Read();
        FxPreset initial=FxPreset.Make(joins?0:6);
        if(existing?.Design is {} fx){
            initial=new(FxDesign.Names[fx.Id],fx,fx.Id>=12?existing.Value:"SaarOSS",existing.Duration,existing.Alpha,(int)Round(existing.Scale),existing.Y,existing.Style);
            Tab0.IsEnabled=false;
        }else if(joins&&blend!=null&&p.Clips[target] is {Transition:>=51} c){
            int id=c.Transition-51;initial=FxPreset.Make(id) with{Design=c.Blend?.Id==id?c.Blend:FxDesign.Default(id),Seconds=c.Fade};
        }
        ShowTab(initial.Design.Id/6);Pick(initial);owner.GuideTips(this);
        timer.Tick+=(_,_)=>{
            if(!ticking)return;
            progress=(progress+watch.Elapsed.TotalSeconds/Max(1.5,Result.Seconds))%1;watch.Restart();Paint();
        };
        Loaded+=(_,_)=>{watch.Restart();timer.Start();};
        Closed+=(_,_)=>{timer.Stop();watch.Stop();};
    }
    void Add(string name,double min,double max,double tick,string hint){
        var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=tick,IsSnapToTickEnabled=true,ToolTip=hint};
        var row=new StackPanel{Margin=new Thickness(0,9,0,0)};
        var caption=new TextBlock{Margin=new Thickness(0,0,0,2)};
        row.Children.Add(caption);row.Children.Add(slider);Sliders.Children.Add(row);
        controls[name]=(slider,caption,row);slider.ValueChanged+=Adjust;
    }
    Slider S(string name)=>controls[name].input;
    void Tab(object s,RoutedEventArgs e){
        int n=int.Parse((string)((Button)s).Tag);ShowTab(n);
        if(n<3)Pick(FxPreset.Make(6*n));
        else if(library.FirstOrDefault(x=>edit==null||x.Design.Id>=6) is {} first)Pick(first);
    }
    void ShowTab(int n){
        tab=n;Shelf.Children.Clear();Remove.Visibility=Visibility.Collapsed;
        for(int i=0;i<4;i++){tabs[i].Background=Ink(i==n?0x21534Fu:0x252E40);tabs[i].Foreground=Ink(i==n?0x7FFFE6u:0xDCE6F2);}
        IEnumerable<FxPreset> entries=n==3?library:Enumerable.Range(n*6,6).Select(FxPreset.Make);
        foreach(var item in entries){
            var f=item.Design;
            var row=new DockPanel{Width=188};
            var icon=new Image{Source=Thumb(item),Width=70,Height=46,Stretch=Stretch.UniformToFill,ClipToBounds=true};
            row.Children.Add(icon);
            var col=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,0,0)};
            col.Children.Add(new TextBlock{Text=item.Name,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
            col.Children.Add(new TextBlock{Text=new[]{"Übergang","Partikel","Titel"}[f.Id/6],Foreground=Ink(0x99ADC4),FontSize=11});
            row.Children.Add(col);
            var button=new Button{Content=row,Tag=item,Padding=new Thickness(6),Margin=new Thickness(0,3,0,3),IsEnabled=edit==null||f.Id>=6,ToolTip=item.Name+"   ·   Auswählen und rechts anpassen."};
            button.Click+=(_,_)=>Pick(item);Shelf.Children.Add(button);
        }
        if(Shelf.Children.Count==0)Shelf.Children.Add(new TextBlock{Text=blocked?"Vorlagendatei nicht lesbar. Sie bleibt unverändert.":"Hier erscheinen deine gespeicherten Varianten. Rechts einen Namen eingeben und „Lokal speichern“ wählen.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,8,4,0)});
    }
    BitmapSource Thumb(FxPreset p){
        if(p.Design.Id<6){
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen())dc.DrawRectangle(Ink(0x243857),null,new(0,0,144,90));
            var baseImage=new RenderTargetBitmap(144,90,96,96,PixelFormats.Pbgra32);baseImage.Render(v);
            return new BlendPreview(baseImage,still,144,90).Frame(p.Design,.5);
        }
        var l=p.Build(0) with{Scale=100};
        var image=ArtStudio.Paint(l,480,270,p.Seconds*.4,240);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(Ink(0x11192B),null,new(0,0,144,90));
            double height=image.PixelHeight*144d/image.PixelWidth;
            dc.DrawImage(image,new(0,45-height/2,144,height));
        }
        var bmp=new RenderTargetBitmap(144,90,96,96,PixelFormats.Pbgra32);bmp.Render(visual);return bmp;
    }
    internal void Pick(FxPreset item){
        sync=true;basis=item;var f=item.Design;int id=f.Id;
        bool join=id<6,title=id>=12;
        foreach(var b in Shelf.Children.OfType<Button>()){
            bool selected=b.Tag is FxPreset q&&(tab==3?q.Name==item.Name:q.Design.Id==id);
            b.Background=Ink(selected?0x23504Fu:0x222C3D);
        }
        Remove.Visibility=tab==3&&library.Contains(item)?Visibility.Visible:Visibility.Collapsed;
        Heading.Text=FxDesign.Names[id]+"    /    "+(join?"Übergang":title?"Animierter Titel":"Partikel");
        Writing.Visibility=title?Visibility.Visible:Visibility.Collapsed;
        Hex.Text=$"#{f.Accent:X6}";Words.Text=item.Text;
        Flip.IsChecked=f.Reverse;Flip.Visibility=id is 13 or 15 or 4?Visibility.Collapsed:Visibility.Visible;
        Dice.Visibility=id is >=6 and <=11 or 2 or 3?Visibility.Visible:Visibility.Collapsed;
        PresetName.Text=item.Name;
        void Set(string name,double value,bool show=true){S(name).Value=value;controls[name].row.Visibility=show?Visibility.Visible:Visibility.Collapsed;}
        S("Dauer").Minimum=join?.1:Min(.1,available);
        S("Dauer").Maximum=join?blend==null?2:Max(.1,maxFrames/(double)fps):Max(S("Dauer").Minimum,Min(available,Max(30,item.Seconds)));
        Set("Dauer",item.Seconds);
        Set("Tempo",f.Tempo);Set("Größe",f.Size);Set("Dichte",f.Density,!title&&id!=4);
        Set("Deckkraft",item.Strength,!join);Set("Breite",item.Scale,!join);Set("Höhe",item.Y*100,!join);
        Accept.Content=join?"Übergang übernehmen":edit!=null?"Änderung übernehmen":"Spur einfügen";
        progress=.4;sync=false;watch.Restart();RefreshDesign();
    }
    void Reset(object sender,RoutedEventArgs e)=>Pick(FxPreset.Make(basis.Design.Id));
    void Shuffle(object sender,RoutedEventArgs e){basis=basis with{Design=basis.Design with{Seed=Random.Shared.Next(1,10000)}};RefreshDesign();}
    void Adjust(object sender,RoutedEventArgs e){if(!sync)RefreshDesign();}
    bool ValidInput(){
        string code=Hex.Text.TrimStart('#');
        return code.Length==6&&uint.TryParse(code,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _)&&(basis.Design.Id<12||!string.IsNullOrWhiteSpace(Words.Text));
    }
    void RefreshDesign(){
        int N(string key)=>(int)Round(S(key).Value);
        bool join=basis.Design.Id<6;
        foreach(var (key,c) in controls)c.label.Text=(key=="Höhe"?"Position vertikal":key)+"     "+c.input.Value.ToString("0.##")+(key=="Dauer"?" s":" %");
        S("Höhe").IsEnabled=N("Breite")<100||basis.Design.Id>=12;
        Accept.IsEnabled=ValidInput()&&(!join||blend!=null&&maxFrames>=fps/10);
        if(!ValidInput()){Info.Text="Bitte Titeltext und sechsstelligen Farbcode prüfen.";return;}
        var style=basis.Design with{Accent=Convert.ToUInt32(Hex.Text.TrimStart('#'),16),Size=N("Größe"),Tempo=N("Tempo"),Density=N("Dichte"),Reverse=Flip.IsChecked==true};
        double length=S("Dauer").Value;
        if(join)length=Max(.1,Round(length*fps)/fps);
        Result=basis with{Design=style,Text=style.Id>=12?Words.Text:"SaarOSS",Seconds=length,Strength=N("Deckkraft"),Scale=N("Breite"),Y=S("Höhe").Value/100};
        Destination.Text=join?blend==null?"Zwei V1-Clips erforderlich":$"Schnitt    ·    Clip {right}  →  Clip {right+1}     /     {length:0.##} s":
            $"{(edit==null?"Neue Spur":"Spur bearbeiten")}    ·    {at:0.##} s  bis  {at+length:0.##} s";
        Info.Text=join&&!Accept.IsEnabled?"Zwei ausreichend lange Clips auf V1 aneinanderlegen. Eine Vorlage kannst du schon speichern.":
            (length<1.5?"Verlangsamte Vorschau. ":"")+"Animation über V1-Standbildern. Die Projektvorschau zeigt alle Spuren und Kamerafahrten mit Ton.";
        Paint();
    }
    void Paint(){
        sync=true;CursorTime.Value=progress;sync=false;
        double t=progress*Result.Seconds;
        Clock.Text=$"{t:0.00} / {Result.Seconds:0.00} s";
        if(Result.Design.Id<6){Preview.Source=blend?.Frame(Result.Design,progress)??still;return;}
        var layer=Result.Build(at);
        var img=ArtStudio.Paint(layer,w,h,t,800);var (a,b)=Engine.ArtSize(layer,w,h);
        var v=new DrawingVisual();
        using(var dc=v.RenderOpen()){
            dc.DrawImage(still,new(0,0,w,h));dc.PushOpacity(layer.Alpha*.01);
            dc.DrawImage(img,new((w-a)*(edit?.X??layer.X),(h-b)*layer.Y,a,b));dc.Pop();
        }
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(v);Preview.Source=bmp;
    }
    void Toggle(object sender,RoutedEventArgs e){ticking=!ticking;Play.Content=ticking?"Ⅱ":"▶";watch.Restart();}
    void Seek(object sender,RoutedPropertyChangedEventArgs<double> e){
        if(sync)return;
        if(ticking)Toggle(this,new());progress=e.NewValue;Paint();
    }
    void Read(){
        if(!File.Exists(file))return;
        try{
            if(new FileInfo(file).Length>524288)throw new IOException();
            var items=JsonSerializer.Deserialize<FxPreset[]>(File.ReadAllBytes(file));
            if(items is not {Length:<=60}||items.Any(i=>i==null||!i.Valid)||items.Select(i=>i.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=items.Length)throw new IOException();
            library.AddRange(items);
        }catch{blocked=true;}
    }
    bool Write(List<FxPreset> items){
        if(blocked){Info.Text="Die Vorlagendatei ist unlesbar. Sie bleibt unverändert.";return false;}
        if(items.Count>60){Info.Text="Maximal 60 eigene Vorlagen. Bitte zuerst eine entfernen.";return false;}
        string tmp=file+Guid.NewGuid().ToString("N")+".tmp";
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(tmp,JsonSerializer.SerializeToUtf8Bytes(items));
            if(File.Exists(file))File.Replace(tmp,file,file+".bak");else File.Move(tmp,file);
            library.Clear();library.AddRange(items);return true;
        }catch(Exception ex){Info.Text=ex.Message;return false;}finally{Engine.Clean(tmp);}
    }
    internal void Save(object s,RoutedEventArgs e){
        string name=PresetName.Text.Trim();
        if(name.Length==0||!ValidInput()){Info.Text="Bitte Namen, Farbe und gegebenenfalls Titeltext eintragen.";return;}
        var value=Result with{Name=name};
        var rest=library.Where(x=>!StringComparer.OrdinalIgnoreCase.Equals(x.Name,name)).ToList();
        if(rest.Count!=library.Count&&MessageBox.Show(this,"Vorlage „"+name+"“ ersetzen?","Effektstudio",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        rest.Insert(0,value);
        if(Write(rest)){ShowTab(3);Pick(value);Info.Text="Vorlage lokal gespeichert. Sie steht auch in anderen Projekten bereit.";}
    }
    void Forget(object s,RoutedEventArgs e){
        if(tab!=3||MessageBox.Show(this,"Vorlage „"+basis.Name+"“ entfernen? Eingefügte Effekte bleiben erhalten.","Effektstudio",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        if(Write(library.Where(x=>x.Name!=basis.Name).ToList())){ShowTab(3);Info.Text="Vorlage entfernt.";}
    }
    void Apply(object s,RoutedEventArgs e){if(Accept.IsEnabled&&Result.Valid)DialogResult=true;}
}
