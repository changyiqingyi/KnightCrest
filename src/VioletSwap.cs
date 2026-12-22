using HarmonyLib;
using TeamCherry.Localization;
using TeamCherry.NestedFadeGroup;
using Change = InventoryItemToolManager.CanChangeEquipsTypes;

namespace KnightCrest;

[HarmonyPatch(typeof(InventoryItemToolManager))]
internal static class VioletSwap
{
    // Both the slot and the tool list pass their own colour. Never patch
    // the parameterless bench check shared by crest selection and crafting.
    private static bool Allowed(InventoryItemToolManager manager, ToolItemType type) =>
        (int)VioletHeader.Type > 0 && type == VioletHeader.Type &&
        Combat.ChargeAccess.Equipped && !manager.IsHeroCursed;

    [HarmonyPrefix]
    [HarmonyPatch("CanChangeEquips", new[]{typeof(ToolItemType),typeof(Change),typeof(LocalisedString)})]
    private static bool Check(InventoryItemToolManager __instance, ToolItemType __0,
        Change __1, ref bool __result)
    {
        if(__1 != Change.Regular || !Allowed(__instance,__0)) return true;
        __result=true;
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch("SetDisplay", new[]{typeof(InventoryItemSelectable)})]
    private static void Prompt(InventoryItemToolManager __instance, InventoryItemSelectable __0,
        NestedFadeGroupBase ___equipPrompt, bool ___showEquipPrompt)
    {
        if(!___showEquipPrompt || !___equipPrompt || !__0)return;
        if(__0 is InventoryToolCrestSlot slot && Allowed(__instance,slot.Type) ||
           __0 is InventoryItemTool tool && tool.ItemData && Allowed(__instance,tool.ItemData.Type))
            ___equipPrompt.AlphaSelf=1f;
    }
}
