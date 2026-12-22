namespace KnightCrest.Combat;

internal static class BlueRules
{
    internal static float Reach(float native,bool pride)=>native+(pride?.25f:0);
    internal static int Strength(int hit)=>hit>0 ? (int)System.Math.Round(hit*1.5) : hit;
    internal static float Cooldown(float value)=>value*(.25f/.41f);
    internal static float Duration(float value)=>value*(.28f/.35f);
}
