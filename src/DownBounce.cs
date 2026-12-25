using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace KnightCrest.Combat;

// Knight Crest uses the first game's constant-velocity Bounce on down-slash
// rebound instead of Silksong's jump-arc DownspikeBounce. Silksong retains
// the same native BounceHigh / BOUNCE_VELOCITY / BOUNCE_TIME machinery as the
// first game (FixedUpdate holds vy constant, Update ends it on the timer), so
// reuse that path and size the timer to keep the existing 3.7435 rise.
[HarmonyPatch]
internal static class DownBounce
{
    private const float TargetRise=3.7435f;
    private static readonly FieldInfo TimerField=AccessTools.Field(typeof(HeroController),"bounceTimer");
    private static readonly FieldInfo AnimField=AccessTools.Field(typeof(HeroController),"animCtrl");
    private static readonly FieldInfo StateField=AccessTools.Field(typeof(HeroController),"cState");
    private static readonly FieldInfo DownSpikeBouncingField=
        AccessTools.Field(typeof(HeroControllerStates),"downSpikeBouncing");
    private static readonly FieldInfo ReboundStepsField=
        AccessTools.Field(typeof(HeroController),"downspike_rebound_steps");
    private static readonly MethodInfo CancelBounceMethod=AccessTools.Method(typeof(HeroController),"CancelBounce");
    private static readonly MethodInfo AirborneMethod=AccessTools.Method(typeof(HeroController),"BecomeAirborne");
    private static readonly MethodInfo ResetAnimBounce=AccessTools.Method(typeof(HeroAnimationController),"ResetDownspikeBounce");

    [HarmonyPrefix]
    [HarmonyPatch(typeof(HeroController),"DownspikeBounce")]
    [HarmonyPriority(Priority.First)]
    private static bool Rebound(HeroController __instance,bool harpoonRecoil,HeroSlashBounceConfig bounceConfig)
    {
        if(__instance!=HeroController.UnsafeInstance || !ChargeAccess.Equipped)return true;
        // Down-cut fires two rebound callbacks; the second must not restart
        // the bounce or fall through to the native jump arc.
        if(__instance.cState.bouncing)return false;
        if(__instance.controlReqlinquished)return true;

        ResetAnimBounce?.Invoke(AnimField?.GetValue(__instance),null);
        CancelBounceMethod?.Invoke(__instance,null);
        __instance.FinishDownspike(false);
        AirborneMethod?.Invoke(__instance,null);
        __instance.BounceHigh();
        // UpdateAnimation only plays the DownSpikeBounce clip when this flag
        // is set; clearing it left Hornet stiff during the constant rise.
        if(StateField!=null && DownSpikeBouncingField!=null)
            DownSpikeBouncingField.SetValue(StateField.GetValue(__instance),true);
        ReboundStepsField?.SetValue(__instance,0);
        // BounceHigh sets vy=BOUNCE_VELOCITY and bounceTimer=-0.03. Update()
        // ends the bounce when bounceTimer reaches BOUNCE_TIME, so a negative
        // timer extends the steady segment to reach TargetRise exactly.
        float vel=__instance.BOUNCE_VELOCITY;
        float limit=__instance.BOUNCE_TIME;
        if(vel>0 && limit>0)
            TimerField?.SetValue(__instance,limit-TargetRise/vel);
        return false;
    }
}
