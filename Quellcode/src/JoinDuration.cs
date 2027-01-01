using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Studio;
public partial class Editor
{
    static string DurationLabel(double seconds)=>seconds.ToString("0.###",CultureInfo.GetCultureInfo("de-DE"));

    void AttachDuration(FrameworkElement element,int target){
        element.PreviewMouseRightButtonUp+=(_,e)=>OpenDuration(e,target);
    }
    void LineDuration(object sender,MouseButtonEventArgs e){
        // The playhead is drawn above the badges. Pass the right click through
        // only where V1 actually contains a transition control.
        var p=e.GetPosition(Track);
        if(p.Y<30||p.Y>=89)return;
        for(int i=1;i<spans.Count;i++){
            if(Clips[i].Transition==0)continue;
            var (x,width)=spans[i];
            if(p.X>=x+3&&p.X<x+3+Math.Min(66,width-4)&&p.Y>=32&&p.Y<53||
               spans[i-1].w>=18&&p.X>=x-16&&p.X<=x-4&&p.Y>=45&&p.Y<=71){
                OpenDuration(e,i);return;
            }
        }
    }
    void PropertyDuration(object sender,MouseButtonEventArgs e)=>OpenDuration(e,index);

    void OpenDuration(MouseButtonEventArgs e,int target){
        if(e.Handled||busy||sync||scrubbing||blending!=null||sizing!=null||Mouse.Captured!=null||
            target<1||target>=Clips.Length||Clips[target].Transition==0)return;
        e.Handled=true;Duration16(target);
    }
    void Duration16(int target){
        if(MainLocked())return;var resume=playing||replayDelay.IsEnabled;
        Pause();
        var c=Clips[target];
        int fps=state.Fps;
        int original=(int)Math.Round(Engine.Fade(Clips,target,fps)*fps);
        int limit=Engine.MaxFadeFrames(Clips,target,fps);
        var dialog=new DurationWindow(this,Engine.Transitions[c.Transition],target,fps,original,limit);
        if(dialog.ShowDialog()!=true||dialog.Frames==original){
            if(resume)Play(this,new());
            return;
        }
        var clips=Clips.ToArray();
        clips[target]=c with{Fade=dialog.Frames/(double)fps};
        double location=index==target&&!whole?Seek.Value:c.Start;
        Remember();
        state=state with{Clips=clips};selected=-1;index=target;
        Refresh(location);SwitchPage(3);markedJoin=target;Draw();
        RemoveBtn.Content="Blende löschen";
        Note($"{Engine.Transitions[c.Transition]}   ·   {DurationLabel(Engine.Fade(Clips,target,fps))} s   ·   {dialog.Frames} Bilder   ·   "+KeyName("Strg+Z")+" zum Rückgängigmachen.");
        if(resume)ReplayJoin();
    }

