namespace KnightCrest.Combat;

internal enum Art { None, GreatSlash, DashSlash, CycloneSlash }

// The caller supplies a single release edge, not the state of the held button.
// Pure rules only: no writes to vanilla ability flags or charge timers.
internal static class ArtRules
{
    internal static bool InDash(bool ground, bool air, bool sprint, bool back, bool harpoon, bool special) =>
        (ground || air) && !sprint && !back && !harpoon && !special;
    public const float ChargeSeconds = 0.75f;
    // Preserve the native quick-tool time ratio on top of our base time.
    internal static float ChargeLimit(float native,float normal) =>
        normal>0 && native>0 && native<normal ? ChargeSeconds*(native/normal) : ChargeSeconds;

    // Apply to the base nail multiplier before the engine rounds the hit.
    internal static (float damage,float x,float y) WithGlory(Art art,bool active,bool strength,bool pride,float x,float y)
    {
        var damage=art==Art.CycloneSlash ? 1.25f : 2.5f;
        if(!active)return (damage,1f,1f);
        float bonus=pride ? .25f : 0f;
        return (damage*(strength?1.5f:1f),x+bonus,y+bonus);
    }

    public static Art OnRelease(bool equipped, bool canAct, float elapsed,
        bool hasDash, bool dashing, bool vertical, float limit=ChargeSeconds)
    {
        if (!equipped || !canAct || !(elapsed >= limit)) return Art.None;
        if (hasDash && dashing) return Art.DashSlash;
        return vertical ? Art.CycloneSlash : Art.GreatSlash;
    }
}

// Only a real dash during this charge can arm the grace period.
// Sprint frames never extend it. Use scaled game time so pausing is harmless.
internal sealed class DashGrace
{
    internal const int LimitMs=250;
    private int? lastDash;
    private int owner;
    private bool airborne;
    public void Clear() => lastDash=null;
    public void Observe(int hero,int now,bool dash,bool air,bool valid)
    {
        if(!valid || owner!=hero || now<lastDash || now-lastDash>LimitMs) Clear();
        if(!valid || !dash) return;
        owner=hero;
        lastDash=now;
        airborne=air;
    }
    public int Consume(int hero,int now,bool allowed,out bool air)
    {
        Observe(hero,now,false,false,allowed);
        air=lastDash.HasValue && airborne;
        var age=lastDash.HasValue ? now-lastDash.Value : -1;
        Clear();
        return age;
    }
}
