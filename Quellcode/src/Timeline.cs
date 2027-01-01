using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Buffers.Binary;
namespace Studio;
public partial class Editor
{
    // One peak per 10 ms for normal footage. Longer sources use larger bins.
    sealed record Peaks(double Step,float[] Samples);
    readonly Dictionary<string,Peaks> waveData=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<(string,int),BitmapSource> tiles=[];

    readonly List<(Image target,Clip clip,double second)> requested=[];
    readonly List<(Grid box,Clip c,double width)> waveBoxes=[];
    CancellationTokenSource? stripJob,waveJob;
    Task stripDone=Task.CompletedTask,waveDone=Task.CompletedTask;
    static float MaxSample(byte[] pcm,int size){
        int high=0;
        for(int i=0;i+1<size;i+=2)high=Math.Max(high,Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i,2))));
        return high/32768f;
    }
    static async Task<Peaks> ReadPeaks(Source m,CancellationToken ct){
        int stride=Math.Max(1,(int)Math.Ceiling(m.Duration/7200))*80;
        var samples=new byte[stride*4];var peak=new List<float>();
        using var audio=new Pipe(["-nostdin","-v","error",..Engine.Input(new(m,0,m.Duration)),"-vn","-map","0:a:0","-ac","2","-ar","8000","-f","s16le","pipe:1"],ct);
        while(true){
            int n=await audio.Stream.ReadAtLeastAsync(samples,samples.Length,false,ct);
            if(n==0)break;
            peak.Add(MaxSample(samples,n));
        }
        await audio.Process.WaitForExitAsync(ct);
        if(audio.Process.ExitCode!=0||peak.Count==0)throw new IOException(await audio.Errors);
        return new(stride/8000d,peak.ToArray());
    }
    void StartWave(){
        waveJob?.Cancel();waveJob=new();waveDone=Analyze(waveJob.Token);
    }
    async Task Analyze(CancellationToken ct){
        foreach(var m in media.Where(m=>m.Audio&&!waveData.ContainsKey(m.Path)).ToArray()){
            try{
                var peaks=await Task.Run(()=>ReadPeaks(m,ct),ct);
                if(ct.IsCancellationRequested)return;
                waveData[m.Path]=peaks;PaintAudio();
            }catch(OperationCanceledException){return;}
            catch(Exception){if(!ct.IsCancellationRequested){waveData[m.Path]=new(1,[]);PaintAudio();}}
        }
    }
    void PaintAudio(){
        int iBox=-1;
        foreach(var (box,_,width) in waveBoxes){
            int id=++iBox;if(id>=Clips.Length)break;
            var c=Clips[id];
            box.Children.Clear();
            if(c.Detached||!c.Media.Audio||!waveData.TryGetValue(c.Media.Path,out var data)||data.Samples.Length==0){
                string txt=c.Detached?"Ton getrennt":!c.Media.Audio?"Ohne Ton":waveData.ContainsKey(c.Media.Path)?"Keine Pegel verfügbar":"Tonspur wird analysiert …";
                box.Children.Add(new TextBlock{Text=txt,Foreground=ColorOf("#96A5BE"),Margin=new Thickness(9,0,0,0),VerticalAlignment=VerticalAlignment.Center,FontSize=11});
                if(c.Media.Audio&&!c.Detached)LevelLine(box,ClipBus(id),spans[id].x+1,width,AudioTop,AudioH-10);
                continue;
            }
            int bars=Math.Max(1,(int)(width/2));
            var drawing=new DrawingVisual();
            using(var g=drawing.RenderOpen()){
                var normal=ColorOf(RowInk(-1,"#AFA1FF"));var clip=ColorOf("#FFB86A");
                g.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,width,38));
                g.DrawRectangle(ColorOf("#575572"),null,new Rect(0,18.5,width,1));
                var ramp=Math.Min(c.Ramp,c.Length/2);
                for(int i=0;i<bars;i++){
                    int from=(int)((c.Start+c.Length*i/bars)/data.Step);
                    int to=Math.Min(data.Samples.Length,(int)Math.Ceiling((c.Start+c.Length*(i+1)/bars)/data.Step));
                    float peak=0;for(int j=from;j<to;j++)peak=Math.Max(peak,data.Samples[j]);
                    var profile=c.Level?.Fx;
                      var vol=peak*Math.Pow(10,(profile?.TrimDb??0)/20)*Engine.Curve(profile?.Dip,c.Start+c.Length*(i+.5)/bars)/100*c.Volume/100d*Engine.Curve(c.Level?.Points,c.Start+c.Length*(i+.5)/bars)/100*(state.MainMuted||c.Level?.Muted==true?0:state.MainGain/100d);
                    if(ramp>0)vol*=Math.Min(1,Math.Min(i+.5,bars-i-.5)*c.Length/bars/ramp);
                    double h=Math.Min(18,18*Math.Sqrt(vol));if(h<.2)continue;
                    g.DrawRectangle(vol>=1?clip:normal,null,new Rect(i*width/bars,19-h,1.55,h*2));
                }
            }
            box.Children.Add(new Image{Source=new DrawingImage(drawing.Drawing),Stretch=Stretch.Fill,Opacity=.72});
            LevelLine(box,ClipBus(id),spans[id].x+1,width,AudioTop,AudioH-10);
        }
    }
    void MakeStrip(Grid panel,Clip c,double width,bool active,bool hasNext){
        var strip=new System.Windows.Controls.Primitives.UniformGrid{Height=VideoH-21,VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true,Opacity=active?1:.76};
        int count=Math.Max(1,(int)Math.Round(width/103));
        strip.Rows=1;strip.Columns=count;
        for(int k=0;k<count;k++){
            double second=c.Start+c.Length*(k+.5)/count;
            var img=new Image{Source=tiles.GetValueOrDefault((c.Media.Path,(int)Math.Round(second*1000))),Stretch=Stretch.UniformToFill,ClipToBounds=true,ToolTip=Time(second)+(hasNext?"\nNach rechts ziehen, um den Übergang einzustellen.":"\nKlicken, um an diese Stelle zu springen.")};
            var holder=new Border{Child=img,ClipToBounds=true,Background=ColorOf(k%2==0?"#232F42":"#202B3D")};
            strip.Children.Add(holder);requested.Add((img,c,second));
        }
        panel.Children.Add(strip);
    }

    void ScheduleStrip(){
        stripJob?.Cancel();
        if(quitting||requested.Count==0){Activity.Text="";return;}
        stripJob=new();stripDone=FillStrip(stripJob.Token);
    }
    async Task FillStrip(CancellationToken ct){
        try{
            await Task.Delay(130,ct);
            Activity.Text="Vorschaubilder …";
            var queue=requested.ToArray();
            double center=TrackScroll.HorizontalOffset+TrackScroll.ViewportWidth/2;
            var sorted=queue.OrderBy(x=>Math.Abs(x.target.TranslatePoint(new Point(),Track).X-center)).ToArray();
            foreach(var (target,c,second) in sorted){
                ct.ThrowIfCancellationRequested();
                int ms=(int)Math.Round(second*1000);
                if(target.Source!=null)continue;
                if(!tiles.TryGetValue((c.Media.Path,ms),out var bmp)){
                    var file=Temp(".jpg");
                    try{
                        var src=new Clip(c.Media,Math.Min(second,Math.Max(0,c.Media.Duration-.1)),c.Media.Duration);
                        await Engine.Image(src,file,166,ct);
                        ct.ThrowIfCancellationRequested();
                        bmp=Bitmap(file);
                        if(tiles.Count>=360)tiles.Remove(tiles.Keys.First());
                        tiles[(c.Media.Path,ms)]=bmp;
                    }catch(IOException){continue;}finally{Engine.Clean(file);}
                }
                target.Source=bmp;
            }
        }catch(OperationCanceledException){}catch(Exception e){if(!ct.IsCancellationRequested)Note("Zeitleiste · "+e.Message);}
        finally{if(!ct.IsCancellationRequested)Activity.Text="";}
    }

    void MarkScenePoints(){
        if(whole||index<0||index>=spans.Count||Current is not Clip c)return;
        foreach(double mark in suggestions){
            var (x,w)=spans[index];
            Place(Track,new Polygon{Fill=ColorOf("#C6A7FF"),Points=[new(0,0),new(10,0),new(5,7)],ToolTip="Möglicher Szenenwechsel bei "+Time(mark)},x+w*(mark-c.Start)/c.Length-5,20);
        }
    }
}
