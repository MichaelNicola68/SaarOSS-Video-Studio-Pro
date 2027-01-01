// SaarOSS.de – Michael Nicola · GPL-3.0
using System;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Drawing;

internal static class Einrichtung {
    const string Paket="1A86F2C8B51B4990AE9A0B0F8BD4F345F5C79389D293AC3FDA128A58EC507B16";
    const string FF="3AB4A9C404504EBFF6662D6A48661DB952F88EE7FB7D5949A711CAD7A763B2CF";
    const string Probe="FF181A5B52664AAE7A9F673C3A718440706B33511E8A3E38064FF4F21F1A7BED";
    static bool Valid(string path,string expected){
        if(!File.Exists(path))return false;
        using(var file=File.OpenRead(path))
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")==expected;
    }
    static bool Pair(string dir){
        return Valid(Path.Combine(dir,"ffmpeg.exe"),FF)&&Valid(Path.Combine(dir,"ffprobe.exe"),Probe);
    }
    static void CopyTools(string selected,string destination){
        selected=Path.GetFullPath(selected);
        if(new Uri(selected).IsUnc || new DriveInfo(Path.GetPathRoot(selected)).DriveType==DriveType.Network)
            throw new IOException("Bitte eine lokale Datei wählen.");
        if(Pair(destination))return;
        if(Directory.Exists(destination))throw new IOException("Das Ziel ist belegt. Bitte zuerst den vorhandenen Ordner sichern und prüfen. Es wurde nichts ersetzt.");
        string root=Path.GetDirectoryName(destination);
        Directory.CreateDirectory(root);
        string temp=Path.Combine(root,"Test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try{
            string from=Path.GetDirectoryName(selected);
            if(selected.EndsWith(".7z",StringComparison.OrdinalIgnoreCase)){
                // Keep the file locked between the digest check and extraction.
                using(var guard=File.OpenRead(selected)){
                    if(!Valid(selected,Paket))throw new IOException("Das Archiv stimmt nicht mit der geprüften Version FFmpeg 9.1 Full von Gyan überein.");
                    var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"tar.exe"),
                        "-xf \""+selected+"\" ffmpeg-9.1-full_build/bin/ffmpeg.exe ffmpeg-9.1-full_build/bin/ffprobe.exe"){
                        WorkingDirectory=temp,CreateNoWindow=true,UseShellExecute=false};
                    using(var task=Process.Start(info)){
                        task.WaitForExit();
                        if(task.ExitCode!=0)throw new IOException("Archiv konnte nicht entpackt werden. Bitte selbst entpacken und ffmpeg.exe im Unterordner bin auswählen.");
                    }
                }
                from=Path.Combine(temp,"ffmpeg-9.1-full_build","bin");
            }else if(!Path.GetFileName(selected).Equals("ffmpeg.exe",StringComparison.OrdinalIgnoreCase)){
                throw new IOException("Bitte das 7z-Archiv oder die Datei ffmpeg.exe wählen.");
            }
            var stage=Path.Combine(temp,"Paar");
            Directory.CreateDirectory(stage);
            foreach(string name in new[]{"ffmpeg.exe","ffprobe.exe"})File.Copy(Path.Combine(from,name),Path.Combine(stage,name),false);
            if(!Pair(stage))throw new IOException("Die beiden SHA-256-Werte passen nicht zu FFmpeg 9.1 Full. Bitte die Herkunft der Programme prüfen.");
            Directory.Move(stage,destination);
        }finally{
            // Only remove this invocation's fresh, private staging area.
            if(Path.GetDirectoryName(temp)==root&&Directory.Exists(temp))Directory.Delete(temp,true);
        }
    }

    [STAThread] static int Main(string[] args){
        if(args.Length==2&&args[0]=="--selbsttest"){
            string sandbox=Path.Combine(Path.GetTempPath(),"SaarOSS-Test-"+Guid.NewGuid().ToString("N"));
            try{
                Directory.CreateDirectory(sandbox);
                var target=Path.Combine(sandbox,"Gyan-9.1");
                var wrong=Path.Combine(sandbox,"falsch.7z");
                File.WriteAllText(wrong,"Test");
                try{CopyTools(wrong,target);return 3;}catch(IOException){}
                if(Directory.Exists(target))return 4;
                CopyTools(args[1],target);
                if(!Pair(target))return 5;
                var first=File.GetLastWriteTimeUtc(Path.Combine(target,"ffmpeg.exe"));
                CopyTools(args[1],target);
                if(first!=File.GetLastWriteTimeUtc(Path.Combine(target,"ffmpeg.exe")))return 6;
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e.Message);return 2;}
            finally{if(Directory.Exists(sandbox))Directory.Delete(sandbox,true);}
        }
        Application.EnableVisualStyles();
        string dest=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SaarOSS","VideoTools","Gyan-9.1");
        const string title="SaarOSS · Videowerkzeuge für die Community Edition";
        try{
            if(Pair(dest)){MessageBox.Show("FFmpeg und FFprobe sind bereits eingerichtet. Beide Prüfsummen stimmen.",title);return 0;}
            if(MessageBox.Show("Schließe beide SaarOSS-Videoprogramme. Wähle das lokale Gyan-Archiv für FFmpeg 9.1 Full oder die entpackte ffmpeg.exe mit ffprobe.exe im selben Ordner.\n\nDie Einrichtung prüft beide Programme und legt sie für dein Windows-Konto ab.\n\n"+dest+"\n\nKeine Downloads. Die Originaldateien bleiben erhalten. Jetzt auswählen?",title,MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes)return 1;
            using(var pick=new OpenFileDialog{Title=title,Filter="FFmpeg 9.1 Full|*.7z;ffmpeg.exe",CheckFileExists=true}){
                if(pick.ShowDialog()!=DialogResult.OK)return 1;
                Cursor.Current=Cursors.WaitCursor;
                CopyTools(pick.FileName,dest);
                Cursor.Current=Cursors.Default;
            }
            MessageBox.Show("Beide SHA-256-Prüfungen waren erfolgreich. Starte jetzt die Community Edition.",title);
            return 0;
        }catch(Exception e){MessageBox.Show(e.Message,title,MessageBoxButtons.OK,MessageBoxIcon.Error);return 2;}
    }
}
