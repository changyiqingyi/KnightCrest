namespace KnightCrest.Combat;

internal static class VioletSelection
{
    internal static bool IsMaster(string? id) =>
        id is "KCGlory" or "KCCyclone" or "KCDash" or "KCGreat";

    // Read the active layout and its parallel save slots, never the extra floating slots.
    // Pick before comparing the requested effect so even duplicated sockets get one winner.
    internal static string? Selected()
    {
        if (!ChargeAccess.Equipped || (int)VioletHeader.Type <= 0) return null;
        const string name = "KnightCrest";
        var crest = ToolItemManager.GetCrestByName(name);
        if (!crest || crest.Slots == null) return null;
        var layout = crest.Slots;
        var slots = PlayerData.instance?.ToolEquips?.GetData(name).Slots;
        if (slots == null) return null;
        for (int i = 0; i < layout.Length && i < slots.Count; i++)
        {
            if (layout[i].Type != VioletHeader.Type) continue;
            var slot = slots[i];
            if (layout[i].IsLocked && !slot.IsUnlocked) continue;
            if (!IsMaster(slot.EquippedTool)) continue;
            var tool = ToolItemManager.GetToolByName(slot.EquippedTool);
            if (tool && tool.IsEquipped) return slot.EquippedTool;
        }
        return null;
    }
}
