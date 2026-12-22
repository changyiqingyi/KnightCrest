namespace KnightCrest.Combat;

// Hero-local coordinates, facing left. Fit the Wanderer main frame to the
// reference envelope, then invert that transform for each independent polygon.
internal sealed class HorizontalCut
{
    internal const float Cooldown=.410f;
    // A visual-only trial. Map() subtracts the lift from both local polygons.
    internal static float Recovery(float vanilla)=>System.Math.Min(vanilla,.10f);
    internal const float Lift=.18f;
    // Keep all six visible frame durations intact while moving both events 1/120 s.
    internal const int Samples=18, Rate=120;
    internal static int SourceFrame(int sample)=>sample/3;
    internal static bool Trigger(int sample)=>sample==4 || sample==13;
    internal readonly float X,Y,Sx,Sy;
    internal readonly (float x,float y)[] Damage,Clash;

    internal HorizontalCut(bool alt,bool core=false)
    {
        var (cx,cy,width,height)=alt
            ? (-1.06895f,-.25820f,4.06551f,2.22255f)
            : (-1.29837f,-.28147f,3.92764f,2.77635f);
        // Unscaled tk2d bounds of hornet_dagger_slash_effect0001 / 0005.
        var (u,v,w,h)=alt
            ? (-1.3828125f,-.4921875f,4.828125f,1.171875f)
            : (-2f,-.1328125f,3.71875f,1.140625f);
        Sx=width/w; Sy=height/h;
        X=cx-u*Sx; Y=cy-v*Sy;

        // KnightCore 1.0.0 Slash / AltSlash, with no reach charms.
        var (x,y,sx,sy)=alt ? (.08f,-.436f,1.25697f,1.422434f) : (-.01f,-.41f,1.601078f,1.645244f);
        if(core){X=x;Y=y+Lift;Sx=sx;Sy=sy;}
        (float,float)[] Map(params (float x,float y)[] points)
        {
            for(int i=0;i<points.Length;i++)
                points[i]=((x+points[i].x*sx-X)/Sx,(y+points[i].y*sy-Y)/Sy);
            return points;
        }
        Damage=alt
            ? Map((-1.2172f,.9806f),(-2.3899f,.5706f),(-2.6464f,-.0792f),(-2.1237f,-.5379f),(-.3672f,-.6932f),(-.2434f,1.0901f))
            : Map((-1.2709f,.7414f),(-1.9154f,.3402f),(-2.0418f,-.175f),(-1.6738f,-.4436f),(-.0747f,-.6419f),(.0079f,.9684f));
        Clash=alt
            ? Map((-1.0717f,1.0284f),(-2.3064f,.5706f),(-2.6357f,-.0519f),(-2.0884f,-.5914f),(-.3923f,-.8808f),(.1108f,.9994f))
            : Map((-1.2709f,.7414f),(-1.9154f,.3402f),(-2.0418f,-.175f),(-1.7475f,-.487f),(-.1562f,-.7891f),(.2109f,1.0156f));
    }
}
