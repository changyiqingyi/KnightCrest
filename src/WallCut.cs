namespace KnightCrest.Combat;

// Attack data: WallSlash. Needleforge applies the negative X scale once
// when a slash is assigned to MovesetData.WallSlash.
internal static class WallCut
{
    internal const float X=.04f, Y=-.41f, ScaleX=1.62f, ScaleY=1.645244f;
    internal const float VisualY=Y+HorizontalCut.Lift;
    internal static float LocalY(float y)=>y-HorizontalCut.Lift/ScaleY;
    internal static readonly (float x,float y)[] Damage=[
        (-1.270915f,.741374f),(-1.915404f,.340230f),(-2.041828f,-.175028f),
        (-1.747511f,-.487012f),(-.156250f,-.789062f),(-.068171f,1.015625f)];
    // Clip the two edges meeting the rear vertex (.210938,1.015625)
    // at the damage polygon's inner edge. Silksong also uses this polygon
    // for terrain recoil. Preserve the entire outward edge on either wall.
    internal static readonly (float x,float y)[] Clash=[
        (-1.343750f,.789062f),(-2.1875f,.101562f),(-1.851562f,-.515625f),
        (-.15625f,-.789062f),(-.068171f,-.356164f),(-.068171f,.974951f)];
    internal static bool UseWall(bool equipped,bool sliding,bool grounded,bool scrambling)
        =>equipped && sliding && !grounded && !scrambling;
}
