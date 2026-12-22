using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace KnightCrest.Combat;

// Read the art only. The Knight's FSM, renderer and sound sources stay untouched.
internal sealed class OroRecharge : MonoBehaviour
{
    private tk2dSpriteAnimationFrame[] frames=null!;
    private tk2dSprite sprite=null!;
    private Renderer surface=null!;
    private AudioSource voice=null!;
    private AudioClip? rise,burst,dash;
    private OroBurst? trail;
    internal bool HasTrail=>trail;
    internal bool HasRing=>trail && trail!.HasRing;
    internal void Launch(Vector3 origin,bool right)
    {
        ResetView();
        if(dash)voice.PlayOneShot(dash!);
        if(trail)trail!.Launch(origin,right);
    }
    private int last,shown;

    internal static OroRecharge? Create(HeroController hero)
    {
        GameObject? go=null;
        try
        {
            var bank=CombatBank.Data;
            var clip=bank.Clip("Shadow Recharge");
            if(clip==null || clip.frames.Length!=OroWindow.FrameCount || clip.fps!=20 ||
               !clip.frames[OroWindow.BurstFrame].triggerEvent)throw new InvalidOperationException("clip mismatch");
            foreach(var f in clip.frames)
                if(!f.spriteCollection || f.spriteId<0 || f.spriteId>=f.spriteCollection.spriteDefinitions.Length)
                    throw new InvalidOperationException("sprite missing");
            go=new GameObject("KC Oro Recharge"){layer=hero.gameObject.layer};
            go.transform.SetParent(hero.Body.transform,false);
            go.transform.localPosition=bank.ChargePosition;
            go.transform.localScale=bank.ChargeScale;
            var fx=go.AddComponent<OroRecharge>();
            fx.frames=clip.frames;
            fx.sprite=go.AddComponent<tk2dSprite>();
            fx.sprite.SetSprite(clip.frames[0].spriteCollection,clip.frames[0].spriteId);
            fx.surface=go.GetComponent<Renderer>();
            var body=hero.GetComponent<Renderer>();
            fx.surface.sortingLayerID=body.sortingLayerID;
            fx.surface.sortingOrder=body.sortingOrder+1;
            fx.surface.enabled=false;
            fx.voice=go.AddComponent<AudioSource>();
            fx.voice.playOnAwake=false;
            var mix=hero.GetComponent<AudioSource>();
            if(mix)fx.voice.outputAudioMixerGroup=mix.outputAudioMixerGroup;
            fx.rise=bank.Sound("Rise");
            fx.burst=bank.Sound("Burst");
            fx.dash=bank.Sound("Shade");
            fx.trail=OroBurst.Create(go,body);
            return fx;
        }
        catch(Exception e)
        {
            if(go)Destroy(go);
            Debug.LogWarning($"KC Oro art fallback {e.Message}");
            return null;
        }
    }

    internal void Suspend()
    {
        ResetView();
        voice.Stop();
        if(trail)trail!.Draw(-1);
    }
    internal void ResetView()
    {
        last=-1;
        shown=0;
        surface.enabled=false;
    }
    internal void Draw(int age)
    {
        if(trail)trail!.Draw(age);
        int index=OroWindow.RechargeFrame(age);
        if(index==last)return;
        if(index<0)
        {
            ResetView();
            return;
        }
        var f=frames[index];
        sprite.SetSprite(f.spriteCollection,f.spriteId);
        surface.enabled=true;
        shown++;
        if(last<0 && index<OroWindow.BurstFrame)
        {
            if(rise)voice.PlayOneShot(rise!);
        }
        if(last<OroWindow.BurstFrame && index>=OroWindow.BurstFrame)
        {
            if(burst)voice.PlayOneShot(burst!);
        }
        last=index;
    }
}
