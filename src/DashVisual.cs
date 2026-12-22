using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Needleforge.Attacks;

namespace KnightCrest.Combat;

internal static class DashVisual
{
    internal const string Clip="KC Core Dash";
    internal static tk2dSpriteAnimationClip? Read()
    {
        try
        {
            var source=CombatBank.Data.Clip("NA Dash Slash Effect");
            if(source==null || source.frames.Length!=7 || source.fps!=20)throw new InvalidOperationException("Dash clip mismatch");
            var frames=new tk2dSpriteAnimationFrame[DashArt.Samples];
            for(int i=0;i<frames.Length;i++)
            {
                var f=source.frames[DashArt.Source(i)];
                if(!f.spriteCollection || f.spriteId<0 || f.spriteId>=f.spriteCollection.spriteDefinitions.Length)
                    throw new InvalidOperationException("Missing dash sprite");
                frames[i]=new tk2dSpriteAnimationFrame { spriteCollection=f.spriteCollection,spriteId=f.spriteId,
                    eventInfo="",triggerEvent=DashArt.Trigger(i) };
            }
            return new tk2dSpriteAnimationClip{name=Clip,frames=frames,fps=DashArt.Rate,wrapMode=tk2dSpriteAnimationClip.WrapMode.Once};
        }
        catch(Exception ex){Debug.LogWarning($"KC dash fallback {ex.Message}");return null;}
    }

    // Work on a private copy. The reference node moves during the dash.
    internal static Vector2[]? Geometry()
    {
        try
        {
            var pts=(Vector2[])CombatBank.Data.DashPoints.Clone();
            var min=pts[0];var max=min;
            foreach(var v in pts){min=Vector2.Min(min,v);max=Vector2.Max(max,v);}
            if(max.x<=min.x || max.y<=min.y)return null;
            for(int i=0;i<pts.Length;i++)
            {
                var p=pts[i];
                pts[i]=new Vector2(Mathf.Lerp(-DashArt.Reach,DashArt.Rear,(p.x-min.x)/(max.x-min.x)),
                    Mathf.Lerp(DashArt.Low,DashArt.Top,(p.y-min.y)/(max.y-min.y)));
            }
            return pts;
        }
        catch(Exception ex){Debug.LogWarning($"KC dash polygon {ex.Message}");return null;}
    }

    // A short-lived renderer only. Never extend the damaging object or player lock.
    internal static void Fade(ChargedAttack.Step step, Transform hero)
    {
        if(step.AnimName!=Clip || !step.GameObject)return;
        GameObject? copy=null;
        try
        {
            var src=step.GameObject!.transform;
            var renderer=src.GetComponent<Renderer>();
            var clip=step.AnimLibrary!.GetClipByName(Clip);
            copy=new GameObject("KC Dash Tail"){layer=src.gameObject.layer};
            copy.transform.SetPositionAndRotation(src.position,src.rotation);
            copy.transform.localScale=src.lossyScale;
            copy.transform.SetParent(hero,true);
            var sprite=copy.AddComponent<tk2dSprite>();
            var a=clip.frames[DashArt.Tail];
            sprite.SetSprite(a.spriteCollection,a.spriteId);
            var mesh=copy.GetComponent<Renderer>();
            mesh.sortingLayerID=renderer.sortingLayerID;
            mesh.sortingOrder=renderer.sortingOrder;
            var player=copy.AddComponent<tk2dSpriteAnimator>();
            player.Library=step.AnimLibrary;
            player.PlayFromFrame(Clip,DashArt.Tail);
            UnityEngine.Object.Destroy(copy,.1f);
            SheoView.Track(player,true);
        }
        catch(Exception ex){if(copy)UnityEngine.Object.Destroy(copy);Debug.LogWarning($"KC dash tail {ex.Message}");}
    }
}
