using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
namespace Studio;

public partial class PhonePair:Window{
    readonly int slot;
    CancellationTokenSource? wait;
    internal PhoneLink? Result;
    internal PhonePair(CaptureDesk owner,Editor editor,int free){
        Owner=owner;slot=free;InitializeComponent();
        Height=Math.Min(Height,SystemParameters.WorkArea.Height-20);
        foreach(var type in new[]{typeof(Button),typeof(ComboBox),typeof(ComboBoxItem),typeof(ScrollBar)})Resources[type]=editor.FindResource(type);
        editor.GuideTips(this);SourceInitialized+=(_,_)=>Editor.DarkTitle(this);
        Closed+=(_,_)=>wait?.Cancel();Refresh(this,new());
    }
    void Refresh(object sender,RoutedEventArgs e){
        try{
            Adapter.ItemsSource=PhoneNetwork.List();
            Adapter.SelectedIndex=Adapter.Items.Count==0?-1:0;Invite.IsEnabled=Adapter.Items.Count>0;
            Status.Text=Invite.IsEnabled?$"Handy {slot}   ·   Noch keine Kopplung aktiv.":"Kein privater Adapter. USB-Tethering oder WLAN prüfen.";
        }catch(Exception ex){Invite.IsEnabled=false;Status.Text=ex.Message;}
    }
    async void Start(object sender,RoutedEventArgs e){
        if(wait!=null){wait.Cancel();return;}
        if(Adapter.SelectedItem is not PhoneNetwork net)return;
        wait=new();var ct=wait.Token;
        Adapter.IsEnabled=Reload.IsEnabled=Invite.IsEnabled=false;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        try{
            Status.Text="Kopplung wird vorbereitet …";
            using var invite=await Task.Run(()=>new PhoneInvite(net,slot),ct);
            ct.ThrowIfCancellationRequested();
            Host.Text=net.Address.ToString();Pin.Text=string.Join(" ",invite.Pin.Chunk(4).Select(s=>new string(s)));
            Code.Text=invite.Code.ToString(CultureInfo.InvariantCulture);
            Invite.Content="Kopplung abbrechen";Invite.IsEnabled=true;
            var left=180;
            void ShowTime()=>Status.Text=$"Handy {slot}   ·   Noch {left/60:00}:{left%60:00}   ·   TCP {invite.Port}";
            ShowTime();timer.Tick+=(_,_)=>{left=Math.Max(0,left-1);ShowTime();};timer.Start();
            var link=await invite.Accept(ct);
            if(ct.IsCancellationRequested||!IsVisible){link.Dispose();return;}
            Result=link;DialogResult=true;
        }catch(OperationCanceledException){Status.Text=ct.IsCancellationRequested?"Abgebrochen.":"Zeit abgelaufen. Bitte erneut starten.";}
        catch(Exception ex){Status.Text="Kopplung fehlgeschlagen. "+ex.Message;}
        finally{
            timer.Stop();wait.Dispose();wait=null;
            Code.Text=Host.Text=Pin.Text="–";Invite.Content="Kopplung starten";Adapter.IsEnabled=Reload.IsEnabled=Invite.IsEnabled=true;
        }
    }
}

public partial class CaptureDesk{
    readonly List<PhoneLink> phones=[];
    readonly Dictionary<PhoneLink,(CheckBox Use,CheckBox Rotate)> picks=[];
    void RemovePhone(PhoneLink phone){
        if(!phones.Remove(phone))return;
        phone.Dispose();picks.Remove(phone);UpdatePhones();RefreshSettings();
    }
    void UpdatePhones(){
        PhoneList.Children.Clear();Pair.IsEnabled=phones.Count<2;
        foreach(var phone in phones){
            var row=new StackPanel{Margin=new Thickness(0,7,0,3)};
            if(!picks.TryGetValue(phone,out var item)){
                var use=new CheckBox{IsChecked=true,Content=phone.Name};
                use.Click+=(_,_)=>RefreshSettings();
                var turn=new CheckBox{Content="180° drehen",FontSize=12};
                editor.GuideTip(use,"Als eigene Bildquelle verwenden. StudioCam überträgt keinen Ton.");
                editor.GuideTip(turn,"Bei umgedrehter Kamera das Bild für Vorschau und Aufnahme drehen.");
                item=picks[phone]=(use,turn);
            }
            if(item.Use.Parent is Panel old){old.Children.Remove(item.Use);}
            if(item.Rotate.Parent is Panel oldTurn)oldTurn.Children.Remove(item.Rotate);
            row.Children.Add(item.Use);
            var sub=new DockPanel{Margin=new Thickness(0,2,0,2)};
            var drop=new Button{Content="Trennen",Padding=new Thickness(9,4,9,4),FontSize=12};
            drop.Click+=(_,_)=>RemovePhone(phone);
            editor.GuideTip(drop,"Verbindung beenden und die Kamera auf dem Handy schließen.");
            DockPanel.SetDock(drop,Dock.Right);sub.Children.Add(drop);sub.Children.Add(item.Rotate);
            row.Children.Add(sub);PhoneList.Children.Add(row);
        }
        Pair.Content=phones.Count==0?"+   Handy verbinden":phones.Count==1?"+   Zweites Handy verbinden":"Beide Handys verbunden";
    }
    void PairClick(object sender,RoutedEventArgs args){
        if(phase!=Phase.Ready||phones.Count>=2)return;
        var dlg=new PhonePair(this,editor,phones.Any(x=>x.Slot==1)?2:1);
        if(dlg.ShowDialog()==true&&dlg.Result is {} link)AttachPhone(link);
    }
    internal void AttachPhone(PhoneLink link){
        phones.Add(link);
        void Disconnected(){
            if(!phones.Contains(link)||!IsVisible)return;
            RemovePhone(link);
            if(phase==Phase.Ready)Info($"Handy {link.Slot} getrennt. Bei Bedarf neu koppeln.",true);
        }
        link.Disconnected+=()=>Dispatcher.InvokeAsync(Disconnected);
        if(!link.Connected){Disconnected();return;}
        UpdatePhones();RefreshSettings();Info(link.Name+" verbunden. Jetzt die Vorschau starten.");
    }
    CaptureSource[] SelectedPhones()=>phones.Where(p=>picks[p].Use.IsChecked==true)
        .Select(p=>new CaptureSource("Handy",p.Name,Phone:p,Rotate:picks[p].Rotate.IsChecked==true)).ToArray();
}
