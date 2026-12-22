using GlobalEnums;
using HarmonyLib;
using UnityEngine;

namespace KnightCrest.Combat;

internal static class OroShade
{
    private static HeroController? owner;
    private static OroWindow window=new();
    private static tk2dSprite? sprite;
    private static Color prior,tinted,shadow;
    private static float launch;
    private static Vector3 origin;
    private static bool right;
    private static OroInk? ink;
    private static OroRim? rim;
    private static OroRecharge? art;
    private static bool playing,launchPending;
    private static void RestoreBody()
    {
        if(sprite && sprite!.color==tinted)sprite.color=prior;
        sprite=null;
    }
    internal static void DisposeVisual()
    {
        RestoreBody();
        if(rim)Object.Destroy(rim!.gameObject);
        rim=null;
        if(ink)Object.Destroy(ink!.gameObject);
        ink=null;
        if(art)Object.Destroy(art!.gameObject);
        art=null;
        playing=false;
    }

    // Retain the hidden components while the same hero crosses a room boundary.
    // Rebuild before input on a replacement hero, never re-arm protection here.
    private static int nextCheck;
    private static void Prepare(HeroController h,tk2dSprite? body)
    {
        if(!rim && body)rim=OroRim.Create(body!);
        if(!ink)ink=OroInk.Create(h);
        if(!art)art=OroRecharge.Create(h);
    }
    private static void Prewarm()
    {
        if((ink && art && rim) || Time.frameCount<nextCheck)return;
        nextCheck=Time.frameCount+20;
        if(!ChargeAccess.Equipped)return;
        var h=HeroController.UnsafeInstance;
        if(!h || !h.isActiveAndEnabled || !h.Body || h.cState==null || h.cState.dead ||
           !BlueTools.OroEquipped() || (owner==h && ink))return;
        if(owner!=h)
        {
            Stop("owner");
            DisposeVisual();
            owner=h;
            window=new OroWindow();
        }
        Prepare(h,h.GetComponent<tk2dSprite>());
    }

    // Only render from LateUpdate. Collision checks also call Tick.
    internal static void Draw()
    {
        try
        {
            if(!playing){Prewarm();return;}
            var h=owner!;
            if(h && h==HeroController.UnsafeInstance && h.cState!=null && h.cState.transitioning)
            {
                Stop("transition");
                if(rim)rim!.Hide();
                if(art)art!.Suspend();
                if(ink)ink!.Hide();
                playing=launchPending=false;
                return;
            }
            if(!h || h!=HeroController.UnsafeInstance || !h.isActiveAndEnabled || h.cState==null ||
               h.cState.dead || h.cState.transitioning || h.cState.hazardDeath || h.cState.hazardRespawning ||
               !ChargeAccess.Equipped || !BlueTools.OroEquipped()){DisposeVisual();return;}
            if(h.cState.isPaused || Time.timeScale<=0)return;
            int now=Now;
            if(!window.Active && sprite)
            {
                if(h.cState.recoiling || h.cState.backDashing || now>=window.Until+OroWindow.BodyTailMs)
                {
                    RestoreBody();
                }
                else Fade(now);
            }
            if(launchPending)
            {
                launchPending=false;
                Prepare(h,sprite);
                if(ink)ink!.Launch(h,launch);
                if(art)art!.Launch(origin,right);
            }
            if(rim && window.Active)rim!.Draw(sprite ? window.Rim(now) : 0,window.Shadow(now));
            if(window.ConsumeRecharge(now))
            {
                var flash=h.GetComponent<SpriteFlash>();
                bool fired=flash && !h.cState.recoiling;
                if(fired)flash!.FlashShadowRecharge();
            }
            if(art)art!.Draw(now-window.Start);
            if(ink)ink!.Render(h,now-window.Start,window.Ready-now,window.Active,!art,art && art!.HasTrail,art && art!.HasRing);
            if(now-window.Ready>=OroWindow.TailMs)playing=false;
        }
        catch(System.Exception e)
        {
            DisposeVisual();
            Debug.LogWarning($"KC Oro visual skipped {e}");
        }
    }
    private static int Now=>Mathf.RoundToInt(Time.time*1000);
    [System.ThreadStatic] private static bool applyingBuffered;

    internal static void Install(Harmony h)
    {
        h.PatchAll(typeof(OroPath));
        h.PatchAll(typeof(DashStart));
        h.PatchAll(typeof(DashEnd));
        h.PatchAll(typeof(Contact));
        h.PatchAll(typeof(Buffered));
        h.PatchAll(typeof(Damage));
    }

    private static bool Eligible(HeroController h)
    {
        if(!h || h!=HeroController.UnsafeInstance || !h.isActiveAndEnabled ||
           !ChargeAccess.Equipped || !h.playerData.hasDash)return false;
        var s=h.cState;
        return s!=null && !s.dead && !s.hazardDeath && !s.hazardRespawning && !s.transitioning &&
            !s.recoiling && !s.recoilingLeft && !s.recoilingRight && !s.backDashing &&
            !s.isHarpoonDashing && !s.superDashing && !s.wallSliding && BlueTools.OroEquipped();
    }

