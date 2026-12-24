using System;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Silksong.UnityHelper.Util;

namespace KnightCrest.Combat;

// Private, visual-only variants. Never change a shared clip, hitbox or attack name.
[HarmonyPatch(typeof(tk2dSpriteAnimator),"Play",new[]{typeof(tk2dSpriteAnimationClip),typeof(float),typeof(float)})]
internal static class PrideCuts
{
    static readonly Dictionary<string,(tk2dSpriteAnimationClip normal,tk2dSpriteAnimationClip marked)> variants=new();
    internal static void BuildVariants(tk2dSpriteAnimationClip[] normal)
    {
        using var input=typeof(PrideCuts).Assembly.GetManifestResourceStream("Pride.bin") ?? throw new InvalidDataException("Pride.bin");
        using var r=new BinaryReader(input);
        var textures=new Texture2D[8];
        var centers=new Vector2[8];
        var quads=new Vector3[8][];
        for(int i=0;i<8;i++){
            var q=quads[i]=new Vector3[4];
            for(int j=0;j<4;j++)q[j]=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            centers[i]=-64f*(Vector2)q[0];
            var tex=textures[i]=new Texture2D(2,2,TextureFormat.RGBA32,false){
                name="KC Mantis "+i,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            if(!ImageConversion.LoadImage(tex,r.ReadBytes(r.ReadInt32()),false))throw new InvalidDataException(tex.name);
        }
        if(input.Position!=input.Length)throw new InvalidDataException("Unexpected Pride data");
        var atlas=PrivateAtlas.Create("Mantis",textures,centers,64f);
        UnityEngine.Object.DontDestroyOnLoad(atlas.gameObject);
        var ids=new int[8];
        for(int i=0;i<8;i++){
            var q=quads[i];
            ids[i]=atlas.CreateFrame(textures[i].name).spriteId;
            var def=atlas.spriteDefinitions[ids[i]];
            def.positions=q;
            def.boundsData=new[]{(q[0]+q[3])*.5f,q[3]-q[0]};
            def.untrimmedBoundsData=def.boundsData;
        }
        var marked=new tk2dSpriteAnimationClip[normal.Length];
        for(int i=0;i<normal.Length;i++){
            var src=normal[i];
            var frames=new tk2dSpriteAnimationFrame[src.frames.Length];
            for(int j=0;j<frames.Length;j++){
                var f=src.frames[j];
                int phase=HorizontalCut.SourceFrame(j)/2;
                // Transparent lead-in and timed events are identical in both versions.
                frames[j]=new tk2dSpriteAnimationFrame{
                    spriteCollection=phase==0?f.spriteCollection:atlas,
                    spriteId=phase==0?f.spriteId:ids[2*i+phase-1],
                    triggerEvent=f.triggerEvent,eventInfo=f.eventInfo
                };
            }
            marked[i]=new tk2dSpriteAnimationClip{name=src.name,fps=src.fps,frames=frames,wrapMode=src.wrapMode};
        }
        SheoPaint.Prepare(marked,false);
        for(int i=0;i<normal.Length;i++)variants[normal[i].name]=(normal[i],marked[i]);
    }

    // Also covers sprint and wall attacks, which reuse these local clips.
    static void Prefix(ref tk2dSpriteAnimationClip __0)
    {
        if(__0?.name==null || !variants.TryGetValue(__0.name,out var pair))return;
        if(!ReferenceEquals(__0,pair.normal) && (__0.frames==null ||
           __0.frames.Length!=pair.normal.frames.Length ||
           __0.frames[6]?.spriteCollection!=pair.normal.frames[6].spriteCollection))return;
        if(ChargeAccess.Equipped && BlueTools.PrideEquipped)__0=pair.marked;
    }
}
