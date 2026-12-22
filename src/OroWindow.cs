namespace KnightCrest.Combat;

// Independent of native dash cooldown. Cancellation never refunds a charge.
internal sealed class OroWindow
{
    internal const int Cooldown=1500, DashFloor=270, StrikeGrace=180, FadeMs=140;
    // Keep the shadow solid during the approach. A committed slash has its
    // own recovery deadline, so don't flash back to normal before it lands.
    internal float Shadow(int now)
    {
        if(!Active || now<Start || now>=Until)return 0f;
        if(!Tail && (Running || Committed))return 1f;
        float t=System.Math.Min(1f,(Until-now)/(float)FadeMs);
        return t*t*(3f-2f*t);
    }
    // Body pigment may linger past the protection cue. Never extend Until.
    internal const int BodyTailMs=120;
    internal float BodyMix(int now)
    {
        if(now<Start)return 0;
        if(Active && !Tail && (Running || Committed))return 1;
        float t=System.Math.Clamp((Until+BodyTailMs-now)/(float)(FadeMs+BodyTailMs),0,1);
        return t*t*(3-2*t);
    }
    // A brief brighter edge on entry settles into a dim outline.
    internal float Rim(int now)
    {
        float shadow=Shadow(now);
        float attack=1f-System.Math.Clamp((now-Start)/100f,0f,1f);
        return shadow*shadow*(.55f+.35f*attack*attack);
    }
    internal int Start { get; private set; }
    internal int Until { get; private set; }
    internal int Ready { get; private set; }
    // Fade before the broad fourth cel switches to the thin wisp at 250ms.
    internal static float TrailOpacity(int age)
    {
        if(age<0)return 0;
        float t=System.Math.Clamp((310-age)/150f,0f,1f);
        return t*t*(3-2*t);
    }
    internal static int TrailFrame(int age)=>age>=0 && age<650 ? age/50 : -1;
    // The leading edge in local atlas coordinates is about -2.6 for
    // frames 0..3. Attach that edge to Hornet through the expansion.
    internal static float TrailAnchor(float origin,float hero,float side)=>
        origin-side*System.Math.Clamp((origin-hero)*side,0f,5.4f);
    internal const float TrailX=1.26f, TrailY=1.32f, TrailPivot=2.24f;
    internal static float TrailSide(bool right)=>right ? -1f : 1f;
    // Recharge Effect waits cooldown - 0.85s. Its frame 17 coincides with readiness.
    internal const int BurstFrame=17, FrameMs=50, FrameCount=21, TailMs=(FrameCount-BurstFrame)*FrameMs;
    internal static int RechargeFrame(int age)
    {
        int elapsed=age-(Cooldown-BurstFrame*FrameMs);
        return elapsed<0 || elapsed>=FrameCount*FrameMs ? -1 : elapsed/FrameMs;
    }
    private bool rechargePending;
    internal bool ConsumeRecharge(int now)
    {
        if(!rechargePending || now<Ready)return false;
        rechargePending=false;
        return now-Ready<150;
    }
    internal bool Running { get; private set; }
    internal bool Active { get; private set; }
    internal bool Committed { get; private set; }
    internal bool Tail { get; private set; }
    internal bool Struck { get; private set; }
    internal bool DashEnded(int now)
    {
        if(!Active || Running || Committed || Tail || now<Start || now>=Until)return false;
        Tail=true;
        // Landing early stops path collection, not the start-relative timer.
        return true;
    }
    // Allow one delayed animation update without protecting the time gap.
    internal bool AwaitingStrike(int now)=>Active && !Tail && (Running || Committed) && now>=Until && now-Until<=40;
    internal bool Strike(int now)
    {
        if(!Active || Struck || now<Start || (!Running && !Committed && !Tail) ||
            (now>=Until && !AwaitingStrike(now)))return false;
        Struck=Tail=true;
        Until=System.Math.Max(Start+DashFloor,now+StrikeGrace);
        return true;
    }
    internal bool Commit(int now)
    {
        if(!Active || Running || Tail || now<Start || now>=Until)return false;
        Committed=true;
        return true;
    }
    internal bool Begin(int now,bool run,int duration)
    {
        if(Active || now<Ready || duration<=0)return false;
        Start=now;
        Ready=now+Cooldown;
        rechargePending=true;
        Tail=Struck=false;
        Running=run;
        Committed=false;
        Until=now+(run?System.Math.Min(duration,DashArt.SprintLeadMs):DashFloor);
        Active=true;
        return true;
    }
    // Physics reaches the last displacement before the FSM opens the hitbox.
    // Keep that final step covered until Strike, even when vx just reached zero.
    internal bool CoversMotion(bool native,bool forward,bool grounded,float distance)=>
        Tail || (Running ? grounded && forward : native || (Committed && (forward || distance>=DashArt.Travel-.001f)));
    internal bool Protects(int now,bool eligible,bool moving)=>
        Active && eligible && moving && now>=Start && now<Until;
    internal void Stop(){Active=Committed=Tail=Struck=false;}
    internal static bool Blocks(bool enemy,bool self,bool forced,int damage)=>
        enemy && !self && !forced && damage>0;
}
