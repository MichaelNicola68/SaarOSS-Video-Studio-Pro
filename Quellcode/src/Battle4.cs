using static System.Math;
namespace Studio;

// 2 measurements per second. Features are estimates for the default Battlefield HUD.
internal readonly record struct View4(int Digits,int Badge,int Title,int Hurt,int Down,int Squad,int State,double Move){
    public bool Rank=>Title>=5;
    public bool Skull=>Badge>=38&&Digits>=8;
    public bool Points=>Digits>=15;
    public bool Damage=>Hurt>=10;
    public bool Revive=>Down>=80;
    public bool Live=>Squad>=12;
}
internal readonly record struct Sound4(double Level,double Attack,double Bass);
internal readonly record struct Sight4(double At,double Score,string Reason,int Bonus=0){
    public double Weight=>Score+Bonus;
}
internal readonly record struct Range4(int A,int B);
internal record Battle4(Sight4[] Shots,Range4[] Pauses,bool Audio){
    internal const int Bytes=1280*360*3;
    internal static View4 Read(byte[] rgb,double aspect,byte[] prev){
        // Horizontal coordinates relative to the centre at a reference height of 360.
        double scale=1280.0/360/Clamp(aspect,1.3,4.0);
        int Offset(int x,int y)=>(y*1280+640+(int)Round((x-640)*scale))*3;
        int L(int x,int y){int i=Offset(x,y);return (rgb[i]+2*rgb[i+1]+rgb[i+2])/4;}
        int Edges(int start,int end,int y,int contrast){
            int count=0;
            for(int x=start;x<end;x++){
                int i=Offset(x,y);
                if(rgb[i]<130||rgb[i+2]+12<rgb[i]||Abs(rgb[i]-rgb[i+1])>42)continue;
                int a=L(x,y);
                if(a-Min(L(x-1,y),L(x+1,y))>contrast)count++;
            }
            return count;
        }
        // Score digits have bright, narrow strokes inside a small fixed area.
        int digits=0;
        for(int y=232;y<=238;y++)digits+=Edges(580,600,y,35);
        digits-= (Edges(580,600,229,35)+Edges(580,600,241,35))*3;
        // A skull-shaped indicator has a bright cap, two eye sockets and a dark border.
        int badge=0;
        for(int x=562;x<=564;x++)for(int y=233;y<=235;y++){
            int cap=(L(x-1,y-1)+L(x+1,y-1)+L(x,y)+L(x-2,y)+L(x+2,y))/5;
            int eye=(L(x-2,y+2)+L(x+2,y+2))/2;
            int edge=(L(x-5,y)+L(x+5,y)+L(x,y-5)+L(x,y+6))/4;
            int jaw=(L(x-2,y+3)+L(x+2,y+3)+L(x,y+1))/3;
            int i=Offset(x,y);
            if(cap>=134&&Abs(rgb[i]-rgb[i+1])<35&&rgb[i+2]>=rgb[i]-12)
                badge=Max(badge,Min(cap-edge,Min(cap-eye,jaw-eye+20)));
        }
        int title=0;
        foreach(int y in new[]{55,58,62,65,68,71}){
            int strokes=0;
            for(int x=559;x<721;x++)if(L(x,y)>Max(L(x,y-1),L(x,y+1))+12)strokes++;
            if(strokes>=(y==55?42:16))title++;
        }
        // Red incoming damage arc. Require colour contrast against the surrounding scenery.
        int hurt=0;
        for(int y=114;y<133;y++)for(int x=610;x<671;x++){
            int i=Offset(x,y);
            if(rgb[i]>67&&rgb[i]>Max(rgb[i+1],rgb[i+2])*2&&rgb[i]-rgb[Offset(x,y-5)]>35)hurt++;
        }
        int down=0;
        for(int y=280;y<=285;y++)down+=Edges(499,614,y,31)+Edges(667,766,y,31);
        for(int y=271;y<=294;y+=2)down-=Edges(500,610,y,31)*(y is >=279 and <=286?0:1);
        // Squad HUD and scoreboard bars, used to discount deployment and menu shots.
        int squad=0,state=0;
        for(int y=297;y<352;y+=2)for(int x=114;x<178;x+=2){
            int i=(y*1280+(int)Round(x*scale))*3;
            if(rgb[i+1]>132&&rgb[i+1]>rgb[i]+24&&rgb[i+1]>rgb[i+2]+40)squad++;
        }
        for(int x=580;x<701;x++){
            int i=Offset(x,23);
            if(rgb[i+2]>165&&(x<640?rgb[i+1]-rgb[i]>37:rgb[i]-rgb[i+1]>42))state++;
        }
        double move=0;int k=0;
        for(int y=60;y<300;y+=6)for(int x=280;x<1000;x+=8){
            byte a=rgb[(y*1280+x)*3+1];move+=Abs(a-prev[k]);prev[k++]=a;
        }
        return new(digits,badge,title,hurt,down,squad,state,move/k);
    }
    // First audio track, 16 kHz mono. Estimate fast attacks and low-frequency bursts
    // using 10 ms RMS windows. Speech, music and other effects can also trigger these.
    internal static Sound4 Listen(ReadOnlySpan<byte> block){
        double low=0,last=0,peak=0,bass=0,edge=0;
        for(int p=0;p+320<=block.Length;p+=320){
            double e=0,b=0,h=0;
            for(int q=p;q<p+320;q+=2){
                double x=(short)(block[q]|(block[q+1]<<8))/32768.0;
                low+=.064*(x-low);e+=x*x;b+=low*low;h+=(x-low)*(x-low);
            }
            double a=Sqrt(e/160);
            if(p>0)edge=Max(edge,(a-last)*Min(1,Sqrt(h/(e+1e-8))*2));
            last=a;peak=Max(peak,a);bass=Max(bass,Sqrt(b/160));
        }
        return new(peak,edge,bass);
    }



