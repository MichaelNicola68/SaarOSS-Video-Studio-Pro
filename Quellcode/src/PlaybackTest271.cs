using System.Diagnostics;
using static System.Math;
namespace Studio;
public partial class Editor {
    Action<int,double>? measure271;
    async Task Test271(){
        string log="Test271.txt";File.WriteAllText(log,"");
        Source m=await Engine.Probe(command.Length>2?Path.GetFullPath(command[2]):SampleFiles[0]);
        bool bench=command.Length>2;await Init251();
        File.AppendAllText(log,$"{m.Codec} {m.Width}×{m.Height} {m.Rate22:0.00} fps\n");
        var c=new Clip(m,0,Min(bench?5:3,m.Duration));
        var a=c with{End=2.6,FocusX=500,Camera=[new(0,1,.5,.5,300),new(2.6,1,.5,.5,690)]};
        var b=a with{Start=2.6,End=5.4,Transition=1,Fade=.4,Camera=[new(2.6,1,.5,.5,650),new(5.4,1,.5,.5,440)]};
        if(Pixels271.Use(1920,1080)){
            int area=1920*1080;
            byte[] planes=new byte[area*3/2],rgba=new byte[area*4];
            var r=new Random(271);r.NextBytes(planes);Pixels271.Convert(planes,rgba,1920,1080);
            for(int i=0;i<area;i+=1031){
                double y=(planes[i]-16)*1.164;
                int uv=area+(i/1920/2)*960+(i%1920)/2;double u=planes[uv]-128,v=planes[uv+area/4]-128;
                bool Near(int j,double value)=>Abs(rgba[i*4+j]-Clamp(value,0,255))<=1.2;
                if(!Near(0,y+2.017*u)||!Near(1,y-.392*u-.813*v)||!Near(2,y+1.596*v)||rgba[i*4+3]!=255)
                    throw new IOException("Farbprüfung fehlgeschlagen.");
            }
            File.AppendAllText(log,"Farbprüfung OK\n");
        }
        foreach(bool flow in new[]{true,false}){
            var project=flow?new Project([a,b],6,60,MasterMuted:true):new Project([c],0,60,MasterMuted:true);
            foreach(int q in bench?new[]{1,3,4,2,0}:new[]{1,2}){
                if(!flow&&bench&&q is 2 or 0)continue;
                SetProject(project,null);Quality.SelectedIndex=q;Jump(0);UpdateLayout();
                await Task.Delay(320);
                var sw=Stopwatch.StartNew();
                playbackFault222=null;
                var frames=new List<(int width,double pos,double wall)>();
                measure271=(width,pos)=>frames.Add((width,pos,sw.Elapsed.TotalSeconds));
                Play(this,new());
                while(playing&&sw.Elapsed.TotalSeconds<25)await Task.Delay(40);
                measure271=null;
                if(playbackFault222!=null)throw playbackFault222;
                if(playing||frames.Count<2){Pause();throw new IOException("Keine Bildfolge. "+Status.Text);}
                var gaps=frames.Zip(frames.Skip(1),(x,y)=>1000*(y.wall-x.wall)).Order().ToArray();
                double duration=Engine.Length(project);
                double span=frames[^1].wall-frames[0].wall;
                File.AppendAllText(log,$"{(flow?"Kamera + Blende":"Einzelclip")} {Quality.SelectedItem} · {frames[0].width}px · {frames.Count}/{Round(duration*30)} · {span:0.00}s · p95 {gaps[(int)(gaps.Length*.95)]:0.0}ms · max {gaps.Last():0.0}ms · >65ms {gaps.Count(n=>n>65)} · Start {frames[0].wall:0.00}s\n");
                if(bench&&q==1&&frames.Count<duration*25)throw new IOException("Zu wenige Vorschaubilder für Full HD.");
                if(state!=project||flow&&index!=1)throw new IOException("Projekt oder Schnitt");
                await Task.Delay(140);
            }
        }
        var many=new Project(Enumerable.Range(0,7).Select(j=>a with{Start=0,End=1.6,Transition=j%2==0?4:1,Fade=.2}).ToArray(),6,60,MasterMuted:true);
        SetProject(many,null);Quality.SelectedIndex=1;Jump(0);UpdateLayout();
        var timer=Stopwatch.StartNew();List<double> marks=[];
        measure271=(_,_)=>marks.Add(timer.Elapsed.TotalSeconds);
        Play(this,new());
        while(playing&&timer.Elapsed.TotalSeconds<32)await Task.Delay(50);
        measure271=null;
        if(playbackFault222!=null)throw playbackFault222;
        if(playing||index!=6||marks.Count<2||Abs(ProjectTime-Engine.Length(many))>.05)throw new IOException("Durchlauf am Gruppenwechsel "+Status.Text);
        File.AppendAllText(log,$"7 Clips, 6 Blenden · {marks.Count} Bilder · {marks[^1]-marks[0]:0.00}s · max {marks.Zip(marks.Skip(1),(x,y)=>y-x).Max()*1000:0}ms\n");
        Jump(.4);Play(this,new());await Task.Delay(350);Pause();await Task.Delay(250);
        if(playing||playbackFault222!=null)throw new IOException("Stopp");
        File.AppendAllText(log,"Abbruch OK\n");
    }
}
