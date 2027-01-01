using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Studio;
public partial class Editor
{
    record SavedLook(string Name,int Look,int Light,Mosaic? Area);
    record Preferences(string[] Stars,SavedLook[] Styles,string[] Keys);
    Preferences prefs=new([],[],[]);
    string LegacyPref20=>Path.Combine(Testing?cache:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SaarOSS","VideoStudio-0.8"),"Werkzeuge.json");
    string PrefPath=>Path.Combine(Path.GetDirectoryName(LegacyPref20)!,"Werkzeuge20.json");
    static Preferences Upgrade20(Preferences data){
        if(data.Keys?.Length!=14)return data;
        var defaults=Defaults();var keys=data.Keys.ToList();
        foreach(var key in defaults.Skip(14)){
            var fallback=Enumerable.Range(0,26).Select(n=>"Strg+Umschalt+"+(char)('A'+n));
            keys.Add(keys.Contains(key)?fallback.First(k=>!keys.Contains(k)&&!defaults.Contains(k)):key);
        }
        return data with{Keys=keys.ToArray()};
    }
    bool prefProtected;
    void ReadPrefs(){
        var path=File.Exists(PrefPath)?PrefPath:LegacyPref20;
        if(!File.Exists(path))return;
        try{
            if(new FileInfo(path).Length>256000)throw new IOException();
            var data=JsonSerializer.Deserialize<Preferences>(File.ReadAllBytes(path));
            if(data!=null)data=Upgrade20(data);
            if(data?.Stars is not {Length:<=100}||data.Styles is not {Length:<=100}||data.Styles.Any(p=>p==null||p.Name is not {Length:>0 and <=36}||p.Look<0||p.Look>=Engine.Looks.Length||p.Light is < -40 or >40||p.Area?.Valid()==false)||!ValidKeys(data.Keys))throw new IOException();
            prefs=data;
        }catch(Exception){prefProtected=true;Note("Einstellungen unlesbar. Die Datei bleibt unverändert. "+PrefPath);}
    }
    bool SavePrefs(Preferences next){
        if(prefProtected){Note("Einstellungen geschützt. Bitte die Datei prüfen. "+PrefPath);return false;}
        var temp=PrefPath+Guid.NewGuid().ToString("N");
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(PrefPath)!);
            File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(next));
            if(File.Exists(PrefPath))File.Replace(temp,PrefPath,PrefPath+".bak");else File.Move(temp,PrefPath);
            prefs=next;return true;
        }catch(Exception e){Error(e);return false;}finally{Engine.Clean(temp);}
    }
    readonly List<(Slider input,TextBlock tag,string title)> areaInputs=[];
    bool readingFx;
    (bool fx,int mode)? draggingFx;
    void OpenTitles(object s,RoutedEventArgs e){
        ReturnToEdit();SwitchPage(4);StarOnly.IsChecked=false;FindFx.Clear();FxGroup.SelectedIndex=8;Tiles();
    }
    void InitCatalog(){
        FxGroup.ItemsSource=ArtStudio.Groups;FxGroup.SelectedIndex=0;
        prefs=prefs with{Keys=Defaults()};ReadPrefs();ShowKeys();
        Speed.ItemsSource=new[]{"0,25×   Zeitlupe","0,5×   Zeitlupe","1,5×   Schneller","2×   Zeitraffer","4×   Zeitraffer","1×   Rückwärts"};Speed.SelectedIndex=1;
        foreach(var exp in ExtrasFx.Children.OfType<Expander>())exp.Foreground=ColorOf("#B6D4EA");
        foreach(var name in new[]{"Links","Oben","Breite","Höhe","Blockgröße"}){
            var input=new Slider{Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true};
            var label=new TextBlock{Foreground=ColorOf("#D4E1F7"),FontSize=12};
            areaInputs.Add((input,label,name));AreaSliders.Children.Add(label);AreaSliders.Children.Add(input);
            Help(input,name=="Blockgröße"?"Seitenlänge der Pixelblöcke in Prozent der Bildbreite.":name+" in Prozent des sichtbaren Clipbildes einstellen.");
            input.ValueChanged+=AreaAdjusted;
        }
        StylesList();
        Track.AllowDrop=true;Track.PreviewDragOver+=FxOver;Track.PreviewDrop+=FxDrop;
    }
    void StylesList(){
        MyStyles.ItemsSource=prefs.Styles.Select(p=>p.Name).ToArray();
        MyStyles.SelectedIndex=prefs.Styles.Length-1;
        MyStyles.IsEnabled=UseStyle.IsEnabled=ForgetStyle.IsEnabled=prefs.Styles.Length>0;
    }
    void SaveLook(object s,RoutedEventArgs e){
        if(Current is not Clip c||whole)return;
        var name=FxName.Text.Trim();
        if(name.Length==0||prefs.Styles.Any(p=>string.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase))){Note("Bitte einen neuen Vorlagennamen eingeben.");FxName.Focus();return;}
        if(prefs.Styles.Length>=100){Note("100 Vorlagen gespeichert. Bitte zuerst eine ungenutzte Vorlage löschen.");return;}
        if(!SavePrefs(prefs with{Styles=[..prefs.Styles,new(name,c.Look,c.Light,c.Area)]}))return;
        FxName.Clear();StylesList();Note("Vorlage gespeichert   ·   "+name);
    }
    void LoadLook(object s,RoutedEventArgs e){
        if(Current is not Clip c||whole||MyStyles.SelectedIndex<0)return;
        var p=prefs.Styles[MyStyles.SelectedIndex];
        ModifyAt(c with{Look=p.Look,Light=p.Light,Area=p.Area});Note("Vorlage angewendet   ·   "+p.Name);
    }
    void DeleteStyle(object s,RoutedEventArgs e){
        int n=MyStyles.SelectedIndex;
        if(n<0||MessageBox.Show(this,$"Vorlage „{prefs.Styles[n].Name}“ löschen?","Eigene Vorlagen",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        if(SavePrefs(prefs with{Styles=prefs.Styles.Where((_,i)=>i!=n).ToArray()}))StylesList();
    }
    void EnableArea(object s,RoutedEventArgs e){
        if(!whole&&Current is Clip c)ModifyAt(c with{Area=AreaOn.IsChecked==true?new():null});
    }
    void SyncArea(Mosaic? area){
        readingFx=true;
        var m=area??new();
        AreaPanel.Header=area==null?"Bereich verpixeln":"Bereich verpixeln  ·  aktiv";
        AreaSliders.IsEnabled=area!=null;AreaOn.IsChecked=area!=null;
        int[] values=[m.X,m.Y,m.Width,m.Height,m.Block],max=[100-m.Width,100-m.Height,100-m.X,100-m.Y,10];
        for(int i=0;i<5;i++){
            var (input,label,name)=areaInputs[i];
            input.Minimum=i<2?0:i<4?5:1;input.Maximum=max[i];input.Value=values[i];
            label.Text=$"{name}   ·   {values[i]} %";
        }
        readingFx=false;
    }
    void AreaAdjusted(object s,RoutedPropertyChangedEventArgs<double> e){
        if(readingFx||sync||whole||Current is not Clip c||c.Area==null)return;
        int V(int i)=>(int)areaInputs[i].input.Value;
        var m=new Mosaic(V(0),V(1),V(2),V(3),V(4));
        if(!m.Valid()||c.Area==m)return;
        Pause();GroupChange(s);var clips=Clips.ToArray();clips[index]=c with{Area=m};state=state with{Clips=clips};SyncArea(m);ShowStill();
    }
    int fxPage=-1;
    readonly string[] filters=["",""];
    void UpdateCatalog(int n,bool edit){
        Visible(JoinOpen29,n==3);Visible(Catalog,n is 3 or 4);Options.Children.Clear();
        if(n is not (3 or 4)){fxPage=-1;return;}
        readingFx=true;fxPage=n;FindFx.Text=filters[n-3];readingFx=false;
        Visible(FxGroup,n==4);Visible(ExtrasFx,n==4);ExtrasFx.IsEnabled=edit;
        if(n==4){SyncArea(Current?.Area);GraphChanged(this,new());}
        if(edit&&(n==4||index>0))PageHint.Text=n==4?"Auf V1 ziehen oder anklicken. Neue Effekte liegen einzeln auf Spuren. Stärke und Dauer rechts einstellen.":"Übergang anklicken oder auf V1 ziehen. Rechtsklick auf die Sekundenanzeige ändert die Dauer.";
        Tiles();
    }
    void ClearFilter(object s,RoutedEventArgs e){if(fxPage==4)FxGroup.SelectedIndex=0;StarOnly.IsChecked=false;FindFx.Clear();Tiles();FindFx.Focus();}
    void FindChanged(object s,RoutedEventArgs e){
        if(readingFx||fxPage<3)return;
        filters[fxPage-3]=FindFx.Text;Tiles();
    }
    void Tiles(){
        if(fxPage<3)return;
        StopDemo();Options.Children.Clear();
        bool fx=fxPage==4;
        var entries=fx?Engine.Looks.Concat(ArtStudio.Names).ToArray():Engine.Transitions;
        string search=FindFx.Text.Trim();
        for(int i=0;i<entries.Length;i++){
            int num=i,id=fx?100+i:i;
            int art=fx?i-20:0;
            if(fx&&FxGroup.SelectedIndex>0&&FxGroup.SelectedIndex!=ArtStudio.Group(art)&&!(FxGroup.SelectedIndex==2&&i==18)&&!(FxGroup.SelectedIndex==6&&i==6))continue;
            string token=(fx?"L":"T")+i,tip=art==41?"Zählt die verbleibenden Sekunden herunter. Ändere die Dauer rechts.":art>0?ArtStudio.Groups[ArtStudio.Group(art)]+" · "+entries[i]+"\n"+(art>30?"Als animierte Textspur einfügen.":"Als eigene Effektspur einfügen.")+" Dauer und Stärke rechts ändern."+(art is 1 or 2 or 13 or 27?" Enthält Lichtimpulse.":""):fx?lookTips[i]:transitionTips[i];
            bool star=prefs.Stars.Contains(token),on=Current!=null&&(fx?Look.SelectedIndex:Join.SelectedIndex)==i;
            if(StarOnly.IsChecked==true&&!star||!entries[i].Contains(search,StringComparison.CurrentCultureIgnoreCase)&&!tip.Contains(search,StringComparison.CurrentCultureIgnoreCase))continue;
            var panel=new StackPanel{Width=168};
            TransitionDemo(panel,id);
            var row=new DockPanel{LastChildFill=true};
            var mark=new Button{Content=star?"★":"☆",FontSize=15,Padding=new Thickness(2,0,2,0),Margin=new Thickness(0),Background=Brushes.Transparent,Foreground=ColorOf(star?"#FFD377":"#9AACC5")};
            DockPanel.SetDock(mark,Dock.Right);row.Children.Add(mark);
            Help(mark,star?"Aus den Favoriten entfernen.":"Als Favorit auf diesem PC merken.");
            mark.Click+=(_,e)=>{
                e.Handled=true;
                string[] stars=star?prefs.Stars.Where(v=>v!=token).ToArray():[..prefs.Stars,token];
                if(SavePrefs(prefs with{Stars=stars}))Tiles();
            };
            var title=new Viewbox{StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Child=new TextBlock{Text=entries[i],FontSize=12.5,VerticalAlignment=VerticalAlignment.Center}};
            row.Children.Add(title);panel.Children.Add(row);
            var b=new Button{Content=panel,Width=180,Margin=new Thickness(1,2,3,3),Padding=new Thickness(4),Foreground=ColorOf(on?"#70F3D9":"#DCE7F7"),Background=ColorOf(on?"#20474F":"#262F40")};
            Help(b,tip,()=>tip+"\n"+(Current==null?"Zuerst ein Video importieren.":!fx&&index==0?TransitionHint():"Klicken oder auf einen Clip in V1 ziehen."));
            b.Click+=(_,e)=>{if(e.OriginalSource==b)ApplyTile(fx,num,index);};
            Point? origin=null;
            b.PreviewMouseLeftButtonDown+=(_,e)=>origin=mark.IsMouseOver?null:e.GetPosition(this);
            b.PreviewMouseLeftButtonUp+=(_,_)=>origin=null;
            b.PreviewMouseMove+=(_,e)=>{
                if(origin==null||e.LeftButton!=MouseButtonState.Pressed||!b.IsMouseCaptured||Current==null||whole||busy||(origin.Value-e.GetPosition(this)).Length<6)return;
                origin=null;b.ReleaseMouseCapture();StopDemo();draggingFx=(fx,num);
                try{DragDrop.DoDragDrop(b,new DataObject("SaarOSS.Studio.Look",token),DragDropEffects.Copy);}
                finally{draggingFx=null;}
            };
            Options.Children.Add(b);
        }
        FxCount.Text=$"{Options.Children.Count} / {entries.Length}";
        Visible(NoMatches,Options.Children.Count==0);
    }
    int FxTarget(Point pt){
        if(busy||whole||pt.Y<30||pt.Y>=89)return -1;
        return spans.FindIndex(r=>pt.X>=r.x&&pt.X<r.x+r.w);
    }
    void FxOver(object s,DragEventArgs e){
        if(draggingFx is not {} drag)return;
        e.Handled=true;e.Effects=FxTarget(e.GetPosition(Track))>=(drag.fx?0:1)?DragDropEffects.Copy:DragDropEffects.None;
    }
    void FxDrop(object s,DragEventArgs e){
        if(draggingFx is not {} drag)return;
        e.Handled=true;int target=FxTarget(e.GetPosition(Track));
        if(target<(drag.fx?0:1)){e.Effects=DragDropEffects.None;return;}
        e.Effects=DragDropEffects.Copy;ApplyTile(drag.fx,drag.mode,target,e.GetPosition(Track).X*Duration/Track.Width);
    }
    void ApplyTile(bool fx,int num,int target,double? drop=null){
        if(busy||whole||target<0||target>=Clips.Length){Note("Zuerst einen Clip in V1 auswählen.");return;}
        if(!fx&&target==0){Note(TransitionHint());return;}
        if(fx&&num>20){
            int id=num-20;
            double t=Math.Clamp(drop??(target==index?InsertionTime:ClipStart(target)),0,Math.Max(0,Duration-.1));
            Insert(ArtStudio.Create(id,t,Math.Min(id is 35 or 36?8:id==41?3:4,Duration-t)));
            Note(ArtStudio.Names[id-1]+"   ·   Dauer und Stärke rechts einstellen. Für weitere Ebenen erneut Effekte öffnen.");
            return;
        }
        double top=OtherPane.VerticalOffset;
        if(target!=index){Pause();index=target;Refresh();}
        if(fx)Look.SelectedIndex=num;else Join.SelectedIndex=num;
        OtherPane.ScrollToVerticalOffset(top);
        Note((fx?Engine.Looks[num]:Engine.Transitions[num])+"   ·   Clip "+(target+1));
    }
}