    internal static Battle4 Detect(IReadOnlyList<View4> frames,IReadOnlyList<Sound4> sound,CancellationToken ct=default){
        int n=frames.Count;
        var pauses=new List<Range4>();
        var candidates=new List<Sight4>();
        bool hud=frames.Count(x=>x.Live&&x.State>=8)>=Max(6,n/12);
        bool hasSound=sound.Count>0;
        var blockers=new bool[n];
        for(int i=0;i<n;i++)blockers[i]=!frames[i].Rank&&
            ((frames[i].Revive&&!frames[i].Live)||(hud&&!frames[i].Live&&!frames[i].Skull));
        for(int i=0;i<n;){
            if(!blockers[i]){i++;continue;}
            int start=i;
            while(i<n&&blockers[i])i++;
            if(i-start>=4)pauses.Add(new(start,i));
        }
        // Use the local median to accommodate quiet and loud recordings.
        double[] levels=new double[41];
        for(int i=0;i<n;i++){
            ct.ThrowIfCancellationRequested();
            var f=frames[i];if(blockers[i])continue;
            int rank=0,kill=0,points=0,hurt=0,pulses=0,booms=0;
            double motion=0;
            int count=0;
            for(int j=Max(0,i-20);j<=Min(i+20,sound.Count-1);j++)levels[count++]=sound[j].Level;
            Array.Sort(levels,0,count);
            double floor=count>0?Max(.004,levels[count/2]):.004;
            for(int j=Max(0,i-3);j<=Min(n-1,i+3);j++){
                var near=frames[j];
                if(blockers[j])continue;
                if(near.Rank)rank++;
                if(near.Skull)kill++;
                if(near.Points)points++;
                if(near.Damage)hurt++;
                motion+=Min(1,near.Move/45);
                if(j>=sound.Count)continue;
                var s=sound[j];
                if(s.Attack>floor*.76&&s.Level>floor*1.35)pulses++;
                if(s.Bass>floor*1.45&&s.Level>floor*1.6)booms++;
            }
            bool banner=f.Rank&&rank>=2,skull=f.Skull&&kill>=2;
            bool tally=f.Points&&points>=2,damage=f.Damage&&hurt>=2;
            if(!hud&&f.State<5&&!banner&&!skull&&!damage&&(!tally||pulses+booms==0))continue;
            if(!banner&&!skull&&!tally&&!damage&&(!(pulses>=2||booms>=2)||motion<1.6))continue;
            double score=(banner?110:0)+(skull?66:0)+(tally?19:0)+(damage?23:0)
                +Min(points,4)*2+Min(hurt,4)*3+Min(pulses,3)*5+Min(booms,2)*5+Min(5,motion);
            string reason=banner?"Rangaufstieg":skull?"Abschusssymbol":tally?"Punkteanzeige":damage?"Beschuss":"Spielton";
            if(damage&&tally)reason+=" + Beschuss";
            if(pulses>0)reason+=" · Schussimpuls";
            if(booms>0)reason+=" · Bassimpuls";
            candidates.Add(new(i*.5+.25,score,reason));
        }
        // Keep local maxima. A persistent notification is not a new kill every half second.
        bool[] occupied=new bool[n];
        List<Sight4> shots=[];
        foreach(var hit in candidates.OrderByDescending(x=>x.Score)){
            int index=(int)(hit.At*2);
            if(occupied[index])continue;
            shots.Add(hit);
            Array.Fill(occupied,true,Max(0,index-9),Min(n,index+10)-Max(0,index-9));
        }
        return new(shots.ToArray(),pauses.ToArray(),hasSound);
    }

    // Pauses use half-second ticks. Output is in whole video frames.
    internal Range4[] Cut(double duration,int fps,int limit,int intro,int before,int after){
        if(fps is not (30 or 60)||!double.IsFinite(duration)||duration<0||limit<=0||intro<0||before<0||after<0)
            throw new ArgumentOutOfRangeException();
        int last=checked((int)Floor(duration*fps)),first=intro*fps,budget=limit*fps;
        List<Range4> parts=[];
        if(first>=last)return [];
        int used=0;
        foreach(var shot in Shots.OrderByDescending(x=>x.Weight)){
            int at=(int)Floor(shot.At*fps);
            if(at<first||at>=last)continue;
            int lo=first,hi=last;
            int p=Array.FindLastIndex(Pauses,x=>x.A*(fps/2)<=at);
            if(p>=0)lo=Max(lo,Pauses[p].B*(fps/2));
            if(p+1<Pauses.Length)hi=Min(hi,Pauses[p+1].A*(fps/2));
            if(at<lo||at>=hi)continue;
            // Keep a one-second event core even when both margins are set to zero.
            int a=Max(lo,at-before*fps-fps/2),b=Min(hi,at+after*fps+fps/2);
            if(b-a<Min(3,1+before+after)*fps)continue;
            if(b-a>budget){
                a=Clamp(at-(int)Round((double)budget*(at-a)/(b-a)),a,b-budget);
                b=a+budget;
            }
            var joined=parts.Where(x=>x.A<hi&&x.B>lo&&x.B>=a-2*fps&&x.A<=b+2*fps).ToArray();
            int left=joined.Aggregate(a,(v,x)=>Min(v,x.A)),right=joined.Aggregate(b,(v,x)=>Max(v,x.B));
            int total=used+right-left-joined.Sum(x=>x.B-x.A);
            if(total>budget)continue;
            foreach(var r in joined)parts.Remove(r);
            parts.Add(new(left,right));used=total;
            if(used==budget)break;
        }
        return parts.OrderBy(x=>x.A).ToArray();
    }
}

