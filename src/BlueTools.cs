using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using Needleforge;
using Needleforge.Data;
using TeamCherry.Localization;
using UnityEngine;

namespace KnightCrest.Combat;

internal static class BlueTools
{
    private static ToolData steady=null!, pride=null!, strength=null!, quick=null!, glory=null!, mato=null!, oro=null!, sheo=null!;
    private static ManualLogSource log=null!;
    // List entries and equipped icons use different renderers. Keep the
    // same texture and centered pivot, with an independent size per view.
    private static readonly Dictionary<Sprite,Sprite> equippedIcons=new();
    [HarmonyPatch(typeof(InventoryToolCrestSlot),"get_ItemSprite")]
    private static class SlotIcon
    {
        static void Postfix(ref Sprite __result)
        {
            if(__result && equippedIcons.TryGetValue(__result,out var fitted))
                __result=fitted;
        }
    }

    private static Texture2D? masters;
    private static Texture2D LoadMasters()
    {
        const string asset="MastersAB.png";
        using var stream=typeof(BlueTools).Assembly.GetManifestResourceStream(asset)
            ?? throw new System.IO.FileNotFoundException(asset);
        using var data=new System.IO.MemoryStream();
        stream.CopyTo(data);
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,true) {
            name="KC Masters AB",wrapMode=TextureWrapMode.Clamp,
            filterMode=FilterMode.Trilinear,hideFlags=HideFlags.HideAndDontSave
        };
        if(!ImageConversion.LoadImage(tex,data.ToArray(),true) || tex.width!=1254 || tex.height!=1254)
            throw new System.IO.InvalidDataException(asset);
        return tex;
    }

    private static Sprite ArtIcon(string master)
    {
        if(!masters)masters=LoadMasters();
        var tex=masters!;
        // Unity UVs start at the bottom. Keep the painted arcs centered at
        // both sizes and leave transparent padding for trilinear filtering.
        bool dash=master=="Oro";
        var rect=dash ? new Rect(0,663,1216,448) : new Rect(42,110,1152,448);
        var pivot=new Vector2(.5f,.47f);
        Sprite Make(float width,string label)
        {
            var icon=Sprite.Create(tex,rect,pivot,rect.width/width,0,SpriteMeshType.FullRect);
            icon.name="KC "+master+" "+label;
            icon.hideFlags=HideFlags.HideAndDontSave;
            return icon;
        }
        var list=Make(1.55f,"list");
        equippedIcons[list]=Make(1.51f,"slot");
        return list;
    }

    internal static void Register(Harmony harmony,ManualLogSource logger,string sheet,ToolItemType purple)
    {
        log=logger;
        ToolData Add(string key,int id,ToolItemType color=ToolItemType.Blue)
        {
            Sprite? sprite=null;
            if(key=="Cyclone" || key=="Dash")sprite=ArtIcon(key=="Dash"?"Oro":"Mato");
            else if(key=="Great")
            {
                var tex=SheoPaint.Icon();
                Sprite Make(float width,string label)
                {
                    var img=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.49f,.5f),
                        tex.width/width,0,SpriteMeshType.FullRect);
                    img.name="KC Sheo "+label;
                    img.hideFlags=HideFlags.HideAndDontSave;
                    return img;
                }
                // Sheo's tall arc occupies more of the circle than the two horizontal arts.
                const float fit=.90f;
                sprite=Make(1.48f*fit,"list");
                equippedIcons[sprite]=Make(1.43f*fit,"slot");
            }
            else if(id>=0)
            {
                var source=CombatBank.Data.Icon(id);
                if(source)
                {
                    var rect=source!.rect;
                    Sprite MakeIcon(float size,string label)
                    {
                        var icon=Sprite.Create(source.texture,rect,new Vector2(.5f,.5f),
                            Mathf.Max(rect.width,rect.height)/size,0,SpriteMeshType.FullRect);
                        icon.name="KC "+source.name+" "+label;
                        icon.hideFlags=HideFlags.HideAndDontSave;
                        return icon;
                    }
                    sprite=MakeIcon(1.22f,"list");
                    equippedIcons[sprite]=MakeIcon(1.29f,"slot");
                }
            }
            var tool=NeedleforgePlugin.AddTool("KC"+key,color,
                new LocalisedString(sheet,key+"_NAME"),new LocalisedString(sheet,key+"_DESC"),sprite);
            tool.UnlockedAtStart=true;
            return tool;
        }
        pride=Add("Pride",13);
        strength=Add("Strength",25);
        quick=Add("Quick",32);
        glory=Add("Glory",26,purple);
        mato=Add("Cyclone",-1,purple);
        oro=Add("Dash",-1,purple);
        sheo=Add("Great",-1,purple);
        steady=Add("Steady",14,ToolItemType.Yellow);
        harmony.PatchAll(typeof(SteadyBody));
        var maker=AccessTools.TypeByName("Needleforge.Makers.ToolMaker");
        var create=maker==null ? null : AccessTools.Method(maker,"CreateBasicTool");
        if(create!=null)harmony.Patch(create,prefix:new HarmonyMethod(typeof(BlueTools),nameof(Reuse)));
        else log.LogWarning("KC duplicate guard unavailable");
        harmony.PatchAll(typeof(HeroAnimSpeed));
        harmony.PatchAll(typeof(SlotIcon));
        harmony.PatchAll(typeof(Size));
        harmony.PatchAll(typeof(Power));
        harmony.PatchAll(typeof(Speed));
    }

    // A second manager Awake can reuse the same ToolItemList. Never suppress
    // creation in a fresh list, or touch another mod's tools.
    internal static bool Owns(string name)=>name is "KCSteady" or "KCQuick" or "KCPride" or "KCStrength" or "KCGlory" or "KCCyclone" or "KCDash" or "KCGreat";

    private static bool Reuse(string __2,ref ToolItemBasic __result)
    {
        if(!Owns(__2))return true;
        if(ToolItemManager.GetToolByName(__2) is not ToolItemBasic existing || !existing)return true;
        __result=existing;
        return false;
    }

    internal static bool SheoEquipped()=>Purple("KCGreat",sheo);
    internal static bool OroEquipped()=>Purple("KCDash",oro);
    internal static bool MatoEquipped()=>Purple("KCCyclone",mato);
    private static bool Purple(string name,ToolData item)
    {
        return VioletSelection.Selected()==name && item.IsEquipped;
    }

    internal static (float damage,Vector2 range) ArtStats(Art art)
    {
        bool active=Purple("KCGlory",glory);
        bool claw=active && GlobalSettings.Gameplay.LongNeedleTool.IsEquipped;
        var mult=claw ? GlobalSettings.Gameplay.LongNeedleMultiplier : Vector2.one;
        var stats=ArtRules.WithGlory(art,active,active && strength.IsEquipped,active && pride.IsEquipped,mult.x,mult.y);
        return (stats.damage,new Vector2(stats.x,stats.y));
    }

    // Whitelist ordinary player attacks only. ChargeSlash, spells, tools and
    // other damage sources do not qualify, even when wielded by the hero.
    internal static bool PrideEquipped=>pride!=null && pride.IsEquipped;
    internal static bool SteadyEquipped=>steady!=null && steady.IsEquipped;
    static bool Ordinary(GameObject obj,out bool vertical)
    {
        vertical=false;
        var hero=HeroController.UnsafeInstance;
        if(!hero || hero.CurrentConfigGroup is not { } c || !obj)return false;
        bool Under(GameObject root)=>root && (obj==root || obj.transform.IsChildOf(root.transform));
        if(Under(c.ChargeSlash))return false;
        vertical=Under(c.UpSlashObject)||Under(c.AltUpSlashObject)||Under(c.DownSlashObject)||Under(c.AltDownSlashObject);
        return vertical || Under(c.NormalSlashObject)||Under(c.AlternateSlashObject)||Under(c.WallSlashObject)||
            Under(c.DashStab)||Under(c.DashStabAlt);
    }

    [HarmonyPatch(typeof(NailAttackBase),"OnSlashStarting")]
    static class Size
    {
        static void Postfix(NailAttackBase __instance,Vector3 ___scale)
        {
            var obj=__instance.gameObject;
            // The cast already included Longclaw. Override the game's second
            // scale pass on these three private hitboxes only.
            if(ChargeAccess.Equipped && obj.name is ("Knight Great Slash" or "KC Dash Slash" or "KC Cyclone"))
            {
                __instance.transform.localScale=___scale;
                return;
            }
            if(!Ordinary(obj,out bool vertical))return;
            bool bonus=pride.IsEquipped;
            bool knight=ChargeAccess.Equipped;
            bool claw=GlobalSettings.Gameplay.LongNeedleTool.IsEquipped;
            if(!bonus && !(knight && claw))return;
            // Other crests keep their native overrides. Needleforge claims
            // Longneedle in its travel component even for stationary slashes.
            var v=__instance.transform.localScale;
            if(knight)
            {
                v=___scale;
                if(claw)
                {
                    var mult=GlobalSettings.Gameplay.LongNeedleMultiplier;
                    v.x*=vertical?mult.y:mult.x;
                    v.y*=vertical?mult.x:mult.y;
                }
            }
            float delta=BlueRules.Reach(1,bonus)-1;
            v.x+=___scale.x*delta;
            v.y+=___scale.y*delta;
            __instance.transform.localScale=v;
        }
    }

    // Apply once to the integer damage on the outgoing hit. This is after
    // the native damage stack and before dispatch to enemies or the dummy.
    [HarmonyPatch(typeof(DamageEnemies),"DoDamage",new[]{typeof(GameObject),typeof(bool)})]
    static class Power
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            instructions=ImpactRules.AdjustDirection(instructions,log);
            var field=AccessTools.Field(typeof(HitInstance),"DamageDealt");
            var code=new List<CodeInstruction>(instructions);
            if(code.FindAll(x=>x.StoresField(field)).Count!=1)
            {
                log.LogWarning("KC strength skipped: unexpected damage assignment");
                return code;
            }
            int i=code.FindIndex(x=>x.StoresField(field));
            code.Insert(i,new CodeInstruction(OpCodes.Ldarg_0));
            code.Insert(i+1,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Power),nameof(Boost))));
            return code;
        }
        static int Boost(int damage,DamageEnemies source)
        {
            if(damage<=0 || !Ordinary(source.gameObject,out _) || !strength.IsEquipped)return damage;
            int result=BlueRules.Strength(damage);
            return result;
        }
    }

    // Other crests' body animation uses the native quickening speed branch in
    // HeroAnimationController::UpdateAnimation. Share that condition so attack
    // duration, cooldown and body animation speed stay in sync; do not enable
    // ActivateQuickening itself (which would also change run speed and VFX).
    internal static bool QuickActive(HeroController hero) =>
        hero.IsUsingQuickening || (quick!=null && quick.IsEquipped && !ChargeAccess.Equipped);

    [HarmonyPatch(typeof(HeroAnimationController),"UpdateAnimation")]
    static class HeroAnimSpeed
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> input,
            System.Reflection.MethodBase original)
        {
            var native=AccessTools.Method(typeof(HeroController),"get_IsUsingQuickening");
            var speedMult=AccessTools.Method(typeof(HeroControllerConfig),"get_QuickAttackSpeedMult");
            var shared=AccessTools.Method(typeof(BlueTools),nameof(QuickActive));
            var code=input.ToList();
            // UpdateAnimation has two quickening checks: the attack-speed one
            // (followed by QuickAttackSpeedMult) and the "Walk Q" one. Replace
            // only the attack branch so walking animation stays untouched.
            int index=-1;
            for(int i=0;i<code.Count && index<0;i++)
            {
                if(!code[i].Calls(native))continue;
                for(int j=i+1;j<System.Math.Min(i+16,code.Count);j++)
                    if(code[j].Calls(speedMult)){index=i;break;}
            }
            if(index<0)
            {
                log.LogWarning($"KC quick animation speed skipped: {original.Name} has no attack quickening check");
                return code;
            }
            code[index].operand=shared;
            return code;
        }
    }

    [HarmonyPatch(typeof(HeroController),"DidAttack")]
    static class Speed
    {
        static void Postfix(HeroController __instance,ref float ___attack_cooldown,ref float ___attackDuration)
        {
            if(__instance!=HeroController.UnsafeInstance || !quick.IsEquipped)return;
            if(ChargeAccess.Equipped)
            {
                float old=___attack_cooldown;
                ___attack_cooldown=BlueRules.Cooldown(old);
                ___attackDuration=Mathf.Min(BlueRules.Duration(___attackDuration),___attack_cooldown);
                return;
            }
            var cfg=__instance.Config;
            if(!cfg)return;
            float native=cfg.AttackCooldownTime;
            float quickCd=cfg.QuickAttackCooldownTime;
            float mult=cfg.QuickAttackSpeedMult;
            if(native<=0 || quickCd<=0 || mult<=0)return;
            // HeroAnimationController::UpdateAnimation speeds the body clip up
            // by the same mult, so attackDuration stays matched to the clip and
            // Update() will not hard-stop UpSlash via StopAttack().
            float duration=___attackDuration/mult;
            float cooldown=Mathf.Min(___attack_cooldown,native)*(quickCd/native);
            ___attackDuration=duration;
            ___attack_cooldown=Mathf.Max(duration,cooldown);
        }
    }
}
