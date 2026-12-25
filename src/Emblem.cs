using System.IO;
using HarmonyLib;
using Needleforge;
using Needleforge.Data;
using UnityEngine;

namespace KnightCrest;

internal static class Emblem
{
    private const int Width=1024, Height=1536;
    // Filled native tools are 1.5 units wide. The closest two centers are 252 px apart.
    private const float Ppu=162f;
    internal static (Sprite Main, Sprite Small, Sprite Glow) Load()
    {
        using var stream=typeof(Emblem).Assembly.GetManifestResourceStream("KnightCrest.png")
            ?? throw new FileNotFoundException("KnightCrest.png");
        using var bytes=new MemoryStream();
        stream.CopyTo(bytes);
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,true) {
            name="KnightCrest.PureNail", wrapMode=TextureWrapMode.Clamp,
            filterMode=FilterMode.Trilinear, hideFlags=HideFlags.HideAndDontSave
        };
        if(!ImageConversion.LoadImage(tex,bytes.ToArray(),true) || tex.width!=Width || tex.height!=Height)
            throw new InvalidDataException("Invalid KnightCrest.png");
        Sprite Make(float scale)
        {
            var s=Sprite.Create(tex,new Rect(0,0,Width,Height),new Vector2(.5f,.5f),scale,0,SpriteMeshType.FullRect);
            s.name=tex.name+"."+scale;
            s.hideFlags=HideFlags.HideAndDontSave;
            return s;
        }
        // The game halves slot coordinates in silhouette mode. Shrink the whole
        // thumbnail below, keeping the artwork at the native 2:1 PPU ratio.
        var small=Make(Ppu*2);
        return (Make(Ppu),small,small);
    }

    internal static ToolItemType Configure(CrestData crest)
    {
        var violet=NeedleforgePlugin.AddToolColor("KnightCrestViolet",new Color32(218,155,255,255),false);
        // Red and white (Skill) tools can also sit in the violet socket,
        // swapping freely with our four master arts. Needleforge's
        // MultiSlot / MultiSlotNav read this same ValidTypes list for list
        // filtering, selection, placement and navigation.
        violet.AddValidTypes(ToolItemType.Red, ToolItemType.Skill);
        // Pixel coordinates measured from the top left of the full inventory sprite.
        static Vector2 At(float x,float y)=>new((x-Width/2)/Ppu,(Height/2-y)/Ppu);
        var top=crest.AddBlueSlot(At(737,228.75f),false);
        var left=crest.AddBlueSlot(At(397,470),false);
        var right=crest.AddBlueSlot(At(789,580.75f),false);
        var goldLeft=crest.AddYellowSlot(At(279.5f,867),false);
        var goldRight=crest.AddYellowSlot(At(651.5f,918.75f),false);
        var guard=crest.AddToolSlot(violet.Type,AttackToolBinding.Neutral,At(538,681.5f),false);

        crest.SetSlotNavigation(top,left:left,down:right);
        crest.SetSlotNavigation(left,up:top,right:guard,down:goldLeft);
        crest.SetSlotNavigation(right,up:top,left:guard,down:goldRight);
        crest.SetSlotNavigation(guard,up:left,left:goldLeft,right:right,down:goldRight);
        crest.SetSlotNavigation(goldLeft,up:left,right:guard,down:goldRight);
        crest.SetSlotNavigation(goldRight,up:guard,left:goldLeft,right:right);
        VioletHeader.Type=violet.Type;
        VioletHeader.Data=violet;
        return violet.Type;
    }

    // 26 source pixels from the canvas midpoint to the purple socket.
    // Scroll animations rewrite x every frame. Apply once per fresh position.
    private static InventoryToolCrest? shifted;
    private static void Offset(InventoryToolCrest item,bool preview,bool fresh)
    {
        if(fresh && shifted==item) shifted=null;
        if((shifted==item)==preview)return;
        var p=item.transform.localPosition;
        p.x+=(preview?-1:1)*26f*.67f/Ppu;
        item.transform.localPosition=p;
        shifted=preview?item:null;
    }
    [HarmonyPatch(typeof(InventoryToolCrestList),"UpdateCrestPositions")]
    internal static class PreviewPosition
    {
        static void Postfix(InventoryToolCrestList __instance, InventoryItemToolManager ___manager)
        {
            if(shifted && shifted!=__instance.CurrentCrest) shifted=null;
            var item=__instance.CurrentCrest;
            if(item && item.gameObject.name=="KnightCrest" && ___manager)
                Offset(item,___manager.EquipState==InventoryItemToolManager.EquipStates.SwitchCrest,true);
        }
    }

    // Both pages use the current crest sprite. Change the native tween target
    // for the entire hierarchy so icons, highlights and backing scale together.
    [HarmonyPatch(typeof(InventoryToolCrest),"TransitionDisplayState")]
    internal static class DisplayScale
    {
        static void Prefix(InventoryToolCrest __instance, InventoryItemToolManager ___manager,
            ref Vector3 __1, bool __2)
        {
            if(!___manager || __instance.gameObject.name!="KnightCrest") return;
            bool selecting=___manager.EquipState==InventoryItemToolManager.EquipStates.SwitchCrest;
            // 610 px tall in the 745 px capture. Keep within the 480 px text gap.
            Offset(__instance,__2 && selecting,false);
            float factor=!__2 ? .80f : selecting ? .67f : .95f;
            __1=new Vector3(__1.x*factor,__1.y*factor,__1.z);
        }
    }

    // The list shares one text renderer across all crests. Keep the native
    // vertical alignment and restore the original layout before switching.
    [HarmonyPatch(typeof(InventoryToolCrestList),"SetCurrentCrest")]
    internal static class Caption
    {
        private static TMProOld.TextMeshPro? active;
        private static TMProOld.TextAlignmentOptions saved;
        private static float originalX;
        internal static void Restore()
        {
            if(active)
            {
                active!.alignment=saved;
                var t=active.transform;
                var p=t.localPosition;
                p.x=originalX;
                t.localPosition=p;
            }
            active=null;
        }
        static void Prefix()=>Restore();
        static void Postfix(InventoryToolCrest __0, TMProOld.TextMeshPro ___crestDescriptionDisplay,
            TMProOld.TextMeshPro[] ___crestNameDisplays)
        {
            var desc=___crestDescriptionDisplay;
            if(!__0 || __0.gameObject.name!="KnightCrest" || !desc || ___crestNameDisplays==null)return;
            var title=System.Array.Find(___crestNameDisplays,x=>x && x.gameObject.activeInHierarchy);
            if(!title || !desc.gameObject.activeInHierarchy)return;
            active=desc;
            saved=desc.alignment;
            originalX=desc.transform.localPosition.x;
            desc.alignment=(TMProOld.TextAlignmentOptions)(((int)saved/4)*4+1);
            desc.ForceMeshUpdate();
            title.ForceMeshUpdate();
            var a=title.textBounds;
            var b=desc.textBounds;
            if(a.size.x<=0 || b.size.x<=0)return;
            float offset=title.transform.TransformPoint(a.center).x-desc.transform.TransformPoint(b.center).x;
            if(Mathf.Abs(offset)<desc.transform.TransformVector(Vector3.right*b.size.x).magnitude*.5f)
                desc.transform.position+=Vector3.right*offset;
        }
    }

    [HarmonyPatch(typeof(PlayerData),"SetupExistingPlayerData")]
    internal static class LegacySlots
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void AfterLoad(PlayerData __instance)
        {
            var equips=__instance.ToolEquips;
            const string name="KnightCrest";
            if(!equips.GetValidNames().Contains(name)) return;
            var data=equips.GetData(name);
            // Original order: skill, red, blue, yellow. Keep the last two positions.
            if(data.Slots?.Count!=4) return;
            // Do not migrate a custom four-slot layout as a legacy development save.
            var current=ToolItemManager.GetCrestByName(name);
            if((current && current.Slots?.Length==data.Slots.Count) || data.Slots.Exists(s=>Combat.VioletSelection.IsMaster(s.EquippedTool))) return;
            var empty=new ToolCrestsData.SlotData { IsUnlocked=true };
            data.Slots=new() { empty,empty,data.Slots[2],data.Slots[3],empty,empty };
            equips.SetData(name,data);
        }
    }
}
