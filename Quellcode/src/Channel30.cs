using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text;
using System.Text.RegularExpressions;
using static System.Math;
namespace Studio;

internal static class Channel30 {
    internal static readonly string[] Colors=["#67EAD0","#FFBE64","#ADA3FF","#FF7981","#82C3FF"];
    internal static readonly int[] Formats=[2,6,5];
    internal static readonly int[] Limits=[15,30,60,90,180];
    internal static string Stamp(double time){
        int n=(int)Floor(Max(0,time));
        return (n>=3600?$"{n/3600:00}:":"")+$"{n/60%60:00}:{n%60:00}";
    }
    internal static string Line(string s)=>Regex.Replace(s.Trim(),@"\s+"," ");
    internal static (string Title,string Body) Text(int theme,string topic,string channel)=>theme switch{
        1=>($"{topic} | Meine Highlights",$"Meine Lieblingsmomente aus {topic}.\r\n\r\nWelche Szene hat euch am besten gefallen? Schreibt mir die Zeit in die Kommentare.\r\n\r\n{channel}"),
        2=>($"{topic} | Build und Spielweise",$"Mein Build für {topic}. Ich zeige euch die Fertigkeiten, die Ausrüstung und wie ich sie im Kampf einsetze.\r\n\r\nWelche Kombination spielt ihr?\r\n\r\n{channel}"),
        3=>($"{topic} | Schritt für Schritt",$"In diesem Video zeige ich euch Schritt für Schritt, wie {topic} funktioniert.\r\n\r\nHabt ihr noch Fragen? Schreibt sie in die Kommentare.\r\n\r\n{channel}"),
        _=>(topic,$"Willkommen bei {channel}!\r\n\r\nHeute geht es um {topic}.\r\n\r\nVielen Dank fürs Zuschauen!")
    };
    internal static string Chapters(Project p){
        int end=(int)Floor(Engine.Length(p)+.000001);
        if(end<30)return "";
        var points=new SortedDictionary<int,string>{{0,"Start"}};
        bool Add(double t,string text){
            int at=(int)Floor(t+.000001);
            if(at<0||at>end-10||points.Count>=30)return false;
            string name=Line(text);
            if(at==0&&name.Length>0){points[0]=name;return true;}
            if(points.Keys.Any(k=>Abs(k-at)<10))return false;
            points.Add(at,name);return true;
        }
        foreach(var m in (p.Notes??[]).OrderBy(m=>m.At))Add(m.At,m.Text);
        var times=CutPlanner.Times(p);
        for(int i=1;i<times.Length;i++)Add(times[i],p.Clips[i].Caption);
        if(points.Count<3){
            for(int j=1;j<=2;j++)Add((long)j*end/3,"");
            if(points.Count<3){
                int middle=points.Keys.Last();
                if(!Add(middle+10,"")&&!Add(middle-10,"")){
                    points.Remove(middle);Add(end/3,"");Add(2L*end/3,"");
                }
            }
        }
        return string.Join("\r\n",points.Select((kv,i)=>Stamp(kv.Key)+"  "+(kv.Value.Length>0?kv.Value:"Kapitel "+(i+1))));
    }
    internal static string Check(string text,double total){
        if(string.IsNullOrWhiteSpace(text))return "";
        double previous=-10;int count=0;
        foreach(string s in text.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)){
            var m=Regex.Match(s,@"^(?:(\d{1,6}):)?([0-5]?\d):([0-5]\d)\s+\S");
            if(!m.Success)return "Zeile "+(count+1)+" prüfen. Beispiel 00:00  Start";
            double t=(m.Groups[1].Success?double.Parse(m.Groups[1].Value)*3600:0)+int.Parse(m.Groups[2].Value)*60+int.Parse(m.Groups[3].Value);
            if(count==0&&t!=0)return "Das erste Kapitel muss bei 00:00 beginnen.";
            if(t-previous<10||total-t<9.99999)return "Reihenfolge und Länge prüfen. Jedes Kapitel braucht mindestens zehn Sekunden.";
            previous=t;count++;
        }
        return count>=3?"":"Für die Kapitelliste brauchst du mindestens drei Zeitmarken.";
    }
    internal static Scene23? At(Project p,double t,double span){
        var times=CutPlanner.Times(p);
        int i=Array.FindLastIndex(times,x=>x<=t);
        if(i<0||t>=Engine.Length(p))return null;
        var c=p.Clips[i];
        double start=c.Start+t-times[i],end=Min(c.End,start+span);
        if(end-start<.5)return null;
        return new(GameKind23.Action,new(i,start,end,t,false),56);
    }
    internal static Project Decorate(Project p,int intro,int outro,string topic,string channel,string last){
        int n=(intro==0?0:1)+(outro==0?0:1);
        if(n==0)return p;
        if(p.Lanes.Length+n>500)throw new IOException("Zu viele Zusatzspuren für Intro und Outro.");
        double total=Engine.Length(p),span=Min(3.5,total/n);
        if(span<.5)throw new IOException("Video zu kurz für die gewählten Titel.");
        List<Layer> layers=[..p.Lanes];
        if(intro>0)layers.Add(Titles28.New(5+intro,0,span,p.Format==3) with{Value=topic+"\n"+channel,Alias="Gaming-Intro"});
        if(outro>0)layers.Add(Titles28.New(outro switch{1=>9,2=>8,_=>0},total-span,span,p.Format==3) with{Value=last+"\n"+channel,Alias="Outro"});
        return p with{Layers=layers.ToArray()};
    }
    internal static BitmapSource Cover(BitmapSource frame,string headline,string brand,int layout,int color,double zoom,double panX,double panY){
        var v=new DrawingVisual();
        using(var dc=v.RenderOpen()){
            dc.PushClip(new RectangleGeometry(new Rect(0,0,1280,720)));
            double k=Max(1280d/frame.PixelWidth,720d/frame.PixelHeight)*zoom,w=k*frame.PixelWidth,h=k*frame.PixelHeight;
            dc.DrawImage(frame,new((1280-w)*panX,(720-h)*panY,w,h));
            if(layout!=3){
                var accent=new SolidColorBrush((Color)ColorConverter.ConvertFromString(Colors[color]));
                bool center=layout==2,right=layout==1;
                var shade=new LinearGradientBrush(Color.FromArgb(245,5,11,26),Color.FromArgb(4,5,11,26),
                    center?new Point(.5,1):new Point(right?1:0,.5),center?new Point(.5,0):new Point(right?0:1,.5));
                shade.GradientStops.Add(new(Color.FromArgb(183,5,11,26),center?.26:.39));
                dc.DrawRectangle(shade,null,new(0,0,1280,720));
                FormattedText Words(string s,double size,Brush ink,bool bold)=>new(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.Black:FontWeights.SemiBold,FontStretches.Normal),size,ink,1);
                double left=center?64:right?469:64,width=center?1152:747;
                var name=Words(brand.ToUpperInvariant(),31,accent,false);
                if(name.Width>width-105)name.SetFontSize(31*(width-105)/name.Width);
                var title=Words(headline,center?94:104,Brushes.White,true);
                title.MaxTextWidth=width;title.TextAlignment=center?TextAlignment.Center:TextAlignment.Left;
                for(int sz=center?92:102;sz>=26&&title.Height>(center?232:379);sz-=2)title.SetFontSize(sz);
                var y=center?640-title.Height:Max(148,381-title.Height/2);
                var x=center?640-(name.Width+93)/2:left;
                dc.DrawRoundedRectangle(accent,null,new(x,y-38,70,7),3,3);
                dc.DrawText(name,new(x+88,y-57));
                dc.DrawText(title,new(left,y));
            }
            dc.Pop();
        }
        var image=new RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);
        image.Render(v);image.Freeze();return image;
    }
    internal static string Save(string parent,BitmapSource bmp,string title,string body,string chapters,double total){
        string error=Check(chapters,total);
        if(error!="")throw new IOException(error);
        if(string.IsNullOrWhiteSpace(title)||title.Length>100)throw new IOException("Bitte einen Videotitel mit maximal 100 Zeichen eingeben.");
        string combined=(body.Trim()+"\r\n\r\n"+chapters.Trim()).Trim();
        if(combined.Length>5000)throw new IOException("Bitte Beschreibung und Kapitel zusammen auf 5.000 Zeichen kürzen.");
        var folder=Vault19.Folder(parent,"YouTube");
        Editor.Production19.Jpg(bmp,Path.Combine(folder,"Titelbild.jpg"));
        void Write(string file,string value){
            using var stream=new FileStream(Path.Combine(folder,file),FileMode.CreateNew);
            using var output=new StreamWriter(stream,new UTF8Encoding(false));output.Write(value);
        }
        Write("Titel.txt",title.Trim());Write("Beschreibung.txt",combined);
        if(!string.IsNullOrWhiteSpace(chapters))Write("Kapitel.txt",chapters.Trim());
        return folder;
    }
}
