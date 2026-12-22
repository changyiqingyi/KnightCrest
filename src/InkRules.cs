namespace KnightCrest.Combat;

internal static class InkRules
{
    internal const int Capacity=24;
    // Angles below horizontal decrease as the blade rises. A supplies
    // the release instants, D adds translation to both position and velocity.
    internal const float Gravity=48f;
    // Integrate the D preview's rate over age. Both axes use this clock
    // so speed changes without changing the ballistic curve.
    internal static float Phase(float age)=>
        1.15f*age+.126f*(1f-(float)System.Math.Exp(-age/.12f));
    internal static int Steps(float span)=>System.Math.Max(1,(int)System.Math.Ceiling(span/.02f));
    const float Speed=16f, Wrist=Speed*100f/460f;
    static float Degrees(int i)=>43-21*i;
    internal static float Release(int i)=>(54-Degrees(i))/740f;
    internal static bool Due(int i,float age)=>i<3 && age+.00001f>=Release(i);
    internal static (float x,float y,float vx,float vy) Launch(int i,int side)
    {
        double a=Degrees(i)*System.Math.PI/180;
        float cos=(float)System.Math.Cos(a),sin=(float)System.Math.Sin(a);
        return (side*(.85f+Wrist*Release(i)+2.05f*cos),.48f-2.05f*sin,
                side*(Wrist+Speed*sin),Speed*cos);
    }
    internal static (float width,float shift) Trim(float minus,float plus)=>
        (minus+plus,(plus-minus)*.5f);
    internal static bool Supported(float distance,float alignment)=>
        System.Math.Abs(distance-.14f)<.045f && alignment>.97f;
    internal static int Damage(int needle)=>
        (int)System.Math.Round(needle/2d,System.MidpointRounding.AwayFromZero);
    internal static int Colour(int next,int offset)=>(next+offset)&3;
    // Alpha-weighted centres, measured from the top edge of each W08 mask.
    internal static float Centre(int id)=>id switch
    {
        19=>.50545f,20=>.44390f,22=>.41141f,26=>.45086f,27=>.46254f,_=>.5f
    };
    internal static (float height,float offset) Fit(int id,float width,float aspect,float up)
    {
        float original=width*aspect;
        if(up<.65f)return (original,original*.29f);
        // Foreshorten the paint along the floor normal. Pin its visible mass
        // to the contact plane, independent of the transparent margins.
        float height=width*System.Math.Min(.137f,aspect*.74f);
        return (height,height*(Centre(id)-.5f));
    }
    // Compare in surface coordinates. Adjacent dabs keep their own silhouette.
    internal static bool SameSpot(float alignment,float depth,float along,float oldWidth,float width)=>
        alignment>.98f && System.Math.Abs(depth)<.10f &&
        System.Math.Abs(along)<.33f*System.Math.Min(oldWidth,width) &&
        System.Math.Min(oldWidth,width)>.65f*System.Math.Max(oldWidth,width);
    internal static int Reuse(int count,int match)=>match>=0?match:count>=Capacity?0:-1;
}
