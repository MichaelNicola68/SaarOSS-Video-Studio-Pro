using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Studio;
public partial class Editor {
    // Prepare the offline examples once from the bundled sample movies.
    async Task Sheets29(Source a,Source b){
        var folder=Path.Combine(Environment.CurrentDirectory,"Details29");
        Directory.CreateDirectory(folder);
        for(int i=0;i<Engine.Transitions.Length;i++){
            string file=Path.Combine(folder,$"Detail29-{i:00}.jpg");
            if(File.Exists(file))continue;
            var p=new Project([new(a,0,4),new(b,0,4,Transition:i,Fade:1.6)],1);
            var frames=await Frames29(p,1,p.Clips[1],default,512);
            int w=frames[0].PixelWidth,h=frames[0].PixelHeight;
            if(w!=512||h!=288)throw new IOException("Format der Blendenbilder");
            var v=new DrawingVisual();
            using(var dc=v.RenderOpen()){
                for(int n=0;n<24;n++){
                    int frame=i==0?1+n*27/23:14+(int)Math.Round(n*50d/23);
                    dc.DrawImage(frames[frame],new(n%6*w,n/6*h,w,h));
                }
            }
            var sheet=new RenderTargetBitmap(6*w,4*h,96,96,PixelFormats.Pbgra32);
            sheet.Render(v);
            var encoder=new JpegBitmapEncoder{QualityLevel=92};
            encoder.Frames.Add(BitmapFrame.Create(sheet));
            using(var stream=File.Open(file+".tmp",FileMode.CreateNew,FileAccess.Write))encoder.Save(stream);
            File.Move(file+".tmp",file);
            File.AppendAllText("Test29.txt",i+"   "+Engine.Transitions[i]+" OK\n");
        }
    }
}
