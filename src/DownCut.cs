namespace KnightCrest.Combat;

// Attack data: DownSlash and its Clash Tink share this local polygon.
internal static class DownCut
{
    // Wanderer signals Bounce two 25 Hz frames after damage opens. Keep our
    // opening frame and use the nearest 120 Hz sample, then close on a miss.
    internal const int Open=4, Bounce=14, Close=15;
    internal static bool Trigger(int sample)=>sample is Open or Bounce or Close;
    internal static string Event(int sample)=>sample==Bounce?"Bounce":"";
    internal const float X=.16f, Y=-1.59f, ScaleX=1.125f, ScaleY=1.28002f;
    internal static readonly (float x,float y)[] Polygon=[
        (1.278316f,.606582f),(1.119068f,-.876593f),(.587543f,-1.621666f),
        (-.447209f,-1.646073f),(-1.069615f,-.731264f),(-1.382053f,.637094f)];
}
