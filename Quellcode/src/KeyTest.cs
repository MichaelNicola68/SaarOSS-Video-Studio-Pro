using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Studio;
public partial class Editor{
    async Task TestKeyMap(){
        static void Check(bool v,string m){if(!v)throw new IOException("Tastenbelegung · "+m);}
        static void Shot(FrameworkElement el,string name){
            el.UpdateLayout();
            var target=new RenderTargetBitmap((int)el.ActualWidth+(int)el.Margin.Left*2,(int)el.ActualHeight,96,96,PixelFormats.Pbgra32);
            target.Render(el);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(target));
            using var f=File.Create(name+".png");enc.Save(f);
        }
        void Send(Key key){
            var ev=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this)!,Environment.TickCount,key){RoutedEvent=Keyboard.PreviewKeyDownEvent};
            RaiseEvent(ev);Check(ev.Handled,key.ToString());
        }
        void Dialog<T>(Action cmd,Action<T> test) where T:Window{
            bool ran=false;Exception? err=null;
            var op=Dispatcher.BeginInvoke(new Action(()=>{
                var modal=OwnedWindows.OfType<T>().SingleOrDefault(w=>w.IsVisible);
                if(modal==null)return;
                try{test(modal);ran=true;}catch(Exception e){err=e;}finally{modal.Close();}
            }),DispatcherPriority.ApplicationIdle);
            cmd();op.Abort();if(err!=null)throw err;Check(ran,typeof(T).Name);
        }
        double w=Width;var project=state;var value=BitrateBtn.Content;
        
        foreach(int width in new[]{1080,1260,1510}){
            Width=width;await Task.Delay(180);BitrateBtn.Content="Bitrate  ·  200 Mbit/s";UpdateLayout();
            Shot(TopLine,"Leiste"+width);
            Check(ExportBtn.TranslatePoint(new Point(ExportBtn.ActualWidth,0),TopLine).X<=TopLine.ActualWidth+1,"Export "+width);
            Check(Shortcuts.TranslatePoint(new Point(),TopLine).X>=Brand.ActualWidth,"Logo "+width);
            Check(ProjectName.ActualWidth>22,"Projektname "+width+" "+ProjectName.ActualWidth);
            int i=0;
            foreach(var button in Shortcuts.Children.OfType<Button>()){
                ++i;
                Check(button.ToolTip is ToolTip&&button.IsVisible&&button.ActualWidth>60&&button.Tag as string=="F"+i,"Taste "+i);
            }
            Check(i==3,"Drei Tasten");
        }
        Width=w;BitrateBtn.Content=value;await Task.Delay(140);UpdateLayout();Shot(TopLine,"Kopfzeile");
        Dialog<ExportGuide>(()=>Send(Key.F1),ui=>{
            Check(ui.Modes.IsChecked==true,"Exporthilfe");ui.KeyMap.IsChecked=true;ui.UpdateLayout();
            Check(ui.KeyRows.IsVisible&&!ui.Use.IsVisible,"Taste Hilfe");Shot(ui,"Tastenbelegung");
            ui.Width=580;ui.Height=460;ui.UpdateLayout();Check(ui.Scroll.ScrollableHeight>0,"Scrollen");
            ui.Modes.IsChecked=true;ui.UpdateLayout();Check(ui.Summary.IsVisible,"Rückkehr");
        });
        Dialog<ExportGuide>(()=>PressButton(HelpKey),ui=>Check(ui.KeyMap.IsVisible,"Hilfeknopf"));
        Dialog<AssistantDialog>(()=>Send(Key.F2),ui=>Check(ui.Prompt.IsVisible,"F2"));
        Send(Key.F3);Check(Status.Text.Contains("Ton"),"Hinweis bei fehlendem Ton");
        var m=await Engine.Probe(SampleFiles[0]);
        SetProject(new([new(m with{Audio=true},0,3)]),null);
        Dialog<SpeechDialog>(()=>Send(Key.F3),ui=>Check(ui.Start.IsVisible,"F3"));
        Dialog<SpeechDialog>(()=>PressButton(SpeechKey),ui=>Check(ui.Start.IsVisible,"Untertitelknopf"));
        SetProject(project,null);SwitchPage(0);
        File.WriteAllText("Tastentest.txt","F1, F2, F3, Hilfeknopf, fehlender Ton, Untertitelknopf, 1080/1260/1510, schmale Hilfe OK");
    }
}
