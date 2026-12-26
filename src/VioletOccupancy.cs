using System.Collections.Generic;
using HarmonyLib;

namespace KnightCrest;

// Needleforge's AddValidTypes is bidirectional, and its MultiColorInvalid
// refuses any different-coloured tool when the target custom slot is occupied.
// Keep the forward compatibility (violet accepts red/white) while closing the
// reverse side (master arts stay violet-only) and allowing red/white tools to
// displace the tool currently in the violet socket.
[HarmonyPatch]
internal static class VioletOccupancy
{
    private static readonly System.Reflection.FieldInfo? CrestListField =
        AccessTools.Field(typeof(InventoryItemToolManager), "crestList");
    private static readonly System.Reflection.PropertyInfo? PickedUpToolProp =
        AccessTools.Property(typeof(InventoryItemToolManager), "PickedUpTool");
    private static readonly System.Reflection.FieldInfo? SelectedBeforePickupField =
        AccessTools.Field(typeof(InventoryItemToolManager), "selectedBeforePickup");

    private static IEnumerable<InventoryToolCrestSlot>? Slots(InventoryItemToolManager manager)
    {
        var list=CrestListField?.GetValue(manager) as InventoryToolCrestList;
        return list ? list.GetSlots() : null;
    }

    private static InventoryToolCrestSlot? VioletSlot(InventoryItemToolManager manager)
    {
        if(!Combat.ChargeAccess.Equipped || (int)VioletHeader.Type<=3)return null;
        var slots=Slots(manager);
        if(slots==null)return null;
        foreach(var slot in slots)
            if(slot && slot.Type==VioletHeader.Type && !slot.IsLocked)return slot;
        return null;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(InventoryToolCrestSlot),"IsSlotInvalid")]
    [HarmonyPriority(Priority.Last)]
    private static void SlotInvalid(ToolItemType type,InventoryToolCrestSlot nextSlot,ref bool __result)
    {
        if(!nextSlot || (int)VioletHeader.Type<=3)return;
        // Master arts are violet-only; block the reverse compatibility.
        if(type==VioletHeader.Type && VioletHeader.NativeCompatible(nextSlot.Type))
        {
            __result=true;
            return;
        }
        // Needleforge keeps __result=true for an occupied custom slot. Our
        // violet socket accepts red/white tools, so allow displacement
        // while still honouring the unlock gate.
        if(__result && nextSlot.Type==VioletHeader.Type &&
           nextSlot.EquippedItem!=null && VioletHeader.Accepts(type))
            __result=nextSlot.IsLocked;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(InventoryItemToolManager),"PlaceTool",
        new[]{typeof(InventoryToolCrestSlot),typeof(bool)})]
    [HarmonyPriority(Priority.First)]
    private static bool BlockMasterOutsideViolet(InventoryItemToolManager __instance,
        InventoryToolCrestSlot slot)
    {
        return slot==null || __instance.PickedUpTool==null ||
               __instance.PickedUpTool.Type!=VioletHeader.Type ||
               slot.Type==VioletHeader.Type;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(InventoryItemToolManager),"GetAvailableSlotCount")]
    [HarmonyPriority(Priority.Last)]
    private static void ExcludeNativeForMaster(IEnumerable<InventoryToolCrestSlot> slots,
        ToolItemType? toolType,bool checkEmpty,ref int __result)
    {
        if(toolType!=VioletHeader.Type || (int)VioletHeader.Type<=3 || __result<=0)return;
        foreach(var slot in slots)
        {
            if(!slot || !VioletHeader.NativeCompatible(slot.Type))continue;
            if(slot.IsLocked && !(slot.EquippedItem==null || !checkEmpty))continue;
            __result--;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(InventoryItemToolManager),"GetAvailableSlot")]
    [HarmonyPriority(Priority.Last)]
    private static void MasterOnlyVioletSlot(IEnumerable<InventoryToolCrestSlot> slots,
        ToolItemType toolType,ref InventoryToolCrestSlot __result)
    {
        if(toolType!=VioletHeader.Type || (int)VioletHeader.Type<=3)return;
        if(__result && __result.Type==VioletHeader.Type)return;
        __result=null!;
        foreach(var slot in slots)
            if(slot && slot.Type==VioletHeader.Type && !slot.IsLocked && slot.EquippedItem==null)
                __result=slot;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(InventoryItemToolManager),"TryPickupOrPlaceTool",
        new[]{typeof(ToolItem)})]
    [HarmonyPriority(Priority.Last)]
    private static bool DisplaceViolet(InventoryItemToolManager __instance,ToolItem tool,ref bool __result)
    {
        if(!tool || !VioletHeader.Accepts(tool.Type) || __instance.IsHeroCursed)return true;
        var slot=VioletSlot(__instance);
        if(!slot || slot.EquippedItem==null)return true;
        // Selecting a new red/white or master tool while the violet socket is
        // occupied: displace the old tool directly instead of letting the
        // native pickup fail on "no empty slot" (which also leaves EquipState
        // set to PlaceTool and can confuse subsequent clicks).
        if(PickedUpToolProp?.CanWrite!=true)return true;
        PickedUpToolProp.SetValue(__instance,tool);
        // PlaceTool only plays the tool tween from the originally selected
        // list item when selectedBeforePickup is set; the native pickup path
        // normally assigns it before calling PlaceTool.
        SelectedBeforePickupField?.SetValue(__instance,__instance.CurrentSelected);
        __instance.PlaceTool(slot,true);
        // DoPress calls ReportFailure on false. Check the actual slot first:
        // another plugin may reject placement even after we select the tool.
        __result=slot.EquippedItem==tool;
        if(__result)__instance.RefreshTools();
        else if(__instance.PickedUpTool==tool)PickedUpToolProp.SetValue(__instance,null);
        return false;
    }
}
