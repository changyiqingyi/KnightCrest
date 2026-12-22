using System.Collections.Generic;
using GlobalEnums;
using HarmonyLib;
using UnityEngine;

namespace KnightCrest.Combat;

// Use the slash's own evaluation, including shields, damage modifiers and silk.
// Nothing touches enemy HP until the real attack collider opens.
[HarmonyPatch(typeof(DamageEnemies),"EvaluateDamage")]
internal static class OroPath
{
    private static Collider2D? body,edge;
    private static DamageEnemies? pending;
    private static double sampledAt;
    private static readonly Dictionary<HealthManager,Collider2D> crossed=new();
    private static readonly List<Collider2D> contacts=new(8);
    private static readonly ContactFilter2D filter=new() {
        useTriggers=true,useLayerMask=true,layerMask=1<<(int)PhysLayers.ENEMIES
    };
    internal static void Clear()
    {
        body=edge=null;
        pending=null;
        sampledAt=-1;
        contacts.Clear();
        crossed.Clear();
    }
    internal static void Begin(HeroController hero)
    {
        Clear();
        var box=hero.GetComponentInChildren<HeroBox>(true);
        body=box ? box.GetComponent<BoxCollider2D>() : null;
        if(!body)body=hero.GetComponent<BoxCollider2D>();
        if(!body)Debug.LogWarning("KC Oro missing hero collider");
    }
    internal static void Sample()
    {
        if(!body || !body!.isActiveAndEnabled)return;
        if(sampledAt==Time.fixedTimeAsDouble)return;
        sampledAt=Time.fixedTimeAsDouble;
        body.Overlap(filter,contacts);
        foreach(var c in contacts)
        {
            var enemy=c.GetComponentInParent<HealthManager>();
            if(!enemy || !enemy.isActiveAndEnabled)continue;
            if(crossed.TryGetValue(enemy,out var prior) && prior && prior.isActiveAndEnabled &&
               (prior.gameObject==enemy.gameObject || c.gameObject!=enemy.gameObject))continue;
            crossed[enemy]=c;
        }
    }
    internal static void Arm(GameObject blade)
    {
        if(crossed.Count==0)return;
        pending=blade.GetComponent<DamageEnemies>();
        edge=blade.GetComponent<PolygonCollider2D>();
        if(!pending || !edge)Debug.LogWarning("KC Oro missing dash damage components");
    }
    private static void Prefix(DamageEnemies __instance,List<Collider2D> ___evaluatingColliders)
    {
        if(!ReferenceEquals(__instance,pending) || !edge || !edge!.isActiveAndEnabled)return;
        pending=null;
        foreach(var entry in crossed)
        {
            var enemy=entry.Key;
            var c=entry.Value;
            if(!enemy || !enemy.isActiveAndEnabled || !c || !c.isActiveAndEnabled ||
               c.GetComponentInParent<HealthManager>()!=enemy)continue;
            bool present=false;
            foreach(var original in ___evaluatingColliders)
                if(original && original.GetComponentInParent<HealthManager>()==enemy){present=true;break;}
            if(!present)___evaluatingColliders.Add(c);
        }
        crossed.Clear();
    }
}
