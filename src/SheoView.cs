using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace KnightCrest.Combat;

// Purely visual. Only our own crest's local slash clips can substitute a frame.
internal sealed class SheoView
{
    static readonly List<SheoView> cuts=new();
    static int cycle;
    internal static int NextInk=>cycle;
    static bool active,failed;
    static Transform? root;
    readonly tk2dSpriteAnimator anim;
    readonly Renderer source;
    readonly MeshFilter mesh;
    SpriteRenderer? overlay;
    int last=-1,index;
    readonly bool tailOnly;
    static readonly Predicate<SheoView> Expired=cut=>!cut.anim;
    // The paired FSM constructs its two renderers after the crest is bound.
    // The dash also spawns a 100 ms cosmetic tail outside the crest root.
    internal static void Track(tk2dSpriteAnimator? a,bool tail=false)
    {
        if(!root || !a || !a!.GetComponent<Renderer>() || !a.GetComponent<MeshFilter>())return;
        cuts.RemoveAll(Expired);
        foreach(var c in cuts)if(c.anim==a)return;
        cuts.Add(new SheoView(a,tail));
    }
    bool hidden,splashed,started;

    SheoView(tk2dSpriteAnimator a,bool tail=false)
    {
        tailOnly=tail;
        anim=a;source=a.GetComponent<Renderer>();mesh=a.GetComponent<MeshFilter>();
    }
    internal static void Bind(Transform? owner)
    {
        Clear();failed=false;
        if(!owner)return;
        try
        {
            root=owner;
            foreach(var a in owner!.GetComponentsInChildren<tk2dSpriteAnimator>(true))
            {
                if(!a.GetComponent<Renderer>() || !a.GetComponent<MeshFilter>())continue;
                cuts.Add(new SheoView(a));
            }
        }
        catch(Exception e){Debug.LogWarning($"KC Sheo bind {e}");Clear();}
    }

    void Hide()
    {
        if(overlay)overlay!.enabled=false;
        if(hidden && source)source.forceRenderingOff=false;
        hidden=false;
    }
    void Reset()
    {
        Hide();
        last=-1;started=splashed=false;
    }
    void Sample()
    {
        if(!anim || !source || !anim.gameObject.activeInHierarchy || !source.enabled || anim.CurrentClip==null)
        {Reset();return;}
        var clip=anim.CurrentClip;
        bool great=clip.name is "KC Core Great" or "KC Great C";
        bool dash=clip.name==DashVisual.Clip;
        bool spin=clip.name=="KC Cyclone Effect";
        bool end=clip.name=="KC Cyclone Effect End";
        bool art=great || dash || spin || end;
        if(!art && clip.name is not ("SlashEffect" or "SlashEffectAlt" or "UpSlashEffect" or "DownSlashEffect"))
        {Reset();return;}
        int f=anim.CurrentFrame;
        if(f<0 || f>=clip.frames.Length){Reset();return;}
        if(f<last)Reset();
        last=f;
        var frame=clip.frames[f];
        var def=frame.spriteCollection.spriteDefinitions[frame.spriteId];
        var sprites=SheoPaint.Lookup(def);
        if(sprites==null || !mesh || !mesh.sharedMesh || (!hidden && source.forceRenderingOff))
        {Hide();return;}
        var bounds=mesh.sharedMesh.bounds;
        if(bounds.size.x<.06f || bounds.size.y<.06f){Hide();return;}
        if(!started)
        {
            started=true;
            index=art?0:cycle;
            if(!art)cycle=(cycle+1)%4;
        }
        if(!overlay)
        {
            var go=new GameObject("KC Sheo wash"){layer=anim.gameObject.layer};
            go.transform.SetParent(anim.transform,false);
            overlay=go.AddComponent<SpriteRenderer>();
        }
        var paint=overlay!;
        paint.sprite=sprites[index];
        var size=paint.sprite.bounds.size;
        paint.transform.localPosition=bounds.center;
        paint.transform.localScale=new Vector3(bounds.size.x/size.x,bounds.size.y/size.y,1);
        paint.sortingLayerID=source.sortingLayerID;
        paint.sortingOrder=source.sortingOrder;
        paint.enabled=true;
        source.forceRenderingOff=true;
        hidden=true;
        if(!splashed && !tailOnly && !end && (!great || f>=4))
        {
            splashed=true;
            Splash(clip.name,bounds,great,dash,spin);
        }
    }

