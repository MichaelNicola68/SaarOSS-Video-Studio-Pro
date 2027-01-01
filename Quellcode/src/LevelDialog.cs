using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Studio;
public partial class Editor
{
    void LevelDialog(int id,int point=-1,double? time=null){
        if(busy||Current==null||levelDrag!=null)return;
        var f=LevelOf(state,id);
        bool individual=id!=MasterBus&&id!=MainBus;
        var (start,length,at)=individual?LevelSpan(id):(0d,0d,0d);
        double t=point>=0?f.Points![point].Time:time??start+Math.Clamp(ProjectTime-at,0,length);
        bool onCurve=f.Points is {Length:>0}&&(time.HasValue||point>=0);
        int initial=onCurve?(int)Math.Round(Engine.Curve(f.Points,t)):f.Percent;
        bool resume=playing;Pause();
        var dlg=new Window{Owner=this,Icon=Icon,Title="Lautstärke",Width=375,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Background=ColorOf("#111722"),Foreground=Brushes.White,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false};
        foreach(var type in new[]{typeof(Button),typeof(TextBox),typeof(ComboBox),typeof(ComboBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})dlg.Resources[type]=FindResource(type);
        dlg.SourceInitialized+=(_,_)=>DarkTitle(dlg);
        var body=new StackPanel{Margin=new Thickness(20)};dlg.Content=body;
        void Label(string text,bool bold=false)=>body.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,FontSize=bold?16:13,Foreground=ColorOf(bold?"#79E7D7":"#D7E2F2")});
        Label(ChannelTitle(id),true);
        Label((onCurve?"Kurve bei "+Time(t-start):"Lautstärke")+"   ·   0 bis 200 %");
        var entry=new TextBox{Text=initial.ToString(),MaxLength=3,FontSize=19,TextAlignment=TextAlignment.Center,Name="PercentInput"};
        Help(entry,"Ganze Prozentzahl eingeben. 100 % entspricht dem Originalpegel.");
        body.Children.Add(entry);
        var ramp=new ComboBox{ItemsSource=Ramp.ItemsSource,SelectedIndex=Array.IndexOf(ramps,f.Ramp),Margin=new Thickness(0,0,0,10)};
        if(individual){
            body.Children.Add(new Border{Height=12});Label("Ein- und ausblenden je Seite");
            Help(ramp,"Die Blende gilt für beide Enden des Clips oder der Zusatzspur.");body.Children.Add(ramp);
            if(f.Points is {Length:>0})Label(onCurve?"Die Kurve wird mit der Lautstärke im Mixer multipliziert.":"Der Regler wirkt auf die gesamte Kurve.");
        }
        var accept=new Button{Content="Übernehmen",IsDefault=true,Style=(Style)FindResource("Accent")};
        var cancel=new Button{Content="Abbrechen",IsCancel=true};
        Help(accept,"Änderung übernehmen und den Dialog schließen.");Help(cancel,"Ohne Änderung zurückkehren.");
        var extra=new StackPanel();body.Children.Add(extra);
        void Validate(){
            bool valid=int.TryParse(entry.Text,NumberStyles.None,CultureInfo.InvariantCulture,out int v)&&v<=200;
            accept.IsEnabled=valid;entry.BorderBrush=ColorOf(valid?"#559C9B":"#F4767C");
            foreach(Button button in extra.Children)button.IsEnabled=valid;
        }
        entry.TextChanged+=(_,_)=>Validate();
        Fader updated=f;
        Fader Fades()=>individual&&ramp.SelectedIndex>=0?f with{Ramp=ramps[ramp.SelectedIndex]}:f;
        void Done(Fader result){updated=result;dlg.DialogResult=true;}
        void Extra(string name,string hint,Func<Fader> run){
            var b=new Button{Content=name,Padding=new Thickness(5,6,5,6),Margin=new Thickness(0,1,0,5)};
            Help(b,hint);b.Click+=(_,_)=>Done(run());extra.Children.Add(b);
        }
        if(individual){
            if(point>=0)Extra("Punkt entfernen","Nur diesen Punkt entfernen. Die anderen Punkte bleiben erhalten.",()=>{
                var left=f.Points!.Where((_,i)=>i!=point).ToArray();
                return Fades() with{Points=left.Length==0?null:left};
            });
            else if(!onCurve&&(f.Points?.Length??0)<Engine.LevelLimit)
                Extra("◆  Punkt bei "+Time(t-start)+" setzen","Einen Punkt mit dem eingegebenen Wert setzen. Die erste Kurve übernimmt den bisherigen Pegel an den Rändern.",
                    ()=>AddPoint(Fades(),t,start,start+length,int.Parse(entry.Text)));
            if(f.Points is {Length:>0})Extra("Kurve entfernen","Alle Punkte dieser Kurve entfernen. Der Pegel im Mixer bleibt erhalten.",()=>Fades() with{Points=null});
        }
        accept.Click+=(_,_)=>{
            int percent=int.Parse(entry.Text);
            if(point>=0)Done(ChangePoint(Fades(),point,t,percent,start,start+length));
            else if(onCurve)Done(AddPoint(Fades(),t,start,start+length,percent));
            else Done(Fades() with{Percent=percent});
        };
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,13,0,0)};
        buttons.Children.Add(cancel);buttons.Children.Add(accept);body.Children.Add(buttons);
        dlg.Loaded+=(_,_)=>{entry.Focus();entry.SelectAll();};
        if(dlg.ShowDialog()==true)SetLevel(id,updated);
        if(resume)Play(this,new());
    }
}
