using System;
namespace KnightCrest.Combat;

internal static class SheoPalette
{
    internal static readonly int[] Cycle={0xf15558,0xffc337,0x4d83ff,0xc84cb6};
    // Icon C, measured clockwise from twelve o'clock on the left-facing arc.
    // Extend the red and blue tips into the open side, away from the sweep.
    static readonly (float angle,int rgb)[] Stops={
        (90,0xff362c),(206,0xff3538),(222,0xff4d36),(248,0xffbd2d),
        (259,0xffcd49),(291,0xff559b),(311,0xff4cad),(337,0xae63ff),
        (360,0x648aff),(440,0x4e86ff)};
    internal static int Great(float x,float y)
    {
        float angle=360+(float)(Math.Atan2(x,y)*180/Math.PI);
        if(angle>=450)angle-=360;
        return Sample(angle);
    }
    // Local -X leads the thrust. Match the same physical location across
    // the seven trimmed frames, including the two detached tail frames.
    internal static int Dash(float x)=>Sample(280+Math.Clamp(x/5.34f,-1,1)*100);
    // Mirror the C ramp on the two sides of the flattened ring so that
    // neither edge has a hard red-to-blue seam when the animation loops.
    internal static int Spin(float x,float y)=>Great(-Math.Abs(x)/3.9f,y/.70f);
    static int Sample(float angle)
    {
        for(int i=1;i<Stops.Length;i++)
        {
            var (end,b)=Stops[i];
            if(angle>end)continue;
            var (start,a)=Stops[i-1];
            float t=(angle-start)/(end-start);
            int Mix(int shift)
            {
                int v=(a>>shift)&255;
                return (int)(v+(((b>>shift)&255)-v)*t+.5f);
            }
            return Mix(16)<<16 | Mix(8)<<8 | Mix(0);
        }
        return Stops[Stops.Length-1].rgb;
    }
}
