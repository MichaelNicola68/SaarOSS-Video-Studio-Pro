using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Shapes;
using Path=System.IO.Path;

namespace Studio;
public partial class Editor
{
    static SolidColorBrush ColorOf(string hex)=>new((Color)ColorConverter.ConvertFromString(hex));
    static BitmapSource Bitmap(string file){
        using var stream=File.OpenRead(file);
        var b=BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreImageCache,BitmapCacheOption.OnLoad);
        b.Freeze();return b;
    }
    async Task Thumbs(CancellationToken ct){
        foreach(var m in media.ToArray()){
            if(images.ContainsKey(m.Path))continue;
            string file=Temp(".jpg");
            try{await Engine.Image(new(m,Math.Min(1,m.Duration*.25),m.Duration),file,260,ct);images[m.Path]=Bitmap(file);}
            catch(IOException){}finally{Engine.Clean(file);}
        }
        ShowLibrary();UpdateWide();Draw();StartWave();
    }
    async void ShowStill(){
        if(playing||Viewing is not Clip c||quitting)return;
        if(!whole&&scrubbing)c=OfflineView(c);
        if(scrubbing&&stillJob is {IsCancellationRequested:false}){nextScrubFrame=true;return;}
        nextScrubFrame=false;
        stillJob?.Cancel();var op=stillJob=new CancellationTokenSource();
        var file=Temp(".jpg");double time=Math.Min(Seek.Value,Math.Max(0,c.Media.Duration-.12));
        try{
            if(!scrubbing){
                await Task.Delay(185,op.Token);
                if(!whole){
                    var original=Engine.Freeze(c,Seek.Value);
                    var still=await Task.Run(async ()=>{
                        try{return await Tracking.Still(original,time,8192,false,op.Token,true);}
                        catch(IOException) when(original.Media.Codec=="av1"&&!op.IsCancellationRequested){
                            return await Tracking.Still(original,time,8192,false,op.Token);
                        }
                    },op.Token);
                    if(!op.IsCancellationRequested&&!playing&&stillJob==op)Still.Source=still;
                    return;
                }
            }
            await Engine.Image(Engine.Freeze(c,Seek.Value) with{Start=time,End=Math.Min(c.Media.Duration,time+1)},file,Math.Max(2,(int)(Math.Min(1,PreviewEdge/(double)Math.Max(Engine.ViewWidth(c),c.Media.Height))*Engine.ViewWidth(c)/2)*2),op.Token);
            if(!op.IsCancellationRequested&&!playing)Still.Source=Bitmap(file);
        }catch(OperationCanceledException){}catch(Exception){if(!op.IsCancellationRequested)Note("Kein Standbild. Versuche die Projektvorschau.");}
        finally{
            Engine.Clean(file);op.Dispose();
            if(stillJob==op){
                stillJob=null;
                if(scrubbing&&nextScrubFrame)ShowStill();
            }
        }
    }
    void ShowLibrary(){
        Library.Children.Clear();Count.Text=media.Count+"";
        if(media.Count==0){Library.Children.Add(new TextBlock{Text="MP4, MOV, MKV, AVI und WebM\nLokal von deiner Festplatte",Style=(Style)FindResource("Small"),Margin=new Thickness(0,8,0,0)});return;}
        foreach(var m in media){
            var grid=new Grid();
            grid.ColumnDefinitions.Add(new(){Width=new GridLength(65)});grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new GridLength(20)});
            var stack=new StackPanel{Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            stack.Children.Add(new TextBlock{Text=NameOf(m),TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12});
            stack.Children.Add(new TextBlock{Text=Time(m.Duration),FontFamily=new FontFamily("Consolas"),FontSize=11,Foreground=ColorOf("#B6C5DA"),Margin=new Thickness(0,4,0,0)});
            grid.Children.Add(new Image{Width=65,Height=42,Source=images.GetValueOrDefault(m.Path),Stretch=Stretch.UniformToFill});
            Grid.SetColumn(stack,1);grid.Children.Add(stack);
            var plus=new TextBlock{Text="＋",FontSize=16,VerticalAlignment=VerticalAlignment.Center,Foreground=ColorOf("#78E5D6")};Grid.SetColumn(plus,2);grid.Children.Add(plus);
            var btn=new Button{Content=grid,Margin=new Thickness(0,0,0,6),Padding=new Thickness(5),ToolTip=m.Path+"\nErneut an die Zeitleiste anhängen"};
            btn.SizeChanged+=(_,_)=>grid.Width=Math.Max(120,btn.ActualWidth-14);
            Help(btn,"Diesen Clip erneut ans Ende der Zeitleiste anfügen.\n"+m.Path);
            btn.Click+=async (_,_)=>await AddFiles([m.Path]);
            Watch20(btn,new Clip(m,0,m.Duration),true);Library.Children.Add(btn);
        }
    }
    readonly List<(double x,double w)> spans=[];
    readonly Grid playhead=MakePlayhead();
    static void Place(Canvas canvas,UIElement item,double x,double y){
        canvas.Children.Add(item);Canvas.SetLeft(item,x);Canvas.SetTop(item,y);
    }
    void Zoomed(object s,RoutedPropertyChangedEventArgs<double> e){if(!sync)Draw();}
    void Resized(object s,SizeChangedEventArgs e){if(!sync)Draw();}
    void Draw(){
        Height21();Wide22();pins21.Clear();
        HidePeek20();stripJob?.Cancel();Track.Children.Clear();LaneNames.Children.Clear();spans.Clear();lines.Clear();requested.Clear();waveBoxes.Clear();Activity.Text="";
        Visible(MoreText,Current!=null&&Lanes.Length>0);
        SplitBtn.Content=Current==null?"✂   Teilen":$"✂   {(Item==null||whole?"V1":LaneId(selected))} teilen";
        double width=Math.Max(250,TrackScroll.ActualWidth-14)*Zoom.Value;
        Track.Width=width;RateLabels();Total.Text=Time(Engine.Length(state));
        if(Clips.Length==0){extraCards20.Clear();Track.Height=153;Stage(true);
            Place(Track,new TextBlock{Text="Deine Clips erscheinen hier.",Foreground=ColorOf("#91A0B7")},24,58);return;
        }
        var lengths=Clips.Select((c,i)=>Math.Round(c.Length*state.Fps)/state.Fps-(Engine.Fade(Clips,i,state.Fps)+(i+1<Clips.Length?Engine.Fade(Clips,i+1,state.Fps):0))/2).ToArray();
        double total=lengths.Sum(),unit=width/total;
        var step=new[]{.1,.2,.5,1,2,5,10,15,30,60,120,300,600,1800,3600,7200,18000,43200,86400,259200}.FirstOrDefault(n=>unit*n>=84,864000);
        for(double t=0;t<total;t+=step){
            Place(Track,new TextBlock{Text=Time(Math.Round(t,3)).TrimEnd('0').TrimEnd('.'),FontSize=11,FontFamily=new FontFamily("Consolas"),Foreground=ColorOf("#A6B4CC")},t*unit+4,4);
            for(int j=0;j<5;j++)if((t+step*j/5)*unit<width)Place(Track,new Rectangle{Width=1,Height=j==0?9:5,Fill=ColorOf("#4C5F77")},(t+step*j/5)*unit,j==0?18:22);
        }
        double x=0;
        for(int i=0;i<Clips.Length;i++){
            var c=Clips[i];double w=lengths[i]*unit;spans.Add((x,w));
            bool active=index==i&&!whole;
            var panel=new Grid{ClipToBounds=true};
            MakeStrip(panel,c,w,active,i+1<Clips.Length);
            var sub=new Border{VerticalAlignment=VerticalAlignment.Bottom,Background=ColorOf(RowDark(-2,active?"#E312494E":"#E32A2E51")),Padding=new Thickness(13,4,11,4)};
            string label=(c.Nested==null?"":"▣ Sequenz   ·   ")+(c.Link==null?"":"∞  ")+(c.Grade==null?"":"Farbe   ·   ")+(i>0&&c.Transition>0?"◇  "+Engine.Transitions[c.Transition]+"   /   ":"")+NameOf(c.Media)+"   ·   "+Time(c.Length)+(c.Area==null?"":"   ·   Pixelbereich")+(c.Look==0?"":"   ·   "+Engine.Looks[c.Look]);
            sub.Child=new TextBlock{Text=label,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Brushes.White,FontSize=12};
            panel.Children.Add(sub);
            var card=new Border{BorderBrush=ColorOf(active?"#68E9CD":RowInk(-2,"#66639C")),BorderThickness=new Thickness(active?2:1),Width=Math.Max(1,w-3),Height=VideoH,CornerRadius=new CornerRadius(5),Child=panel,Background=ColorOf("#202940"),ToolTip=label,Cursor=Cursors.Hand};
            Watch20(card,c,false);ClipMenu16(card,i);if(group16.Contains(i)){card.BorderBrush=ColorOf("#FFBF64");sub.Background=ColorOf("#804718");}
            Help(card,label+"\nStrg für mehrere Clips, Umschalt für einen Bereich. Am Namen sortieren, an den Griffen kürzen. Alt und Ziehen zum präzisen Einsetzen." +(i>0&&c.Transition>0?"\nRechtsklick für Schnittmenü und Übergangsdauer.":"")+(i+1<Clips.Length?"\nNach rechts in den nächsten Clip ziehen, um die Blende einzustellen.":"\nKlicken, um an diese Stelle zu springen."));
            Place(Track,card,x+1,30);JoinHandle(i,x+w,w);PutJoin(i,x,w);Grips16(x,w);
            var audio=new Grid{Width=Math.Max(1,w-3),Height=AudioH,ClipToBounds=true,Background=ColorOf(RowDark(-1,active?"#322E52":"#222537")),Cursor=Cursors.Hand};
            Help(audio,c.Media.Audio?"A1 zeigt die Lautstärke des Originaltons. Klicken, um an diese Stelle zu springen.":"Dieser Clip hat keinen Originalton. Über „+ Spur“ kannst du Ton ergänzen.");
            audio.MouseRightButtonUp+=(_,e)=>{e.Handled=true;OpenRow16(audio,-1);};Place(Track,audio,x+1,AudioTop);waveBoxes.Add((audio,c,Math.Max(1,w-3)));x+=w;
        }
        foreach(var c in state.Switches.Where(c=>c.At<total)){
            int cam=Array.FindIndex(Lanes,l=>l.CameraId==c.Target&&Engine.Available(l,c.At));
            var flag=new Border{Width=7,Height=8,Background=ColorOf(cam>=0?"#BFA2FF":"#69E6D0"),CornerRadius=new CornerRadius(2)};
            Help(flag,"Mehrkamera   ·   "+Time(c.At)+"   ·   "+(c.Target==Engine.LayoutView?"Bild im Bild":cam<0?"Hauptvideo":LaneId(cam))+". Im Mehrkamera-Schnitt bearbeiten.");
            Place(Track,flag,Math.Clamp(c.At*unit-3,0,width-7),17);
        }
        Place(Track,bars,0,RowY);DrawRowsOnly();MarkScenePoints();DrawCamera();Place(Track,playhead,0,0);Position();PaintAudio();ScheduleStrip();Flags16(unit);
    }
    void TrackClick(object s,MouseButtonEventArgs e){
        SelectAt(e.GetPosition(Track));
    }
    void SelectAt(Point point){
        if(HasJoin){ClearJoin();Draw();}
        var x=point.X;
        if(whole){Pause();Seek.Value=Math.Clamp(x/Track.Width*Duration,0,Duration);return;}
        if(point.Y>=RowY&&quickLanes.IsMouseOver)return;
        if(point.Y<28||point.Y>=RowY){Jump(x/Track.Width*Duration);return;}
        if(Item!=null)Deselect(this,new());
        for(int i=0;i<spans.Count;i++){
            var (left,width)=spans[i];if(x>left+width)continue;
            var c=Clips[i];double t=c.Start+c.Length*Math.Clamp((x-left)/width,0,1);
            if(index!=i||whole){index=i;Refresh(t);}else{Pause();Seek.Value=t;}
            break;
        }
    }
    void Position(){
        Stage();DrawSubs();SyncCamera();TimeNow.Text=Time(Seek.Value);
        if(Current is not Clip c||index>=spans.Count)return;
        Canvas.SetLeft(playhead,ProjectTime/Math.Max(.05,Duration)*Track.Width-GripHalf);
    }
    internal static string Eta251(double t,double seconds){
        if(t<.005||t>=1||seconds<2||!double.IsFinite(t)||!double.IsFinite(seconds))return "";
        double left=Math.Clamp(seconds*(1-t)/t,1,359999);
        var span=TimeSpan.FromSeconds(left);
        return $"   ·   noch ca. {(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
    }
    void Report(double fraction,string suffix=""){
        Dispatcher.BeginInvoke(()=>{if(!busy)return;Progress.IsIndeterminate=false;Progress.Value=fraction;Note($"Video wird berechnet   ·   {fraction:P0}"+suffix);});
    }
    async Task MakePreview(){
        if(whole){ReturnToEdit();return;}
        if(Current==null)return;
        await Work("Projektvorschau wird berechnet …",async ct=>{
            stillJob?.Cancel();var file=Temp(".mp4");await Engine.Render(state,file,true,ct,x=>Report(x),Math.Min(3840,PreviewEdge),WriteTitle,WriteAsset,ArtStudio.Write);
            previewSource=await Engine.Probe(file,ct);rendered=file;whole=true;Still.Source=null;Overlay.Source=null;Quality.IsEnabled=false;SwitchPage(page);
            sync=true;Seek.Minimum=0;Seek.Maximum=Engine.Length(state);Seek.Value=0;TimeEnd.Text=Time(Seek.Maximum);sync=false;
            Props.IsEnabled=DetectBtn.IsEnabled=Format.IsEnabled=Frames.IsEnabled=false;Marks.Visibility=Visibility.Collapsed;
            PlayerMode.Text="Projektvorschau";PreviewBtn.Content="Zurück zum Clip";Draw();Play(this,new());
        });
    }
    async void Preview(object s,RoutedEventArgs e)=>await MakePreview();
    async void Export(object s,RoutedEventArgs e){
        if(Current==null||busy||!Before19())return;
        var (w,h)=Engine.Size(state);
        if(w>4096&&Engine.Tool("ffmpeg").StartsWith(Engine.Audials,StringComparison.OrdinalIgnoreCase)){
            MessageBox.Show(this,"Für diese Breite wurde auf diesem PC kein passender H.264-Encoder gefunden. Wähle rechts unter Ausgabe „YouTube · 2560 × 1440“ oder „Full HD“. Für ein bildfüllendes Video wähle beim breiten Clip „16:9-Fokus“.","Breite der Ausgabe",MessageBoxButton.OK,MessageBoxImage.Information);return;
        }
        var dlg=new SaveFileDialog{InitialDirectory=Options25.StartPath(Setup25.Export),Title=$"MP4 exportieren  ·  {RateValue.Text}   ·   {w} × {h}   ·   {state.Fps} Bilder/s",Filter="MP4-Video|*.mp4",DefaultExt=".mp4",FileName="Schnitt-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".mp4",OverwritePrompt=false};
        if(dlg.ShowDialog(this)!=true)return;
        await Work("Export wird vorbereitet …",async ct=>{
            var clock251=System.Diagnostics.Stopwatch.StartNew();
            await Engine.Render(state,dlg.FileName,false,ct,x=>Report(x,Eta251(x,clock251.Elapsed.TotalSeconds)),PreviewEdge,WriteTitle,WriteAsset,ArtStudio.Write);Note("Export geprüft   ·   "+dlg.FileName);
            MessageBox.Show(this,"Video exportiert und geprüft.\n\n"+dlg.FileName,"Export abgeschlossen",MessageBoxButton.OK,MessageBoxImage.Information);
        });
    }
    void Snap(string file){
        UpdateLayout();var target=new RenderTargetBitmap((int)Body.ActualWidth+14,(int)Body.ActualHeight+31,96,96,PixelFormats.Pbgra32);
        target.Render(this);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(target));using var fs=File.Create(file);enc.Save(fs);
    }
    async Task Smoke(){
        try{
            if(command.Contains("--effekte")){await TestEffects();Application.Current.Shutdown(0);return;}
            if(command.Contains("--gaming22")){await Test22();Application.Current.Shutdown(0);return;}
            if(command.Contains("--plus21")){await Test21();Application.Current.Shutdown(0);return;}
            if(command.Contains("--schnitt20")){await Test20();Application.Current.Shutdown(0);return;}
            if(command.Contains("--produktion")){await Test19();Application.Current.Shutdown(0);return;}
            if(command.Contains("--ton18")){await TestSound18();Application.Current.Shutdown(0);return;}
            if(command.Contains("--atelier")){await TestAtelier();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studio16")){await TestStudio();Application.Current.Shutdown(0);return;}
            if(command.Contains("--weg")){await TestPath();Application.Current.Shutdown(0);return;}
            if(command.Contains("--animation")){await TestAnimation();Application.Current.Shutdown(0);return;}
            if(command.Contains("--kreativ")){await TestCreative();Application.Current.Shutdown(0);return;}
            if(command.Contains("--regie")){await TestDirector();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studiocam")){await TestPhones();Application.Current.Shutdown(0);return;}
            if(command.Contains("--aufnahme")){await TestCapture();Application.Current.Shutdown(0);return;}
            if(command.Contains("--audio-lab")){await TestDesk();Application.Current.Shutdown(0);return;}
            if(command.Contains("--mixer")){await TestMixer();Application.Current.Shutdown(0);return;}
            if(command.Contains("--dauer")){await TestDuration();Application.Current.Shutdown(0);return;}
            if(command.Contains("--kamera")){await TestCamera();Application.Current.Shutdown(0);return;}
            if(command.Contains("--tasten")){await TestKeyMap();Application.Current.Shutdown(0);return;}
            if(command.Contains("--sprache")){await TestSpeech();Application.Current.Shutdown(0);return;}
            if(command.Contains("--battle4")){await TestBattle4();Application.Current.Shutdown(0);return;}
            if(command.Contains("--guided")){await TestGuided();Application.Current.Shutdown(0);return;}
            if(command.Contains("--smart")){await TestSmart();Application.Current.Shutdown(0);return;}
            if(command.Contains("--rc1")){await TestRC();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studio30")){await Test30();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studio29")){await Test29();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studio28")){await Test28();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studio271")){await Test271();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studio27")){await Test27();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studio26")){await Test26();Application.Current.Shutdown(0);return;}
            if(command.Contains("--hardware251")){await Test251();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studio25")){await Test25();Application.Current.Shutdown(0);return;}
            if(command.Contains("--credits241")){await TestCredits241();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studio24")){await Test24();Application.Current.Shutdown(0);return;}
            if(command.Contains("--studio23")){await Test23();Application.Current.Shutdown(0);return;}
            if(command.Contains("--preview222")){await TestPlayback222();Application.Current.Shutdown(0);return;}
            if(command.Contains("--fortschritt")){await TestProgress221();Application.Current.Shutdown(0);return;}
            if(command.Contains("--assistent")){await TestAssistant();Application.Current.Shutdown(0);return;}
            await Task.Delay(400);Snap("Start.png");await AddFiles(SampleFiles,true);
            await stripDone;await Task.Delay(350);
            if(requested.Count<5||requested.Any(x=>x.target.Source==null))throw new IOException("Fehlende Zeitleistenbilder");
            var first=tiles.Values.First();var last=tiles.Values.Last();
            static byte[] Raw(BitmapSource b){int stride=(b.PixelWidth*b.Format.BitsPerPixel+7)/8;var data=new byte[stride*b.PixelHeight];b.CopyPixels(data,stride,0);return data;}
            if(Raw(first).SequenceEqual(Raw(last)))throw new IOException("Keine Bildwechsel");
            TestGuide();await TestInput();await TestGestures();await TestFlow();Quality.SelectedIndex=1;SwitchPage(2);CaptionBox.Text="SaarOSS Video Studio Pro";TintBox.SelectedIndex=1;SetCaption(this,new());
            await stripDone;await Task.Delay(700);Snap("Classic.png");
            if(Overlay.Source==null||Current!.Caption!="SaarOSS Video Studio Pro")throw new IOException("Titel fehlt");
            Full(this,new());await Task.Delay(350);if(cinema?.IsVisible!=true)throw new IOException("Vollbild");Full(this,new());
            SwitchPage(3);SwitchPage(4);SwitchPage(5);SwitchPage(0);
            LeftSide.Width=new GridLength(286);RightSide.Width=new GridLength(245);UpdateLayout();
            if(Math.Abs(LeftSide.ActualWidth-286)>1||Math.Abs(RightSide.ActualWidth-245)>1)throw new IOException("Seitenbereiche");
            Quality.SelectedIndex=0;
            await Task.Delay(850);
            if(Still.Source==null||Clips.Length!=2||Math.Abs(Engine.Length(state)-11)>.001)throw new IOException("Import oder Vorschau fehlerhaft.");
            Seek.Value=2;Split(this,new());if(Clips.Length!=3)throw new IOException("Teilen");
            Undo(this,new());Redo(this,new());Undo(this,new());if(Clips.Length!=2)throw new IOException("Rückgängig");
            Seek.Value=1;TrimIn(this,new());if(Current!.Start!=1)throw new IOException("Anfang");
            Seek.Value=5;TrimOut(this,new());if(Current.End!=5)throw new IOException("Ende");
            Look.SelectedIndex=1;Light.Value=3;
            Quality.SelectedIndex=1;Format.SelectedIndex=2;
            var store=Temp(".svs");Engine.Save(state,store,false);
            var project=await Engine.Load(store);if(project.Clips[1].Caption!="SaarOSS Video Studio Pro")throw new IOException("Titel nicht geladen");
            await MakePreview();await Task.Delay(1800);
            if(!whole||!File.Exists(rendered)||Seek.Value<.1||previewSource?.Width!=1920||previewSource.Height!=1080)throw new IOException("Wiedergabe fehlerhaft. "+Status.Text+" "+Seek.Value);
            await Engine.Image(new Clip(previewSource,7,8),"Titel-"+Guid.NewGuid().ToString("N")[..5]+".jpg",780,default);
            BeginScrub(0);ScrubTo(Track.Width*.7);StopScrub();
            if(!whole||Math.Abs(ProjectTime-Duration*.7)>.001)throw new IOException("Projektvorschau ziehen");
            TestToolSelection();if(!Format.IsEnabled)throw new IOException("Bedienung");
            var outTest=Temp(".mp4");
            await Engine.Render(new Project([Clips[1] with {End=2,Caption="SaarOSS · Grüße 100 % [#1]"},Clips[0] with {End=1,Caption="Zweiter Titel",Transition=1}],1),outTest,false,default,null,960,WriteTitle);
            if((await Engine.Probe(outTest)).Width!=1280)throw new IOException("Titelexport");
            if(command.Length==2){
                await AddFiles([Path.GetFullPath(command[1])]);await waveDone;
                var m=Current!.Media;
                if(!waveData.TryGetValue(m.Path,out var peaks)||peaks.Samples.Length<100||peaks.Samples.Max()!=0||MaxSample([0,0,0,128],4)!=1)throw new IOException("Pegelprüfung");
                SwitchPage(1);Ramp.SelectedIndex=2;Vol.Value=75;
                if(Current!.Volume!=75||Current.Ramp!=.5)throw new IOException("Tonbedienung");
                Play(this,new());
                await Task.Delay(1300);
                if(Seek.Value<.15||!Current!.Media.Audio||Status.Text.Contains("nicht verfügbar"))throw new IOException("Tonvorschau "+Status.Text);
                Pause();
            }
            await TestLayers();await TestFour();await TestAssistant();await TestSpeech();File.WriteAllText("UITest.txt","OK "+DateTime.Now);
            Application.Current.Shutdown(0);
        }catch(Exception e){File.WriteAllText("Fehler.txt",e.ToString());Application.Current.Shutdown(1);}
    }
}

