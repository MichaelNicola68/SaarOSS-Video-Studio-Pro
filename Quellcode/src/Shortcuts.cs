using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Text.RegularExpressions;
namespace Studio;

public partial class Editor
{
    static string[] Defaults()=>["F1","F2","F3","F11","K","Leertaste","I","O","S","Entf","Strg+Z","Strg+Y","Strg+S","Strg+O","Strg+C","Strg+V","Strg+Umschalt+V","Strg+A","Strg+D","F4","F5","F6","F7"];
    static readonly string[] actions=["Hilfe","KI-Assistent","Auto-Untertitel","Vollbild","Keyframe","Wiedergabe / Pause","Anfang setzen","Ende setzen","Teilen","Entfernen","Rückgängig","Wiederholen","Speichern","Öffnen","Auswahl kopieren","Einfügen","Einstellungen übertragen","Alle V1-Clips auswählen","Auswahl duplizieren","Auswahlrahmen","Mausvorschau","Arbeitsbereiche","Produktion"];
    static bool ValidKeys(string[]? keys)=>keys!=null&&keys.Length==actions.Length&&keys.Distinct().Count()==keys.Length&&keys.All(k=>k!=null&&k.Length<24&&Regex.IsMatch(k,@"\A(Strg\+)?(Umschalt\+)?(F[1-9]|F1[0-2]|[A-Z]|[0-9]|Leertaste|Entf)\z"));
    static string Chord(KeyEventArgs e){
        var mods=Keyboard.Modifiers;var key=e.Key;
        if((mods&(ModifierKeys.Windows|ModifierKeys.Alt))!=0)return "";
        var basic=key switch{
            Key.Delete=>"Entf",Key.Space=>"Leertaste",>=Key.D0 and <=Key.D9=>((int)key-(int)Key.D0).ToString(),
            >=Key.F1 and <=Key.F12 or >=Key.A and <=Key.Z=>key.ToString(),_=>""
        };
        return basic==""?"":(mods.HasFlag(ModifierKeys.Control)?"Strg+":"")+(mods.HasFlag(ModifierKeys.Shift)?"Umschalt+":"")+basic;
    }
    int Bound(KeyEventArgs e)=>Array.IndexOf(prefs.Keys,Chord(e));
    internal string KeyName(string original){
        int n=Array.IndexOf(Defaults(),original.Replace(" + ","+"));
        return n<0?original:prefs.Keys[n];
    }
    internal string KeyText(string text)=>Regex.Replace(text,@"(?<![\p{L}\d])(?:F11|F[123]|Strg\+[SOYZ]|Leertaste|Entf|[KSIO])(?![\p{L}\d])",m=>KeyName(m.Value));
    void ShowKeys(){
        var k=prefs.Keys;
        HelpKey.Tag=k[0];AssistBtn.Tag=k[1];SpeechKey.Tag=k[2];
        Transcribe.Content="Automatische Untertitel   "+k[2];GuideBtn.Content="Export erklärt   ·   "+k[0];
        InBtn.Content="Anfang  ["+k[6]+"]";OutBtn.Content="Ende  ["+k[7]+"]";
        foreach(var b in new[]{HelpKey,AssistBtn,SpeechKey}){
            b.MaxWidth=b==HelpKey?110:b==AssistBtn?146:180;
        }
        foreach(var b in new[]{Transcribe,GuideBtn,InBtn,OutBtn,SetKey}){
            b.ContentTemplate=FindResource("KeyLabel") as DataTemplate;
        }
    }
    internal void Customize(Window owner){
        var keys=prefs.Keys.ToArray();
        var dialog=new Window{Owner=owner,Title="Tasten anpassen",Width=605,Height=Math.Min(758,SystemParameters.WorkArea.Height-20),MinWidth=420,MinHeight=420,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Background=ColorOf("#111723"),Foreground=ColorOf("#EBF1FC")};
        dialog.Resources[typeof(Button)]=FindResource(typeof(Button));
        dialog.SourceInitialized+=(_,_)=>DarkTitle(dialog);
        var body=new DockPanel{Margin=new Thickness(19)};
        dialog.Content=body;
        var note=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,0,4,10),Foreground=ColorOf("#85E9DA"),MinHeight=42};
        const string help="Funktion anklicken, dann A–Z, 0–9, F1–F12, Leertaste oder Entf drücken. Strg und Umschalt sind möglich. Esc bricht die Eingabe ab.";
        note.Text=help;DockPanel.SetDock(note,Dock.Top);body.Children.Add(note);
        var bottom=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
        DockPanel.SetDock(bottom,Dock.Bottom);body.Children.Add(bottom);
        var rows=new StackPanel();body.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        int pending=-1;
        List<Button> choices=[];
        void RefreshKeys(){for(int i=0;i<keys.Length;i++)choices[i].Content=i==pending?"Jetzt drücken …":keys[i];}
        for(int i=0;i<keys.Length;i++){
            int n=i;
            var row=new DockPanel{Margin=new Thickness(3,2,4,2)};
            var b=new Button{Width=201,Foreground=ColorOf("#78E5D2"),Content=keys[n]};
            Help(b,"Neue Tastenkombination für „"+actions[n]+"“ eingeben.");
            b.Click+=(_,_)=>{pending=n;note.Text=actions[n]+"   ·   Neue Taste drücken oder mit Esc abbrechen.";RefreshKeys();};
            DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);choices.Add(b);
            row.Children.Add(new TextBlock{Text=actions[n],VerticalAlignment=VerticalAlignment.Center,Foreground=dialog.Foreground});
            rows.Children.Add(row);
        }
        dialog.PreviewKeyDown+=(_,e)=>{
            if(pending<0){if(e.Key==Key.Escape)dialog.Close();return;}
            e.Handled=true;
            if(e.Key==Key.Escape){note.Text=help;pending=-1;RefreshKeys();return;}
            if(e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift)return;
            string key=Chord(e);
            if(key==""){note.Text=help;return;}
            if(key=="Strg+Umschalt+F"+Setup25.SaveKey||key=="Strg+Umschalt+F"+Setup25.StopKey){note.Text="Diese Taste ist für Instant Replay reserviert.";return;}
            int taken=Array.IndexOf(keys,key);
            if(taken>=0&&taken!=pending){note.Text=key+" ist bereits für „"+actions[taken]+"“ vergeben. Andere Taste wählen oder Esc drücken.";return;}
            keys[pending]=key;pending=-1;note.Text=help;RefreshKeys();
        };
        void Add(string name,string hint,Action run){
            var b=new Button{Content=name};Help(b,hint);b.Click+=(_,_)=>run();bottom.Children.Add(b);
        }
        Add("Standard","Alle Belegungen in diesem Entwurf zurücksetzen.",()=>{keys=Defaults();pending=-1;RefreshKeys();note.Text=help;});
        Add("Abbrechen","Fenster ohne Änderungen schließen.",dialog.Close);
        Add("Speichern","Tasten für dieses Windows-Konto speichern.",()=>{
            if(pending>=0){note.Text="Zuerst eine Taste wählen oder die Eingabe mit Esc abbrechen.";return;}
            if(ValidKeys(keys)&&SavePrefs(prefs with{Keys=keys})){ShowKeys();SyncCamera();SwitchPage(page);dialog.DialogResult=true;}
        });
        dialog.ShowDialog();
    }
}