    sealed class DurationWindow:Window
    {
        internal readonly TextBox Seconds=new(){TextAlignment=TextAlignment.Center,FontSize=22,MaxLength=14,MinHeight=43,Margin=new Thickness(7,0,7,0)};
        internal readonly Button Apply=new(){Content="Übernehmen",IsDefault=true,Margin=new Thickness(9,0,0,0),MinWidth=118};
        internal readonly Button CancelEdit=new(){Content="Abbrechen",IsCancel=true};
        internal readonly Button Less=new(){Content="−",Width=43,FontSize=19,Padding=new Thickness(0),Margin=new Thickness(0)};
        internal readonly Button More=new(){Content="+",Width=43,FontSize=19,Padding=new Thickness(0),Margin=new Thickness(0)};
        internal int Frames{get;private set;}
        internal readonly TextBlock Feedback=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0),MinHeight=39,FontWeight=FontWeights.SemiBold};

        internal DurationWindow(Editor owner,string name,int target,int fps,int original,int last){
            Owner=owner;Title="Übergangsdauer";ShowInTaskbar=false;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;ResizeMode=ResizeMode.NoResize;
            SizeToContent=SizeToContent.Height;Width=416;
            Background=ColorOf("#111722");Foreground=Brushes.White;FontSize=13;
            FontFamily=owner.FontFamily;Icon=owner.Icon;
            SourceInitialized+=(_,_)=>DarkTitle(this);
            Resources[typeof(Button)]=owner.FindResource(typeof(Button));
            Resources[typeof(TextBox)]=owner.FindResource(typeof(TextBox));
            Apply.Style=(Style)owner.FindResource("Accent");
            int first=Math.Min(last,fps/10);
            string Stamp(int frames)=>DurationLabel(frames/(double)fps);
            var body=new StackPanel{Margin=new Thickness(22,18,22,20)};
            Content=body;
            body.Children.Add(new TextBlock{Text=$"V1    /    CLIP {target} → {target+1}     ·     {fps} BILDER/S",FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=ColorOf("#6DE4D0")});
            body.Children.Add(new TextBlock{Text=name,FontSize=21,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,3,0,16)});
            body.Children.Add(new TextBlock{Text="Dauer in Sekunden",Margin=new Thickness(0,0,0,6),Foreground=ColorOf("#C1CEE4")});
            var controls=new DockPanel();
            DockPanel.SetDock(More,Dock.Right);
            controls.Children.Add(Less);controls.Children.Add(More);controls.Children.Add(Seconds);
            body.Children.Add(controls);body.Children.Add(Feedback);
            string bounds=first==last?"Diese Clips lassen nur "+Stamp(last)+" s zu.":$"Möglich sind {Stamp(first)} bis {Stamp(last)} s. Die Blende darf höchstens 45 % des kürzeren Clips und maximal 2 Sekunden dauern.";
            body.Children.Add(new TextBlock{Text=bounds,TextWrapping=TextWrapping.Wrap,Foreground=ColorOf("#AFBDD2"),FontSize=12});
            var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
            actions.Children.Add(CancelEdit);actions.Children.Add(Apply);body.Children.Add(actions);
            owner.Help(Seconds,"Sekunden mit Komma oder Punkt eingeben. Die Dauer wird auf ganze Bilder gerundet. Enter übernimmt, Esc verwirft.");
            owner.Help(Less,"Um ein Bild verkürzen. Auch mit der Pfeiltaste nach unten.");
            owner.Help(More,"Um ein Bild verlängern. Auch mit der Pfeiltaste nach oben.");
            owner.Help(Apply,"Die Dauer nur für diesen Übergang ändern. Der gewählte Übergangstyp bleibt erhalten.");
            owner.Help(CancelEdit,"Schließen und die bisherige Dauer behalten.");
            void Set(int n){Seconds.Text=Stamp(n);Seconds.Focus();Seconds.SelectAll();}
            void Validate(){
                var value=Seconds.Text.Trim().Replace(',','.');
                bool ok=decimal.TryParse(value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var seconds)
                    &&seconds>=decimal.Round((decimal)first/fps,3)&&seconds<=decimal.Round((decimal)last/fps,3);
                Frames=ok?Math.Clamp((int)decimal.Round(seconds*fps,0,MidpointRounding.AwayFromZero),first,last):original;
                Less.IsEnabled=ok&&Frames>first;
                More.IsEnabled=ok&&Frames<last;
                Apply.IsEnabled=ok&&Frames!=original;
                Feedback.Foreground=ColorOf(ok?"#77E9D1":"#FFCA72");
                Feedback.Text=ok?$"{Stamp(Frames)} s   ·   {Frames} "+(Frames==1?"Bild":"Bilder")+(seconds!=decimal.Round((decimal)Frames/fps,3)?"   ·   auf ganze Bilder gerundet":""):
                    $"Bitte einen Wert von {Stamp(first)} bis {Stamp(last)} eingeben.";
            }
            Less.Click+=(_,_)=>Set(Frames-1);
            More.Click+=(_,_)=>Set(Frames+1);
            Seconds.TextChanged+=(_,_)=>Validate();
            Seconds.PreviewKeyDown+=(_,key)=>{
                if(key.Key==Key.Up||key.Key==Key.Down){
                    key.Handled=true;
                    if(key.Key==Key.Up&&More.IsEnabled)Set(Frames+1);
                    else if(key.Key==Key.Down&&Less.IsEnabled)Set(Frames-1);
                }
            };
            Seconds.IsReadOnly=first==last;
            Seconds.Text=Stamp(original);
            Apply.Click+=(_,_)=>{if(Apply.IsEnabled)DialogResult=true;};
            CancelEdit.Click+=(_,_)=>DialogResult=false;
            Loaded+=(_,_)=>{Seconds.Focus();Seconds.SelectAll();};
        }
    }
}
