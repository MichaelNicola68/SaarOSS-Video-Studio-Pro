using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Studio;
public partial class TrackDesk26:Window{
    readonly Project original;
    readonly HashSet<int> selected=[];
    readonly double cursor;
    internal Project Draft;
    static Brush Ink(string v)=>(Brush)new BrushConverter().ConvertFromString(v)!;
    internal TrackDesk26(Editor editor,Project project,int[] picked,double position){
        Owner=editor;Draft=original=project;cursor=position;InitializeComponent();
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);
        Width=Math.Min(Width,SystemParameters.WorkArea.Width-20);
        foreach(var type in new[]{typeof(Button),typeof(Slider),typeof(CheckBox),typeof(System.Windows.Controls.Primitives.ScrollBar)})Resources[type]=editor.FindResource(type);
        Apply.Style=(Style)editor.FindResource("Accent");
        SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        Go.Content="Zur Linie  ·  "+Time(cursor);
        selected.UnionWith(Batch26.Expand(Draft.Lanes,picked.Where(i=>i>=0&&i<Draft.Lanes.Length)));
        Redraw();editor.GuideTips(this);
    }
    static string Time(double t)=>$"{(int)(t/60):00}:{t%60:00.0}";
    void Accept(object s,RoutedEventArgs e)=>DialogResult=true;
    void Dismiss(object s,RoutedEventArgs e)=>Close();
    void Count26(){
        Count.Text=$"{selected.Count} von {Draft.Lanes.Length} Zusatzspuren markiert";
        Apply.IsEnabled=Draft!=original;
    }
    void Command26(object s,RoutedEventArgs e)=>Execute26((string)((Button)s).Tag);
    internal void Execute26(string action){
        try{
            if(action=="all")selected.UnionWith(Enumerable.Range(0,Draft.Lanes.Length));
            else if(action=="none")selected.Clear();
            else if(action=="reset"){Draft=original;selected.Clear();}
            else{
                var a=Batch26.Arrange(Draft.Lanes,selected.ToArray(),action,cursor,Engine.Length(Draft));
                if(a.SequenceEqual(Draft.Lanes)){Info.Text="Keine Änderung nötig. Die ausgewählten Spuren sind bereits so angeordnet.";return;}
                Draft=Draft with{Layers=a};
            }
            Info.Text=action switch{"pack"=>"Lücken zwischen den markierten Inhalten sind im Entwurf geschlossen.","link"=>"Gruppiert. Ziehe später einen Gruppenteil, um alle gemeinsam zu verschieben.","free"=>"Gruppierung gelöst.","move"=>"Die Auswahl beginnt nun an der gelben Linie.",_=>"Entwurf   ·   Erst Übernehmen ändert das Projekt."};
            Redraw();
        }catch(IOException ex){Info.Text=ex.Message;}
    }
    void Edit(int id,Func<Layer,Layer> edit){
        var rows=Draft.Lanes.ToArray();rows[id]=edit(rows[id]);Draft=Draft with{Layers=rows};Count26();
    }
    void Redraw(){
        Rows.Children.Clear();
        var a=Draft.Lanes;var groups=a.Where(l=>l.Link!=null).Select(l=>l.Link!).Distinct().ToList();
        var r=Draft.Rows??new();
        int[] order=[-2,-1,..Enumerable.Range(0,a.Length).OrderByDescending(i=>a[i].Pin).ThenByDescending(i=>i)];
        foreach(int i in order){
            var row=new DockPanel{Margin=new(12,9,10,9)};
            var layer=i>=0?a[i]:null;bool video=i==-2,sound=i==-1;
            bool locked=video?r.LockVideo:sound?r.LockAudio:layer!.Locked;
            var style=video?r.VStyle:sound?r.AStyle:layer!.Row;
            int height=style?.Height??(video?59:sound?43:54);
            bool audio=sound||layer!=null&&Engine.HasSound(layer),visual=video||layer!=null&&layer.Kind!="Audio";
            string code=video?"V1":sound?"A1":(layer!.Kind switch{"Text"=>"T","Audio"=>"A","Bild"=>"B",_=>"V"})+(a.Take(i+1).Count(l=>l.Kind==layer.Kind)+(layer.Kind is "Audio" or "Video"?1:0));
            string name=video?r.Video:sound?r.Audio:layer!.Name;
            string group=layer?.Link is {} link?"  ∞ "+(groups.IndexOf(link)+1):"";
            var outer=new Border{Child=row,Background=Ink(i>=0&&selected.Contains(i)?"#1B393E":"#192231"),CornerRadius=new(6),Margin=new(0,0,4,5)};
            Rows.Children.Add(outer);
            void Add(UIElement view,bool right=false){if(right)DockPanel.SetDock(view,Dock.Right);row.Children.Add(view);}
            TextBlock Text(string text,double width=double.NaN,string color="#C4D3E5")=>new(){Text=text,ToolTip=text,Foreground=Ink(color),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,Width=width};
            void Toggle(int width,bool? on,string hint,Action<bool> apply,bool right=true,bool enabled=true){
                if(on==null){Add(Text("–",width,"#60728A"),right);return;}
                var check=new CheckBox{IsChecked=on,ToolTip=hint,Width=width,IsEnabled=enabled,VerticalAlignment=VerticalAlignment.Center};
                check.Click+=(_,_)=>{apply(check.IsChecked==true);Redraw();};Add(check,right);
            }
            Toggle(48,i<0?null:selected.Contains(i),"Spur und zugehörige Gruppe auswählen.",v=>{
                var ids=Batch26.Expand(a,[i]);if(v)selected.UnionWith(ids);else selected.ExceptWith(ids);
            },false);
            var title=Text(code+group,92,layer?.Kind=="Audio"||sound?"#BEB3FF":"#72EAD6");title.FontWeight=FontWeights.SemiBold;Add(title);
            var size=new DockPanel{Width=155};var number=Text(layer?.Compact==true?"klein":height.ToString(),42);DockPanel.SetDock(number,Dock.Right);size.Children.Add(number);
            var slider=new Slider{Minimum=video?54:sound?30:48,Maximum=180,Value=height,TickFrequency=1,IsSnapToTickEnabled=true,IsEnabled=!locked,ToolTip="Höhe der Spur in Pixeln. Ziehen klappt eine kompakte Spur auf.",Margin=new(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
            slider.ValueChanged+=(_,_)=>{
                var next=new RowStyle20((int)slider.Value,style?.Color??0);number.Text=next.Height.ToString();
                var current=Draft.Rows??new();
                if(i>=0)Edit(i,l=>l with{Row=next,Compact=false});
                else Draft=Draft with{Rows=video?current with{VStyle=next}:current with{AStyle=next}};
                Count26();
            };size.Children.Add(slider);Add(size,true);
            Toggle(85,!audio?null:sound?Draft.MainMuted:layer!.Level?.Muted==true||layer.Kind=="Audio"&&layer.Hidden,"Nur den Ton dieser Spur stummschalten.",v=>{
                if(sound)Draft=Draft with{MainMuted=v};
                else Edit(i,l=>l with{Hidden=l.Kind=="Audio"&&!v?false:l.Hidden,Level=(l.Level??new()) with{Muted=v}});
            },enabled:!locked);
            Toggle(88,!visual?null:video?!r.Hide:!layer!.Hidden,"Spur einblenden. Bei Video gilt das auch für den zugehörigen Ton der Zusatzspur.",v=>{
                if(video)Draft=Draft with{Rows=(Draft.Rows??new()) with{Hide=!v},Clips=Draft.Clips.Select(c=>c with{Dark=!v}).ToArray()};
                else Edit(i,l=>l with{Hidden=!v});
            },enabled:!locked);
            Toggle(88,locked,"Sperrt die Spur gegen Bearbeitung. Erneut klicken zum Entsperren.",v=>{
                var current=Draft.Rows??new();
                if(i>=0)Edit(i,l=>l with{Locked=v});
                else Draft=Draft with{Rows=video?current with{LockVideo=v}:current with{LockAudio=v}};
            });
            Add(Text(i<0?Time(0)+"  /  "+Time(Engine.Length(Draft)):Time(layer!.At)+"  /  "+Time(layer.Duration),145),true);
            Add(Text((layer?.Pin==true?"◆  ":"")+(layer?.Follow22!=null?"V1  ·  ":"")+name));
        }
        Count26();
    }
}
