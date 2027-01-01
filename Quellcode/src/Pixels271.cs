using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Runtime.CompilerServices;
using static System.Runtime.Intrinsics.X86.Sse2;
namespace Studio;

// Keep the preview in 4:2:0 up to the last stage. WPF needs opaque BGRA.
// The UI consumes this separate buffer only after the workers have joined.
internal static class Pixels271 {
    internal static bool Use(int w,int h)=>Sse2.IsSupported&&w%16==0&&h%2==0&&w*h>=1500000;
    internal static void Convert(byte[] planes,byte[] pixels,int w,int h){
        int area=checked(w*h);
        if(!Use(w,h)||planes.Length<checked(area+area/2)||pixels.Length<checked(area*4))throw new IOException("Ungültiges Vorschaubild.");
        Parallel.For(0,(h+63)/64,block=>{
            int end=Math.Min(h,64*(block+1));
            for(int y=64*block;y<end;y+=2){
                int uv=area+y/2*(w/2);
                for(int x=0;x<w;x+=16,uv+=8){
                    var u=Vector64.LoadUnsafe(ref planes[uv]).ToVector128();
                    var v=Vector64.LoadUnsafe(ref planes[uv+area/4]).ToVector128();
                    var uu=UnpackLow(u,u);var vv=UnpackLow(v,v);
                    int pos=y*w+x;
                    Row(planes,pixels,pos,uu,vv);Row(planes,pixels,pos+w,uu,vv);
                }
            }
        });
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static Vector128<short> Gain(Vector128<short> sample,short factor)=>
        MultiplyHigh(ShiftLeftLogical(sample,7),Vector128.Create(factor));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static Vector128<byte> Pack(Vector128<short> a,Vector128<short> b)=>
        PackUnsignedSaturate(ShiftRightArithmetic(a,4),ShiftRightArithmetic(b,4));
    // BT.601 limited range, fixed-point with four fractional output bits.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static void Row(byte[] src,byte[] dst,int pos,Vector128<byte> u,Vector128<byte> v){
        var y=Vector128.LoadUnsafe(ref src[pos]);
        var zero=Vector128<byte>.Zero;var mid=Vector128.Create((short)128);
        var yl=Gain(UnpackLow(y,zero).AsInt16()-Vector128.Create((short)16),9539)+Vector128.Create((short)8);
        var yh=Gain(UnpackHigh(y,zero).AsInt16()-Vector128.Create((short)16),9539)+Vector128.Create((short)8);
        var ul=UnpackLow(u,zero).AsInt16()-mid;var uh=UnpackHigh(u,zero).AsInt16()-mid;
        var vl=UnpackLow(v,zero).AsInt16()-mid;var vh=UnpackHigh(v,zero).AsInt16()-mid;
        var blue=Pack(yl+Gain(ul,16525),yh+Gain(uh,16525));
        var red=Pack(yl+Gain(vl,13075),yh+Gain(vh,13075));
        var green=Pack(yl-Gain(ul,3209)-Gain(vl,6660),yh-Gain(uh,3209)-Gain(vh,6660));
        var alpha=Vector128.Create((byte)255);
        var bg=UnpackLow(blue,green).AsUInt16();var ra=UnpackLow(red,alpha).AsUInt16();
        UnpackLow(bg,ra).AsByte().StoreUnsafe(ref dst[pos*4]);
        UnpackHigh(bg,ra).AsByte().StoreUnsafe(ref dst[pos*4+16]);
        bg=UnpackHigh(blue,green).AsUInt16();ra=UnpackHigh(red,alpha).AsUInt16();
        UnpackLow(bg,ra).AsByte().StoreUnsafe(ref dst[pos*4+32]);
        UnpackHigh(bg,ra).AsByte().StoreUnsafe(ref dst[pos*4+48]);
    }
}
