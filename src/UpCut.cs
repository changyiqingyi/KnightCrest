namespace KnightCrest.Combat;

// KnightCore 1.0.0: Attack data: UpSlash. Clash Tink has the same path.
internal static class UpCut
{
    // Raise the shared attack transform, keeping blade, clash and damage aligned.
    internal const float Lift=.85f;
    internal const float Y=.69f+Lift, ScaleX=1.15f, ScaleY=1.4f;
    internal static readonly (float x,float y)[] Polygon=[
        (-.470516f,1.442496f),(.471546f,1.463388f),(1.081783f,.673814f),
        (1.148464f,-.890397f),(-1.285381f,-.865991f),(-1.072254f,.618898f)];
}
