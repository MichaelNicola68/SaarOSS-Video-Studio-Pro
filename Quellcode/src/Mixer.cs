using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace Studio;
public partial class Editor
{
    sealed record Channel(Slider Slider,Button Value,Button Mute,Button? Fade,Border Meter,TextBlock Heading);
    readonly Dictionary<int,Channel> channels=[];
    bool readingMix;
    DateTime overloadUntil;
    float heldPeak;
    void QuickMute(object s,RoutedEventArgs e){
        if(Item!=null){var f=LevelOf(state,selected);SetLevel(selected,f with{Muted=!f.Muted});}
    }
    void LaneDetails(object s,RoutedEventArgs e){if(Item!=null)LevelDialog(selected);}
    void InitMixer(){
        MasterButton.Click+=(_,_)=>OpenTool(1);
        Help(MasterButton,"Audiomixer öffnen. Der Balken zeigt die Summe vor dem Begrenzer an. Rot warnt vor Übersteuerung.");
        LevelMouse(Gain,()=>selected>=0?selected:null);
        LevelMouse(ClipGain,()=>index>=0?ClipBus(index):null);
        LevelMouse(Vol,()=>index>=0?ClipBus(index):null);
    }
    void LevelMouse(Slider slider,Func<int?> source){
        slider.PreviewMouseRightButtonUp+=(_,e)=>{if(source() is int bus){e.Handled=true;LevelDialog(bus);}};
        slider.PreviewMouseDoubleClick+=(_,e)=>{if(e.ChangedButton==MouseButton.Left&&source() is int bus){e.Handled=true;SetLevel(bus,LevelOf(state,bus) with{Percent=100});}};
    }
    string ChannelTitle(int id)=>id switch{
        MasterBus=>state.FinishDb==0?"Master":$"Master  ·  {state.FinishDb:+0.0;-0.0} dB",MainBus=>"V1 / A1  ·  Gesamt",<0=>"Clip "+(-id)+"  ·  "+NameOf(Clips[-id-1].Media),_=>LaneId(id)+"  ·  "+Lanes[id].Name
    };
    (double start,double length,double at) LevelSpan(int bus){
        if(bus<0){var c=Clips[-bus-1];return (c.Start,c.Length,ClipStart(-bus-1));}
        var l=Lanes[bus];return (l.Offset,l.Duration,l.At);
    }
    static Project WithLevel(Project p,int bus,Fader f){
        if(bus==MasterBus)return p with{Master=f.Percent,MasterMuted=f.Muted};
        if(bus==MainBus)return p with{MainGain=f.Percent,MainMuted=f.Muted};
        var fx=bus<0?p.Clips[-bus-1].Level?.Fx:p.Lanes[bus].Level?.Fx;
        Automation? level=f.Muted||f.Points is {Length:>0}||fx!=null?new(f.Muted,f.Points,fx):null;
        if(bus<0){
            int i=-bus-1;var a=p.Clips.ToArray();
            a[i]=a[i] with{Volume=f.Percent,Ramp=f.Ramp,Level=level};
            return p with{Clips=a};
        }
        var lanes=p.Lanes.ToArray();
        lanes[bus]=lanes[bus] with{Gain=f.Percent,Ramp=f.Ramp,Level=level};
        return p with{Layers=lanes};
    }
    void SetLevel(int bus,Fader f,object? group=null){
        if(busy||readingMix||sync||Current==null||f==LevelOf(state,bus))return;
        if(bus!=MasterBus&&(bus<0?MainLocked():Lanes[bus].Locked)){LockedNote();RefreshLevels(bus);return;}if(group==null){previousSlider=null;Remember();}else GroupChange(group);
        state=WithLevel(state,bus,f);
        RefreshLevels(bus);
    }
    void RefreshLevels(int bus){
        bool old=sync;sync=true;
        try{
            if(Current is Clip c&&ClipBus(index)==bus){
                Vol.Value=c.Volume;Ramp.SelectedIndex=Array.IndexOf(ramps,c.Ramp);
                Labels();AudioStatus();
            }
            if(selected==bus&&Item is Layer l){Gain.Value=l.Gain;Values(l);}
        }finally{sync=old;}
        UpdateChannels();RedrawLevels(bus);
    }
    void BuildMixer(){
        if(page!=1){channels.Clear();MixerRows.Children.Clear();return;}
        channels.Clear();MixerRows.Children.Clear();
        if(Current==null)return;
        AddChannel(MasterBus,"#69E6CF");
        if(Clips.Any(c=>c.Media.Audio&&!c.Detached))AddChannel(MainBus,"#95D8FB");
        if(Current.Media.Audio&&!Current.Detached)AddChannel(ClipBus(index),"#B4AAFF");
        for(int i=0;i<Lanes.Length;i++)if(Engine.HasSound(Lanes[i]))AddChannel(i,Lanes[i].Kind=="Video"?"#70E3D0":"#CAABFF");
        UpdateChannels();
    }
    void AddChannel(int bus,string accent){
        var box=new StackPanel();
        var body=new Border{Child=box,Background=ColorOf(bus==MasterBus?"#143238":"#202838"),CornerRadius=new CornerRadius(6),Padding=new Thickness(9,7,9,7),Margin=new Thickness(0,0,0,6)};
        MixerRows.Children.Add(body);
        var head=new DockPanel();
        var heading=new TextBlock{VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=ColorOf(accent)};
        Help(heading,ChannelTitle(bus)+(bus==MasterBus?" · Regelt die Summe aller Spuren.":bus==MainBus?" · Regelt den verbundenen Originalton aller Clips in V1.":" · Die Lautstärke wirkt zusätzlich zur Kurve."));
        var val=new Button{Width=57,Padding=new Thickness(2,3,2,3),FontSize=12,Background=Brushes.Transparent,Foreground=ColorOf(accent),Margin=new Thickness(0)};
        Help(val,"Prozentwert eingeben. 100 % entspricht dem ursprünglichen Pegel.");
        val.Click+=(_,_)=>LevelDialog(bus);
        DockPanel.SetDock(val,Dock.Right);head.Children.Add(val);head.Children.Add(heading);box.Children.Add(head);
        var row=new DockPanel();
        var mute=new Button{Padding=new Thickness(3,3,3,3),Width=54,FontSize=11,Margin=new Thickness(6,0,0,0)};
        Help(mute,"Ton stummschalten oder wieder einschalten. Lautstärke und Punkte bleiben erhalten. Das Videobild bleibt sichtbar.");
        mute.Click+=(_,_)=>{var f=LevelOf(state,bus);SetLevel(bus,f with{Muted=!f.Muted});};
        DockPanel.SetDock(mute,Dock.Right);row.Children.Add(mute);
        Button? fade=null;
        if(bus!=MasterBus&&bus!=MainBus){
            fade=new Button{Padding=new Thickness(1,3,1,3),Width=42,FontSize=11,Margin=new Thickness(5,0,0,0),Foreground=ColorOf("#B6E0FF")};
            Help(fade,"Blende für Anfang und Ende einstellen. Die Zeit gilt je Seite, maximal bis zur Mitte.");
            fade.Click+=(_,_)=>LevelDialog(bus);
            DockPanel.SetDock(fade,Dock.Right);row.Children.Add(fade);
        }
        var level=new Slider{Minimum=0,Maximum=200,TickFrequency=1,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center};
        Help(level,"Live von 0 bis 200 % regeln. Rechtsklick für eine Zahl, Doppelklick für 100 %. Mit Punkten steuert der Regler die gesamte Kurve.");
        LevelMouse(level,()=>bus);
        level.ValueChanged+=(_,_)=>{if(!readingMix)SetLevel(bus,LevelOf(state,bus) with{Percent=(int)Math.Round(level.Value)},level);};
        row.Children.Add(level);box.Children.Add(row);
        var meter=new Border{Width=0,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(2)};
        var bed=new Border{Child=meter,Height=4,Background=ColorOf("#101520"),Margin=new Thickness(0,6,0,0),CornerRadius=new CornerRadius(2)};
        Help(bed,"Spitzenpegel bei der Wiedergabe. Gelb ab −6 dB, Rot ab 0 dB. Bei rotem Master die Lautstärke reduzieren.");
        box.Children.Add(bed);
        channels[bus]=new(level,val,mute,fade,meter,heading);
    }
    bool HasProfile(int id)=>id>=0?Lanes[id].Level?.Fx!=null:id!=MasterBus&&id!=MainBus&&Clips[-id-1].Level?.Fx!=null;
    void UpdateChannels(){
        readingMix=true;
        try{
            foreach(var (bus,row) in channels){
                if(bus>=Lanes.Length||bus<0&&bus!=MasterBus&&bus!=MainBus&&-bus>Clips.Length)continue;
                var f=LevelOf(state,bus);
                bool hidden=bus>=0&&Lanes[bus].Hidden;
                row.Heading.Text=(hidden?"Aus  ·  ":"")+(HasProfile(bus)?"FX  ":"")+(f.Points is {Length:>0}?"◆  ":"")+ChannelTitle(bus);
                row.Slider.Value=f.Percent;row.Value.Content=f.Percent+" %";
                row.Mute.Content=f.Muted?"Ton an":"Stumm";
                row.Mute.Background=ColorOf(f.Muted?"#803C4C":"#303B50");
                row.Mute.Foreground=ColorOf(f.Muted?"#FFE2D9":"#E3EDFF");
                if(row.Fade!=null)row.Fade.Content=f.Ramp>0?DurationLabel(f.Ramp)+" s":"Fade";
            }
        }finally{readingMix=false;}
    }
    static void Meter(FrameworkElement el,float peak){
        if(el.Parent is not FrameworkElement parent||el is not Border bar)return;
        bar.Width=Math.Max(0,parent.ActualWidth*Math.Clamp(1+20*Math.Log10(Math.Max(.001,peak))/60,0,1));
        bar.Background=peak>=1?RedPeak:peak>=.501?GoldPeak:GreenPeak;
    }
    static readonly Brush RedPeak=ColorOf("#FF666F"),GoldPeak=ColorOf("#FFCB63"),GreenPeak=ColorOf("#5BDFAD");
    void ShowMeters(Dictionary<int,float> peaks){
        foreach(var (id,row) in channels)Meter(row.Meter,peaks.GetValueOrDefault(id));
        float peak=peaks.GetValueOrDefault(MasterBus);
        heldPeak=Math.Max(peak,heldPeak*.75f);
        Meter(GlobalMeter,heldPeak);
        if(peak>=1)overloadUntil=DateTime.UtcNow.AddSeconds(1.6);
        bool over=DateTime.UtcNow<overloadUntil;
        MeterWords.Foreground=over?RedPeak:GreenPeak;
        MeterWords.Text=over?"Pegel zu hoch":heldPeak<.001?"−∞ dB":(20*Math.Log10(heldPeak)).ToString("0.0")+" dB";
    }
    void ResetMeters(){
        if(GlobalMeter==null)return;
        heldPeak=0;overloadUntil=DateTime.MinValue;
        ShowMeters([]);MeterWords.Text="Master";
    }
}
