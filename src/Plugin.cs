using BepInEx;
using HarmonyLib;
using Needleforge;
using Needleforge.Data;
using TeamCherry.Localization;
using UnityEngine;

namespace KnightCrest;

[BepInDependency("org.silksong-modding.unityhelper", "1.2.0")]
[BepInDependency("org.silksong-modding.i18n", "1.0.2")]
[BepInDependency("Patchwork",BepInDependency.DependencyFlags.SoftDependency)]
[BepInPlugin(Id, "Knight Crest", "1.3.1")]
[BepInDependency("io.github.needleforge", "0.11.0")]
[BepInDependency("org.silksong-modding.prepatcher", "1.4.0")]
public sealed class Plugin : BaseUnityPlugin
{
    public const string Id = "local.knightcrest";
    private const string Sheet = "Mods." + Id;
    private readonly Harmony patches = new(Id);
    private CrestData? registered;
    private bool lastEquipped;
    private Combat.ChargeTracker? tracker;
    private bool initialized;
    private void LateUpdate()
    {
        if(!initialized)
        {
            // Skin plugins may install Material setters in OnEnable() while
            // their lookup tables are only built in Start(). Creating our
            // private atlases in Awake() would land in that gap. All plugins'
            // Start() callbacks have run before the second frame's LateUpdate.
            if(Time.frameCount<2)return;
            initialized=true;
            try { Initialize(); }
            catch(System.Exception e){Logger.LogError($"KnightCrest initialization failed: {e}");return;}
        }
        Combat.SheoView.Tick();
        Combat.InkField.Tick();
        Combat.OroShade.Tick();
        Combat.OroShade.Draw();
        Combat.MatoLift.FlushJump();
        tracker?.Update(lastEquipped);
    }
    private void Update()
    {
        if (!initialized || registered?.ToolCrest == null) return;
        var equipped = registered.IsEquipped;
        if (equipped == lastEquipped) return;
        if (!equipped) Combat.ChargeAccess.ClearSelection();
        lastEquipped = equipped;
    }

    private static Needleforge.Attacks.Attack FlatSlash(bool alt,Combat.CoreCuts? core)
    {
        var attack=alt ? VanillaAttacks.Wanderer.AltSlash() : VanillaAttacks.Wanderer.Slash();
        FitHorizontal(attack,alt,core!=null);
        core?.Apply(attack,alt);
        return attack;
    }

    private static void FitHorizontal(Needleforge.Attacks.AttackBase attack,bool alt,bool borrowed)
    {
        var cut=new Combat.HorizontalCut(alt,borrowed);
        attack.Position=new Vector3(cut.X,cut.Y,attack.Position.z);
        attack.Scale=new Vector2(cut.Sx,cut.Sy);
        attack.Hitbox=System.Array.ConvertAll(cut.Damage,p=>new Vector2(p.x,p.y));
        attack.TinkerHitbox=System.Array.ConvertAll(cut.Clash,p=>new Vector2(p.x,p.y));
    }

