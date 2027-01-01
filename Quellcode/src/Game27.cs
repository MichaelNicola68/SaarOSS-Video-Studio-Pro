using static System.Math;
namespace Studio;

internal static class Game27 {
    internal record Tune(string Name,double Still,double Menu,double Action,int Walk);
    internal static readonly Tune[] Profiles=[
        new("Allgemeines Gaming",3.4,.105,13,9),
        new("Diablo IV",3.9,.088,12,7),
        new("Battlefield 6",3.15,.122,17,11),
        new("Rollenspiel (RPG)",3.8,.093,10.5,8),
        new("Shooter",3.0,.114,15,10)
    ];
    internal static readonly string[] Colors=["#FFD276","#63E6AA","#FF8595","#76B5FF","#CF9CFF"];
    internal static int Guess(Project p){
        var name=Path.GetFileNameWithoutExtension(p.Clips[0].Media.Path);
        if(name.Contains("Diablo",StringComparison.OrdinalIgnoreCase))return 1;
        if(name.Contains("Battlefield",StringComparison.OrdinalIgnoreCase))return 2;
        return 0;
    }
    internal static Project Mark(Project p,IEnumerable<Scene23> scenes){
        var marks=new List<Bookmark>(p.Notes??[]);
        foreach(var x in scenes){
            string text=x.Name+(x.Blocked?" · geschützt":"")+(x.Highlight?$" · {x.Points27}/100":"")+
                $" · {x.Gap.End-x.Gap.Start:0.#} s";
            var m=new Bookmark(x.Gap.At,text,x.Color27);
            if(!marks.Contains(m))marks.Add(m);
        }
        if(marks.Count>2000)throw new IOException("Mehr als 2.000 Marken. Bitte zuerst die Anzahl der Projektmarken verringern.");
        return p with{Notes=marks.OrderBy(m=>m.At).ToArray()};
    }
    internal static Clip Frame(Clip clip,Scene23 scene,int format,int mode,int profile,int previous){
        if(mode==0||format is not (1 or 2 or 3 or 5 or 6)||clip.Area!=null)return clip;
        bool vertical=format==3;
        var src=clip.Media;
        if((long)src.Width*16<=src.Height*9)return clip;
        var parts=clip.Game?.Parts??[];
        var framed=clip with{FocusX=500,Camera=null,Zoom=1,PanX=.5,PanY=.5,LinearCamera=false,
            Game=new(vertical,parts,clip.FocusX,previous)};
        double fraction=(double)Engine.ViewWidth(framed)/src.Width;
        if(mode==3&&parts.Length==0&&fraction<.84){
            // Deliberately opt-in: the location of HUD elements varies with the game and UI scale.
            HudPart map=profile is 2 or 4?
                new("Radar links",0,.66,.155,.34,.02,.97,vertical?.42:.235):
                new("Karte rechts",.845,0,.155,.32,.98,.025,vertical?.43:.23);
            HudPart bar=new("Status unten",.345,.813,.31,.187,.5,.98,.91);
            framed=framed with{Game=framed.Game! with{Parts=vertical&&profile is 1 or 3?[map,bar]:[map]}};
        }
        if(mode==1||fraction>=.999||scene.Focus27.Length==0)return framed;
        var samples=scene.Focus27;
        double center=.5;
        List<CameraKey> keys=[];
        for(int i=0;i<samples.Length;i++){
            double t=scene.Gap.Start+i*.5;
            if(t>clip.End)break;
            double target=samples[Max(0,i-1)..Min(samples.Length,i+2)].Average();
            // Soft dead zone and rate limit to avoid hunting on flashes or rapid camera turns.
            if(Abs(target-center)>.018)center+=Clamp((target-center)*.47,-.048,.048);
            double left=Clamp((center-fraction/2)/(1-fraction),0,1);
            if(t<clip.Start||keys.Count>=Engine.MaxKeys)continue;
            keys.Add(new(t,1,.5,.5,(int)Round(left*1000)));
        }
        return keys.Count==0?framed:framed with{Camera=keys.ToArray(),FocusX=keys[0].Focus};
    }
}
