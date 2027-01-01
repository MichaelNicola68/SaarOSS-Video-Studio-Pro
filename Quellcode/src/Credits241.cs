using System.Windows;
namespace Studio;

public static class Credits241 {
    public const string Maker="SaarOSS.de – Michael Nicola";
    public const string Code="Programmiert von ChatGPT (OpenAI)";
}

public partial class Editor {
    async Task TestCredits241(){
        File.WriteAllText("Test241.txt","");
        void Pass(bool ok,string name){
            if(!ok)throw new IOException(name);
            File.AppendAllText("Test241.txt",name+" OK\n");
        }
        WindowState=WindowState.Normal;Width=1460;Height=910;
        SetProject(new([]),null);Refresh();await Task.Delay(170);UpdateLayout();
        Pass(Maker241.IsVisible&&Code241.IsVisible&&Maker241.Text==Credits241.Maker&&Code241.Text==Credits241.Code,"Startbild und beide Namen");
        Snap("Start241.png");
        Width=1080;Height=730;UpdateLayout();
        Pass(Maker241.IsVisible&&Code241.IsVisible&&Welcome.ActualHeight>0,"Kleines Fenster");
        var clip=await Engine.Probe(SampleFiles[0]);
        var p=new Project([new(clip,0,3)],Format:1);
        SetProject(p,null);Refresh();UpdateLayout();
        Pass(!Welcome.IsVisible&&!Maker241.IsVisible&&!Code241.IsVisible,"Videovorschau ohne Namenszeilen");
        var help=new ExportGuide(this,p);help.Show();
        try{
            help.UpdateLayout();Picture18(help,"Hilfe241.png");
            Pass(help.Maker241.IsVisible&&help.Maker241.Text==Credits241.Maker&&help.Code241.Text==Credits241.Code,"F1 im offenen Projekt");
            help.Width=580;help.Height=460;help.KeyMap.IsChecked=true;help.UpdateLayout();
            Pass(help.Code241.IsVisible&&help.Maker241.IsVisible&&help.KeyMap.IsVisible&&help.Heading.Text=="Tastenbelegung"&&!help.Use.IsVisible,"Kleine Hilfe");
        }finally{help.Close();}
        var path=Temp(".svs");Engine.Save(p,path,false);Engine.Save(p with{Cq=16},path,true);
        var backup=await Engine.Load(path+".bak");
        Pass(backup.Cq==p.Cq&&backup.Clips.Length==1&&!File.ReadAllText(path).Contains("Michael Nicola"),"Wiederherstellung ohne Namenszusatz");
        var dest=Temp(".mp4");await Engine.Render(backup,dest,false,default);var media=await Engine.Probe(dest);
        Pass(media.Width==1280&&Math.Abs(media.Duration-3)<.1,"MP4-Testexport");
        SetProject(new([]),null);Refresh();UpdateLayout();Pass(Maker241.IsVisible,"Zurück zum Start");
    }
}
