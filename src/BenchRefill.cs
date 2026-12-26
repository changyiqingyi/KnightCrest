using HarmonyLib;

namespace KnightCrest.Combat;

// KnightCrest-only bench behaviour: refill every unlocked tool for free,
// including liquid reserves, without touching the native currency-consuming
// replenish path. Other crests keep the vanilla rules.
[HarmonyPatch]
internal static class BenchRefill
{
    // The bench FSM can start with DoReplenish false; forcing it on for our
    // crest makes the refill happen on the first bench frame, not after a
    // crest switch.
    [HarmonyPrefix]
    [HarmonyPatch(typeof(HutongGames.PlayMaker.Actions.TryReplenishTools),"get_IsTrue")]
    private static void ForceBench(HutongGames.PlayMaker.Actions.TryReplenishTools __instance)
    {
        if(!ChargeAccess.Equipped || __instance.DoReplenish==null || __instance.Method==null)return;
        if((ToolItemManager.ReplenishMethod)__instance.Method.Value!=ToolItemManager.ReplenishMethod.Bench)return;
        __instance.DoReplenish.Value=true;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(ToolItemManager),"TryReplenishTools")]
    private static bool FreeRefill(bool doReplenish,ToolItemManager.ReplenishMethod method,ref bool __result)
    {
        if(!ChargeAccess.Equipped || !doReplenish ||
           method is not (ToolItemManager.ReplenishMethod.Bench or ToolItemManager.ReplenishMethod.BenchSilent))return true;
        var data=PlayerData.instance;
        if(data==null)return true;
        bool changed=false;
        foreach(var tool in ToolItemManager.GetUnlockedTools())
        {
            if(!tool)continue;
            int max=ToolItemManager.GetToolStorageAmount(tool);
            var entry=data.GetToolData(tool.name);
            if(entry.AmountLeft<max)
            {
                entry.AmountLeft=max;
                data.SetToolData(tool.name,entry);
                changed=true;
            }
            if(tool is ToolItemStatesLiquid liquid)
            {
                var reserve=liquid.LiquidSavedData;
                if(reserve.RefillsLeft< liquid.RefillsMax || reserve.UsedExtra)
                {
                    liquid.RefillRefills(false);
                    changed=true;
                }
            }
        }
        __result=changed;
        if(changed)
        {
            ToolItemManager.ReportAllBoundAttackToolsUpdated();
            ToolItemManager.SendEquippedChangedEvent(true);
        }
        return false;
    }
}
