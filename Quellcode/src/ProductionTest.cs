using System.Windows;
using NAudio.Wave;
using System.Windows.Controls;
using static System.Math;
namespace Studio;
public partial class Editor {
    async Task Test19(){
        File.WriteAllText("Produktionstest.txt","");
        void Pass(bool ok,string s){if(!ok)throw new IOException(s);File.AppendAllText("Produktionstest.txt",s+" OK\n");}
        var m=await Engine.Probe(SampleFiles[0]);var n=await Engine.Probe(SampleFiles[1]);
        var file=Temp(".wav");
        using(var target=new WaveFileWriter(file,new WaveFormat(8000,16,1))){
            for(int i=0;i<80000;i++)target.WriteSample(i%4000<64?(i%2==0?.45f:-.45f):0);
        }
        var audio=await Engine.AudioSource(file,default);var rhythm=await Rhythm19(audio,0,0,10,default);
        Pass(Abs(rhythm.bpm-120)<2&&rhythm.beats.Length>=18,"Impulsabstand 500 ms   "+rhythm.bpm);
        var l=new Layer("Audio",file,0,10,Input:audio,Alias:"Impulstest");
        var p=new Project([new(m,0,5),new(n,0,5)],1,Layers:[l,ArtStudio.Create(33,2,2) with{Value="{Titel} · {Folge}"}],Captions:[new(1,2,"Erste Zeile"),new(6,7,"Zweite Zeile")],Notes:[new(0,"Start",1),new(6,"Kapitel",2)]);
        SetProject(p,null);
        var dlg=new Production19(this,p,1.2,0,0,cache);
        dlg.Show();
        for(int i=0;i<11;i++){dlg.Switch(i);dlg.UpdateLayout();Pass(dlg.body.Children.Count>0,"Bereich "+i);}
        dlg.scan=await Analyze19(p,_=>{},default);Pass(dlg.scan.Hits.Count>0,"Bild- und Mixprüfung");
        dlg.Switch(0);dlg.UpdateLayout();Picture18(dlg,"Produktion.png");dlg.Switch(6);dlg.UpdateLayout();
        static IEnumerable<T> Nodes<T>(DependencyObject root) where T:DependencyObject{
            if(root is T item)yield return item;
            foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
                foreach(var sub in Nodes<T>(child))yield return sub;
        }
        async Task Hit(string label){
            dlg.UpdateLayout();
            PressButton(Nodes<Button>(dlg.body).First(b=>b.Content as string==label));
            for(int i=0;i<600&&!dlg.body.IsEnabled;i++)await Task.Delay(50);
            dlg.UpdateLayout();Pass(dlg.body.IsEnabled,"Schaltfläche "+label);
        }
        var lab=Nodes<ListBox>(dlg.body).Single();
        lab.SelectedItems.Add(lab.Items[5]);lab.SelectedItems.Add(lab.Items[6]);
        await Hit("Vorschau");Pass(Nodes<Image>(dlg.body).Any(x=>x.Source!=null),"Effektvorschau");
        Picture18(dlg,"Labor.png");await Hit("Neu speichern");lab.UnselectAll();await Hit("Mischung laden");Pass(lab.SelectedItems.Count==2,"Effektmischung laden");
        dlg.Switch(7);Nodes<TextBox>(dlg.body).First().Text="Die Reise ins Nordlicht";await Hit("Zeitzeiger");
        Pass(Nodes<Image>(dlg.body).Any(x=>x.Source!=null),"Titelbild im Dialog");Picture18(dlg,"YouTube.png");
        dlg.Switch(5);await Hit("Vergleich laden");Pass(Nodes<Image>(dlg.body).Count(x=>x.Source!=null)==2,"Bildvergleich");
        dlg.Switch(1);await Hit("Vorschlag erstellen");Pass(Nodes<ListBox>(dlg.body).Single().SelectedItems.Count>0,"Vorschlagsliste");
        var aligned=Edit19.Align(p with{Clips=[new(m,0,3.2),new(n,1,4)]},[3.0]);
        Pass(Abs(aligned.Clips[0].End-3)<.001&&Abs(aligned.Clips[1].Start-.8)<.001,"Bestehende Schnitte am Takt");
        
        var cut=Edit19.Cut(p,[new(1,2)],true);
        Pass(Engine.Length(cut)==9&&cut.Subs.Length==1&&cut.Subs[0].From==5&&cut.Notes![1].At==5&&cut.Lanes[1].Offset==2,"Textschnitt über Ton, Text und Marken");
        var h=Edit19.Cut(p,[new(1,3),new(6,9)],false);Pass(Engine.Length(h)==5,"Highlights");
        var beat=Edit19.Beats(p,rhythm.beats,4,true);Pass(beat.Clips.Length>2&&Abs(Engine.Length(beat)-10)<.001,"Taktblenden");
        var template=Vault19.Fill(p,new(),"Programm","42","SaarOSS");
        Pass(template.Lanes[1].Value=="Programm · 42"&&Vault19.Compare(p,template).Contains("Zusatzspur 2"),"Vorlagen und Vergleich");
        var cover=Production19.Cover(await dlg.Frame(2,1280,default),"Aufbruch ins Nordlicht","SaarOSS.de",false,0);
        Production19.Jpg(cover,Temp(".jpg"));Pass(cover.PixelWidth==1280&&Production19.Chapters(p).Contains("00:06"),"Titelbild und Kapitel");
        var dir=await Vault19.Archive(template,cache,[2,6],_=>{},default);
        Directory.Move(dir,dir+"-neu");dir+="-neu";
        var restored=await Vault19.Restore(Path.Combine(dir,"Auftrag-6.svs"),default);
        Pass(restored.Format==6&&Vault19.Paths(restored).All(s=>s.StartsWith(dir)),"Paket versetzt und neu verbunden");
        File.AppendAllText(Path.Combine(dir,"Archiv.svs")," ");
        bool rejected=false;try{await Vault19.Restore(Path.Combine(dir,"Archiv.svs"),default);}catch(IOException){rejected=true;}
        Pass(rejected,"Defekte Sicherung zurückgewiesen");
        var speakers=Speaker19.Installed();
        foreach(var voice in speakers){
            var wav=await voice.Synthesize([new(0,3,"Guten Tag und herzlich willkommen.")],cache,0,1,false,_=>{},default);
            var levels=await SoundRoom.Envelope(wav,default);Pass(wav.Duration>.3&&levels.Max()>.01,voice.Name);
        }
        if(speakers.Length>0){
            var dub=await speakers[0].Synthesize([new(.4,2.4,"Willkommen!"),new(3,5,"Guten Morgen!")],cache,0,0,true,_=>{},default);
            Pass(Abs(dub.Duration-5)<.01,"Synchronzeiten");
            var speech=new Project([new(dub,0,5)]);
            var en=await Listen(speech,-1,0,(_,_)=>{},default,true);
            Pass(en.Lines.Length>0,"Whisper Englisch   "+string.Join(" ",en.Lines.Select(s=>s.Text)));
        }
        var sample=Edit19.Channel(new([new(m,0,2.2)],1),"Polarlicht","SaarOSS.de");
        sample=Edit19.Add(sample,ArtStudio.Create(6,0,1),ArtStudio.Create(12,0,1),l with{Duration=2.2});
        var folder=Vault19.Folder(cache,"Formate");
        await Production19.Export19(sample,[1,4],folder,_=>{},default);
        var first=await Engine.Probe(Path.Combine(folder,"Film-1.mp4"));var second=await Engine.Probe(Path.Combine(folder,"Film-4.mp4"));
        Pass(first.Width==1280&&second.Width==1080&&second.Height==1080&&first.Audio,"Effektmix, Intro, Outro und zwei MP4-Formate");
        dlg.Close();
        var pre=new Production19(this,p,0,0,-1,cache,true);pre.Show();
        for(int i=0;i<500&&!pre.body.IsEnabled;i++)await Task.Delay(50);
        pre.UpdateLayout();PressButton(Nodes<Button>(pre.body).First(x=>x.Content as string=="Export fortsetzen"));
        Pass(pre.ContinueExport&&pre.scan!=null,"Optionale Prüfung beim Export");
        foreach(var folder19 in new[]{dir,folder,Path.Combine(cache,"Effektmischungen")}){
            if(!Path.GetFullPath(folder19).StartsWith(Path.GetFullPath(cache)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Testverzeichnis prüfen");
            foreach(var path in Directory.GetFiles(folder19,"*",SearchOption.AllDirectories))Engine.Clean(path);
            foreach(var path in Directory.GetDirectories(folder19))Directory.Delete(path);
            Directory.Delete(folder19);
        }
    }
}
