namespace KnightCrest.Combat;

// Both Hollow Knight and KIS accept a held press through step five inclusive.
// Track only the queue created by an ordinary dash, never synthesize a swing.
internal sealed class DashQueue
{
    internal const int Limit=5;
    private bool pending;
    internal void Reset()=>pending=false;
    internal void Press(bool dash,bool queued)=>pending=dash && queued;
    internal bool Expired(bool equipped,bool queued,int steps)
    {
        if(!equipped || !queued)Reset();
        if(!pending || steps<=Limit)return false;
        Reset();
        return true;
    }
}
