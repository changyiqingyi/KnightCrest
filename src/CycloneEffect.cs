using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace KnightCrest.Combat;

// One visual and one voice per cast. Needleforge's pulse object owns only contact.
internal sealed class CycloneEffect
{
    private readonly GameObject owner;
    private readonly Vector3 baseScale,basePosition;
    private readonly tk2dSpriteAnimator view;
    private readonly tk2dSprite sprite;
    private readonly Color originalColor;
    private readonly tk2dSpriteAnimationClip loop,tail;
    private readonly AudioSource? sound;
    private readonly Renderer pulse;
    private readonly AudioSource? pulseSound;
    private readonly bool originalMute;
    private readonly bool originallyHidden;
    internal static Transform? ActiveTransform;

    internal static Vector2[] Outline(Vector2[] fallback)
    {
        try
        {
            var p=CombatBank.Data.SpinPoints;
            if(p[4].x>=p[0].x || p[1].y<=p[2].y)return fallback;
            static Vector2 Mirror(Vector2 v)=>new(-v.x,v.y);
            return new[]{p[4],p[0],p[1],Mirror(p[1]),Mirror(p[0]),Mirror(p[4]),Mirror(p[3]),Mirror(p[2]),p[2],p[3]};
        }
        catch(Exception ex){Debug.LogWarning($"KC cyclone outline fallback {ex.Message}");return fallback;}
    }

    internal static CycloneEffect? Create(Transform parent,GameObject blade)
    {
        GameObject? go=null;
        try
        {
            go=new GameObject("KC Cyclone FX"){layer=blade.layer};
            go.transform.SetParent(parent,false);
            return new CycloneEffect(go,blade);
        }
        catch(Exception ex)
        {
            if(go)UnityEngine.Object.Destroy(go);
            Debug.LogWarning($"KC cyclone visual fallback {ex.Message}");return null;
        }
    }

    private CycloneEffect(GameObject go,GameObject blade)
    {
        owner=go;
        var reference=CombatBank.Data;
        tk2dSpriteAnimationClip Copy(string name,int count,tk2dSpriteAnimationClip.WrapMode wrap)
        {
            var clip=reference.Clip(name);
            if(clip==null || clip.frames.Length!=count || clip.fps!=20)throw new InvalidOperationException(name);
            return new tk2dSpriteAnimationClip{name="KC "+name,wrapMode=wrap,fps=20,
                frames=Array.ConvertAll(clip.frames,f=>new tk2dSpriteAnimationFrame{
                    spriteCollection=f.spriteCollection,spriteId=f.spriteId,eventInfo="",triggerEvent=false})};
        }
        loop=Copy("Cyclone Effect",5,tk2dSpriteAnimationClip.WrapMode.Loop);
        tail=Copy("Cyclone Effect End",1,tk2dSpriteAnimationClip.WrapMode.Once);
        SheoPaint.Prepare([loop,tail],true);
        go.transform.localPosition=reference.SpinPosition;
        basePosition=reference.SpinPosition;
        baseScale=go.transform.localScale=reference.SpinScale;
        pulse=blade.GetComponent<Renderer>();
        originallyHidden=pulse.forceRenderingOff;
        pulseSound=blade.GetComponent<AudioSource>();
        originalMute=pulseSound && pulseSound!.mute;
        sprite=go.AddComponent<tk2dSprite>();
        sprite.SetSprite(loop.frames[0].spriteCollection,loop.frames[0].spriteId);
        originalColor=sprite.color;
        var mesh=go.GetComponent<Renderer>();
        mesh.sortingLayerID=pulse.sortingLayerID;
        mesh.sortingOrder=pulse.sortingOrder;
        view=go.AddComponent<tk2dSpriteAnimator>();
        var audio=reference.Sound("Spin");
        if(audio)
        {
            sound=go.AddComponent<AudioSource>();
            sound.playOnAwake=false;sound.loop=false;sound.clip=audio;
            if(pulseSound)
            {
                sound.outputAudioMixerGroup=pulseSound!.outputAudioMixerGroup;
                sound.volume=pulseSound.volume;
            }
        }
        go.SetActive(false);
        SheoView.Track(view);
    }

    internal void SetRange(Vector2 range)
    {
        var factor=new Vector3(range.x,range.y,1f);
        owner.transform.localScale=Vector3.Scale(baseScale,factor);
        owner.transform.localPosition=Vector3.Scale(basePosition,factor);
    }
    internal void Start(bool rising)
    {
        owner.SetActive(true);
        ActiveTransform=owner.transform;
        view.Play(loop);
        // Tint the crest's own vertices, leaving the reference atlas and shared materials intact.
        sprite.color=rising ? new Color32(WindOrbit.Red,255,WindOrbit.Blue,255) : originalColor;
        if(sound)
        {
            sound!.Play();
        }
    }
    internal void HidePulse()
    {
        pulse.forceRenderingOff=true;
        if(sound && pulseSound)pulseSound!.mute=true;
    }
    internal void Recover()
    {
        if(owner.activeSelf)view.Play(tail);
    }
    internal void FinishTail()
    {
        if(owner.activeSelf)view.GetComponent<Renderer>().enabled=false;
    }
    internal void Stop()
    {
        if(ReferenceEquals(ActiveTransform,owner.transform))ActiveTransform=null;
        if(owner)
        {
            owner.SetActive(false);
            view.GetComponent<Renderer>().enabled=true;
            sprite.color=originalColor;
        }
        if(pulse)pulse.forceRenderingOff=originallyHidden;
        if(pulseSound)pulseSound!.mute=originalMute;
    }
}
