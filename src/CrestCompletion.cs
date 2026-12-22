using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace KnightCrest;

[HarmonyPatch(typeof(PlayerData),"CountGameCompletion")]
internal static class CrestCompletion
{
    internal static BepInEx.Logging.ManualLogSource Log=null!;
    // Filter before the native CountKey grouping. Inventory and quest queries
    // still see the complete list of unlocked tools.
    static IEnumerable<ToolItem> ForProgress(IEnumerable<ToolItem> unlocked)
    {
        var list=unlocked.ToList();
        list.RemoveAll(t=>t && Combat.BlueTools.Owns(t.name));
        return list;
    }

    static int WithoutKnight(int total)
    {
        int count=ToolItemManager.GetAllCrests().Count(c=>c && c.name=="KnightCrest"
            && !c.IsHidden && c.IsBaseVersion && c.IsUnlocked);
        return System.Math.Max(0,total-count);
    }

    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code=instructions.ToList();
        var tools=AccessTools.Method(typeof(ToolItemManager),"GetUnlockedTools");
        var crests=AccessTools.Method(typeof(ToolItemManager),"GetUnlockedCrestsCount");
        if(code.Count(i=>i.Calls(tools))!=1 || code.Count(i=>i.Calls(crests))!=1)
        {
            Log.LogWarning("KC completion method changed, leaving native count intact");
            return code;
        }
        foreach(var pair in new[]{(tools,nameof(ForProgress)),(crests,nameof(WithoutKnight))})
            code.Insert(code.FindIndex(i=>i.Calls(pair.Item1))+1,
                new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(CrestCompletion),pair.Item2)));
        return code;
    }
}
