using System;
using System.Collections.Generic;
using System.IO;
using Silksong.UnityHelper.Util;
using UnityEngine;

namespace KnightCrest.Combat;

// Fixed order, versioned with the embedded data. No external assemblies or scene objects.
internal sealed class CombatBank
{
    internal static CombatBank Data { get; private set; }=null!;
    internal static void Load()
    {
        if(Data==null)Data=new CombatBank();
    }
    readonly Dictionary<string,tk2dSpriteAnimationClip> clips=new();
    readonly Dictionary<string,AudioClip> sounds=new();
    readonly Dictionary<int,Sprite> icons=new();
    internal tk2dSpriteAnimationClip Clip(string name)=>clips[name];
    internal AudioClip Sound(string name)=>sounds[name];
    internal Sprite Icon(int id)=>icons[id];
    internal readonly Vector3 SpinPosition,SpinScale,ChargePosition,ChargeScale;
    internal readonly Vector2[] DashPoints,SpinPoints;
    internal readonly Sprite Ring;

    CombatBank()
    {
        using var input=typeof(CombatBank).Assembly.GetManifestResourceStream("Combat.bin")
            ?? throw new InvalidDataException("Missing combat bank");
        using var r=new BinaryReader(input);
        if(r.ReadString()!="KC110")throw new InvalidDataException("Invalid combat bank");
        Vector3 V()=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        Vector2[] Polygon(int count,bool spin)
        {
            Vector2 offset=V();
            if(r.ReadInt32()!=count)throw new InvalidDataException("Unexpected polygon");
            var pts=new Vector2[count];
            for(int i=0;i<count;i++)
            {
                Vector2 v=V();
                pts[i]=spin?Vector2.Scale(v+offset,SpinScale)+(Vector2)SpinPosition:v;
            }
            return pts;
        }
        Texture2D Texture(string name)
        {
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false)
                {name=name,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,hideFlags=HideFlags.HideAndDontSave};
            if(!ImageConversion.LoadImage(tex,r.ReadBytes(r.ReadInt32()),false))
                throw new InvalidDataException(name);
            return tex;
        }
        Sprite IconSprite(string key)
        {
            float ppu=r.ReadSingle();
            var pivot=V();
            var t=Texture(key);
            var sprite=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(pivot.x/t.width,pivot.y/t.height),ppu,0,SpriteMeshType.FullRect);
            sprite.hideFlags=HideFlags.HideAndDontSave;
            sprite.name=key;
            return sprite;
        }
        void Audio(string key)
        {
            int channels=r.ReadInt32(),rate=r.ReadInt32(),samples=r.ReadInt32();
            if(sounds.ContainsKey(key)){input.Seek(samples*2,SeekOrigin.Current);return;}
            var pcm=new float[samples];
            for(int i=0;i<samples;i++)pcm[i]=GreatSound.Gain*r.ReadInt16()/32768f;
            var clip=AudioClip.Create(key,samples/channels,channels,rate,false);
            clip.hideFlags=HideFlags.HideAndDontSave;
            if(!clip.SetData(pcm,0))throw new InvalidDataException(key);
            sounds.Add(key,clip);
        }
        var textures=new List<Texture2D>();
        var quads=new List<Vector3[]>();
        var centers=new List<Vector2>();
        void Animation(string name,int count,int rate)
        {
            if(r.ReadSingle()!=rate || r.ReadInt32()!=count)throw new InvalidDataException(name);
            var frames=new tk2dSpriteAnimationFrame[count];
            for(int i=0;i<count;i++)
            {
                bool trigger=r.ReadBoolean();
                int id=r.ReadInt32();
                if(id==textures.Count)
                {
                    var quad=new[]{V(),V(),V(),V()};
                    quads.Add(quad);
                    textures.Add(Texture("KC frame "+id));
                    centers.Add(-64f*(Vector2)quad[0]);
                }
                if(id<0 || id>=textures.Count)throw new InvalidDataException("Frame index");
                frames[i]=new tk2dSpriteAnimationFrame{spriteId=id,triggerEvent=trigger,eventInfo=""};
            }
            clips[name]=new tk2dSpriteAnimationClip{name=name,frames=frames,fps=rate,wrapMode=tk2dSpriteAnimationClip.WrapMode.Once};
        }
        Animation("SlashEffect",6,40);Audio("sword_3");
        Animation("SlashEffectAlt",6,40);Audio("sword_4");
        Animation("UpSlashEffect",6,40);Audio("sword_3");
        Animation("DownSlashEffect",6,40);Audio("sword_2");
        Animation("NA Big Slash Effect",16,40);
        Animation("NA Dash Slash Effect",7,20);
        DashPoints=Polygon(7,false);
        Animation("Cyclone Effect",5,20);
        Animation("Cyclone Effect End",1,20);
        SpinPosition=V();SpinScale=V();SpinPoints=Polygon(5,true);
        Animation("Shadow Recharge",21,20);
        Animation("Shadow Dash Burst",13,20);
        ChargePosition=V();ChargeScale=V();
        foreach(int id in new[]{13,25,32,26})icons.Add(id,IconSprite("KC charm "+id));
        Ring=IconSprite("KC ring");
        using var resource=typeof(CombatBank).Assembly.GetManifestResourceStream("Steady.png") ?? throw new InvalidDataException("Steady.png");
        using var bytes=new MemoryStream();
        resource.CopyTo(bytes);
        var steady=new Texture2D(2,2,TextureFormat.RGBA32,false)
            {name="KC charm 14",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        if(!ImageConversion.LoadImage(steady,bytes.ToArray(),true))throw new InvalidDataException("Steady.png");
        icons[14]=Sprite.Create(steady,new Rect(0,0,steady.width,steady.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
        icons[14].name=steady.name;
        Audio("Spin");Audio("Rise");Audio("Burst");Audio("Shade");
        if(r.ReadString()!="end" || input.Position!=input.Length || textures.Count!=70)
            throw new InvalidDataException("Incomplete combat bank");
        var data=PrivateAtlas.Create("CombatBank",sprites:textures,spriteCenters:centers,pixelsPerUnit:64f);
        UnityEngine.Object.DontDestroyOnLoad(data.gameObject);
        var indices=new int[textures.Count];
        for(int i=0;i<textures.Count;i++)
        {
            int id=data.CreateFrame(textures[i].name).spriteId;
            indices[i]=id;
            var d=data.spriteDefinitions[id];
            var quad=quads[i];
            d.positions=quad;
            d.boundsData=new[]{(quad[0]+quad[3])*.5f,quad[3]-quad[0]};
            d.untrimmedBoundsData=d.boundsData;
        }
        foreach(var clip in clips.Values)foreach(var f in clip.frames)
        {
            f.spriteCollection=data;
            f.spriteId=indices[f.spriteId];
        }
    }
}
