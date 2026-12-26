using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Object=UnityEngine.Object;

namespace KnightCrest.Combat;

// Native charged slashes carry HeroExtraNailSlash (which asks for
// GetCurrentElement(true) so nail-arts-only infusions such as Salt Satchel
// reach the damagers) and five HeroNailImbuementEffect components (which
// switch on the crest's needle_art_salt_effect_* particle objects).
// Needleforge charged steps have neither, so our three arts get damage and
// hit effects but no crystal spray on the slash itself.
[HarmonyPatch(typeof(NailAttackBase), "OnSlashStarting")]
internal sealed class ArtImbuement : MonoBehaviour
{
    private const float CycloneReach=6.34f;
    private static GameObject? crystalHost;
    private static Transform? attacksRoot;
    private static readonly List<GameObject> HostChildren=new();
    // Native Recycle restores the old parent BEFORE disabling. Do the same
    // for our reusable clones without returning them to the game's pool.
    private static readonly List<ParticleSystemAutoDisable> AutoDisable=new();
    private static readonly System.Action<ParticleSystemAutoDisable>? RestoreParent=
        AccessTools.Method(typeof(ParticleSystemAutoDisable),"Reparent",System.Type.EmptyTypes)
            ?.CreateDelegate(typeof(System.Action<ParticleSystemAutoDisable>)) as System.Action<ParticleSystemAutoDisable>;
    private static readonly Dictionary<NailElements,GameObject[]> Effects=new();
    private static readonly Dictionary<NailElements,GameObject[]> Mirrors=new();
    private static readonly Dictionary<GameObject,Vector3> NativePositions=new();
    private static readonly Dictionary<GameObject,Quaternion> NativeRotations=new();
    private static Vector3 emitterOffset;

    private static readonly Dictionary<NailElements,string[]> Names=new()
    {
        [NailElements.Fire]=new[]{"embers (4)","embers (5)"},
        [NailElements.Poison]=new[]{"Poison Wanderer"},
        [NailElements.Salt]=new[]{"needle_art_salt_effect_dagger"},
        [NailElements.FireSalt]=new[]{"needle_art_salt_effect_dagger_flintsone"},
        [NailElements.PoisonSalt]=new[]{"needle_art_salt_effect_dagger_poisonstone"}
    };

    internal static void Mark(GameObject? root)
    {
        if (root && !root.GetComponent<ArtImbuement>()) root.AddComponent<ArtImbuement>();
    }

    private static GameObject? Host(HeroController hero)
    {
        if (crystalHost) return crystalHost;
        var attacks=((Component)hero).transform.Find("Attacks");
        attacksRoot=attacks;
        var source=attacks?.Find("Charge Slash Wanderer/Flintstone Charge Slash Wanderer");
        if (!attacks || !source)return null;
        var clone=Object.Instantiate(source.gameObject,attacks,false);
        clone.name="KC Imbuement Crystal";
        // Reproduce the native host's transform relative to Attacks, including
        // the parent Charge Slash Wanderer's offset and scale.
        clone.transform.localPosition=attacks.InverseTransformPoint(source.position);
        clone.transform.localRotation=Quaternion.Inverse(attacks.rotation)*source.rotation;
        Vector3 world=source.lossyScale, parent=attacks.lossyScale;
        clone.transform.localScale=new Vector3(
            parent.x!=0 ? world.x/parent.x : world.x,
            parent.y!=0 ? world.y/parent.y : world.y,
            parent.z!=0 ? world.z/parent.z : world.z);
        HostChildren.Clear();
        AutoDisable.Clear();
        Effects.Clear();
        Mirrors.Clear();
        NativePositions.Clear();
        NativeRotations.Clear();
        foreach(Transform child in clone.transform)
        {
            HostChildren.Add(child.gameObject);
            NativePositions[child.gameObject]=child.localPosition;
            NativeRotations[child.gameObject]=child.localRotation;
            child.gameObject.SetActive(false);
        }
        // The native salt prefab's root sits far from its actual particle
        // emitters (Pt Blow / salt linger / salt streak). Measure that offset
        // once on the original and apply it symmetrically to both sides.
        emitterOffset=Vector3.zero;
        if(Effects.TryGetValue(NailElements.Salt,out var saltEffects) && saltEffects.Length>0)
        {
            var sample=saltEffects[0];
            var sum=Vector3.zero;
            int count=0;
            foreach(Transform part in sample.transform)
                if(part.name is "Pt Blow" or "salt linger" or "salt streak")
                {
                    sum+=part.localPosition;
                    count++;
                }
            if(count>0)
            {
                var delta=sample.transform.TransformPoint(sum/count)-sample.transform.position;
                emitterOffset=attacks ? attacks.InverseTransformVector(delta) : delta;
            }
        }
        foreach(var (element,names) in Names)
        {
            var list=new List<GameObject>(names.Length);
            foreach(var name in names)
                foreach(var child in HostChildren)
                    if(child.name==name)list.Add(child);
            Effects[element]=list.ToArray();
            // Cyclone's spin covers both sides of Hornet, while the native
            // charged-salt spray is directional. Mirror the crystal particle
            // prefab so the full revolution carries the salt visual.
            if(element is NailElements.Salt or NailElements.FireSalt or NailElements.PoisonSalt)
            {
                var mirrors=new List<GameObject>(list.Count);
                foreach(var original in list)
                {
                    var mirror=Object.Instantiate(original,clone.transform,false);
                    mirror.name=original.name+" mirror";
                    var p=mirror.transform.localPosition;
                    p.x=-p.x;
                    mirror.transform.localPosition=p;
                    var s=mirror.transform.localScale;
                    s.x=-s.x;
                    mirror.transform.localScale=s;
                    mirror.SetActive(false);
                    HostChildren.Add(mirror);
                    mirrors.Add(mirror);
                }
                Mirrors[element]=mirrors.ToArray();
            }
        }
        // Cache before the emitters can detach from their original hierarchy.
        AutoDisable.AddRange(clone.GetComponentsInChildren<ParticleSystemAutoDisable>(true));
        clone.SetActive(true);
        crystalHost=clone;
        return clone;
    }

