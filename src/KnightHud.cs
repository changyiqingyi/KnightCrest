using System;
using System.IO;
using Needleforge.Data;
using Silksong.UnityHelper.Util;
using UnityEngine;

namespace KnightCrest;

internal static class KnightHud
{
    const float Ppu=144f;
    // Both images are rendered offline by scripts/steel-wing.cjs.
    // In bottom-left coordinates the silk dial sits at (204,257) in play
    // and (268,194.5) on the compact save card.
    const int Height=464;
    const float PivotX=454+.834f*Ppu;
    static Texture2D Load(string name,int width,int height)
    {
        using var input=typeof(KnightHud).Assembly.GetManifestResourceStream(name+".png")
            ?? throw new InvalidDataException("Missing HUD image "+name);
        using var stream=new MemoryStream();
        input.CopyTo(stream);
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,false)
            {name=name,hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
        if(ImageConversion.LoadImage(tex,stream.ToArray(),false) &&
           tex.width==width && tex.height==height)return tex;
        UnityEngine.Object.Destroy(tex);
        throw new InvalidDataException("Invalid HUD image "+name);
    }

    static Sprite Profile()
    {
        var tex=Load("SteelCard",508,389);
        var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),
            new Vector2(.5f,.5f),Ppu,0,SpriteMeshType.FullRect);
        sprite.hideFlags=HideFlags.HideAndDontSave;
        return sprite;
    }

    internal static void Install(HudFrameData hud,BepInEx.Logging.ManualLogSource log)
    {
        try
        {
            var frame=Load("SteelWing",824,Height);
            var data=Tk2dUtil.CreateTk2dSpriteCollection(sprites:new[]{frame},
                spriteCenters:new[]{new Vector2(PivotX-250,Height/2)},pixelsPerUnit:Ppu);
            UnityEngine.Object.DontDestroyOnLoad(data.gameObject);
            tk2dSpriteAnimationClip Clip(string suffix,bool idle=false)=>new() {
                name="KC Steel Wing "+suffix, fps=20,
                frames=[data.CreateFrame(frame.name)],
                wrapMode=idle ? tk2dSpriteAnimationClip.WrapMode.Loop : tk2dSpriteAnimationClip.WrapMode.Once
            };
            var enter=Clip("Equip");
            var start=Clip("Start");
            var idle=Clip("Idle",true);
            var exit=Clip("Exit");
            hud.ProfileIcon=hud.SteelProfileIcon=Profile();
            hud.Appear=enter;
            hud.AppearFromNone=start;
            hud.Idle=idle;
            hud.Disappear=exit;
        }
        catch(Exception ex)
        {
            hud.Appear=hud.AppearFromNone=hud.Idle=hud.Disappear=null;
            log.LogWarning($"KC HUD Wanderer fallback {ex}");
        }
    }
}



