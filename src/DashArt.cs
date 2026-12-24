namespace KnightCrest.Combat;

// 7 source frames at 20 Hz. Resample without interpolation to separate the
// 140 ms contact from the 250 ms pose and the two remaining cosmetic frames.
internal static class DashArt
{
    internal const int Rate=200, Samples=70, First=1, Last=29, Tail=50;
    internal static int Source(int i)=>i/10;
    internal static bool Trigger(int i)=>i==First || i==Last;
    // KIS Home runs 4, 5 and 8. Keep the same art and align its root at strike.
    internal const float Reach=7.3429f, Rear=1.0808f, Top=1.0330f, Low=-1.0934f;
    internal const float Travel=5.2f;
    internal const int StrikeMs=265;
    // A running release spends only a short lead at the existing speed.
    // Allow L to come up just before attack, only while still moving forward.
    internal const int SprintLeadMs=90;
    internal static float SprintCarry(bool eligible,bool right,float vx,int sinceSprint)
    {
        if(!eligible || sinceSprint<0 || sinceSprint>80 || (right?vx:-vx)<1f) return 0;
        return System.Math.Clamp(vx,-Speed,Speed);
    }
    internal const float Speed=20f, Drift=.90f;
    // Same total budget as the calibrated ground dash (5.2 + .9). Air dash
    // flags end very early, while Hornet is still travelling at dash speed.
    // Carry only existing forward momentum, never restart from rest.
    internal static bool ContinueAir(int direction,bool facingRight,bool blocked,
        float vx,float displacement,int elapsed)
        => direction==(facingRight?1:-1) && !blocked && vx*direction>0 &&
           displacement*direction>=0 && System.Math.Abs(displacement)<Travel &&
           elapsed>=0 && elapsed<StrikeMs;
    // Average the fitted exponential over one physics step. Never restart a
    // blocked dash, reverse velocity or add speed to a late buffered release.
    internal static float Coast(float velocity,float remaining,float step)
    {
        if(remaining<=0 || step<=0)return 0;
        // Do not starve the first recovery step on a fractional last step.
        float cap=System.Math.Clamp(remaining/step,Recover(Speed,0,step),Speed);
        return System.Math.Clamp(velocity,-cap,cap);
    }
    internal static float Recover(float velocity,float age,float step)
    {
        const double k=14.0, end=ArtClock.DashDuration/1000.0;
        if(step<=0 || age>=end || age<0)return 0;
        double next=System.Math.Min(end,age+step);
        float cap=(float)(Drift*(System.Math.Exp(-k*age)-System.Math.Exp(-k*next))
                  /((1-System.Math.Exp(-k*end))*step));
        return System.Math.Clamp(velocity,-cap,cap);
    }
    internal const float X=-.68f,Y=0f,Scale=1.3162083f;
    internal static (float x,float y) Local(float x,float y)=>((x-X)/Scale,(y-Y)/Scale);
}
