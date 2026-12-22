namespace KnightCrest.Combat;

// Store only what was true at the accepted release, never the next Update.
internal sealed class ReleaseTicket
{
    private Art pending;
    private float stamp;
    internal bool Rise { get; private set; }
    public void Clear() { pending=Art.None; Rise=false; }
    public void Capture(Art art, float time, bool up=false, bool down=false)
    {
        pending=art; stamp=time;
        Rise=art==Art.CycloneSlash && up && !down;
    }
    public Art Consume(float time)
    {
        var age = time - stamp;
        var result = age >= 0 && age <= .35f ? pending : Art.None;
        Clear();
        return result;
    }
}

internal enum Cue { Wait, DashStrike, Pulse, End, Abort }

// Durations are game time in ms. The 250 ms cyclone art loop repeats
// independently of the 450 ms spin timer. Pulse offsets require dummy validation.
internal sealed class ArtClock
{
    public const int DashWaitLimit=350, DashDuration=250;
    public const int Windup=100, BaseSpin=450, Extension=300, MaxSpin=1200, Recovery=100;
    public const int MaxExtensions=3;
    private static readonly int[] Offsets = {100,300,500,700,900,1100};
    // A stall may skip scheduled offsets, never the first animation cue.
    private int nextOffset;
    public int Delivered { get; private set; }
    public int Extra { get; private set; }
    public int EndTime => Windup + System.Math.Min(MaxSpin,BaseSpin+Extra*Extension) + Recovery;
    public bool InRecovery => elapsed >= EndTime-Recovery;
    // Hover Start clamps once. Extend clamps each tick until its Wait returns to Spin.
    public bool Braking => art==Art.CycloneSlash && !closed && !InRecovery &&
        (hoverStart || elapsed-lastExtend<CycloneAir.BrakeMs);
    private bool hoverStart;
    private int elapsed, last=-1, lastExtend=-1000, strike=-1;
    private bool closed;
    private readonly Art art;
    public ArtClock(Art selected) { art=selected; }
    public Cue Tick(int now, bool dashActive=false, bool press=false, bool cancel=false)
    {
        if(closed) return Cue.Wait;
        if(cancel || now<0 || now<last) return Close(Cue.Abort);
        last=elapsed=now;
        if(art==Art.DashSlash)
        {
            if(strike<0)
            {
                if(now>DashWaitLimit) return Close(Cue.Abort);
                if(dashActive) return Cue.Wait;
                strike=now;
                Delivered=1;
                return Cue.DashStrike;
            }
            return now-strike>=DashDuration ? Close(Cue.End) : Cue.Wait;
        }
        if(art!=Art.CycloneSlash) return Close(Cue.Abort);
        if(now>=EndTime) return Close(Cue.End);
        hoverStart=press && now<Windup;
        if(press && now>=Windup && !InRecovery && now-lastExtend>=CycloneAir.BrakeMs)
        {
            lastExtend=now;
            if(Extra<MaxExtensions)Extra++;
        }
        if(nextOffset<3+Extra && now>=Offsets[nextOffset] && !InRecovery)
        {
            Delivered++;
            // A long stalled frame must not deliver a burst of retroactive hits.
            while(nextOffset<3+Extra && now>=Offsets[nextOffset]) nextOffset++;
            return Cue.Pulse;
        }
        return Cue.Wait;
    }
    private Cue Close(Cue cue) { closed=true;return cue; }
}

internal static class CycloneAir
{
    internal const int BrakeMs=250;
    internal const float Drift=6f, SlowFall=4f;
    internal static float Horizontal(bool left,bool right) =>
        left==right ? 0f : left ? -Drift : Drift;
    internal static int Turn(bool follow,bool facingRight,bool left,bool right)
    {
        if(!follow || left==right || facingRight==right)return 0;
        return right ? 1 : -1;
    }
    // Use the native fall limit. Supply acceleration only if the FSM suspended gravity.
    internal static float Vertical(float vy,float terminal,float missingGravity,float dt,bool braking)
    {
        float limit=braking ? System.Math.Min(terminal,SlowFall) : terminal;
        float falling=vy-missingGravity*dt;
        return System.Math.Max(-System.Math.Max(0f,limit),falling);
    }
}

internal static class CyclonePlayback
{
    // One body revolution per five-frame, 20 Hz effect cycle.
    internal const int CycleMs=250, TurnFrames=6, RecoverFrames=3;
    internal const float TurnFps=1000f*TurnFrames/CycleMs;
    internal const float RecoverFps=1000f*RecoverFrames/ArtClock.Recovery;
}
