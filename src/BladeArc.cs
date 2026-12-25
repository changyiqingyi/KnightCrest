using GlobalEnums;
using Needleforge.Attacks;
using Silksong.UnityHelper.Util;
using UnityEngine;
using System;

namespace KnightCrest.Combat;

internal static class BladeArc
{
    const int Count=16, Width=544, Height=480;
    const float Ppu=67f;
    const string Clip="KC Great C";
    static tk2dSpriteAnimation Fallback()
    {
        var frames=new Texture2D[7];
        var centers=new Vector2[frames.Length];
        for(int i=0;i<frames.Length;i++)
        {
            frames[i]=LoadFrame(i);
            centers[i]=new Vector2(408,180);
        }
        var data=PrivateAtlas.Create("BladeArc",sprites:frames,spriteCenters:centers,pixelsPerUnit:Ppu);
        UnityEngine.Object.DontDestroyOnLoad(data.gameObject);
        var library=data.gameObject.AddComponent<tk2dSpriteAnimation>();
        var sequence=new tk2dSpriteAnimationFrame[Count];
        // Antic precedes this clip. Align the burst with the existing first trigger.
        // Slot 6 is transparent. Keep both events and the 400 ms lifetime.
        int[] art={6,6,0,1,1,2,2,3,3,3,4,5,6,6,6,6};
        for(int i=0;i<Count;i++) sequence[i]=data.CreateFrame(frames[art[i]].name,triggerEvent:i==2 || i==9);
        library.clips=[new tk2dSpriteAnimationClip {
            name=Clip, fps=40, frames=sequence, wrapMode=tk2dSpriteAnimationClip.WrapMode.Once
        }];
        return library;
    }

    static tk2dSpriteAnimation? BuildGreat(BepInEx.Logging.ManualLogSource log)
    {
        GameObject? local=null;
        try
        {
            var source=CombatBank.Data.Clip("NA Big Slash Effect");
            if(source==null || source.frames.Length!=GreatLayout.Frames || source.fps!=GreatLayout.Rate)
                throw new InvalidOperationException("Unexpected Great Slash sequence");
            var frames=new tk2dSpriteAnimationFrame[GreatLayout.Frames];
            for(int i=0;i<frames.Length;i++)
            {
                var src=source.frames[GreatLayout.Source(i)];
                if(!src.spriteCollection || src.spriteId<0 || src.spriteId>=src.spriteCollection.spriteDefinitions.Length)
                    throw new InvalidOperationException("Unresolved Great Slash sprite");
                frames[i]=new tk2dSpriteAnimationFrame {
                    spriteCollection=src.spriteCollection,spriteId=src.spriteId,
                    triggerEvent=GreatLayout.Trigger(i),eventInfo=""
                };
            }
            local=new GameObject("KC Great visual library");
            var library=local.AddComponent<tk2dSpriteAnimation>();
            library.clips=[new tk2dSpriteAnimationClip {
                name="KC Core Great",fps=GreatLayout.Rate,frames=frames,wrapMode=tk2dSpriteAnimationClip.WrapMode.Once
            }];
            UnityEngine.Object.DontDestroyOnLoad(local);
            return library;
        }
        catch(Exception ex)
        {
            if(local)UnityEngine.Object.Destroy(local);
            log.LogWarning($"KC Great visual fallback: {ex.Message}");
            return null;
        }
    }

