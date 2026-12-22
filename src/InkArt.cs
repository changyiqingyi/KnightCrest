using System;

namespace KnightCrest.Combat;

// Procedural pigment masks. UV origin is the lower left, contact is bottom centre.
internal static class InkArt
{
    internal const float Diameter=.725f;
    internal const int Frames=6;
    internal static int Frame(float age)=>(int)(age*24);
    internal static float Stretch(float speed)=>Math.Clamp(speed*.012f,0,.21f);
    // Age in scaled game time, so the pinching neck pauses with hit stop.
    internal const float Detach=.14f;
    internal static float Form(float age)=>Math.Clamp(age/Detach,0,1);
    internal static float Neck(float x,float y)
    {
        // UV along the filament, from blade to bead.
        float half=.14f+.51f*x*x*x+.15f*(1-x)*(1-x);
        float edge=Math.Min(1f,Math.Min(x,1-x)*16);
        return Math.Clamp((half*edge-Math.Abs(y))*15+.5f,0,1);
    }
    static float Oval(float x,float y,float cx,float cy,float rx,float ry)
    {
        x=(x-cx)/rx;y=(y-cy)/ry;
        return 1-x*x-y*y;
    }
    static float Union(float a,float b)
    {
        float h=Math.Max(.0f,.45f-Math.Abs(a-b));
        return Math.Max(a,b)+h*h/1.8f;
    }
    // The crown opens, separates into satellite beads, then falls back to the ground.
    internal static float Crown(float x,float y,int frame)
    {
        float t=frame*.2f;
        float q=Oval(x,y,0,.04f,.5f+.31f*t,.66f-.58f*t);
        float curl=1.6f*t*(1-t);
        for(int i=-2;i<=2;i++)
        {
            float side=i*.45f;
            float top=.50f+curl-.12f*Math.Abs(i)+.08f*(i%2)-.16f*t*t;
            float cx=side*(.36f+.58f*t)+.04f;
            float width=.14f-.09f*t;
            float a=Oval(x,y,cx,top,width,width*2);
            if(frame<4)
            {
                float axis=cx*(.46f+.54f*y/top);
                a=Union(a,Oval(x,y,axis,top*.43f,width*.81f,top*(.72f-.13f*frame)));
            }
            q=Union(q,a);
        }
        return q;
    }
}
