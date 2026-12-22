using BepInEx.Logging;
using UnityEngine;
using Needleforge.Data;

namespace KnightCrest.Combat;

// Play private, event-free body clips. Only the attack clock owns transitions.
internal sealed class CyclonePose
{
    private tk2dSpriteAnimator? anim;
    private ManualLogSource? logger;
    private tk2dSpriteAnimationClip? turn,settle;
    private tk2dSpriteAnimationClip? source,finishSource;

    internal void Begin(HeroController hero,ManualLogSource log)
    {
        logger=log;
        anim=hero.GetComponent<tk2dSpriteAnimator>();
    }

    private static tk2dSpriteAnimationClip Copy(tk2dSpriteAnimationClip original,
        string name,int start,int count,float fps,bool loop)
    {
        var frames=new tk2dSpriteAnimationFrame[count];
        for(int i=0;i<count;i++)
        {
            var f=original.frames[start+i];
            if(!f.spriteCollection || f.spriteId<0 || f.spriteId>=f.spriteCollection.spriteDefinitions.Length)
                throw new System.InvalidOperationException("Missing body frame");
            frames[i]=new tk2dSpriteAnimationFrame{spriteCollection=f.spriteCollection,
                spriteId=f.spriteId,triggerEvent=false,eventInfo=""};
        }
        return new tk2dSpriteAnimationClip{name=name,frames=frames,fps=fps,
            wrapMode=loop?tk2dSpriteAnimationClip.WrapMode.Loop:tk2dSpriteAnimationClip.WrapMode.Once};
    }

    internal void Windup()
    {
        if(!anim || !anim!.library)return;
        var main=anim.library.GetClipByName("Slash_Charged");
        if(main==null)return;
        anim.Play(main);
        try
        {
            // Needleforge substitutes a one-shot for a missing Slash_Charged_Loop.
            // Read the native six-frame rotation directly, never equip its crest.
            var lib=VanillaReferences.GetLibraryForCrestType(VanillaCrest.WITCH);
            var spin=lib ? lib!.GetClipByName("Slash_Charged_Loop") : null;
            if(spin?.frames?.Length!=CyclonePlayback.TurnFrames)
                throw new System.InvalidOperationException("No six-frame native rotation");
            if(source!=spin || finishSource!=main || turn==null || settle==null)
            {
                var next=Copy(spin,"KC Cyclone Turn",0,CyclonePlayback.TurnFrames,CyclonePlayback.TurnFps,true);
                settle=Copy(main,"KC Cyclone Recover",main.frames.Length-CyclonePlayback.RecoverFrames,
                    CyclonePlayback.RecoverFrames,CyclonePlayback.RecoverFps,false);
                turn=next;source=spin;finishSource=main;
            }
        }
        catch(System.Exception e)
        {
            turn=settle=null;
            logger?.LogWarning($"KC body fallback {e.Message}");
        }
    }

    private tk2dSpriteAnimationClip? opening,gliding,closing;
    private float openAt;
    internal void Glide()
    {
        if(!anim || gliding==null || opening==null || Time.time<openAt)return;
        if(anim!.CurrentClip==opening)anim.Play(gliding);
        opening=null;
    }

    internal void Spin(bool lift)
    {
        if(!anim || !anim!.library)return;
        if(lift)
        {
            var lib=anim.library;
            gliding=lib.GetClipByName("Umbrella Float");
            opening=lib.GetClipByName("Umbrella Inflate");
            closing=lib.GetClipByName("Umbrella Deflate");
            if(gliding!=null)
            {
                openAt=Time.time+(opening==null ? 0 : opening.frames.Length/Mathf.Max(1,opening.fps));
                anim.Play(opening ?? gliding);
                return;
            }
            logger?.LogWarning("KC Mato missing Umbrella Float, using regular spin");
            opening=closing=null;
        }
        var next=turn ?? anim.library.GetClipByName("Slash_Charged_Loop");
        if(next!=null)anim.Play(next);
    }

    internal void Recover()
    {
        if(anim && gliding!=null && (anim!.CurrentClip==gliding || (opening!=null && anim.CurrentClip==opening)))
        {
            if(closing!=null)anim.Play(closing);
            else anim.Stop();
            return;
        }
        if(anim && turn!=null && anim!.CurrentClip==turn && settle!=null)
            anim.Play(settle);
    }

    internal void End()
    {
        // An early interrupt must not leave a looping pose or replace a hurt pose.
        if(anim && anim!.CurrentClip is {} current && (current==turn || current==opening || current==gliding || current==closing))anim.Stop();
        opening=gliding=closing=null;
        anim=null;
        logger=null;
    }
}
