using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;
using Needleforge.Attacks;
using UnityEngine;

namespace KnightCrest.Combat;

// Remap the immutable source frames onto local hit events.
internal sealed class CoreCuts
{
    private readonly tk2dSpriteAnimation library;
    private readonly AudioClip[] sounds;
    private CoreCuts(tk2dSpriteAnimation library,AudioClip[] sounds)
    {
        this.library=library;
        this.sounds=sounds;
    }

    internal static CoreCuts? TryLoad(ManualLogSource log)
    {
        GameObject? owner=null;
        try
        {
            var clips=new tk2dSpriteAnimationClip[4];
            var audio=new AudioClip[4];
            void Load(int i)
            {
                string node=i==3?"DownSlash":i==2?"UpSlash":i==0?"Slash":"AltSlash";
                string effect=i==3?"DownSlashEffect":i==2?"UpSlashEffect":i==0?"SlashEffect":"SlashEffectAlt";
                var src=CombatBank.Data.Clip(effect);
                var sound=CombatBank.Data.Sound(i==3?"sword_2":i==1?"sword_4":"sword_3");
                if(src==null || src.frames.Length!=6 || src.fps!=40 || !sound || sound.name!=(i==3?"sword_2":i==1?"sword_4":"sword_3"))
                    throw new InvalidOperationException($"Unexpected {node} effect or sound");
                audio[i]=sound;
                var frames=new tk2dSpriteAnimationFrame[HorizontalCut.Samples];
                for(int j=0;j<frames.Length;j++)
                {
                    var frame=src.frames[HorizontalCut.SourceFrame(j)];
                    if(!frame.spriteCollection)throw new InvalidOperationException("No sprite collection");
                    frames[j]=new tk2dSpriteAnimationFrame {
                        spriteCollection=frame.spriteCollection, spriteId=frame.spriteId,
                        triggerEvent=i==3 ? DownCut.Trigger(j) : HorizontalCut.Trigger(j),
                        eventInfo=i==3 ? DownCut.Event(j) : ""
                    };
                }
                clips[i]=new tk2dSpriteAnimationClip {
                    name=effect, fps=HorizontalCut.Rate, frames=frames, wrapMode=tk2dSpriteAnimationClip.WrapMode.Once
                };
            }
            for(int i=0;i<3;i++)Load(i);
            try
            {
                Load(3);
            }
            catch(Exception ex)
            {
                Array.Resize(ref clips,3);
                log.LogWarning($"KC using Wanderer down slash: {ex.Message}");
            }
            owner=new GameObject("KC local slash events");
            var library=owner.AddComponent<tk2dSpriteAnimation>();
            library.clips=clips;
            SheoPaint.Prepare(clips,false);
            try { PrideCuts.BuildVariants(clips); }
            catch(Exception e){ log.LogWarning($"KC Mantis fallback: {e}"); }
            UnityEngine.Object.DontDestroyOnLoad(owner);
            return new CoreCuts(library,audio);
        }
        catch(Exception ex)
        {
            if(owner)UnityEngine.Object.Destroy(owner);
            log.LogWarning($"KC Core cuts unavailable, using existing pair: {ex}");
            return null;
        }
    }
    internal void Apply(Attack attack,bool alt)=>ApplyClip(attack,alt?1:0);
    internal void ApplyWall(Attack attack)
    {
        ApplyClip(attack,0);
        attack.Rotation=Quaternion.identity;
        attack.Position=new Vector3(WallCut.X,WallCut.VisualY,attack.Position.z);
        attack.Scale=new Vector2(WallCut.ScaleX,WallCut.ScaleY);
        attack.Hitbox=Array.ConvertAll(WallCut.Damage,p=>new Vector2(p.x,WallCut.LocalY(p.y)));
        attack.TinkerHitbox=Array.ConvertAll(WallCut.Clash,p=>new Vector2(p.x,WallCut.LocalY(p.y)));
    }
    internal void ApplyUp(Attack attack)
    {
        ApplyClip(attack,2);
        // The original sprite already faces up. Undo the rotated Wanderer template.
        attack.Rotation=Quaternion.identity;
        attack.Position=new Vector3(0,UpCut.Y,attack.Position.z);
        attack.Scale=new Vector2(UpCut.ScaleX,UpCut.ScaleY);
        attack.Hitbox=Array.ConvertAll(UpCut.Polygon,p=>new Vector2(p.x,p.y));
        attack.TinkerHitbox=(Vector2[])attack.Hitbox.Clone();
    }
    // As with down slash, the copy already has live components.
    internal void ApplySprint(DashAttack.Step step,bool alt)
    {
        int index=alt?1:0;
        step.AnimLibrary=library;
        step.AnimName=library.clips[index].name;
        step.Sound=sounds[index];
    }
    internal bool HasDown=>library.clips.Length==4;
    internal void ApplyDown(DownAttack attack)
    {
        // Already instantiated. Clearing UseVanillaSound here calls Needleforge's
        // vanilla lookup with a null crest and aborts HeroController.Awake.
        attack.AnimLibrary=library;
        attack.AnimName=library.clips[3].name;
        attack.Sound=sounds[3];
        attack.Rotation=Quaternion.identity;
        attack.Position=new Vector3(DownCut.X,DownCut.Y,attack.Position.z);
        attack.Scale=new Vector2(DownCut.ScaleX,DownCut.ScaleY);
        attack.Hitbox=Array.ConvertAll(DownCut.Polygon,p=>new Vector2(p.x,p.y));
        attack.TinkerHitbox=(Vector2[])attack.Hitbox.Clone();
    }
    private void ApplyClip(Attack attack,int index)
    {
        attack.UseVanillaAnimLibrary=null;
        attack.UseVanillaSound=null;
        attack.AnimLibrary=library;
        attack.AnimName=library.clips[index].name;
        attack.Sound=sounds[index];
    }
}