    internal static void Tick()
    {
        if(!root || failed)return;
        try
        {
            if(!ChargeAccess.Equipped || !BlueTools.SheoEquipped())
            {
                if(active)
                {
                    Stop();
                }
                return;
            }
            active=true;
            var hero=HeroController.UnsafeInstance;
            if(!hero || hero.cState==null || hero.cState.transitioning || hero.cState.dead)
            {Stop();return;}
            foreach(var cut in cuts)cut.Sample();
            foreach(var drop in drops)drop.Draw();
        }
        catch(Exception e){failed=true;Stop();Debug.LogWarning($"KC Sheo effect disabled {e}");}
    }
    static void Stop()
    {
        active=false;cycle=0;
        foreach(var c in cuts)c.Reset();
        foreach(var d in drops)if(d.view)d.view.enabled=false;
    }
    internal static void Clear()
    {
        Stop();
        foreach(var c in cuts)if(c.overlay)Object.Destroy(c.overlay!.gameObject);
        cuts.Clear();
        foreach(var d in drops)if(d.view)Object.Destroy(d.view.gameObject);
        drops.Clear();cursor=0;root=null;
        if(bead){Object.Destroy(bead!.texture);Object.Destroy(bead);bead=null;}
    }

    // Small teardrop sprites. No collision components, damage events or physics bodies.
    static readonly List<Drop> drops=new();
    static Sprite? bead;
    static int cursor;
    static Sprite MakeBead()
    {
        const int w=48,h=24;
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        var px=new Color32[w*h];
        for(int i=0;i<px.Length;i++)
        {
            float x=(i%w+.5f)/24-1,y=(i/w+.5f)/12-1;
            float radius=.72f*(1+.55f*x)*Mathf.Sqrt(1-x*x);
            px[i]=new Color(1,1,1,Mathf.Clamp01((radius-Mathf.Abs(y))*10));
        }
        tex.SetPixels32(px);tex.Apply(false,true);
        var s=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f),w);
        s.hideFlags=HideFlags.HideAndDontSave;return s;
    }
    sealed class Drop
    {
        internal SpriteRenderer view=null!;
        internal Vector3 pos,vel;
        internal Color color;
        internal float birth,scale;
        internal void Draw()
        {
            if(!view || !view.enabled)return;
            float t=Time.time-birth,u=t/.24f;
            if(u>=1){view.enabled=false;return;}
            var tr=view.transform;
            tr.position=pos+vel*t+Vector3.down*(5*t*t);
            tr.rotation=Quaternion.Euler(0,0,Mathf.Atan2(vel.y-10*t,vel.x)*Mathf.Rad2Deg);
            tr.localScale=Vector3.one*(scale*(1-.55f*u));
            color.a=1-Mathf.SmoothStep(0,1,(u-.35f)/.65f);view.color=color;
        }
    }
    void Splash(string clip,Bounds b,bool great,bool dash,bool spin)
    {
        if(!bead)bead=MakeBead();
        int n=great || dash ? 5 : 2;
        for(int i=0;i<n;i++)
        {
            if(drops.Count<10)
            {
                var go=new GameObject("KC paint fleck"){layer=anim.gameObject.layer};
                go.transform.SetParent(root,false);
                var v=go.AddComponent<SpriteRenderer>();v.sprite=bead;v.enabled=false;
                drops.Add(new Drop{view=v});
            }
            var d=drops[cursor++%drops.Count];
            d.view.sortingLayerID=source.sortingLayerID;d.view.sortingOrder=source.sortingOrder+1;
            float sign=i%2==0?1:-1;
            Vector3 dir=clip=="UpSlashEffect"?Vector3.up:clip=="DownSlashEffect"?Vector3.down:Vector3.left;
            Vector3 tangent=new(-dir.y,dir.x,0);
            var p=b.center+Vector3.Scale(b.extents,dir*(.76f-.06f*i)+tangent*(sign*.32f));
            if(great)p=b.center+Vector3.Scale(b.extents,new Vector3(-.86f+.085f*i,-.35f-i*.085f,0));
            if(dash)
            {
                p=b.center+Vector3.Scale(b.extents,new Vector3(-.89f+.15f*i,.21f*sign,0));
                dir=new Vector3(-.8f,.75f*sign,0);
            }
            if(spin)
            {
                p=b.center+Vector3.Scale(b.extents,new Vector3(.88f*sign,.23f*sign,0));
                dir=new Vector3(sign,.54f*sign,0);
            }
            var tr=anim.transform;
            d.pos=tr.TransformPoint(p);
            d.vel=tr.TransformVector(dir*(2.3f-.2f*i)+tangent*(great?1.1f+.5f*i:sign*1.4f)).normalized*(2.4f+.45f*i);
            d.color=SheoPaint.Ink(dash?SheoPalette.Dash(p.x):spin?SheoPalette.Spin(p.x,p.y):great?SheoPalette.Great(p.x-.25f,p.y+.16f):SheoPalette.Cycle[index]);
            d.scale=(great || dash ? .24f : .17f)*(i%2==0?1:.7f);
            d.birth=Time.time;d.view.enabled=true;
        }

    }
}