    private static void Start(HeroController h,bool run,int duration)
    {
        if(!Eligible(h) || h.cState.isPaused || Time.timeScale<=0)return;
        if(owner!=h){Stop("owner");DisposeVisual();owner=h;window=new OroWindow();}
        int now=Now;
        if(!window.Begin(now,run,duration))
        {
            return;
        }
        if((ink && ink!.transform.parent!=h.Body.transform) || (art && art!.transform.parent!=h.Body.transform))DisposeVisual();
        RestoreBody();
        playing=launchPending=true;
        OroPath.Begin(h);
        launch=h.Body.position.x;
        origin=h.Body.transform.position;
        origin.x=launch;
        right=h.cState.facingRight;
        sprite=h.GetComponent<tk2dSprite>();
        if(sprite)
        {
            prior=sprite!.color;
            shadow=new Color(.048f,.034f,.078f,prior.a);
            sprite.color=shadow;
            tinted=sprite.color;
        }
    }

    private static void Fade(int now)
    {
        if(!sprite)return;
        // Yield to other effects that have taken over the sprite.
        if(sprite!.color!=tinted)
        {
            sprite=null;
            return;
        }
        float opacity=window.BodyMix(now);
        var next=Color.Lerp(prior,shadow,opacity);
        if(next==tinted)return;
        sprite.color=next;
        tinted=sprite.color;
    }

    internal static void Commit(HeroController h)
    {
        if(owner==h)window.Commit(Now);
    }

    internal static void Strike(HeroController h,GameObject blade)
    {
        if(owner!=h || !window.Active || !Eligible(h))return;
        if(!window.Tail && Now<window.Until)OroPath.Sample();
        if(!window.Strike(Now))return;
        OroPath.Arm(blade);
    }

    internal static void Sprint(HeroController h,int remaining)=>Start(h,true,remaining);
    internal static void Stop(string reason)
    {
        if(!window.Active){RestoreBody();return;}
        bool linger=reason=="timeout" && playing && window.Tail;
        OroPath.Clear();
        window.Stop();
        if(rim)rim!.Hide();
        if(!linger)RestoreBody();
    }

    internal static void Tick()
    {
        if(!window.Active)return;
        var h=owner!;
        if(!Eligible(h)){Stop("interrupted");return;}
        var s=h.cState;
        bool forward=h.Body.linearVelocity.x*(s.facingRight?1f:-1f)>.1f;
        bool native=(s.dashing || s.airDashing) && !s.isSprinting && !h.IsDashingDown();
        bool moving=window.CoversMotion(native,forward,s.onGround,Mathf.Abs(h.Body.position.x-launch));
        if(moving && window.AwaitingStrike(Now))return;
        if(!window.Protects(Now,true,moving)){Stop(moving?"timeout":"motion");return;}
        Fade(Now);
        if(!window.Tail && !s.isPaused && Time.timeScale>0)OroPath.Sample();
    }

    private static bool Block(HeroController h,GameObject source,int damage,HazardType type,DamagePropertyFlags flags)
    {
        if(!window.Active || owner!=h || !h)return false;
        Tick();
        if(!window.Active || Now>=window.Until || h.cState.isPaused || Time.timeScale<=0)return false;
        bool self=(flags & DamagePropertyFlags.Self)!=0 || source==h.gameObject;
        bool forced=(flags & DamagePropertyFlags.HazardDamageOverride)!=0;
        bool block=OroWindow.Blocks(type==HazardType.ENEMY,self,forced,damage);
        return block;
    }

    [HarmonyPatch(typeof(HeroController),"HeroDash")]
    private static class DashStart
    {
        static void Postfix(HeroController __instance,bool __0,float ___nailChargeTimer,
            GameObject ___dashBurstPrefab,GameObject ___airDashEffect)
        {
            var h=__instance;
            if(__0 || !ChargeAccess.Equipped || ___nailChargeTimer<=0 ||
               ___nailChargeTimer<ChargeAccess.Limit(h) || !h.cState.dashing || h.IsDashingDown())return;
            bool ready=!window.Active;
            Start(h,false,OroWindow.DashFloor);
            // Only retire the vanilla visual just started by this HeroDash.
            // Cooldown dashes and the pooled terrain puff remain untouched.
            if(ready && owner==h && window.Active && !window.Running)
            {
                var fx=h.cState.airDashing ? ___airDashEffect : ___dashBurstPrefab;
                if(fx && fx!=h.gameObject && fx.activeSelf)
                {
                    fx.SetActive(false);
                }
            }
        }
    }

    [HarmonyPatch(typeof(HeroController),"CancelDash")]
    private static class DashEnd
    {
        static void Prefix(HeroController __instance)
        {
            if(owner==__instance && window.Active && !window.Tail && Now<window.Until)OroPath.Sample();
            if(owner==__instance)window.DashEnded(Now);
        }
    }

    // Decide at collision time so a hit cannot leak through after the dash.
    [HarmonyPatch(typeof(HeroBox),"TakeDamageFromDamager")]
    private static class Contact
    {
        static bool Prefix(HeroController ___heroCtrl,DamageHero __0,GameObject __1)=>
            !window.Active || !__0 || !__0.enabled || !__0.CanCauseDamage ||
            !Block(___heroCtrl,__1,__0.damageDealt,__0.hazardType,__0.damagePropertyFlags);
    }

    // Do not retroactively shield a contact buffered before the dash started.
    [HarmonyPatch(typeof(HeroBox),"ApplyBufferedHit")]
    private static class Buffered
    {
        static void Prefix(out bool __state){__state=applyingBuffered;applyingBuffered=true;}
        static void Finalizer(bool __state)=>applyingBuffered=__state;
    }

    [HarmonyPatch(typeof(HeroController),"TakeDamage")]
    private static class Damage
    {
        static bool Prefix(HeroController __instance,GameObject __0,int __2,HazardType __3,DamagePropertyFlags __4)
            => applyingBuffered || !Block(__instance,__0,__2,__3,__4);
    }
}
