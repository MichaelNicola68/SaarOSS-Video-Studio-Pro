using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
namespace Studio;
public partial class Editor
{
    Layer[] Lanes=>state.Lanes;
    int selected=-1;
    Layer? Item=>selected>=0&&selected<Lanes.Length?Lanes[selected]:null;
    bool filling;
    static readonly string[] animations=["Keine","Ein- und ausblenden","Von links","Von unten","Laufschrift"];
    sealed record TitlePreset(Lettering Style,double X,double Y,int Motion,int Alpha,string? Words,int Art=0,double Scale=26,FxDesign? Design=null,TitleLook28? Title28=null);
    readonly Dictionary<string,TitlePreset> presets=new(StringComparer.OrdinalIgnoreCase);
    string PresetDir=>Testing?cache:Path.Combine(Path.GetDirectoryName(recovery)!,"Vorlagen");
    static string Short(double n)=>n.ToString("0.###");
    static string Label(Layer l,int n)=>l.Kind switch{"Audio"=>"A"+(n+2),"Video"=>"V"+(n+2),"Text"=>"T"+(n+1),_=>"B"+(n+1)};
    string LaneId(int i)=>Label(Lanes[i],Lanes.Take(i).Count(x=>x.Kind==Lanes[i].Kind));
    void InitLanes(){
        filling=true;
        FontsBox.ItemsSource=Fonts.SystemFontFamilies.Select(f=>f.Source).Distinct().OrderBy(x=>x).ToArray();
        Animate.ItemsSource=animations;
        try{
            foreach(var dir in Testing?new[]{PresetDir}:new[]{Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(recovery)!)!,"VideoStudio-0.3","Vorlagen"),PresetDir})if(Directory.Exists(dir)){
                foreach(string file in Directory.EnumerateFiles(dir,"*.json")){
                    try{
                        if(new FileInfo(file).Length>8192)continue;
                        var s=JsonSerializer.Deserialize<TitlePreset>(File.ReadAllText(file));
                        if(s is {Art:0 or (>=31 and <=56),Scale:>=1 and <=100,Style:not null,X:>=0 and <=1,Y:>=0 and <=1,Motion:>=0 and <=4,Alpha:>=0 and <=100,Words:null or {Length:>0 and <=400}}&&Engine.ValidStyle(s.Style)&&(s.Art>=45?s.Title28 is {Ramp:>=.1 and <=2} look&&Engine.Colour(look.Accent):s.Title28==null)&&(s.Design==null||s.Design is {Valid:true,Id:>=12}&&s.Art==32))presets[Path.GetFileNameWithoutExtension(file)]=s;
                    }catch{}
                }
            }
        }catch{}
        Styles.ItemsSource=presets.Keys.Order().ToArray();filling=false;
    }
    void SaveStyle(object s,RoutedEventArgs e){
        if(Item?.Style is not Lettering style)return;
        var name=StyleName.Text.Trim().TrimEnd('.');
        if(name.Length==0||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0){Note("Bitte einen gültigen Vorlagennamen eingeben.");StyleName.Focus();return;}
        try{
            Directory.CreateDirectory(PresetDir);var path=Path.Combine(PresetDir,name+".json");
            if(presets.ContainsKey(name)||File.Exists(path)){Note("Dieser Vorlagenname ist vergeben. Bitte einen anderen Namen wählen.");return;}
            var template=new TitlePreset(style,Item.X,Item.Y,Item.Motion,Item.Alpha,WithWords.IsChecked==true?Item.Value:null,Item.Art,Item.Scale,Item.Design,Item.Title28);
            using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write))JsonSerializer.Serialize(file,template);
            presets[name]=template;Styles.ItemsSource=presets.Keys.Order().ToArray();Styles.SelectedItem=name;
            Note("Textvorlage gespeichert · "+name);
        }catch(Exception ex){Error(ex);}
    }
    void LoadStyle(object sender,RoutedEventArgs e){
        if(Item?.Style==null||Styles.SelectedItem is not string key)return;
        var p=presets[key];
        Revise(Item with{Style=p.Style,Design=p.Design,Title28=p.Title28,Art=p.Art,Scale=p.Scale,X=p.X,Y=p.Y,Motion=p.Motion,Alpha=p.Alpha,Value=p.Words??Item.Value});UpdateTools();
        Note(p.Words==null?"Vorlage geladen. Dein Text bleibt erhalten.":"Vorlage mit Wortlaut geladen. Strg+Z macht die Änderung rückgängig.");
    }
    string RowTitle(int i,Layer l)=>$"{LaneId(i)}   {(l.Hidden?"(aus) ":"")}{l.Name}";
    void UpdateTools(){
        if(filling)return;
        filling=true;
        try{
            bool active=!whole&&Current!=null;
            bool special=active&&Item!=null;
            Visible(DirectorButton,Lanes.Any(l=>l.Kind=="Video"));
            Visible(ItemProps,special);Visible(ClipProps,!special);
            Visible(LaneTools,page is 6 or 2);Visible(FileButtons,page==6);Visible(Legacy,page==2);
            LaneTools.IsEnabled=Current!=null;
            Visible(LetterPanel,special&&Item?.Kind=="Text"&&Item.Art is 0 or >30);
            LayerList.Children.Clear();
            if(page is 6 or 2){
                for(int i=Lanes.Length-1;i>=0;i--){
                    int id=i;var m=Lanes[i];
                    if(page==2&&m.Kind!="Text")continue;
                    var item=new Button{Tag=i,Content=new TextBlock{Text=RowTitle(i,m),TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=Math.Max(120,LeftSide.ActualWidth-80)},ToolTip=m.Name,Padding=new Thickness(7),Margin=new Thickness(0,2,0,2),Background=ColorOf(i==selected?"#26504F":"#262F40")};
                    Help(item,"Diese Spur auswählen und zu ihrem Inhalt springen.",()=>item.ToolTip is ToolTip&&id<Lanes.Length?Lanes[id].Name+"\nDiese Spur auswählen und zu ihrem Inhalt springen.":"Spur auswählen.");
                    item.Click+=(_,_)=>{ReturnToEdit();ChooseLayer(id,true);};LayerList.Children.Add(item);
                }
            }
            if(!special)return;
            var l=Item!;
            Visible(EditTitle28,l.Art>=45);Visible(EditDesign,l.Design!=null);ItemHeading.Text=LaneId(selected)+"   "+(l.Design!=null?FxDesign.Names[l.Design.Id]:l.Art>0?Titles28.Name(l.Art):l.Kind);ItemName.Text=l.Name;
            StartBox.Text=Short(l.At);LengthBox.Text=Short(l.Duration);OffsetBox.Text=Short(l.Offset);
            Visible(TrimSource,l.Moving);Visible(EditMotion,l.Kind!="Audio");Visible(VisualProps,l.Kind!="Audio"&&l.PathFx==null);Visible(ScalePanel,l.Kind!="Text"||l.Art>0);Visible(GainPanel,Engine.HasSound(l));
            HideBtn.Content=l.Hidden?"Einblenden":"Ausblenden";
            Animate.SelectedIndex=l.Motion;Gain.Value=l.Gain;Alpha.Value=l.Alpha;PosX.Value=l.X;PosY.Value=l.Y;ObjectScale.Value=l.Scale;
            if(l.Style is Lettering f){
                Words.IsEnabled=l.Art!=41;
                if(Words.Text!=l.Value)Words.Text=l.Value;
                TypeSize.Value=f.Size;FontsBox.SelectedItem=f.Family;
                Shadow.IsChecked=f.Shadow;Outline.IsChecked=f.Outline;Back.IsChecked=f.Back;
                BackLevel.Value=f.BackAlpha;Ink.Text=f.Ink;PaperBtn.Background=ColorOf(f.Paper);
                BoldBtn.Tag=f.Bold;ItalicBtn.Tag=f.Italic;UnderBtn.Tag=f.Underline;
            }
            Values(l);
        }finally{filling=false;}
    }
    void Values(Layer l){
        AlphaLabel.Text=(l.Art>0?"Stärke  ":"")+l.Alpha+" %";ScaleLabel.Text=l.Scale.ToString("0.#")+" %";GainLabel.Text="Lautstärke   "+l.Gain+" %";LaneMute.Content=l.Level?.Muted==true?"Ton an":"Stumm";
        PosX.IsEnabled=l.Motion!=4&&(l.Art==0||l.Scale<100);PosY.IsEnabled=l.Art==0||l.Scale<100||l.Art>=45||l.Art is 31 or 32 or 33 or 34 or 36 or 37 or 38 or 39 or 40 or 42;XLabel.Text=l.X.ToString("P0");YLabel.Text=l.Y.ToString("P0");
        ItemName.Text=l.Name;
        if(l.Style is not Lettering st)return;
        TypeSizeLabel.Text=st.Size.ToString("0.#")+" px*";
        TypeSizeLabel.ToolTip="Größe bezogen auf 1080 Pixel Bildhöhe. Lange Texte werden automatisch eingepasst.";
        InkBtn.Background=ColorOf(st.Ink);BackLevel.IsEnabled=PaperBtn.IsEnabled=st.Back;
        foreach(var b in new[]{BoldBtn,ItalicBtn,UnderBtn})b.Background=ColorOf(b.Tag is true?"#21665E":"#293347");
    }
    void ChooseLayer(int i,bool jump){
        if(i<0||i>=Lanes.Length||whole)return;
        ClearGroup();ClearJoin();selected=i;var l=Lanes[i];
        if(jump){double offset=Math.Min(.65,l.Duration*.5);Jump(Math.Min(Duration,l.At+offset));}
        selected=i;SwitchPage(l.Kind=="Text"&&l.Art is 0 or >30?2:6);Draw();Stage();
    }
    void Deselect(object s,RoutedEventArgs e){groupLanes20.Clear();selected=-1;UpdateTools();Draw();}
    void Commit(Layer[] layers,int at){
        if(Lanes.Any(l=>l.Locked&&!layers.Any(n=>ReferenceEquals(n,l)))){LockedNote();return;}
        ClearGroup();Pause();Remember();
        var missing=Lanes.Where(l=>l.CameraId!=null&&!layers.Any(n=>n.CameraId==l.CameraId)).Select(l=>l.CameraId).ToHashSet();
        state=state with{Layers=layers,Cuts=missing.Count==0?state.Cuts:state.Cuts?.Select(c=>missing.Contains(c.Target)?c with{Target=Engine.MainView}:c).ToArray()};selected=at;
        if(at>=0)ChooseLayer(at,true);else{UpdateTools();Draw();Stage(true);}
        lastControl=null;
    }
    void Insert(Layer item){
        if(Lanes.Length>=500){Note("Das Projekt enthält bereits 500 zusätzliche Spuren.");return;}
        Commit([..Lanes,item],Lanes.Length);
        TrackScroll.UpdateLayout();
        TrackScroll.ScrollToVerticalOffset(Math.Max(0,RowY+RowH+4-TrackScroll.ViewportHeight));
        double left=item.At*Track.Width/Duration;
        if(left<TrackScroll.HorizontalOffset||left>TrackScroll.HorizontalOffset+TrackScroll.ViewportWidth-12)
            TrackScroll.ScrollToHorizontalOffset(Math.Max(0,left-TrackScroll.ViewportWidth*.15));
    }
    double InsertionTime=>Math.Min(ProjectTime,Math.Max(0,Duration-.1));
    void NewTitle(object s,RoutedEventArgs e){
        ReturnToEdit();if(Current==null)return;
        double t=InsertionTime;Insert(new("Text","Dein Titel",t,Math.Min(4,Duration-t),Style:new()));
        Words.Focus();Words.SelectAll();
    }
    async void AddFileLayer(object sender,RoutedEventArgs e){
        ReturnToEdit();if(Current==null){Note("Zuerst ein Video für die Hauptspur importieren.");return;}
        string kind=(string)((Button)sender).Tag;
        Pause();
        if(Testing){if(testLayerFile!=null)await ImportLayer(kind,testLayerFile);return;}
        var d=new OpenFileDialog{Filter=kind switch{"Bild"=>"Bild oder Logo|*.png;*.jpg;*.jpeg;*.bmp","Video"=>"Video|*.mp4;*.mov;*.m4v;*.webm;*.mkv;*.avi",_=>"Audio oder Video mit Ton|*.wav;*.mp3;*.m4a;*.flac;*.ogg;*.aac;*.mp4;*.mov;*.m4v;*.webm;*.mkv;*.avi"}};
        if(d.ShowDialog(this)!=true)return;
        await ImportLayer(kind,d.FileName);
    }
    async Task ImportLayer(string kind,string file){
        await Work("Zusatzspur wird vorbereitet …",async ct=>{
            double start=InsertionTime;
            Source? m=kind=="Video"?await Engine.Probe(file,ct):kind=="Audio"?await Engine.AudioSource(file,ct):null;
            var l=new Layer(kind,file,start,Math.Min(Duration-start,m?.Duration??Duration),X:kind=="Video"?.95:.04,Y:.06,Scale:kind=="Video"?30:16,Input:m);
            await CacheVisual(l,ct);ct.ThrowIfCancellationRequested();Insert(l);
            Note(kind=="Video"?"Bild im Bild · Ton im Audiomixer regeln. Die Bewegung zeigt die Projektvorschau.":kind=="Audio"?"Tonspur eingefügt. Mit der Leertaste die Mischung anhören.":"Bild hinzugefügt. Ziehe es in der Vorschau an die gewünschte Position.");
        });
    }
    object? lastControl;
    DateTime lastEdit;
    void Revise(Layer l,object? control=null){
        if(Item==null||Item==l||whole)return;if(Item.Locked){LockedNote();UpdateTools();return;}
        Pause();
        if(control==null||control!=lastControl||(DateTime.Now-lastEdit).TotalMilliseconds>600||redo.Count>0||undo.Count==0)Remember();else Changed();
        lastEdit=DateTime.Now;lastControl=control;
        var a=Lanes.ToArray();a[selected]=l;state=state with{Layers=a};
        foreach(Button button in LayerList.Children)
            if(button.Tag is int n&&n==selected&&button.Content is TextBlock title){title.Text=RowTitle(n,l);}
        Values(l);DrawRowsOnly();Stage();
    }
    void EditLane(object sender,RoutedEventArgs e){
        if(sync||filling||whole||Item is not Layer l)return;
        if(sender==Gain){SetLevel(selected,LevelOf(state,selected) with{Percent=(int)Math.Round(Gain.Value)},Gain);return;}
        var next=l with{Scale=ObjectScale.Value,Alpha=(int)Math.Round(Alpha.Value),Gain=(int)Math.Round(Gain.Value),X=PosX.Value,Y=PosY.Value,Motion=Math.Max(0,Animate.SelectedIndex)};
        if(l.Style is Lettering f&&l.Art is 0 or >30){
            var st=new Lettering(FontsBox.SelectedItem as string??f.Family,TypeSize.Value,BoldBtn.Tag is true,ItalicBtn.Tag is true,UnderBtn.Tag is true,
                Engine.Colour(Ink.Text)?Ink.Text:f.Ink,Shadow.IsChecked==true,Outline.IsChecked==true,Back.IsChecked==true,
                ((SolidColorBrush)PaperBtn.Background).Color.ToString()[3..].Insert(0,"#"),(int)BackLevel.Value);
            Ink.BorderBrush=ColorOf(Engine.Colour(Ink.Text)?"#3C4B62":"#F69595");
            if(!Engine.ValidStyle(st)){Note("Schriftformat ungültig.");return;}
            next=next with{Style=st,Value=Words.Text.Length>0?Words.Text:" "};
        }
        Revise(next,sender);
    }
    void ToggleType(object sender,RoutedEventArgs e){var b=(Button)sender;b.Tag=b.Tag is not true;EditLane(b,e);}
    [StructLayout(LayoutKind.Sequential)]struct ColorDialog{
        public int Size;public IntPtr Owner,Instance;public int Result;public IntPtr Custom;public int Flags;public IntPtr Data,Hook,Template;
    }
    [DllImport("comdlg32.dll",EntryPoint="ChooseColorW")]static extern bool Pick(ref ColorDialog dialog);
    void ChooseInk(object sender,RoutedEventArgs e){
        if(Item?.Style==null)return;
        var b=(Button)sender;var c=((SolidColorBrush)b.Background).Color;
        var custom=Marshal.AllocHGlobal(64);
        try{
            Marshal.Copy(new int[16],0,custom,16);
            var d=new ColorDialog{Size=Marshal.SizeOf<ColorDialog>(),Owner=new WindowInteropHelper(this).Handle,Flags=3,Result=c.R|(c.G<<8)|(c.B<<16),Custom=custom};
            if(!Pick(ref d))return;
            string hex=$"#{d.Result&255:X2}{(d.Result>>8)&255:X2}{(d.Result>>16)&255:X2}";
            if(b==InkBtn)Ink.Text=hex;else{b.Background=ColorOf(hex);EditLane(b,e);}
        }finally{Marshal.FreeHGlobal(custom);}
    }
    void TimingLost(object s,KeyboardFocusChangedEventArgs e){ApplyTime();}
    void TimingKey(object s,KeyEventArgs e){if(e.Key==Key.Enter){ApplyTime();e.Handled=true;}}
    static bool Seconds(string text,out double v)=>double.TryParse(text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out v)&&double.IsFinite(v);
    void ApplyTime(){
        if(filling||sync||whole||Item is not Layer l)return;
        if(StartBox.Text==Short(l.At)&&LengthBox.Text==Short(l.Duration)&&OffsetBox.Text==Short(l.Offset))return;
        if(!Seconds(StartBox.Text,out var at)||!Seconds(LengthBox.Text,out var len)||!Seconds(OffsetBox.Text,out var offset)||at>Duration-.05||len<.05||offset>(l.Input?.Duration??86400)-.05){
            Note("Zeiten in Sekunden eingeben. Start und Dauer müssen innerhalb des Projekts liegen.");UpdateTools();return;
        }
        ChangeTiming(l with{At=at,Offset=offset,Duration=len});
    }
    void ChangeTiming(Layer l){
        double at=Math.Clamp(l.At,0,Math.Max(0,Duration-.05));
        double length=Math.Min(Duration-at,Math.Min(l.Duration,(l.Input?.Duration??1e9)-l.Offset));
        Revise(l with{At=at,Duration=Math.Max(.05,length)});UpdateTools();Jump(at+Math.Min(.65,length/2));Draw();
    }
    void AtHead(object s,RoutedEventArgs e){if(Item is Layer l)ChangeTiming(l with{At=InsertionTime});}
    void ToEnd(object s,RoutedEventArgs e){if(Item is Layer l)ChangeTiming(l with{Duration=Duration-l.At});}
    void HideLane(object s,RoutedEventArgs e){if(Item is Layer l){Revise(l with{Hidden=!l.Hidden});UpdateTools();}}
    void DeleteLane(object s,RoutedEventArgs e){if(Item!=null&&!whole)Commit(Lanes.Where((_,i)=>i!=selected).ToArray(),-1);}
    void Order(int by){
        int next=selected+by;if(Item==null||next<0||next>=Lanes.Length||whole)return;
        if(Item.Locked||Lanes[next].Locked){LockedNote();return;}var a=Lanes.ToArray();(a[next],a[selected])=(a[selected],a[next]);Commit(a,next);
    }
    void RaiseLane(object s,RoutedEventArgs e)=>Order(1);
    void LowerLane(object s,RoutedEventArgs e)=>Order(-1);
}
