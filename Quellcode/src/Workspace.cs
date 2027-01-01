using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Studio;

public partial class Editor
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr handle,int key,ref int value,int size);
    static readonly string[] pages=["Medien","Audio","Texte","Übergänge","Effekte","KI · Szenen","Spuren","Untertitel"];
    static readonly string[] codes=["\uE714","\uE767","\uE8D2","\uE8AB","\uE790","\uE945","\uE81E","\uE7F0"];
    int page;
    Window? cinema;
    int PreviewEdge=>Quality.SelectedIndex switch{1=>1920,3=>3840,4=>5120,2 when Current!=null=>AutoEdge251(),_=>960};
    void InitWorkspace(){
        SourceInitialized+=(_,_)=>{
            var h=new WindowInteropHelper(this).Handle;int dark=1,bg=0x160F0C,fg=0xF9F5EC;
            if(DwmSetWindowAttribute(h,20,ref dark,4)!=0)DwmSetWindowAttribute(h,19,ref dark,4);
            DwmSetWindowAttribute(h,35,ref bg,4);DwmSetWindowAttribute(h,36,ref fg,4);
        };
        InitLanes();Quality.ItemsSource=new[]{"Kompakt","Full HD","Automatisch","Ultra","Original"};Quality.SelectedIndex=2;
        AlignBox.ItemsSource=new[]{"Oben","Mitte","Unten"};
        TintBox.ItemsSource=new[]{"Weiß","Mint","Gold","Lavendel"};
        Ramp.ItemsSource=new[]{"Aus","0,25 Sekunden","0,5 Sekunden","1 Sekunde","2 Sekunden","3 Sekunden"};
        for(int i=0;i<pages.Length;i++){
            int num=i;
            var panel=new StackPanel{Orientation=Orientation.Horizontal};
            panel.Children.Add(new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=codes[i],FontSize=15,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)});
            panel.Children.Add(new TextBlock{Text=pages[i],VerticalAlignment=VerticalAlignment.Center});
            var b=new Button{Content=panel,Padding=new Thickness(10,7,10,7)};
            Help(b,pageTips[num],()=>pageTips[num]+(whole?" Die Bearbeitung öffnet sich an der gelben Linie.":""));
            b.Click+=(_,_)=>OpenTool(num);Tools.Children.Add(b);
        }
    }
    void FitShortcuts(object sender,SizeChangedEventArgs e){
        bool compact=e.NewSize.Width<1210;
        if(BrandName==null||HeaderActions==null)return;
        BrandName.FontSize=compact?15:18;
        System.Windows.Documents.TextElement.SetFontSize(HeaderActions,compact?12:13);
        Shortcuts.Margin=new Thickness(0,0,compact?3:10,0);
        ProjectName.Margin=new Thickness(compact?6:18,0,compact?6:18,0);
        foreach(var b in HeaderActions.Children.OfType<Button>()){
            if(compact)b.Padding=new Thickness(6,7,6,7);
            else if(b==ExportBtn)b.Padding=new Thickness(21,9,21,9);
            else b.ClearValue(PaddingProperty);
        }
        foreach(var b in Shortcuts.Children.OfType<Button>())
            b.Padding=compact?new Thickness(4,5,6,5):new Thickness(7,6,11,6);
    }
    void FitSides(object s,SizeChangedEventArgs e){
        if(!IsInitialized||e.NewSize.Width<=0)return;
        if(Activity!=null)Activity.MaxWidth=Math.Clamp(e.NewSize.Width-1110,0,194);
        FitSides22(e.NewSize.Width);
    }
    static void Visible(UIElement item,bool yes)=>item.Visibility=yes?Visibility.Visible:Visibility.Collapsed;
    static readonly double[] ramps=[0,.25,.5,1,2,3];
    void AudioStatus(){
        if(Current is not Clip c){AudioInfo.Text="Kein Clip ausgewählt.";return;}
        AudioInfo.Text=c.Detached?"A1   /   Originalton getrennt":!c.Media.Audio?"Dieser Clip hat keine Tonspur.":$"A1   /   {c.Volume} %   ·   {Time(c.Length)}";
    }
    void ReturnToEdit(){
        if(!whole||Current==null)return;
        double here=ProjectTime;
        Pause();
        Jump(here);
        Note("Bearbeitung an der gelben Linie  ·  "+Time(ProjectTime));
    }
    void OpenTool(int n){
        if(busy)return;
        bool resume=whole&&playing&&n==1;
        ReturnToEdit();
        SwitchPage(n);
        if(resume&&!playing)Play(this,new());
    }
    void EditFromPreview(object s,RoutedEventArgs e)=>OpenTool(page);
    void SwitchPage(int n){
        if(n!=2&&n!=6&&selected>=0&&!whole){selected=-1;Draw();}
        if(HasJoin&&n!=3){ClearJoin();Draw();}
        StopDemo();page=n;
        for(int i=0;i<Tools.Children.Count;i++){
            var b=(Button)Tools.Children[i];b.Foreground=ColorOf(i==n?"#70F3D9":"#B4BED1");b.Background=ColorOf(i==n?"#1D4144":"#171C27");
        }
        Visible(MediaPane,n==0);Visible(OtherPane,n!=0);
        Visible(AudioPane,n==1);Visible(CaptionPane,n==2);Visible(Options,n is 3 or 4);Visible(AiPane,n==5);Visible(SubPane,n==7);if(n==7)UpdateSubs();
        Visible(UseMark,!whole&&Marks.SelectedIndex>0);
        PageTitle.Text=n==1?"Audiomixer":pages[n];if(n!=1||!playing)OtherPane.ScrollToTop();
        bool edit=Current!=null&&!whole;Visible(EditHere,whole);
        PageHint.Text=whole?"Klicke zum Bearbeiten auf einen Reiter. Die Position bleibt erhalten.":Current==null?"Zuerst ein Video importieren oder die Testclips öffnen.":n switch{
            7=>"Sprache in einem Clip oder auf V1 lokal erkennen. Du kannst auch eine SRT-Datei laden.",
            1=>"Live mischen. Prozentwert anklicken oder per Rechtsklick bearbeiten. Rot warnt vor Übersteuerung.",
            2=>"Textspur wählen oder an der aktuellen Position hinzufügen.",
            6=>"Überlagerungen und Tonspuren auf der Projektzeit anordnen.",
            3=>Clips.Length<2?"Ein Übergang braucht zwei Clips. Mit S an der gelben Linie teilen oder ein zweites Video hinzufügen.":index==0?"Wähle in V1 den zweiten oder einen späteren Clip. Der Übergang beginnt am Ende des vorigen Clips.":"Übergang auswählen. Rechtsklick auf die Sekundenanzeige in V1 öffnet die genaue Dauer. Mit der Leertaste abspielen.",
            4=>"Klicke auf einen Look. Das Ergebnis erscheint in der Vorschau.",
            5=>"Bildwechsel im ausgewählten Clip finden und als Schnittpunkte prüfen.",_=>""};
        PageHint.Text=KeyText(PageHint.Text);
        bool prior=sync;sync=true;
        DetachBtn.IsEnabled=Current?.Media.Audio==true;DetachBtn.Content=Current?.Detached==true?"Originalton aktivieren":"Ton vom Video trennen";SoundControls.IsEnabled=edit&&Current!.Media.Audio&&!Current.Detached;CaptionPane.IsEnabled=AiPane.IsEnabled=edit;
        Ramp.SelectedIndex=Array.IndexOf(ramps,Current?.Ramp??0);
        sync=prior;AudioStatus();UpdateTools();BuildMixer();
        UpdateCatalog(n,edit);
        if(n==2)Draft(this,new());else ShowTitle(whole?null:Current);
    }
    void Mute(object s,RoutedEventArgs e)=>Vol.Value=0;
    void Normal(object s,RoutedEventArgs e)=>Vol.Value=100;
    void RampChanged(object s,SelectionChangedEventArgs e){
        if(!sync&&!whole&&Current!=null&&Ramp.SelectedIndex>=0)SetLevel(ClipBus(index),LevelOf(state,ClipBus(index)) with{Ramp=ramps[Ramp.SelectedIndex]});
    }
    void ResetTitle(){
        CaptionBox.Text=Current?.Caption??"";
        AlignBox.SelectedIndex=Current?.Align??2;TintBox.SelectedIndex=Current?.Tint??0;
        DraftInfo.Text="";
    }
    Clip TitleClip(Clip c)=>c with{Caption=CaptionBox.Text.Trim(),Align=Math.Max(0,AlignBox.SelectedIndex),Tint=Math.Max(0,TintBox.SelectedIndex)};
    void Draft(object s,RoutedEventArgs e){
        if(sync||whole||Current is not Clip c||page!=2)return;
        var next=TitleClip(c);ShowTitle(next);
        DraftInfo.Text=c!=next?"Entwurf · Vor dem Wechsel „Titel übernehmen“ wählen.":"";
    }
    void SetCaption(object s,RoutedEventArgs e){
        if(Current is Clip c&&!whole){
            var next=TitleClip(c);if(c!=next)ModifyAt(next);
            Note(next.Caption.Length==0?"Titel entfernt.":"Titel übernommen.");
        }
    }
    void DropCaption(object s,RoutedEventArgs e){CaptionBox.Text="";SetCaption(s,e);}
    static BitmapSource TitleBitmap(Clip c,int w,int h){
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            double size=Math.Max(3,Math.Min(w*.05,h*.078));
            string[] colors=["#FFFFFF","#75F5D6","#FFDD87","#DBC4FF"];
            var label=new FormattedText(c.Caption,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),size,ColorOf(colors[c.Tint]),1);
            label.MaxTextWidth=w*.84;label.TextAlignment=TextAlignment.Center;
            while(label.Height>h*.38&&size>3){size*=.9;label.SetFontSize(size);}
            double y=c.Align switch{0=>h*.09,1=>(h-label.Height)/2,_=>h*.91-label.Height};
            double pad=size*.35,tw=Math.Min(w*.95,label.Width+pad*3.2);
            dc.DrawRoundedRectangle(ColorOf("#CF080E1C"),null,new Rect((w-tw)/2,y-pad*.65,tw,label.Height+pad*1.3),pad*.6,pad*.6);
            dc.DrawText(label,new Point(w*.08,y));
        }
        var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);bitmap.Freeze();return bitmap;
    }
    static void WriteTitle(Clip c,int w,int h,string file){
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(TitleBitmap(c,w,h)));
        using var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write);png.Save(stream);
    }
    void ShowTitle(Clip? c){
        if(c==null||string.IsNullOrWhiteSpace(c.Caption)){Overlay.Source=null;return;}
        var (w,h)=Engine.Size(state);double scale=Math.Min(1,1920d/Math.Max(w,h));
        Overlay.Source=TitleBitmap(c,Math.Max(2,(int)(w*scale)),Math.Max(2,(int)(h*scale)));
    }
    void QualityChanged(object s,SelectionChangedEventArgs e){
        if(sync||whole||Current==null)return;
        bool resume=playing;Pause();if(resume)Play(this,new());else ShowStill();
        Note(Quality.SelectedIndex==0?"Kompakt · bis 960 Pixel. Für mehr Details Full HD wählen oder pausieren.":Quality.SelectedIndex==2?$"Automatisch · Vorschau bis {PreviewEdge} Pixel Kantenlänge.":$"{Quality.SelectedItem} · Clip bis {PreviewEdge} Pixel. Beim Anhalten lädt das Studio das Originalbild.");
    }
    void Full(object s,RoutedEventArgs e){
        if(Current==null||busy)return;
        if(cinema!=null){cinema.Close();return;}
        var screen=new Window{Owner=this,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=700,Height=400,Background=Brushes.Black,ShowInTaskbar=false};
        cinema=screen;
        var grid=new Grid();screen.Content=grid;
        grid.Children.Add(new System.Windows.Shapes.Rectangle{Fill=new VisualBrush(Frame){Stretch=Stretch.Uniform}});
        var hint=new TextBlock{Text=KeyName("Leertaste")+"   Wiedergabe / Pause      ·      ←  →   Einzelbild      ·      Esc   Zurück",Padding=new Thickness(16,8,16,8),Background=ColorOf("#C01A2130"),Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(18)};
        grid.Children.Add(hint);
        screen.PreviewKeyDown+=(_,key)=>{
            if(key.Key==Key.Escape||Bound(key)==3)screen.Close();else if(Bound(key)==5)Play(this,new());else switch(key.Key){case Key.Left:BackFrame(this,new());break;case Key.Right:NextFrame(this,new());break;}
            key.Handled=true;
        };
        screen.MouseLeftButtonDown+=(_,click)=>{if(click.ClickCount==2)screen.Close();else Play(this,new());};
        screen.Closed+=(_,_)=>cinema=null;
        screen.Loaded+=async (_,_)=>{screen.WindowState=WindowState.Maximized;await Task.Delay(2600);hint.Visibility=Visibility.Collapsed;};
        screen.Show();
    }
}
