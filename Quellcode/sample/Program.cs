using System.Diagnostics;
using System.Numerics;
using static System.Math;
using V=System.Numerics.Vector3;
const int W=1280,H=720;
Directory.CreateDirectory("Beispiele");
foreach(bool dawn in new[]{false,true}){
var name=dawn?"Morgenrot":"Polarlicht";
using var ff=Process.Start(new ProcessStartInfo(@"D:\Program Files\Audials\Audials 2024\ffmpeg_x64.exe",$"-v error -f rawvideo -pix_fmt rgb24 -s {W}x{H} -r 30 -i - -c:v h264_nvenc -preset p4 -cq 19 -b:v 0 -pix_fmt yuv420p -movflags +faststart Beispiele/{name}.mp4"){UseShellExecute=false,RedirectStandardInput=true})!;
var stars=new Random(42);
var dots=Enumerable.Range(0,460).Select(i=>(stars.Next(W),stars.Next(400),stars.NextDouble())).ToArray();
double noise(double x)=>Sin(x)*.46+Cos(x*2.7)*.21+Sin(x*6.9)*.13+Sin(x*14.1)*.067+Cos(x*32.4)*.027+Sin(x*85.9)*.014+Sin(x*177)*.006;
for(int f=0;f<180;f++){
var t=f/180.0; var pix=new byte[W*H*3];
int sx=(int)((dawn?.35:.64)*W+24*t),sy=(int)((dawn?.41-.09*t:.29+.04*t)*H);
var top=dawn?new V(36,14,70):new V(6,9,38);var mid=dawn?new V(217,51,101):new V(42,57,139);
var bot=dawn?new V(255,168,77):new V(30,209,221);
var light=dawn?new V(255,232,140):new V(181,255,248);
var mountains=new int[W,6];
for(int j=0;j<6;j++)for(int x=0;x<W;x++){
double u=x/(double)W; mountains[x,j]=(int)(H*(.49+j*.064-.21*Abs(u-.52)+.114*noise((u+t*(.016+j*.018))*(8-j*.65)+j*8+(dawn?2:0))));}
Parallel.For(0,H,y=>{
var yy=y/(float)H; var sky=yy<.38?V.Lerp(top,mid,yy/.38f):V.Lerp(mid,bot,Min(1,(yy-.38f)/.22f));
for(int x=0;x<W;x++){
double dx=x-sx,dy=y-sy,rr=dx*dx+dy*dy;
var c=sky+light*(float)(.57*Exp(-rr/52000));
if(!dawn) {double curve=yy-.13-.05*Sin(x*.01+t*2)-.08*Cos(x*.005-t*3);c+=new V(0,93,82)*(float)(Exp(-Abs(curve)*13)*(.25+.75*Pow(Cos(.015*x+t),2)));}
if(rr<(dawn?10800:6600)&&(!dawn||dy<0||(int)dy%14>dy*.075))c=light;
for(int j=5;j>=0;j--)if(y>=mountains[x,j]){
var a=dawn?new V(170,53,92):new V(39,110,163);
c=V.Lerp(a,new V(5,9,25),1-(float)Pow(1-j/5.5,1.45))*(float)(1+.15*Sin(x*.02+j)-Min(.34,(y-mountains[x,j])*.002)); break;}
c*=1-(float)(.22*Pow((x-W/2.0)/(W/2),2));
int p=(y*W+x)*3;
pix[p]=(byte)Min(c.X,255);pix[p+1]=(byte)Min(c.Y,255);pix[p+2]=(byte)Min(c.Z,255);
}});
foreach(var(x,y,a) in dots){if(y>235||Pow(x-sx,2)+Pow(y-sy,2)<11600)continue;int p=(y*W+x)*3;for(int z=0;z<3;z++)pix[p+z]=(byte)Min(255,pix[p+z]+a*(137+44*Sin(t*9+x)));}
ff.StandardInput.BaseStream.Write(pix);
}
ff.StandardInput.Close();ff.WaitForExit();Console.WriteLine(name+" "+ff.ExitCode);
}
