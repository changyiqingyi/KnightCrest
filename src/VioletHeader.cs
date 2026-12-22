using HarmonyLib;
using TeamCherry.NestedFadeGroup;
using UnityEngine;

namespace KnightCrest;

// Needleforge clones the Blue header. Replace just our section, retaining
// the native layout and the opacity selected by the inventory.
[HarmonyPatch(typeof(InventoryItemToolManager),"RefreshTools",new[]{typeof(bool),typeof(bool)})]
internal static class VioletHeader
{
    internal static ToolItemType Type;
    private static Sprite? glyph;

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(NestedFadeGroupSpriteRenderer[] ___listSectionHeaders)
    {
        int index=(int)Type;
        if(index<=0 || ___listSectionHeaders==null || index>=___listSectionHeaders.Length)return;
        var header=___listSectionHeaders[index];
        if(!header || !header.Sprite)return;
        if(!glyph)
        {
            var source=header.Sprite;
            glyph=Make(source);
        }
        if(header.Sprite!=glyph)header.Sprite=glyph;
        var color=header.Color;
        header.Color=new Color(218f/255,155f/255,1,color.a);
    }

    // A pointed nail inside an open eye, with two tapering side flourishes.
    private static Sprite Make(Sprite source)
    {
        var rect=source.rect;
        int w=384,h=Mathf.Clamp(Mathf.RoundToInt(w*rect.height/rect.width),48,384);
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,true) {
            name="KC Violet Divider",wrapMode=TextureWrapMode.Clamp,
            filterMode=FilterMode.Trilinear,hideFlags=HideFlags.HideAndDontSave
        };
        var pixels=new Color32[w*h];
        for(int j=0;j<h;j++)
        for(int i=0;i<w;i++)
        {
            float x=Mathf.Abs(i+.5f-w*.5f),y=j+.5f-h*.5f;
            float u=x/h,v=Mathf.Abs(y)/h;
            float ring=Mathf.Abs(Mathf.Sqrt(u*u+v*v)-.304f)-.033f;
            float nail=Mathf.Max(u+.22f*v-.102f,v-.47f);
            float wing=Mathf.Max(Mathf.Max(.35f-u,u-w*.5f/h),
                v-.053f*(1-2*x/w)-.091f*Mathf.Exp(-14*Mathf.Abs(u-.41f)));
            float dist=Mathf.Min(wing,Mathf.Min(nail,Mathf.Max(ring,.106f-u)));
            pixels[j*w+i]=new Color32(255,255,255,(byte)(255*Mathf.Clamp01(.5f-dist*h)));
        }
        tex.SetPixels32(pixels);
        tex.Apply(true,true);
        var sprite=Sprite.Create(tex,new Rect(0,0,w,h),source.pivot/rect.size,
            w*source.pixelsPerUnit/rect.width,0,SpriteMeshType.FullRect);
        sprite.name=tex.name;
        sprite.hideFlags=HideFlags.HideAndDontSave;
        return sprite;
    }
}