    public static ChargedAttack Build(BepInEx.Logging.ManualLogSource log)
    {
        var native=BuildGreat(log);
        var library=native ?? Fallback();
        SheoPaint.Prepare(library.clips,true);
        var step=new ChargedAttack.Step {
            Name="Knight Great Slash",AnimLibrary=library,AnimName=library.clips[0].name,
            DamageMult=2.5f,SilkGeneration=HitSilkGeneration.Full,
            Sound=GreatSweep(),Scale=Vector2.one,KeepWorldPosition=true,
            Hitbox=[new(.24f, .32f),new(-.24f,2.84f),new(-1.62f,2.71f),
                new(-3.22f,2.1f),new(-4.32f,1.18f),new(-4.75f,.1f),
                new(-4.38f,-.95f),new(-3.3f,-1.55f),new(-1.62f,-1.79f),
                new(-.3f,-1.6f)]
        };
        if(native)
        {
            step.Position=new Vector3(GreatLayout.X,0,step.Position.z);
            step.Scale=new Vector2(GreatLayout.Scale,GreatLayout.Scale);
            static Vector2 ConvertPoint(Vector2 p)
            {
                var local=GreatLayout.Local(p.x,p.y);
                return new Vector2(local.x,local.y);
            }
            var clash=step.TinkerHitbox;
            step.Hitbox=Array.ConvertAll(step.Hitbox,ConvertPoint);
            if(clash!=null)step.TinkerHitbox=Array.ConvertAll(clash,ConvertPoint);
        }
        return new ChargedAttack {Name="KC Great Slash",Steps=[step],
            PlayOnActivation=true,PlayStepsInSequence=false,DisableAfterLastStep=true};
    }

    static Texture2D LoadFrame(int frame)
    {
        var tex=new Texture2D(Width,Height,TextureFormat.RGBA32,false);
        if(frame==6)
        {
            tex.SetPixels32(new Color32[Width*Height]);
            tex.Apply(false,false);
        }
        else
        {
            string key=$"GreatC.{frame}.png";
            using var source=typeof(BladeArc).Assembly.GetManifestResourceStream(key)
                ?? throw new InvalidOperationException($"Missing {key}");
            using var bytes=new System.IO.MemoryStream();
            source.CopyTo(bytes);
            if(!ImageConversion.LoadImage(tex,bytes.ToArray(),false) ||
               tex.width!=Width || tex.height!=Height)
                throw new InvalidOperationException($"Invalid {key}");
        }
        tex.name="KC_GreatC_"+frame;
        tex.wrapMode=TextureWrapMode.Clamp;
        tex.filterMode=FilterMode.Bilinear;
        return tex;
    }

    internal static AudioClip GreatSweep()
    {
        try
        {
            var dir=System.IO.Path.GetDirectoryName(typeof(BladeArc).Assembly.Location);
            var core=System.IO.Path.Combine(dir!,"GreatCore.stereo.pcm");
            if(System.IO.File.Exists(core))
            {
                try
                {
                    var data=GreatSound.ReadCore(core);
                    var original=AudioClip.Create("KC Great Core",GreatSound.CoreFrames,2,GreatSound.Rate,false);
                    if(original.SetData(data,0))
                    {
                        return original;
                    }
                    UnityEngine.Object.Destroy(original);
                }
                catch(Exception e){ Debug.LogWarning($"KC core unavailable: {e.Message}"); }
            }
            var samples=GreatSound.Read(System.IO.Path.Combine(dir!,"GreatRelease.pcm"));
            var clip=AudioClip.Create("KC Great Release",samples.Length,1,GreatSound.Rate,false);
            if(clip.SetData(samples,0))
            {
                return clip;
            }
            UnityEngine.Object.Destroy(clip);
        }
        catch(Exception e){ Debug.LogWarning($"KC recording unavailable: {e.Message}"); }
        return Sweep();
    }

    internal static AudioClip Sweep()
    {
        const int rate=44100;
        var samples=new float[rate*2/5];
        var rng=new System.Random(198);
        double low=0,high=0;
        for(int i=0;i<samples.Length;i++)
        {
            double t=i/(double)rate,n=rng.NextDouble()*2-1;
            low+=.042*(n-low); high+=(.54-.38*t/.4)*(n-high);
            double air=Math.Exp(-Math.Pow((t-.091)/.052,2))*(high-low);
            double body=Math.Sin(2*Math.PI*(310*t-300*t*t))*Math.Exp(-12*t);
            double ring=Math.Sin(2*Math.PI*1840*t)*Math.Exp(-17*t);
            samples[i]=GreatSound.Gain*(float)((.55*air+.23*body+.08*ring)*Math.Min(1,t*110)*Math.Min(1,(.4-t)*30));
        }
        var clip=AudioClip.Create("KC Silk Edge",samples.Length,1,rate,false);
        clip.SetData(samples,0);
        return clip;
    }
}
