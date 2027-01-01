using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows;
namespace Studio;

internal static class AppStart23 {
    static void Release(object? obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
    internal static string? Select(bool copilot,IEnumerable<(string Name,string Id)> apps){
        string[] families=copilot?["Microsoft.Copilot_8wekyb3d8bbwe","Microsoft.MicrosoftOfficeHub_8wekyb3d8bbwe"]:
            ["OpenAI.ChatGPT-Desktop_2p2nqsd0c76g0","OpenAI.Codex_2p2nqsd0c76g0"];
        foreach(var family in families)foreach(var a in apps){
            if(!a.Id.StartsWith(family+"!",StringComparison.OrdinalIgnoreCase))continue;
            if(copilot?(a.Name is "Copilot" or "Microsoft Copilot" or "Microsoft 365 Copilot" or "Microsoft 365 Copilot (Office)" or "M365 Copilot"):a.Name=="ChatGPT")return a.Id;
        }
        return null;
    }
    internal static List<(string Name,string Id)> Installed(){
        object? shell=null,root=null,items=null;
        List<(string,string)> result=[];
        try{
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true)!)!;
            root=((dynamic)shell).NameSpace("shell:AppsFolder");
            items=((dynamic)root).Items();
            foreach(object item in (dynamic)items){
                try{
                    string name=((dynamic)item).Name;
                    if(name!=null&&(name=="ChatGPT"||name.Contains("Copilot",StringComparison.OrdinalIgnoreCase))){
                        string? id=((dynamic)item).Path;
                        if(!string.IsNullOrEmpty(id))result.Add((name,id));
                    }
                }finally{Release(item);}
            }
        }finally{Release(items);Release(root);Release(shell);}
        return result;
    }
    internal static bool Launch(bool copilot)=>WithRegisteredApp(copilot,item=>((dynamic)item).InvokeVerb("open"));
    internal static bool WithRegisteredApp(bool copilot,Action<object> open){
        object? shell=null,root=null,item=null;
        try{
            string? id=Select(copilot,Installed());if(id==null)return false;
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true)!)!;
            root=((dynamic)shell).NameSpace("shell:AppsFolder");
            item=((dynamic)root).ParseName(id);
            if(item==null)return false;
            string name=((dynamic)item).Name,path=((dynamic)item).Path;
            if(path!=id||Select(copilot,[(name,path)])!=id)return false;
            open(item);
            return true;
        }catch(Exception){return false;}
        finally{Release(item);Release(root);Release(shell);}
    }
    internal static string Open(bool app,bool copilot,Func<bool,bool> launch,Action<string> browser){
        string name=copilot?"Copilot":"ChatGPT";
        if(app&&launch(copilot))return name+"-App angefordert. Auftrag mit Strg+V einfügen und selbst senden.";
        var url=AssistantDialog.ChatAddress(copilot);
        try{browser(url);return (app?"App nicht verfügbar. ":"")+name+" im Browser angefordert. Mit Strg+V einfügen und selbst senden.";}
        catch(Exception){return "Öffne im Browser bitte "+url;}
    }
}

public partial class Editor {
    string ChatSettings23=>Path.Combine(Home16,"Chatstart23.txt");
    internal bool AppPreferred23(){
        try{return !File.Exists(ChatSettings23)||File.ReadAllText(ChatSettings23)!="Browser";}catch{return true;}
    }
    internal void RememberApp23(bool app){
        Directory.CreateDirectory(Home16);
        string tmp=ChatSettings23+"."+Guid.NewGuid().ToString("N");File.WriteAllText(tmp,app?"App":"Browser");File.Move(tmp,ChatSettings23,true);
    }
}
public partial class AssistantDialog {
    void ChangeApp23(object sender,RoutedEventArgs args){
        try{editor.RememberApp23(PreferApp23.IsChecked==true);
            Status.Text=PreferApp23.IsChecked==true?"Windows-App bevorzugt. Falls sie fehlt, öffnet sich der Browser.":"Copilot und ChatGPT im Browser öffnen.";
        }catch(IOException){Status.Text="Die Auswahl gilt nur für dieses Fenster.";}catch(UnauthorizedAccessException){Status.Text="Die Auswahl gilt nur für dieses Fenster.";}
    }
    void OpenSite(bool copilot){
        Status.Text=AppStart23.Open(PreferApp23.IsChecked==true,copilot,AppStart23.Launch,url=>{
            using var process=Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
        });
    }
}