    private void Initialize()
    {
        PrivateAtlas.Install(patches,Logger);
        Combat.CombatBank.Load();
        var art = Emblem.Load();
        var crest = NeedleforgePlugin.AddCrest("KnightCrest",
            new LocalisedString(Sheet, "NAME"), new LocalisedString(Sheet, "DESC"),
            art.Main, art.Small, art.Glow);
        crest.UnlockedAtStart = true;
        crest.HudFrame.Preset = VanillaCrest.WANDERER;
        KnightHud.Install(crest.HudFrame, Logger);
        CrestCompletion.Log=Logger;
        patches.PatchAll(typeof(CrestCompletion));
        Combat.BlueTools.Register(patches,Logger,Sheet,Emblem.Configure(crest));
        patches.PatchAll(typeof(Combat.DownBounce));
        patches.PatchAll(typeof(Combat.ArtImbuement));
        patches.PatchAll(typeof(Combat.BenchRefill));
        patches.PatchAll(typeof(Combat.FlatWallContact));
        patches.PatchAll(typeof(Combat.MatoLift));
        patches.PatchAll(typeof(Emblem.PreviewPosition));
        patches.PatchAll(typeof(Emblem.LegacySlots));
        patches.PatchAll(typeof(Emblem.DisplayScale));
        patches.PatchAll(typeof(Emblem.Caption));
        patches.PatchAll(typeof(VioletHeader));
        patches.PatchAll(typeof(VioletSwap));
        patches.PatchAll(typeof(VioletOccupancy));

        var arts = new Combat.PairedArts(crest, Logger);
        var moves = crest.Moveset;
        var core=Combat.CoreCuts.TryLoad(Logger);
        if(core!=null)patches.PatchAll(typeof(Combat.PrideCuts));
        moves.Slash = FlatSlash(false,core);
        moves.AltSlash = FlatSlash(true,core);
        var wall=VanillaAttacks.Wanderer.WallSlash();
        core?.ApplyWall(wall);
        moves.WallSlash=wall;
        var upward=VanillaAttacks.Wanderer.UpSlash();
        core?.ApplyUp(upward);
        moves.UpSlash=upward;
        moves.UseVanillaDownSlash = VanillaCrest.WANDERER;
        moves.UseVanillaDashSlash = VanillaCrest.WANDERER;
        moves.ChargedSlash = Combat.BladeArc.Build(Logger);
        arts.GreatScale=moves.ChargedSlash.Steps[0].Scale;
        moves.OnInitialized += () =>
        {
            var src = ToolItemManager.GetCrestByName("Wanderer")?.HeroConfig;
            var dst = moves.HeroConfig;
            if (!src || !dst || src == dst)
            {
                Logger.LogError("Missing or shared attack configuration. Skipping timing setup.");
                return;
            }
            dst!.SetAttackFields(src!.AttackDuration, Combat.HorizontalCut.Recovery(src.AttackRecoveryTime), Combat.HorizontalCut.Cooldown,
                src.QuickAttackSpeedMult, src.QuickAttackCooldownTime);
            AccessTools.Field(typeof(HeroControllerConfig),"canTurnWhileSlashing")?.SetValue(dst,src.CanTurnWhileSlashing);
            AccessTools.Field(typeof(HeroControllerConfig),"wallSlashSlowdown")?.SetValue(dst,false);
            // Needleforge selects Slash mode and clones the body animation and attack on load.
            if(core?.HasDown==true && moves.DownSlash is { } down)
            {
                try
                {
                    core.ApplyDown(down);
                    // Needleforge's WandererCopy uses Default. Read the actual vanilla prefab.
                    var slash=((Component)HeroController.instance).transform.Find("Attacks/Wanderer/DownSlash")?.GetComponent<NailSlash>();
                    if(slash && AccessTools.Field(typeof(NailSlash),"bounceConfig")?.GetValue(slash) is HeroSlashBounceConfig cfg && cfg)
                    {
                        down.BounceConfig=cfg;
                    }
                    else Logger.LogWarning("KC Wanderer bounce unavailable, retaining Needleforge default");
                }
                catch(System.Exception ex)
                {
                    // Never interrupt HeroController.Awake for an optional attack override.
                    Logger.LogError($"KC down override failed, continuing hero setup: {ex}");
                }
            }
            // Sprint is a separate Silksong FSM. Keep its movement and recoil
            // step, fitting only this crest's two forward attack objects.
            if(core!=null && moves.DashSlash?.Steps is { Length: >=2 } steps)
            {
                try
                {
                    for(int i=0;i<2;i++)
                    {
                        var step=steps[i];
                        step.Rotation=Quaternion.identity;
                        FitHorizontal(step,i==1,true);
                        core.ApplySprint(step,i==1);
                    }
                }
                catch(System.Exception ex){Logger.LogError($"KC sprint override failed: {ex}");}
            }
            Combat.GreatSlash.Configure(moves, Logger, arts);
            Combat.ArtImbuement.Mark(moves.ChargedSlash?.GameObject);
            Combat.SheoView.Bind(moves.ConfigGroup?.ChargeSlash?.transform.parent);
        };
        registered = crest;
        Combat.ChargeAccess.Install(patches, crest, arts);
        Combat.OroShade.Install(patches);
        tracker = new Combat.ChargeTracker(arts);
        Combat.InkField.Preload();
        Logger.LogInfo("KnightCrest registration complete");
    }

    private void OnDestroy() { Combat.InkField.Dispose(); Combat.SheoView.Clear(); Combat.SheoPaint.Clear(); Combat.OroShade.Stop("unload"); Combat.OroShade.DisposeVisual(); Emblem.Caption.Restore(); Combat.ChargeAccess.Remove(); patches.UnpatchSelf(); }
}
