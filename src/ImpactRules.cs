using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using GlobalEnums;

namespace KnightCrest.Combat;

internal static class ImpactRules
{
    // Change the outgoing hit only. The damager can be shared by multiple targets in one tick.
    internal static IEnumerable<CodeInstruction> AdjustDirection(IEnumerable<CodeInstruction> input,BepInEx.Logging.ManualLogSource log)
    {
        var field=AccessTools.Field(typeof(HitInstance),nameof(HitInstance.Direction));
        var code=new List<CodeInstruction>(input);
        if(code.FindAll(x=>x.StoresField(field)).Count!=1)
        {
            log.LogWarning("KC art direction skipped: unexpected direction assignment");
            return code;
        }
        int i=code.FindIndex(x=>x.StoresField(field));
        code.Insert(i,new CodeInstruction(OpCodes.Ldarg_0));
        code.Insert(i+1,new CodeInstruction(OpCodes.Ldarg_1));
        code.Insert(i+2,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(ImpactRules),nameof(Direction))));
        return code;
    }

    static float Direction(float original,DamageEnemies source,GameObject target)
    {
        if(!source || !target || !ChargeAccess.Equipped)return original;
        var hero=HeroController.UnsafeInstance;
        if(!hero || !source.transform.IsChildOf(((Component)hero).transform))return original;
        var name=source.name;
        if(name is not ("Knight Great Slash" or "KC Dash Slash" or "KC Cyclone"))return original;
        bool right=hero.cState.facingRight;
        if(name=="KC Cyclone")
        {
            var body=target.GetComponentInParent<HealthManager>();
            float dx=(body ? body.transform : target.transform).position.x-((Component)hero).transform.position.x;
            if(Mathf.Abs(dx)>.001f)right=dx>0;
        }
        return right ? 0f : 180f;
    }
}

// Only regular horizontal kickback from needle impacts. Do not intercept
// control transitions, charged attacks, dedicated bouncers or damage recoil.
[HarmonyPatch]
internal static class SteadyBody
{
    static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        foreach(var (type,method) in new (System.Type,string)[]{
            (typeof(NailSlashRecoil),"HitResponse"),
            (typeof(NailSlashTerrainThunk),"HandleCollision"),
            (typeof(NailSlashTerrainThunk),"HandleQueuedCollision"),
            (typeof(HeroController),"TryDoTerrainThunk"),
            (typeof(TinkEffect),"TryDoTinkReactionNoDamager"),
            (typeof(ThunkTarget),"OnTriggerEnter2D"),
            (typeof(ThunkTarget),"TryThunk"),
            (typeof(HealthManager),"Invincible"),
            (typeof(HitResponse),"Hit"),
            (typeof(HitRigidbody2D),"Hit"),
            (typeof(Lever),"Hit")
        }){
            var target=AccessTools.DeclaredMethod(type,method);
            if(target!=null)yield return target;
        }
    }

    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> input,System.Reflection.MethodBase original)
    {
        // Thunks belong to the attacking object. TinkEffect lives on the
        // target and receives the attacking GameObject as its first argument.
        var type=original.DeclaringType;
        var source=type==typeof(NailSlashTerrainThunk) || type==typeof(NailSlashRecoil)
            ? OpCodes.Ldarg_0 : type==typeof(TinkEffect) ? OpCodes.Ldarg_1 : OpCodes.Ldnull;
        var left=AccessTools.Method(typeof(HeroController),"RecoilLeft");
        var right=AccessTools.Method(typeof(HeroController),"RecoilRight");
        var wrap=AccessTools.Method(typeof(SteadyBody),nameof(Apply));
        foreach(var op in input)
        {
            if(!op.Calls(left) && !op.Calls(right)){yield return op;continue;}
            yield return new CodeInstruction(op.Calls(left)?OpCodes.Ldc_I4_1:OpCodes.Ldc_I4_0).MoveLabelsFrom(op);
            yield return new CodeInstruction(source);
            yield return new CodeInstruction(OpCodes.Call,wrap);
        }
    }
    static bool FromArt(UnityEngine.Object? source)
    {
        if(!ChargeAccess.Equipped)return false;
        var obj=source is Component c && c ? c.gameObject : source as GameObject;
        // The same marker is attached to the great slash and paired arts
        // even without any nail imbuement. A queued wall hit retains its owner.
        if(obj && obj!.GetComponentInParent<ArtImbuement>(true))return true;
        return ChargeAccess.ArtLive;
    }
    static void Apply(HeroController hero,bool left,UnityEngine.Object? source)
    {
        if(hero==HeroController.UnsafeInstance && (BlueTools.SteadyEquipped || FromArt(source)))return;
        if(left)hero.RecoilLeft();else hero.RecoilRight();
    }
}
// A deep horizontal clash polygon may graze the floor before hitting a
// wall. The native handler consumes its cooldown even for a rejected hit.
[HarmonyPatch(typeof(NailSlashTerrainThunk),"HandleCollision")]
internal static class FlatWallContact
{
    static bool Prefix(NailSlashTerrainThunk __instance,Collision2D __0)
    {
        if(__0==null || __0.contactCount==0 || __0.gameObject.layer!=(int)PhysLayers.TERRAIN)return true;
        var h=HeroController.UnsafeInstance;
        if(!h || !h.cState.onGround || !ChargeAccess.Equipped)return true;
        // Preserve legitimate up-slash ceiling and down-slash floor bounce.
        if(h.cState.upAttacking || h.cState.downAttacking)return true;
        var attack=__instance.transform.parent;
        // Apply to every melee attack of our crest, including the three master
        // arts: their terrain thunks also call RecoilLeft/Right via
        // SetAllowRecoilWhileRelinquished, which interrupts the art FSM.
        if(!attack || !attack.transform.IsChildOf(((Component)h).transform))return true;
        if(__0.gameObject.GetComponent<ForceThunker>())return true;
        float foot=((Component)h).transform.position.y-1.1f;
        bool graze=true;
        for(int i=0;i<__0.contactCount;i++){
            var c=__0.GetContact(i);
            // A sloped floor or step edge can present a near-horizontal normal
            // while still sitting below the hero's feet. Contact height, not
            // normal, separates a floor graze from a real wall strike.
            if(c.point.y>foot)graze=false;
        }
        return !graze;
    }
}
