using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace KnightCrest.Combat;

[HarmonyPatch(typeof(HeroController),"FixedUpdate")]
internal sealed class MatoLift
{
    private static readonly ConditionalWeakTable<HeroController,MatoLift> lifts=new();
    private readonly LiftWindow window=new();
    private float origin;
    private bool measuring;

    private static readonly AccessTools.FieldRef<HeroController,bool> Used=
        AccessTools.FieldRefAccess<HeroController,bool>("doubleJumped");
    private static readonly System.Action<HeroController> Jump=
        AccessTools.MethodDelegate<System.Action<HeroController>>(AccessTools.Method(typeof(HeroController),"DoDoubleJump"));
    private static readonly System.Action<HeroController,bool> Leave=
        AccessTools.MethodDelegate<System.Action<HeroController,bool>>(AccessTools.Method(typeof(HeroController),"LeftGround"));
    private static HeroController? pending;
    private static float deadline;
    private float pressedAt;

    internal bool JumpRequested(HeroController h,bool pressed,int ms)
    {
        if(!measuring)return false;
        if(pressed)
        {
            pressedAt=Time.time;
        }
        if(!LiftWindow.CanChain(ms,Time.time-pressedAt,h.cState.onGround,
            PlayerData.instance.hasDoubleJump,Used(h) || h.cState.doubleJumping) || h.CheckTouchingGround())return false;
        pending=h;
        deadline=Time.unscaledTime+.2f;
        return true;
    }

    // Give the normal input handler first chance. Never restore a spent jump.
    internal static void FlushJump()
    {
        var h=pending;
        if(!h)return;
        var s=h!.cState;
        if(h!=HeroController.UnsafeInstance || s==null || s.onGround || s.dead || s.isPaused ||
           s.transitioning || s.hazardDeath || s.hazardRespawning || s.recoiling ||
           s.recoilingLeft || s.recoilingRight || s.dashing || s.airDashing || s.wallSliding ||
           Time.timeScale<=0 || Time.unscaledTime>deadline || !ChargeAccess.Equipped ||
           Used(h) || s.doubleJumping)
        {
            pending=null;
            return;
        }
        if(!h.CanDoubleJump(true))return;
        pending=null;
        Jump(h);
    }

    internal static MatoLift? Launch(HeroController h)
    {
        var lift=lifts.GetValue(h,_=>new MatoLift());
        if(h.CheckNearRoof() || !lift.window.Begin(h.cState.onGround,h.DOUBLE_JUMP_RISE_STEPS))
        {
            return null;
        }
        lift.origin=h.Body.position.y;
        lift.pressedAt=float.NegativeInfinity;
        lift.measuring=true;
        return lift;
    }
    // The charged FSM can keep onGround latched even after leaving a platform.
    internal bool AboveFloor(HeroController h)=>measuring && h.Body.position.y>origin+.04f && !h.CheckTouchingGround();
    internal void Stop()
    {
        window.Stop();
        measuring=false;
    }

    private static void Postfix(HeroController __instance)
    {
        var h=__instance;
        if(!lifts.TryGetValue(h,out var lift) || !lift.window.Spent)return;
        var s=h.cState;
        if(s==null || s.isPaused || Time.timeScale<=0)return;
        if(s.dead || s.hazardDeath || s.hazardRespawning || s.transitioning ||
           s.recoiling || s.recoilingLeft || s.recoilingRight || !ChargeAccess.Equipped)
            lift.Stop();
        var rb=h.Body;
        if(!rb)return;
        if(s.onGround && lift.AboveFloor(h))Leave(h,false);
        bool grounded=s.onGround;
        if(!grounded || rb.linearVelocity.y<=.01f)lift.window.Observe(grounded);
        if(!lift.window.Spent)
        {
            lift.Stop();
            return;
        }
        if(!lift.measuring)return;
        var v=rb.linearVelocity;
        bool push=lift.window.Remaining>0 && lift.window.Push(h.CheckNearRoof());
        float vy=push ? LiftWindow.Speed(h.JUMP_SPEED) : v.y;
        vy=LiftWindow.Limit(vy,rb.position.y-lift.origin,Time.fixedDeltaTime);
        if(vy!=v.y)rb.linearVelocity=new Vector2(v.x,vy);
    }
}
