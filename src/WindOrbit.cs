using System;

namespace KnightCrest.Combat;

// The original five-frame animation owns the entire slash. Only the petals
// use an independent orbit, with a short drift after the attack ends.
internal static class WindOrbit
{
    internal const byte Red=181,Blue=242;
    internal const int Petals=3;
    internal const float Center=-.34f, Afterglow=.2f;
    internal static float PetalAlpha(float elapsed,float age)=>
        Math.Clamp(elapsed/.085f,0,1)*Math.Clamp(1-age/Afterglow,0,1);
    internal static float Angle(int i,float elapsed,float age)=>
        2.26f+i*(2*MathF.PI/Petals)+elapsed*(6.4f+i*.38f)+age*2.5f;
}
