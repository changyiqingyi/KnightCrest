using HarmonyLib;
using UnityEngine;

namespace KnightCrest.Combat;

// The dash grace window and sprint carry require a fully charged attack.
internal sealed class ChargeTracker(PairedArts arts)
{
    private static readonly AccessTools.FieldRef<HeroController,float> Timer =
        AccessTools.FieldRefAccess<HeroController,float>("nailChargeTimer");
    internal void Update(bool equipped)
    {
        var hero=HeroController.instance;
        if(!equipped || !hero){arts.Track(hero,false);return;}
        float time=Timer(hero);
        arts.Track(hero,time>0 && time>=ChargeAccess.Limit(hero));
    }
}
