using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace KnightCrest.Combat;

internal static class SheoPaint
{
    static readonly Dictionary<tk2dSpriteDefinition,Sprite[]> cache=new();
    internal static Sprite[]? Lookup(tk2dSpriteDefinition def)=>cache.TryGetValue(def,out var sprites)?sprites:null;
    internal static Color Ink(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
    static readonly (float x,float y,float w,float h,float inner)[] White={
        (.62f,.56f,.13f,.16f,.75f),(.72f,.59f,.15f,.16f,.82f),(.70f,.69f,.14f,.06f,.63f),
        (.59f,.42f,.06f,.17f,.82f),(.60f,.34f,.03f,.09f,.69f),(.71f,.43f,.16f,.11f,.70f),
        (.80f,.38f,.06f,.08f,.82f),(.80f,.56f,.06f,.07f,.80f)};
    internal static Texture2D Icon()
    {
        using var input=typeof(SheoPaint).Assembly.GetManifestResourceStream("SheoMask.png")!;
        using var stream=new System.IO.MemoryStream();
        input.CopyTo(stream);
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,true){name="KC Sheo C",
            wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,hideFlags=HideFlags.HideAndDontSave};
        if(!ImageConversion.LoadImage(tex,stream.ToArray(),false))throw new InvalidOperationException("Sheo icon");
        var p=tex.GetPixels32();
        for(int i=0;i<p.Length;i++)
        {
            if(p[i].a==0)continue;
            float x=(i%tex.width+.5f)/tex.width,y=1-(i/tex.width+.5f)/tex.height;
            float white=0;
            foreach(var m in White)
            {
                float u=(x-m.x)/m.w,v=(y-m.y)/m.h;
                white=Mathf.Max(white,Mathf.InverseLerp(1,m.inner,Mathf.Sqrt(u*u+v*v)));
            }
            var c=Color.Lerp(Ink(SheoPalette.Great(x-.54f,.57f-y)),Color.white,white);
            c.a=p[i].a/255f;
            p[i]=c;
        }
        tex.SetPixels32(p);
        tex.Apply(true,true);
        return tex;
    }

    // Read each distinct atlas rectangle once, including packed rotations.
    // A local sprite follows the live mesh bounds. No writes to KnightCore.
    static Color32[] Read(tk2dSpriteDefinition def,out int w,out int h)
    {
        var atlas=def.material.mainTexture;
        var uv=def.uvs;
        Vector2 Px(int k)=>new(Mathf.Round(uv[k].x*atlas.width),Mathf.Round(uv[k].y*atlas.height));
        var a=Px(0); var u=Px(1)-a; var v=Px(2)-a;
        w=Mathf.RoundToInt(u.magnitude);h=Mathf.RoundToInt(v.magnitude);
        if(w<4 || h<4)return Array.Empty<Color32>();
        if(w>1024 || h>1024 || Vector2.Dot(u,v)!=0)throw new InvalidOperationException("unexpected UVs");
        var lo=Vector2.Min(a,a+u+v);
        int width=(int)Mathf.Abs(u.x+v.x),height=(int)Mathf.Abs(u.y+v.y);
        var rt=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);
        var old=RenderTexture.active;
        var temp=new Texture2D(width,height,TextureFormat.RGBA32,false);
        try
        {
            Graphics.Blit(atlas,rt,new Vector2((float)width/atlas.width,(float)height/atlas.height),
                new Vector2(lo.x/atlas.width,lo.y/atlas.height));
            RenderTexture.active=rt;
            temp.ReadPixels(new Rect(0,0,width,height),0,0,false);
            var raw=temp.GetPixels32();var pixels=new Color32[w*h];
            u/=w;v/=h;var origin=a-lo+.5f*(u+v);
            int strideX=(int)u.x+width*(int)u.y,strideY=(int)v.x+width*(int)v.y;
            int offset=(int)origin.x+width*(int)origin.y;
            for(int j=0;j<h;j++)for(int i=0;i<w;i++)pixels[j*w+i]=raw[offset+i*strideX+j*strideY];
            return pixels;
        }
        finally{RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Object.Destroy(temp);}
    }

    internal static void Prepare(tk2dSpriteAnimationClip[] clips,bool great)
    {
        try
        {
            int count=0;
            bool dash=clips[0].name==DashVisual.Clip;
            bool spin=clips[0].name=="KC Cyclone Effect";
            foreach(var clip in clips)foreach(var f in clip.frames)
            {
                var d=f.spriteCollection.spriteDefinitions[f.spriteId];
                if(cache.ContainsKey(d))continue;
                var raw=Read(d,out int w,out int h);
                if(raw.Length==0)continue;
                byte peak=0;
                foreach(var c in raw)if(c.a>peak)peak=c.a;
                if(peak==0)continue;
                var set=new Sprite[great?1:4];
                var pixels=new Color32[raw.Length];
                for(int n=0;n<set.Length;n++)
                {
                    var hue=Ink(SheoPalette.Cycle[n]);
                    for(int k=0;k<raw.Length;k++)
                    {
                        float x=(k%w+.5f)/w,y=(k/w+.5f)/h;
                        float coverage=raw[k].a/(float)peak;
                        Color c;
                        if(great)
                        {
                            var p=d.positions[0]+(d.positions[1]-d.positions[0])*x+(d.positions[2]-d.positions[0])*y;
                            c=Ink(dash ? SheoPalette.Dash(p.x) : spin ? SheoPalette.Spin(p.x,p.y)
                                : SheoPalette.Great(p.x-.25f,p.y+.16f));
                            c=Color.Lerp(c,Color.white,.13f*Mathf.Pow(coverage,6));
                        }
                        else
                        {
                            // A wet edge, a wash of colour, then a pale core on the densest bristles.
                            float wash=.60f+.40f*Mathf.SmoothStep(0,1,coverage);
                            float light=.80f*Mathf.SmoothStep(0,1,(coverage-.84f)/.16f);
                            c=Color.Lerp(hue*wash,Color.white,light);
                        }
                        c.a=raw[k].a/255f;
                        pixels[k]=c;
                    }
                    var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){name="KC paint "+d.name+n,
                        wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
                    tex.SetPixels32(pixels);tex.Apply(false,true);
                    var s=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f),64,0,SpriteMeshType.FullRect);
                    s.hideFlags=HideFlags.HideAndDontSave;
                    set[n]=s;
                }
                cache[d]=set;count++;
            }
        }
        catch(Exception e){Debug.LogWarning($"KC Sheo atlas fallback {e}");}
    }
    internal static void Clear()
    {
        foreach(var set in cache.Values)foreach(var s in set)if(s){Object.Destroy(s.texture);Object.Destroy(s);}
        cache.Clear();
    }
}
