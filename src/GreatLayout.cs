namespace KnightCrest.Combat;

// KnightCore Great Slash uses a centered atlas frame. Convert hit points back
// into that frame so that the template's geometry is unchanged in hero space.
internal static class GreatLayout
{
    internal const int Frames=16, Rate=40;
    internal const float X=-.68f, Scale=1.3162083f;
    internal static int Source(int slot)=>(slot+4)%Frames;
    internal static bool Trigger(int slot)=>slot==2 || slot==9;
    internal static (float x,float y) Local(float x,float y)=>((x-X)/Scale,y/Scale);
}
