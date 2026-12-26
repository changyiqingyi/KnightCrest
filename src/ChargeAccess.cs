using System;
using HarmonyLib;
using Needleforge.Data;
using PrepatcherPlugin;

namespace KnightCrest.Combat;

// Only the unlock read within CanNailCharge is virtual. No save flags are written.
internal static class ChargeAccess
{
    private static PairedArts? arts;
    private static CrestData? crest;
    internal static bool Equipped=>crest?.IsEquipped==true;
    internal static bool ArtLive=>arts?.ArtLive==true;
    [ThreadStatic] private static bool evaluating;
    public static void Install(Harmony harmony, CrestData owner, PairedArts paired)
    {
        arts=paired;
        crest = owner;
        harmony.PatchAll(typeof(WallDirection));
        harmony.PatchAll(typeof(QueueInput));
        harmony.PatchAll(typeof(Release));
        harmony.PatchAll(typeof(AirLaunch));
        harmony.PatchAll(typeof(Gate));
        harmony.PatchAll(typeof(Duration));
        Limit=(Func<HeroController,float>)AccessTools.PropertyGetter(typeof(HeroController),"CurrentNailChargeTime")
            .CreateDelegate(typeof(Func<HeroController,float>));
        PlayerDataVariableEvents.OnGetBool += CheckUnlock;
    }
    public static void ClearSelection() { arts?.Clear(); QueueInput.Clear(); }

    // HK selects the wall branch before evaluating up/down. Use the existing
    // Silksong normal attack branch so the engine still handles detachment.
    [HarmonyPatch(typeof(HeroController),"Attack",new[]{typeof(GlobalEnums.AttackDirection)})]
    private static class WallDirection
    {
        private static void Prefix(HeroController __instance,ref GlobalEnums.AttackDirection __0)
        {
            var s=__instance.cState;
            if(s!=null && WallCut.UseWall(crest?.IsEquipped==true,s.wallSliding,s.onGround,s.wallScrambling))
                __0=GlobalEnums.AttackDirection.normal;
        }
    }

    [HarmonyPatch(typeof(HeroController),"LookForQueueInput")]
    private static class QueueInput
    {
        private static readonly DashQueue queue=new();
        private static HeroController? owner;
        internal static void Clear(){owner=null;queue.Reset();}
        private static void Prefix(HeroController __instance,ref bool ___attackQueuing,int ___attackQueueSteps)
        {
            if(!ReferenceEquals(owner,__instance)){Clear();owner=__instance;}
            if(queue.Expired(crest?.IsEquipped==true,___attackQueuing,___attackQueueSteps))
                ___attackQueuing=false;
        }
        private static void Postfix(HeroController __instance,bool ___attackQueuing,int ___attackQueueSteps)
        {
            if(crest?.IsEquipped!=true || !InputHandler.Instance ||
                InputHandler.Instance.inputActions?.Attack?.WasPressed!=true)return;
            var s=__instance.cState;
            bool dash=ArtRules.InDash(s.dashing,s.airDashing,s.isSprinting,s.backDashing,s.isHarpoonDashing,s.superDashing)
                && !InputHandler.Instance.inputActions.Down.IsPressed;
            queue.Press(dash,___attackQueuing && ___attackQueueSteps==0);
        }
    }
    public static void Remove()
    {
        PlayerDataVariableEvents.OnGetBool -= CheckUnlock;
        QueueInput.Clear();
        arts=null;
        crest = null;
    }
    private static bool CheckUnlock(PlayerData _, string name, bool value) =>
        value || (evaluating && name == "hasChargeSlash");

    [HarmonyPatch(typeof(HeroController), "HeroDash")]
    private static class AirLaunch
    {
        static void Postfix(HeroController __instance,bool __0)
        {
            if(!Equipped)return;
            var h=__instance;
            // Record the launch unconditionally; release rules still require
            // a full charge, including when the charge completes mid-dash.
            arts?.RecordAirLaunch(h,!__0 && h.cState.airDashing && !h.IsDashingDown());
        }
    }

    [HarmonyPatch(typeof(HeroController), "CanNailArt")]
    private static class Release
    {
        private static void Prefix(float ___nailChargeTimer, out float __state) =>
            __state = ___nailChargeTimer;
        private static void Postfix(HeroController __instance, bool __result, float __state)
        {
            arts?.Accept(__instance, __state, __result);
        }
    }

    [HarmonyPatch(typeof(HeroController), "CanNailCharge")]
    private static class Gate
    {
        private static void Prefix(out bool __state)
        {
            __state = evaluating;
            evaluating = crest?.IsEquipped == true;
        }
        private static void Finalizer(bool __state) => evaluating = __state;
    }

    internal static Func<HeroController,float> Limit { get; private set; } = null!;

    [HarmonyPatch(typeof(HeroController), "get_CurrentNailChargeTime")]
    private static class Duration
    {
        private static void Postfix(ref float __result,float ___NAIL_CHARGE_TIME)
        {
            if (crest?.IsEquipped == true)
                __result=ArtRules.ChargeLimit(__result,___NAIL_CHARGE_TIME);
        }
    }
}
