using BepInEx.Logging;
using HutongGames.PlayMaker;
using Needleforge.Data;
using Silksong.FsmUtil;
using UnityEngine;

namespace KnightCrest.Combat;

internal static class GreatSlash
{
    // Configure only the independent, single-step attack.
    public static void Configure(MovesetData moves, ManualLogSource log, PairedArts arts)
    {
        var config = moves.HeroConfig;
        var slash = moves.ConfigGroup?.ChargeSlash;
        if (!config || !slash || !slash!.transform.parent ||
            slash.transform.parent.name != "KnightCrest")
        {
            log.LogError("KC: unverified attack ownership; skipping configuration");
            return;
        }
        config!.SetChargedSlashFields(chain:0, lungeSpeed:-1f, recoils:false, doesKickoff:false);
        config.ChargedSlashFsmEdit = (PlayMakerFSM fsm, FsmState entry, out FsmState[] ends) =>
        {
            // Use the common attack windup directly, without the vertical launch.
            ends = new[] {entry};
            var windup = fsm.GetState("Antic");
            if (windup == null)
            {
                log.LogError("KC: missing charged windup; return control without attacking");
                return;
            }
            if (fsm.GetState("Set Finished") != null)
            {
                try { arts.Connect(fsm,entry,slash.transform.parent.gameObject); return; }
                catch (System.Exception error) { log.LogError(error); }
            }
            const string route = "KC GREAT SLASH";
            entry.AddTransition(route, windup.Name);
            entry.AddMethod(() =>
            {
                fsm.Fsm.Event(route);
            });
        };
    }
}
