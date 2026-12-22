using System;
using HarmonyLib;
using UnityEngine;

namespace KnightCrest.Combat;

// The ring stays at launch. The trail follows the first part of the dash
// then dissipates in place, independent of facing changes.
internal sealed class OroBurst : MonoBehaviour
{
    private tk2dSpriteAnimationFrame[] frames=null!;
    private tk2dSprite sprite=null!;
    private Renderer surface=null!;
    private SpriteRenderer? ring;
    private Vector3 origin,anchor;
    private Transform hero=null!;
    private float side;
    private int last;
    internal bool HasRing=>ring;

    internal static OroBurst? Create(GameObject parent,Renderer body)
    {
        GameObject? go=null;
        try
        {
            var clip=CombatBank.Data.Clip("Shadow Dash Burst");
            if(clip==null || clip.fps!=20 || clip.frames.Length!=13)throw new InvalidOperationException("trail clip");
            foreach(var f in clip.frames)
                if(!f.spriteCollection || f.spriteId<0 || f.spriteId>=f.spriteCollection.spriteDefinitions.Length)
                    throw new InvalidOperationException("trail sprite");
            go=new GameObject("KC Oro Burst"){layer=parent.layer};
            go.transform.SetParent(parent.transform,false);
            var fx=go.AddComponent<OroBurst>();
            fx.hero=parent.transform.parent;
            fx.frames=clip.frames;
            fx.sprite=go.AddComponent<tk2dSprite>();
            fx.sprite.SetSprite(clip.frames[0].spriteCollection,clip.frames[0].spriteId);
            fx.surface=go.GetComponent<Renderer>();
            fx.surface.sortingLayerID=body.sortingLayerID;
            fx.surface.sortingOrder=body.sortingOrder-1;
            fx.surface.enabled=false;
            var mat=fx.surface.sharedMaterial;
            if(mat && mat.HasProperty("_FlashAmount") && mat.HasProperty("_FlashColor"))
            {
                var tint=new MaterialPropertyBlock();
                fx.surface.GetPropertyBlock(tint);
                tint.SetColor("_FlashColor",new Color(.166f,.166f,.166f,1));
                tint.SetFloat("_FlashAmount",.38f);
                fx.surface.SetPropertyBlock(tint);
            }
            try
            {
                var source=CombatBank.Data.Ring;
                if(source)
                {
                    var circle=new GameObject("KC Oro Ring"){layer=go.layer};
                    circle.transform.SetParent(go.transform,false);
                    fx.ring=circle.AddComponent<SpriteRenderer>();
                    fx.ring.sprite=source;
                    fx.ring.sortingLayerID=body.sortingLayerID;
                    fx.ring.sortingOrder=body.sortingOrder-2;
                    fx.ring.enabled=false;
                }
            }
            catch(Exception e){Debug.LogWarning($"KC Oro ring fallback {e.Message}");}
            return fx;
        }
        catch(Exception e)
        {
            if(go)Destroy(go);
            Debug.LogWarning($"KC Oro trail fallback {e.Message}");
            return null;
        }
    }
    internal void Launch(Vector3 start,bool right)
    {
        origin=anchor=start;
        side=OroWindow.TrailSide(right);
        last=-1;
    }
    internal void Draw(int age)
    {
        int index=OroWindow.TrailFrame(age);
        if(index<0)
        {
            last=-1;
            surface.enabled=false;
            if(ring)ring!.enabled=false;
            return;
        }
        var scale=transform.parent.lossyScale;
        if(Mathf.Abs(scale.x)<.001f || Mathf.Abs(scale.y)<.001f)return;
        var here=hero.position;
        if(index<=3 || last<0)
        {
            anchor.x=OroWindow.TrailAnchor(origin.x,here.x,side);
            anchor.y=here.y;
        }
        transform.position=anchor+new Vector3(side*OroWindow.TrailPivot*OroWindow.TrailX,-.40f,.00101f);
        transform.rotation=Quaternion.identity;
        transform.localScale=new Vector3(side*OroWindow.TrailX/scale.x,OroWindow.TrailY/scale.y,1);
        if(index!=last)
        {
            var frame=frames[index];
            sprite.SetSprite(frame.spriteCollection,frame.spriteId);
            surface.enabled=true;
            last=index;
        }
        sprite.color=new Color(1,1,1,OroWindow.TrailOpacity(age));
        if(!ring)return;
        float t=Mathf.Clamp01(age/400f);
        ring!.enabled=t<1;
        if(t>=1)return;
        ring.transform.position=origin;
        float radius=Mathf.Lerp(.5f,1.4f,t*(2-t));
        ring.transform.localScale=new Vector3(side*radius/OroWindow.TrailX,radius/OroWindow.TrailY,1);
        ring.color=new Color(1,1,1,1-Mathf.SmoothStep(0,1,t));
    }
}
