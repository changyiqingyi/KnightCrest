namespace KnightCrest.Combat;

// One launch per airborne interval. A grounded cast may still report ground
// during its first physics frame. Only a later air -> ground edge rearms it.
internal sealed class LiftWindow
{
    // Four full ground jumps in Duo062: 4.729..4.737 units. Measure gain
    // from the first pulse, independently of the direction of entry.
    internal const float Height=4.73f;
    internal static float Speed(float jumpSpeed)=>jumpSpeed*1.09f;
    internal static float Limit(float velocity,float gain,float dt)=>
        velocity<=0 || dt<=0 ? velocity : System.Math.Min(velocity,System.Math.Max(0,Height-gain)/dt);
    // The first pulse starts at 100 ms. Keep a fresh press for the apex.
    internal static bool CanChain(int ms,float age,bool grounded,bool unlocked,bool used)=>
        ms>=400 && age>=0 && age<=.14f && !grounded && unlocked && !used;
    public bool Spent { get; private set; }
    public int Remaining { get; private set; }
    private bool leftFloor;
    public bool Begin(bool grounded,int steps)
    {
        if(Spent || steps<=0)return false;
        Spent=true;
        leftFloor=!grounded;
        Remaining=steps;
        return true;
    }
    public void Observe(bool grounded)
    {
        if(!Spent)return;
        if(!grounded)leftFloor=true;
        else if(leftFloor){Spent=false;Remaining=0;leftFloor=false;}
    }
    public bool Push(bool blocked)
    {
        if(blocked)Remaining=0;
        if(Remaining<=0)return false;
        --Remaining;
        return true;
    }
    public void Stop()=>Remaining=0;
}
