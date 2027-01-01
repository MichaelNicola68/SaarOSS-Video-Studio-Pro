using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static System.Math;
namespace Studio;
public partial class Editor {
    // Learn a local foreground/background classifier from brush samples and edge pixels.
    static byte[] Matte21(byte[] image,int w,int h,List<(int x,int y,bool keep)> points){
        double[] a=new double[4913],b=new double[4913];
        void Vote(int x,int y,bool fg,double weight){
            int k=4*(x+y*w);double r=image[k+2]/15.9375,g=image[k+1]/15.9375,z=image[k]/15.9375;
            for(int i=Max(0,(int)r-3);i<=Min(16,(int)r+3);i++)
            for(int j=Max(0,(int)g-3);j<=Min(16,(int)g+3);j++)
            for(int m=Max(0,(int)z-3);m<=Min(16,(int)z+3);m++)
                (fg?a:b)[i+17*j+289*m]+=weight*Exp(-.48*((r-i)*(r-i)+(g-j)*(g-j)+(z-m)*(z-m)));
        }
        for(int x=0;x<w;x+=4){Vote(x,0,false,.025);Vote(x,h-1,false,.025);}
        for(int y=0;y<h;y+=4){Vote(0,y,false,.025);Vote(w-1,y,false,.025);}
        foreach(var p in points)for(int j=Max(0,p.y-4);j<Min(h,p.y+5);j++)for(int i=Max(0,p.x-4);i<Min(w,p.x+5);i++)Vote(i,j,p.keep,1);
        byte[] cube=new byte[14739];
        for(int i=0;i<4913;i++)cube[3*i]=cube[3*i+1]=cube[3*i+2]=(byte)Clamp((int)Round(255*a[i]/(a[i]+b[i]+.018)),0,255);
        return cube;
    }
    static byte[] Transparent21(byte[] src,byte[] mask){
        var mat=(Grade21.Flat() with{Cube=mask}).Proof(src);var pixels=(byte[])src.Clone();
        for(int i=0;i<src.Length;i+=4)pixels[i+3]=mat[i];return pixels;
    }
    // Fit a regularized detail coefficient from simulated low-resolution examples.
    static double Learn21(byte[] pixels,int w,int h){
        double L(int x,int y){int i=4*(x+w*y);return (pixels[i]+2*pixels[i+1]+pixels[i+2])/4d;}
        double Soft(int x,int y)=>(4*L(x,y)+L(x+1,y)+L(x-1,y)+L(x,y+1)+L(x,y-1))/8;
        double xy=0,xx=5000;
        for(int y=2;y<h-2;y+=2)for(int x=2;x<w-2;x+=2){
            double t=Soft(x,y),d=t-(Soft(x-1,y)+Soft(x+1,y)+Soft(x,y+1)+Soft(x,y-1))*.25;
            xy+=d*(L(x,y)-t);xx+=d*d;
        }
        return Clamp(xy/xx,0,1.3);
    }
    static async Task LabMovie21(Clip c,string output,byte[]? mask,double detail,bool noise,bool enlarge,int fps,CancellationToken ct,Action<double>? progress=null){
        if(!Engine.Local(output)||File.Exists(output))throw new IOException("Bitte eine neue lokale Datei wählen.");
        string tmp=Path.Combine(Path.GetDirectoryName(output)!,".labor-"+Guid.NewGuid().ToString("N")+(mask==null?".mp4":".mov"));
        try{
            int w=c.Media.Width,h=c.Media.Height;
            if(enlarge&&(w*2>7680||h*2>4320))throw new IOException("Die doppelte Größe überschreitet 7680 × 4320.");
            var fx=$"fps={fps},format=yuv420p"+(noise?",hqdn3d=3:2:4:3":"")+(enlarge?",scale=iw*2:ih*2:flags=lanczos,unsharp=5:5:"+Engine.N(detail)+":5:5:0":"");
            List<string> args=["-nostdin","-v","error","-n","-progress","pipe:1",..Engine.Input(c)];
            if(mask==null)args.AddRange(["-vf",fx,"-c:v","h264_nvenc","-preset","p5","-cq","17","-b:v","0"]);
            else args.AddRange(["-filter_complex","[0:v]"+fx+",format=rgb24,split[fg][bg];[bg]"+Grade21.LutFile(mask)+",format=gray[mask];[fg][mask]alphamerge,format=argb[result]","-map","[result]","-map","0:a:0?","-c:v","qtrle"]);
            args.AddRange(["-c:a","aac","-b:a","192k",tmp]);
            await Engine.Run("ffmpeg",args,ct,progress);ct.ThrowIfCancellationRequested();File.Move(tmp,output,false);
        }finally{Engine.Clean(tmp);}
    }
    async void Lab21(){
        if(Current is not Clip c)return;
        Pause();ReturnToEdit();
        await Work("Quellbild vorbereiten …",async ct=>{
            var img=await Tracking.Still(c,CursorTime,920,true,ct);int sw=img.PixelWidth,sh=img.PixelHeight;
            var raw=Raw21(img);var points=new List<(int x,int y,bool keep)>();byte[]? mask=null;byte[]? alpha=null;
            var root=Sheet20("Bildlabor   /   lokaler Farbschlüssel");
            var w=Modal20("Bildlabor",root,(int)Min(1010,SystemParameters.WorkArea.Width-40));
            root.Children.Add(Text20("Linksklick behält eine Farbe, Rechtsklick entfernt sie. Die Bildränder liefern Hintergrundproben. Bei ähnlichen Farben im Motiv und Hintergrund können Teile verschwinden."));
            var pic=new Image{Source=img,Width=sw,Height=sh,Cursor=Cursors.Cross,ToolTip="Helle Bereiche bleiben sichtbar. Ein Rechtsklick markiert eine Hintergrundfarbe."};
            root.Children.Add(new Viewbox{Height=Min(400,SystemParameters.WorkArea.Height*.42),Child=new Border{Child=pic,Background=ColorOf("#423D57")}});
            var status=Text20("Unbearbeitete Quelle   ·   "+c.Media.Width+" × "+c.Media.Height,13,"#7BF4D7");root.Children.Add(status);
            void Show(){
                mask=points.Any(x=>x.keep)?Matte21(raw,sw,sh,points):null;
                alpha=mask==null?null:Transparent21(raw,mask);pic.Source=alpha==null?img:Pixels21(sw,sh,alpha);
                status.Text=points.Count+" Farbproben   ·   Transparente Bereiche erscheinen violett.";
            }
            pic.MouseDown+=(_,e)=>{var p=e.GetPosition(pic);if(points.Count<100)points.Add(((int)p.X,(int)p.Y,e.ChangedButton==MouseButton.Left));Show();e.Handled=true;};
            var row=new WrapPanel();root.Children.Add(row);
            string? path=null;
            void Output(string suffix,string filter,bool matte){
                if(matte&&mask==null){status.Text="Zuerst mit links eine Motivfarbe wählen.";return;}
                var s=new SaveFileDialog{InitialDirectory=Options25.StartPath(Setup25.Export),FileName=NameOf(c.Media)+"-Labor"+suffix,Filter=filter};
                if(s.ShowDialog(w)!=true)return;
                if(File.Exists(s.FileName)||!Engine.Local(s.FileName)){status.Text="Neuen lokalen Dateinamen wählen.";return;}
                path=s.FileName;w.DialogResult=true;
            }
            void Add(string name,string help,Action action){var btn=Action20(name,help);btn.Click+=(_,_)=>action();row.Children.Add(btn);}
            Add("Letzte Probe zurück","Zuletzt gewählte Farbe entfernen.",()=>{if(points.Count>0)points.RemoveAt(points.Count-1);Show();});
            Add("PNG freigestellt","Standbild in Laborauflösung mit Transparenz speichern.",()=>Output(".png","Standbild|*.png",true));
            Add("MOV mit Alpha","Transparenter Film in Originalauflösung. Große Datei, statisches Farbmodell.",()=>Output(".mov","QuickTime Alpha|*.mov",true));
            var clean=new CheckBox{Content="Bildrauschen räumlich und zeitlich reduzieren",Foreground=Brushes.White,IsChecked=true,Margin=new(0,14,0,6),ToolTip="Zeitliche Glättung kann Bewegungsdetails reduzieren."};
            var up=new CheckBox{Content="Doppelte Auflösung mit angepasster Schärfe",Foreground=Brushes.White,Margin=new(0,2,0,8),ToolTip="Lanczos-Vergrößerung mit lokal aus dem Standbild geschätzter Schärfe."};
            var learned=new CheckBox{Content="Lokales Lernverfahren für Kanten verwenden",Foreground=Brushes.White,IsEnabled=false,Margin=new(12,2,0,6),ToolTip="Lernt pro Bildbereich aus verkleinerten Beispielen dieses Standbilds. Braucht mehr Rechenzeit."};
            up.Checked+=(_,_)=>learned.IsEnabled=true;up.Unchecked+=(_,_)=>learned.IsEnabled=false;
            root.Children.Add(clean);root.Children.Add(up);root.Children.Add(learned);
            root.Children.Add(Text20("MP4 bearbeitet den gewählten Quellausschnitt ohne Spuren und Freistellung. MOV enthält den Farbschlüssel. Beide verwenden den Originalton. Die Originaldatei bleibt erhalten.",13));
            row=new WrapPanel();root.Children.Add(row);
            Add("Verbesserte MP4 speichern","Neue MP4 mit Rauschminderung oder Vergrößerung exportieren.",()=>{if(clean.IsChecked!=true&&up.IsChecked!=true){status.Text="Bitte mindestens eine Verbesserung auswählen.";return;}Output(".mp4","Video|*.mp4",false);});
            if(w.ShowDialog()!=true||path==null)return;
            if(path.EndsWith(".png",StringComparison.OrdinalIgnoreCase)){
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(Pixels21(sw,sh,alpha!)));
                using var f=new FileStream(path,FileMode.CreateNew);encoder.Save(f);
            }else{
                bool mov=path.EndsWith(".mov",StringComparison.OrdinalIgnoreCase);
                if(!mov&&up.IsChecked==true&&learned.IsChecked==true){
                    bool smooth=clean.IsChecked==true;int fps=state.Fps;
                    await Task.Run(()=>Learned21(c,path,new Detail21(raw,sw,sh),smooth,fps,ct,k=>Dispatcher.InvokeAsync(()=>Note("Lokale Rekonstruktion   ·   "+Time(k/(double)fps)))),ct);
                }else await LabMovie21(c,path,mov?mask:null,Learn21(raw,sw,sh),clean.IsChecked==true,!mov&&up.IsChecked==true,state.Fps,ct,t=>Note("Bildlabor   ·   "+Time(t)+" / "+Time(c.Length)));
            }
            Note("Gespeichert   ·   "+path);
        });
    }
}