    private static void Place(GameObject child,bool left)
    {
        if(!attacksRoot)return;
        // Align the emitted crystal spray (not the offset prefab root) with the
        // two ends of the cyclone blade sweep. Keep the native orientation,
        // never rotating with the asynchronous pulse clock.
        var center=CycloneEffect.ActiveTransform
            ? CycloneEffect.ActiveTransform.localPosition : Vector3.zero;
        float side=left ? -1f : 1f;
        var target=new Vector3(center.x+side*CycloneReach,center.y,0f);
        // Original sprays toward +x, mirror toward -x; compensate the root by
        // the same magnitude on each side so both emitters land at +-Reach.
        var offset=new Vector3(side*Mathf.Abs(emitterOffset.x),emitterOffset.y,0f);
        var p=attacksRoot.TransformPoint(target-offset);
        child.transform.position=p;
        child.transform.rotation=attacksRoot.rotation;
    }

    private static void Play(HeroController hero,NailElements element,bool full)
    {
        var host=Host(hero);
        if (!host || !Effects.TryGetValue(element,out var targets)) return;
        if(RestoreParent!=null)
            foreach(var auto in AutoDisable)
                if(auto && auto.isActiveAndEnabled)RestoreParent(auto);
        foreach(var child in HostChildren)
        {
            child.SetActive(false);
            if(NativePositions.TryGetValue(child,out var native))child.transform.localPosition=native;
            if(NativeRotations.TryGetValue(child,out var rot))child.transform.localRotation=rot;
        }
        // Great and Dash slashes keep the native charged-salt placement and
        // direction. Cyclone sprays from the two ends of the blade sweep:
        // original prefab on the right, mirrored on the left.
        // The native charged-salt spray is wide toward the character and
        // narrow outward; swapping original and mirror at the two ends gives
        // the cyclone the desired narrow-inward / wide-outward shape.
        foreach(var target in targets)
        {
            if(full)Place(target,true);
            target.SetActive(true);
        }
        if(full && Mirrors.TryGetValue(element,out var mirrors))
            foreach(var mirror in mirrors)
            {
                Place(mirror,false);
                mirror.SetActive(true);
            }
    }

    [HarmonyPostfix]
    private static void Apply(NailAttackBase __instance)
    {
        if (!__instance || !ChargeAccess.Equipped ||
            !__instance.GetComponentInParent<ArtImbuement>()) return;
        var damager = __instance.EnemyDamager;
        if (!damager || damager.NailElement != NailElements.None) return;
        var hero = HeroController.instance;
        if (!hero || !hero.NailImbuement) return;
        var element = hero.NailImbuement.GetCurrentElement(true);
        if (element == NailElements.None) return;
        var config = hero.NailImbuement.GetConfig(element);
        if (!config) return;
        __instance.SetNailImbuement(config, element);
        Play(hero,element,__instance.gameObject.name=="KC Cyclone");
    }
}
