using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Studio;
public partial class Editor {
    readonly HashSet<int> group16=[];
    int anchor16=-1;
    volatile Project stored=new([]);
    Project state {
        get=>stored;
        set{
            var old=stored;
            if(old==value)return;
            try{value=Follow22(old,value);}catch(IOException ex){Note(ex.Message);return;}
            if((old.Rows is {LockAudio:true} or {LockVideo:true})&&(!old.Clips.SequenceEqual(value.Clips)||old.MainMuted!=value.MainMuted||old.MainGain!=value.MainGain)||
               old.Lanes.Any(l=>l.Locked&&!value.Lanes.Contains(l))){
                Dispatcher.BeginInvoke(new Action(()=>{if(!quitting){Refresh(Seek.Value);LockedNote();}}));return;
            }
            if(value.Rows?.Hide==true&&value.Clips.Any(c=>!c.Dark))value=value with{Clips=value.Clips.Select(c=>c with{Dark=true}).ToArray()};
            if(old.Clips.Length!=value.Clips.Length)ClearGroup();
            if(old.Lanes.Length!=value.Lanes.Length)groupLanes20.Clear();
            stored=value;
        }
    }
    void LockedNote()=>Note("Spur gesperrt. Zum Entsperren mit der rechten Maustaste auf den Spurnamen klicken.");
    bool MainLocked(){
        if(!Lanes.Any(l=>l.Locked&&l.Follow22.HasValue)&&state.Rows is not ({LockAudio:true} or {LockVideo:true}))return false;
        LockedNote();return true;
    }
    void ClearGroup(){groupLanes20.Clear();group16.Clear();anchor16=-1;}
    void GroupPick(int i,bool range){
        Pause();ReturnToEdit();ClearJoin();groupLanes20.Clear();selected=-1;
        if(anchor16<0)anchor16=index;
        if(group16.Count==0&&index>=0)group16.Add(index);
        if(range){group16.Clear();for(int j=Math.Max(0,Math.Min(anchor16,i));j<=Math.Max(anchor16,i);j++)group16.Add(j);}
        else{if(!group16.Add(i)&&group16.Count>1)group16.Remove(i);anchor16=i;}
        index=group16.Contains(i)?i:group16.Min();Refresh();
        Note($"{group16.Count} Clips markiert. Unten am Namen ziehen oder die Pfeiltasten in der Zeitleiste verwenden.");
    }
    void MoveGroup(int before){
        if(group16.Count==0||MainLocked())return;
        int pos=Math.Clamp(before-group16.Count(i=>i<before),0,Clips.Length-group16.Count);
        var order=Enumerable.Range(0,Clips.Length).Where(i=>!group16.Contains(i)).ToList();
        order.InsertRange(pos,group16.Order());int count=group16.Count;
        if(order.SequenceEqual(Enumerable.Range(0,Clips.Length)))return;
        Replace(order.Select(i=>Clips[i]).ToArray(),pos);
        group16.UnionWith(Enumerable.Range(pos,count));anchor16=pos;MoveLeftBtn.IsEnabled=pos>0;MoveRightBtn.IsEnabled=pos+count<Clips.Length;Draw();
    }
    void DeleteGroup(){
        if(MainLocked())return;
        var keep=Clips.Where((_,i)=>!group16.Contains(i)).ToArray();
        Replace(keep,group16.Min());
    }
    record Drag16(int Id,int Side,double Start,double Unit,Clip Clip,bool Exact=false);
    Drag16? gesture;
    readonly Border cue16=new(){Width=3,Height=111,Background=Brushes.Gold,IsHitTestVisible=false};
    int DropIndex(double x)=>spans.Count(a=>a.x+a.w*.5<x);
    bool Start16(Point p,bool onLine){
        if(p.Y<30||p.Y>=VideoH+30||whole)return false;
        int i=spans.FindIndex(a=>p.X>=a.x&&p.X<a.x+a.w);if(i<0)return false;
        if(Keyboard.Modifiers is ModifierKeys.Control or ModifierKeys.Shift){GroupPick(i,Keyboard.Modifiers==ModifierKeys.Shift);return true;}
        var (x,w)=spans[i];int side=w>=28&&p.Y>=VideoH+13?(p.X<=x+11?-1:p.X>=x+w-11?1:0):0;
        bool exact=Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);if(exact)side=0;
        if(!exact&&onLine&&side==0)return false;
        if(!group16.Contains(i)||side!=0){if(group16.Count>0){ClearGroup();Draw();}}
        if(!exact&&side==0&&p.Y<VideoH+13&&group16.Count<2)return false;
        if(MainLocked())return false;
        if(side==0&&Clips[i].Link is {} id&&group16.Count<2){ClearGroup();group16.UnionWith(Enumerable.Range(0,Clips.Length).Where(k=>Clips[k].Link==id));anchor16=i;}
        if(!Track.CaptureMouse())return false;
        Pause();ClearJoin();selected=-1;
        gesture=new(i,side,p.X,Track.Width/Duration,Clips[i],exact);cue16.Height=RowY-27;
        Track.Cursor=side==0?Cursors.SizeAll:Cursors.SizeWE;Track.ForceCursor=true;
        return true;
    }
    Clip Trimmed(Drag16 d,double x){
        var c=d.Clip;double delta=Math.Round((x-d.Start)/d.Unit*state.Fps)/state.Fps;
        return d.Side<0?c with{Start=Math.Clamp(c.Start+delta,0,Math.Max(0,c.End-.1))}:
            c with{End=Math.Clamp(c.End+delta,Math.Min(c.Media.Duration,c.Start+.1),c.Media.Duration)};
    }
    void DragPreview(double x){
        if(gesture is not {} d)return;
        if(!Track.Children.Contains(cue16))Place(Track,cue16,0,27);
        int target=DropIndex(x);double pos=target==spans.Count?Track.Width:spans[target].x;
        if(d.Exact){double time=DropTime20(x);pos=time*d.Unit;Note("V1 hier einsetzen   ·   "+Time(time)+"   ·   Esc bricht ab");}
        else if(d.Side!=0){
            var v=Trimmed(d,x);var (left,w)=spans[d.Id];
            pos=d.Side<0?left+(v.Start-d.Clip.Start)*d.Unit:left+w+(v.End-d.Clip.End)*d.Unit;
            Note($"V1   ·   {Time(v.Start)} – {Time(v.End)}    /    Dauer {Time(v.Length)}");
        }else Note($"V1    ·    {Math.Max(1,group16.Count)} Clip(s) vor Position {target+1} einfügen");
        Canvas.SetLeft(cue16,Math.Clamp(pos-1,0,Track.Width-3));
    }
    void End16(double? x){
        if(gesture is not {} d)return;
        gesture=null;Track.Children.Remove(cue16);Track.ForceCursor=false;Track.Cursor=null;
        if(Track.IsMouseCaptured)Track.ReleaseMouseCapture();
        if(x==null)return;
        if(Math.Abs(x.Value-d.Start)<3){ClearGroup();SelectAt(new Point(x.Value,76));Draw();return;}
        if(d.Exact){MoveExact20(d.Id,DropTime20(x.Value));return;}
        if(d.Side!=0){
            var a=Clips.ToArray();a[d.Id]=Trimmed(d,x.Value);if(d.Clip!=a[d.Id])Replace(a,d.Id);
        }else{if(group16.Count==0)group16.Add(d.Id);MoveGroup(DropIndex(x.Value));}
    }
    void Grips16(double left,double w){
        if(w<28||whole)return;
        foreach(double pos in new[]{left+4,left+w-9}){
            var grip=new Border{Width=5,Height=13,Background=ColorOf("#B6E9E7"),Cursor=Cursors.SizeWE,CornerRadius=new(2)};
            Help(grip,"Hier ziehen, um Anfang oder Ende zu ändern. V1 schließt die Lücke automatisch.");Place(Track,grip,pos,VideoH+14);
        }
    }
    static readonly string[] markerInks=["#FFB451","#71E0CA","#FF8198","#9DAFFF","#D3A5FF"];
    ContextMenu Pop16()=>new(){Background=ColorOf("#1B2231"),Foreground=ColorOf("#EAF3FF"),Template=(ControlTemplate)FindResource("Popup22"),MaxHeight=SystemParameters.WorkArea.Height*.88};
    void Entry16(ContextMenu menu,string name,Action action,bool enabled=true){
        var entry=new MenuItem{Header=name,Style=(Style)FindResource("Options22"),Background=Brushes.Transparent,IsEnabled=enabled,Padding=new Thickness(8,5,14,5)};
        entry.Click+=(_,_)=>{menu.IsOpen=false;if(!busy)try{action();}catch(Exception ex){Error(ex);}};menu.Items.Add(entry);
    }
    void Display16(ContextMenu menu,FrameworkElement bar,bool bottom=false){
        foreach(var sep in menu.Items.OfType<Separator>()){sep.Background=ColorOf("#334158");sep.Margin=new(6,3,6,3);sep.Height=1;}menu.PlacementTarget=bar;menu.Placement=bottom?System.Windows.Controls.Primitives.PlacementMode.Bottom:System.Windows.Controls.Primitives.PlacementMode.MousePoint;menu.IsOpen=true;
    }
    string? Caption16(string title,string value,int max,Action<int>? color=null,int current=0){
        Pause();
        var panel=new StackPanel{Margin=new Thickness(16)};
        var dlg=new Window{Owner=this,Title=title,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=400,SizeToContent=SizeToContent.Height,Background=ColorOf("#181E2A"),Content=panel};
        dlg.SourceInitialized+=(_,_)=>DarkTitle(dlg);
        var input=new TextBox{Text=value,MaxLength=max,Padding=new Thickness(7),FontSize=15};
        panel.Children.Add(input);
        if(color!=null){
            var line=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0)};
            for(int i=0;i<5;i++){
                int k=i;var item=new RadioButton{Content="●",FontSize=24,Foreground=ColorOf(markerInks[k]),Margin=new Thickness(4,0,16,0),IsChecked=k==current,ToolTip=new[]{"Orange","Mint","Rot","Blau","Violett"}[k]};
                item.Checked+=(_,_)=>color(k);line.Children.Add(item);
            }panel.Children.Add(line);
        }
        var yes=new Button{IsDefault=true,Content="Übernehmen",Padding=new Thickness(8),Margin=new Thickness(0,14,0,0)};
        yes.Click+=(_,_)=>{if(input.Text.Trim().Length>0)dlg.DialogResult=true;};
        panel.Children.Add(yes);dlg.Loaded+=(_,_)=>{input.Focus();input.SelectAll();};
        return dlg.ShowDialog()==true?input.Text.Trim():null;
    }
    void Mark16(double at,Bookmark? original=null,bool remove=false){
        var list=(state.Notes??[]).ToList();int color=original?.Color??4;
        if(original!=null)list.Remove(original);
        if(!remove){
            if(list.Count>=2000||Current==null)return;
            var text=Caption16("Markierung   ·   "+Time(at),original?.Text??"Kommentar",160,i=>color=i,color);
            if(text==null)return;
            list.Add(new(at,text,color));
        }
        Remember();state=state with{Notes=list.OrderBy(m=>m.At).ToArray()};Draw();
    }
    void Flags16(double unit){
        foreach(var m in state.Notes??[]){
            if(m.At>Duration)continue;
            var flag=new Border{Tag=m,Cursor=Cursors.Hand,Background=ColorOf(markerInks[m.Color]),CornerRadius=new CornerRadius(2,2,6,6),Width=12,Height=16};
            Help(flag,Time(m.At)+"   ·   "+m.Text+"\nKlicken zum Anspringen, Rechtsklick zum Bearbeiten.");
            flag.MouseRightButtonUp+=(_,e)=>{e.Handled=true;var menu=Pop16();Entry16(menu,"Kommentar und Farbe …",()=>Mark16(m.At,m));Entry16(menu,"Markierung löschen",()=>Mark16(m.At,m,true));Display16(menu,flag);};
            Place(Track,flag,Math.Clamp(m.At*unit-6,0,Track.Width-12),2);
        }
    }
    void StudioMark(object s,RoutedEventArgs e){if(Current!=null)Mark16(ProjectTime);else Note("Bitte zuerst ein Video laden.");}
    void RulerMenu(object s,MouseButtonEventArgs e){
        if(Current==null||busy||e.Handled)return;var p=e.GetPosition(Track);
        if(p.Y>28)return;
        e.Handled=true;var menu=Pop16();double t=Math.Clamp(p.X/Track.Width,0,1)*Duration;
        Entry16(menu,"Markierung bei "+Time(t)+" …",()=>Mark16(t));
        foreach(var m in state.Notes??[])Entry16(menu,Time(m.At)+"   "+m.Text,()=>Mark16(m.At,m));
        Display16(menu,Track);
    }

    void ClipMenu16(FrameworkElement el,int i){
        el.MouseRightButtonUp+=(_,e)=>{
            e.Handled=true;if(busy)return;
            var menu=Pop16();var p=e.GetPosition(Track);
            void Here(){Pause();ReturnToEdit();ClearGroup();ClearJoin();selected=-1;SelectAt(p);}
            Entry16(menu,"Spurzentrale öffnen …",()=>Tracks26());
            if(group16.Contains(i)&&group16.Count>1)Entry16(menu,"Clips verknüpfen",()=>Link21(null));
            if(Clips[i].Link is {} key){
                Entry16(menu,"Verknüpfte Clips markieren",()=>{Here();group16.UnionWith(Enumerable.Range(0,Clips.Length).Where(k=>Clips[k].Link==key));anchor16=i;Draw();});
                Entry16(menu,"Verknüpfung lösen",()=>{Here();Link21(null,true);});
            }
            if(Clips[i].Nested is {} path){
                Entry16(menu,"Sequenz in neuem Reiter öffnen …",()=>Child21(i,path,false));
                Entry16(menu,"Sequenz neu rendern …",()=>Child21(i,path,true));
            }
            if(i>0)Entry16(menu,"Schnittbilder vergleichen …",()=>Compare21(i));
            void Pick20(){Pause();ReturnToEdit();selected=-1;if(!group16.Contains(i))Here();}
            Entry16(menu,"Kopieren    "+KeyName("Strg+C"),()=>{Pick20();Copy20();});
            Entry16(menu,"Hier einfügen    "+KeyName("Strg+V"),()=>{Here();Paste20();},copied20!=null);
            Entry16(menu,"Einstellungen übertragen …",()=>{Pick20();Transfer20();},copied20?.Clips.Length>0);
            if(i>0&&Clips[i].Transition!=0)Entry16(menu,"Übergangsdauer …",()=>Duration16(i));
            if(Clips[i].Media.Tracks22>1)Entry16(menu,"Weitere Tonspuren einlesen",()=>Extras22(i));
            Entry16(menu,"Hier teilen",()=>{Here();Split(this,new());});
            Entry16(menu,"Anfang hier setzen",()=>{Here();TrimIn(this,new());});
            Entry16(menu,"Ende hier setzen",()=>{Here();TrimOut(this,new());});
            Entry16(menu,"Gesamte Quelle verwenden",()=>{Here();ResetTrim(this,new());});
            Entry16(menu,"Gaming-Ausschnitte …",()=>{Here();OpenGame(this,new());});
            Entry16(menu,"Markieren / abwählen",()=>GroupPick(i,false));
            Entry16(menu,"Markierung mit Kommentar …",()=>Mark16(Math.Clamp(p.X/Track.Width,0,1)*Duration));
            Entry16(menu,"Clip duplizieren",()=>{Here();Duplicate(this,new());});
            if(group16.Count>1&&group16.Contains(i))Entry16(menu,$"{group16.Count} markierte Clips entfernen",DeleteGroup);
            else Entry16(menu,"Clip entfernen",()=>{Here();Remove(this,new());});
            Display16(menu,el);
        };
    }
    void Row16(FrameworkElement el,int i){
        var r=state.Rows??new();var lane=i<0?null:Lanes[i];
        var name=i==-2?r.Video:i==-1?r.Audio:lane!.Alias==""?lane.Name:lane.Alias;
        bool locked=i==-2?r.LockVideo:i==-1?r.LockAudio:lane!.Locked;
        bool hidden=i==-2?r.Hide:i==-1?state.MainMuted:lane!.Hidden;
        string label=(locked?"▣ ":"")+(hidden?"– ":"")+(i==-2?"V1 "+name:i==-1?"A1 "+name:LaneId(i)+" "+(lane!.Alias==""?lane.Art is >0 and <=30?"Effekt":lane.Kind:name));
        if(el is Button b)b.Content=new TextBlock{Text=label,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=69};
        Help(el,name+"\nRechtsklick für Spurname, Höhe, Farbe, Sperre und Sichtbarkeit. V1 und A1 bleiben beim Schnitt gekoppelt.");
        el.MouseRightButtonUp+=(_,e)=>{e.Handled=true;OpenRow16(el,i);};
    }
    void OpenRow16(FrameworkElement el,int i){
        if(busy)return;
        var r=state.Rows??new();var lane=i<0?null:Lanes[i];var menu=Pop16();
        var name=i==-2?r.Video:i==-1?r.Audio:lane!.Name;
        bool locked=i==-2?r.LockVideo:i==-1?r.LockAudio:lane!.Locked;
        bool hidden=i==-2?r.Hide:i==-1?state.MainMuted:lane!.Hidden;
        bool edit=i<0?!r.LockAudio&&!r.LockVideo:!locked;
        void SetRow(TrackOptions opt,Layer? next=null,bool? muted=null){
            Pause();ReturnToEdit();double time=Seek.Value;Remember();
            var a=Lanes.ToArray();if(next!=null)a[i]=next;
            stored=state with{Rows=opt,Layers=a,MainMuted=muted??state.MainMuted,Clips=opt.Hide==r.Hide?Clips:Clips.Select(c=>c with{Dark=opt.Hide}).ToArray()};
            Refresh(time);Stage(true);Draw();
        }
        Entry16(menu,"Spurzentrale   ·   Gruppen und Lücken …",()=>Tracks26(i));
        if(i==-1||lane!=null&&Engine.HasSound(lane))Entry16(menu,"Gaming-Mix   ·   Spielton und Kommentar …",()=>{if(i>=0)ChooseLayer(i,false);Audio26(true);});
        if(i>=0)TrackOps21(menu,i);
        Entry16(menu,locked?"Spur entsperren":"Spur sperren",()=>SetRow(i==-2?r with{LockVideo=!locked}:i==-1?r with{LockAudio=!locked}:r,lane==null?null:lane with{Locked=!locked}));
        Entry16(menu,"Name, Farbe und Höhe …",()=>RowDialog20(i),edit);
        Entry16(menu,"Spur umbenennen …",()=>{
            var n=Caption16("Spur umbenennen",name[..Math.Min(40,name.Length)],40);
            if(n!=null)SetRow(i==-2?r with{Video=n}:i==-1?r with{Audio=n}:r,lane==null?null:lane with{Alias=n});
        },edit);
        Entry16(menu,i==-1||lane?.Kind=="Audio"?hidden?"Ton einschalten":"Stummschalten":hidden?"Einblenden":"Ausblenden",()=>
            SetRow(i==-2?r with{Hide=!hidden}:r,lane==null?null:lane with{Hidden=!hidden},i==-1?!hidden:null),edit);
        if(lane!=null){
            void Choose(){Pause();ReturnToEdit();ChooseLayer(i,false);}
            void Pick20(){if(!groupLanes20.Contains(i))Choose();}
            Entry16(menu,"Kopieren    "+KeyName("Strg+C"),()=>{Pick20();Copy20();});
            Entry16(menu,"An gelber Linie einfügen",Paste20,copied20!=null);
            Entry16(menu,"Einstellungen übertragen …",()=>{Pick20();Transfer20();},edit&&copied20?.Tracks.Length>0);
            Entry16(menu,"An der gelben Linie teilen",()=>{Choose();Split(this,new());},edit);
            Entry16(menu,"Lücke bis zur gelben Linie schließen",()=>{Choose();Revise(lane with{At=ProjectTime});Draw();},edit&&lane.At>ProjectTime);
            Entry16(menu,"Duplizieren",()=>{Choose();Duplicate(this,new());});
            Entry16(menu,"Spur entfernen",()=>{Choose();DeleteLane(this,new());},edit);
        }
        Display16(menu,el);
    }
}
