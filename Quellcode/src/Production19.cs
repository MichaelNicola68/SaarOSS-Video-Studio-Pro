using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    bool autoAudit19;
    bool Before19(){
        if(!autoAudit19)return true;
        try{
            Pause();ReturnToEdit();StopDemo();
            var dialog=new Production19(this,state,ProjectTime,index,selected,Home16,true);
            dialog.ShowDialog();
            if(dialog.JumpTo is double position)Jump(position);
            return dialog.ContinueExport;
        }catch(Exception e){Error(e);return false;}
    }
    async void Produce19(object sender,RoutedEventArgs e){
        if(busy)return;
        try{
            Pause();ReturnToEdit();StopDemo();
            var before=state;
            var w=new Production19(this,before,ProjectTime,index,selected,Home16);
            w.ShowDialog();
            if(state!=before)return;
            if(w.Link!=null){w.Link();return;}
            if(w.Result is Project next){
                if(w.Fresh&&!CanLeave())return;
                await Work("Projekt vorbereiten …",async ct=>{
                    foreach(var l in next.Lanes)await CacheVisual(l,ct);
                    if(w.Fresh){SetProject(next,null);Changed();}
                    else{
                        Archive16(true);Remember();ClearGroup();state=next;selected=-1;index=Clamp(index,0,Clips.Length-1);Refresh();
                    }
                    Jump(Min(w.JumpTo??w.At,Duration));await Thumbs(ct);
                    Note(w.Fresh?"Als neues Projekt geöffnet. Bitte unter neuem Namen speichern.":"Übernommen   ·   Strg+Z macht den Schritt rückgängig.");
                });
            }else if(w.JumpTo is double pos)Jump(pos);
        }catch(Exception ex){Error(ex);}
    }
    internal sealed partial class Production19:Window {
        readonly Editor editor;
        readonly Project p;
        internal readonly double At;
        readonly double end;
        readonly int ix,lane;
        readonly string home;
        internal Project? Result;
        internal Action? Link;
        internal double? JumpTo;
        internal bool Fresh,ContinueExport;
        readonly bool preflight;
        internal readonly StackPanel menu=new(),body=new();
        readonly TextBlock head=Txt("",26,"#F6F9FF",true),status=Txt("Bereit",13,"#B2C4DB"),subtitle=Txt("");
        readonly Button stop=new(){Content="Abbrechen",Visibility=Visibility.Collapsed};
        readonly ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        CancellationTokenSource? job19;
        readonly string[] pages=["Qualitätskontrolle","Highlights","Textschnitt","Vertonung","Musiktakt","Ultrawide","Effektlabor","YouTube","Vorlagen","Projekte","Ausgabe"];
        internal static Brush Ink19(string hex)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        static TextBlock Txt(string text,double size=14,string color="#B5C4D8",bool bold=false)=>new(){Text=text,FontSize=size,Foreground=Ink19(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,LineHeight=size*1.36,Margin=new(0,3,0,5)};
        static Border Card(UIElement root,string bg="#191F2D",double pad=16)=>new(){Background=Ink19(bg),CornerRadius=new(8),Padding=new(pad),Child=root,Margin=new(0,0,0,10)};
        static StackPanel Stack(params UIElement[] elements){var st=new StackPanel();foreach(var e in elements)st.Children.Add(e);return st;}
        static WrapPanel Row(params UIElement[] elements){var r=new WrapPanel();foreach(var e in elements)r.Children.Add(e);return r;}
        static Grid Split19(UIElement a,UIElement b,double weight=1){
            var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(weight,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(14)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            grid.Children.Add(a);Grid.SetColumn(b,2);grid.Children.Add(b);return grid;
        }
        static ComboBox Choice(System.Collections.IEnumerable list,int selected=0,string tip="Auswahl ändern")=>new(){ItemsSource=list,SelectedIndex=selected,ToolTip=tip,MinWidth=130,Margin=new(0,3,8,7),MinHeight=33};
        static CheckBox Check19(string text,bool on=false)=>new(){Content=text,IsChecked=on,ToolTip=text,Margin=new(0,8,17,8),Foreground=Ink19("#DCF0F8"),VerticalContentAlignment=VerticalAlignment.Center};
        static TextBox Field(string text,string tip,int lines=1)=>new(){Text=text,ToolTip=tip,MinWidth=82,Height=lines==1?34:lines*25,TextWrapping=lines>1?TextWrapping.Wrap:TextWrapping.NoWrap,VerticalScrollBarVisibility=lines>1?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled,AcceptsReturn=lines>1,Margin=new(0,2,8,8),Padding=new(8,5,8,4)};
        static Slider Slide(double from,double to,double val,string label)=>new(){Minimum=from,Maximum=to,Value=val,TickFrequency=1,IsSnapToTickEnabled=true,AutoToolTipPlacement=System.Windows.Controls.Primitives.AutoToolTipPlacement.TopLeft,AutoToolTipPrecision=0,Margin=new(0,5,10,9),ToolTip=label};
        static Button Button19(string title,string tip,bool primary=false){
            var b=new Button{Content=title,ToolTip=tip,Padding=new(14,7,14,7),Margin=new(0,4,8,4),MinHeight=34};
            if(primary){b.Background=Ink19("#60E1CD");b.Foreground=Ink19("#09202A");}return b;
        }
        Button Btn(string label,Action click,string tip="",bool primary=false){
            var b=Button19(label,tip==""?label:tip,primary);b.Click+=(_,_)=>{try{click();}catch(Exception e){Fail(e);}};return b;
        }
        Button AsyncBtn(string label,Func<CancellationToken,Task> click,string tip="",bool primary=false)=>Btn(label,()=>Run19(click),tip,primary);
        void Fail(Exception ex){status.Foreground=Ink19("#FFB68C");status.Text=ex is OperationCanceledException?"Abgebrochen.":ex.GetBaseException().Message;status.ToolTip=status.Text;}
        void Say(string text){if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action(()=>Say(text)));return;}status.Foreground=Ink19("#8EEAD9");status.Text=text;status.ToolTip=text;}
        async void Run19(Func<CancellationToken,Task> fn){
            if(job19!=null)return;
            using var c=job19=new();
            stop.Visibility=Visibility.Visible;body.IsEnabled=menu.IsEnabled=false;Say("Wird vorbereitet …");
            try{await fn(c.Token);if(status.Text=="Wird vorbereitet …")Say("Fertig.");}
            catch(Exception e){Result=null;Fresh=false;Fail(e);}
            finally{job19=null;stop.Visibility=Visibility.Collapsed;body.IsEnabled=menu.IsEnabled=true;if(Result!=null||Link!=null)Close();}
        }
        void Back(Action action){Link=action;if(job19==null)Close();}
        void Go(double pos){JumpTo=pos;Close();}
        void Apply19(Project next,double? at=null,bool fresh=false){
            if(!fresh&&((p.Rows is {LockAudio:true} or {LockVideo:true})&&!next.Clips.SequenceEqual(p.Clips)||p.Lanes.Any(l=>l.Locked&&!next.Lanes.Contains(l))))throw new IOException("Bitte betroffene Spuren zuerst entsperren.");
            if(!fresh&&next==p)throw new IOException("Keine Änderung ausgewählt.");
            if(!Editor.Testing&&MessageBox.Show(this,fresh?"Als neue Projektkopie öffnen?":"Änderung übernehmen? Du kannst sie mit Strg+Z rückgängig machen.\n\n"+Vault19.Compare(p,next).Split('\n').Take(8).Aggregate((a,b)=>a+"\n"+b),"Produktion",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
            Result=next;JumpTo=at;Fresh=fresh;if(job19==null)Close();
        }
        string? Folder19(string title){
            var dlg=new OpenFolderDialog{Title=title};if(dlg.ShowDialog(this)!=true)return null;
            if(!Engine.Local(dlg.FolderName))throw new IOException("Bitte einen lokalen Ordner wählen.");
            return dlg.FolderName;
        }
        string? Pick(string filter,string title,string? dir=null){
            var dlg=new OpenFileDialog{Title=title,Filter=filter};if(dir!=null&&Directory.Exists(dir))dlg.InitialDirectory=dir;
            return dlg.ShowDialog(this)==true?dlg.FileName:null;
        }
        void Add19(params UIElement[] items){foreach(var x in items)body.Children.Add(x);}
        static TextBlock Label19(string s)=>Txt(s,16,"#F2F6FC",true);
        internal Production19(Editor owner,Project project,double at,int clip,int selectedLane,string root,bool check=false){
            preflight=check;
            p=project;At=at;ix=clip;lane=selectedLane;editor=owner;end=Engine.Length(p);home=root;
            Title="SaarOSS Video Studio Pro   ·   Produktion";Owner=owner;Icon=owner.Icon;WindowStartupLocation=WindowStartupLocation.CenterOwner;
            Background=Ink19("#0E131F");FontFamily=new("Segoe UI");FontSize=14;MinWidth=860;MinHeight=540;
            Width=Min(1220,SystemParameters.WorkArea.Width-24);Height=Min(834,SystemParameters.WorkArea.Height-20);
            foreach(var t in new[]{typeof(Button),typeof(CheckBox),typeof(Slider),typeof(TextBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})Resources[t]=owner.FindResource(t);
            SourceInitialized+=(_,_)=>DarkTitle(this);
            var main=new DockPanel{Margin=new(18,12,18,8)};Content=main;
            var bar=new DockPanel{Margin=new(0,0,0,10)};
            var leave=Btn("Zurück zum Schnitt",()=>Close(),"Zurück. Offene Entwürfe verwerfen.");
            DockPanel.SetDock(leave,Dock.Right);bar.Children.Add(leave);
            bar.Children.Add(Stack(Txt("SAAROSS    /    VIDEO STUDIO PRO                                        ●   LOKAL",11,"#74EBD4",true),Txt("Produktion",23,"#F2FAFF",true)));
            DockPanel.SetDock(bar,Dock.Top);main.Children.Add(bar);
            var foot=new DockPanel{Margin=new(2,7,0,0),MinHeight=38};stop.Click+=(_,_)=>job19?.Cancel();DockPanel.SetDock(stop,Dock.Right);foot.Children.Add(stop);
            status.MaxHeight=56;status.TextTrimming=TextTrimming.CharacterEllipsis;foot.Children.Add(status);DockPanel.SetDock(foot,Dock.Bottom);main.Children.Add(foot);
            for(int i=0;i<pages.Length;i++){
                int k=i;var b=Btn($"{i+1:00}    {pages[i]}",()=>Switch(k),pages[i]+" öffnen");b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=new(0,2,0,2);b.Padding=new(10,9,5,9);menu.Children.Add(b);
            }
            var navigation=Card(new ScrollViewer{Content=menu,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"#151B28",9);navigation.Width=224;navigation.Margin=new(0,0,19,0);DockPanel.SetDock(navigation,Dock.Left);main.Children.Add(navigation);
            var area=new DockPanel();main.Children.Add(area);var titles=Stack(head,subtitle);titles.Margin=new(0,0,0,12);DockPanel.SetDock(titles,Dock.Top);area.Children.Add(titles);
            scroll.Content=body;area.Children.Add(scroll);
            PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;if(job19!=null)job19.Cancel();else Close();}};
            Closing+=(_,e)=>{if(job19!=null){e.Cancel=true;job19.Cancel();}};
            Switch(p.Clips.Length==0?9:0);if(preflight)navigation.Visibility=Visibility.Collapsed;
        }
        readonly Dictionary<int,(string Title,UIElement[] Content)> draftPages=new();
        int lastPage=-1;
        internal void Switch(int k){
            if(lastPage==k&&k!=0)return;
            if(lastPage is >=1 and <=10)draftPages[lastPage]=(subtitle.Text,body.Children.Cast<UIElement>().ToArray());
            lastPage=k;
            for(int i=0;i<pages.Length;i++){
                var b=(Button)menu.Children[i];b.Foreground=Ink19(i==k?"#79F3DD":"#C0CDE1");b.Background=Ink19(i==k?"#1D4547":"#151B28");
            }
            body.Children.Clear();scroll.ScrollToTop();head.Text=pages[k];
            Say(p.Clips.Length==0?"Öffne ein Projekt oder lade Medien in die Zeitleiste.":$"Zeitzeiger   {SoundRoom.Stamp(At)}      /      {SoundRoom.Stamp(end)}      ·      {p.Clips.Length} Clips      ·      {p.Lanes.Length} Zusatzspuren");
            subtitle.Text="";
            if(draftPages.TryGetValue(k,out var draft)){
                subtitle.Text=draft.Title;Add19(draft.Content);return;
            }
            if(p.Clips.Length==0&&k!=9&&k!=8){Add19(Card(Stack(Label19("Zuerst ein Video laden"),Btn("Projekte öffnen",()=>Switch(9)))));return;}
            switch(k){
                case 0:Audit();break;case 1:Highlights();break;case 2:Transcript();break;case 3:Dub();break;case 4:Rhythm();break;case 5:Wide();break;
                case 6:Lab();break;case 7:Channel();break;case 8:Templates();break;case 9:Vault();break;case 10:Batch();break;
            }
        }
    }
}
