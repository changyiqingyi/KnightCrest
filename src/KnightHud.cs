using System;
using System.IO;
using Needleforge.Data;
using Silksong.UnityHelper.Util;
using UnityEngine;

namespace KnightCrest;

internal static class KnightHud
{
    const float Ppu=144f;
    // Atlas coordinates use top-left origin. Keep the orb circular and
    // shorten only the blade past the guard to the fitted HUD endpoint.
    const int Width=824, Height=320, PivotY=839;
    const float PivotX=454+.834f*Ppu;
    // A stationary backplate behind the native fill. Radius 46 and boss 18
    // at 64 px/unit correspond to 103.5 and 40.5 on the 144 px/unit frame.
    static Color32 Socket(int x,int y,float r)
    {
        float light=Mathf.Clamp01(.5f-(x*.45f+y*.85f)/80f);
        Color32 black=new(9,6,9,255);
        float slot=y+.56f*x;
        if(r<31 && Mathf.Abs(slot)<5)return black;
        if(r<30 && slot>=5 && slot<8)return new(241,232,227,255);
        if(r<29)return Color32.Lerp(new(94,83,93,255),new(217,206,202,255),light);
        if(r<32)return new(51,40,45,255);
        if(r<37)return Color32.Lerp(new(132,119,122,255),new(242,233,222,255),light);
        if(r<42 || r>99)return black;
        float t=Mathf.Clamp01(.68f-y/185f+x/470f-Mathf.Abs(r-72)/105f);
        return Color32.Lerp(new(34,19,21,255),new(78,43,54,255),t);
    }

    // Only sample the two metal housings. Stop before the first mask
    // and taper the last clean blade cross-section to the fitted point.
    const float Scale=129f/103f, BladeEnd=3.5f;
    static Color32 Silver(Color32[] atlas,float dx,float dy)
    {
        float r=Mathf.Sqrt(dx*dx+dy*dy);
        if(r<103)return Socket(Mathf.RoundToInt(dx),Mathf.RoundToInt(dy),r);
        float u=521+dx*Scale, v=dy*Scale;
        if(u<296 || Mathf.Abs(v)>161)return default;
        // Straighten the two free tips, fading to the original arc at the rim.
        if(u<385f)
        {
            float t=Mathf.Clamp01((385f-u)/85f);
            float tip=Mathf.Lerp(18f,21f,Mathf.Clamp01(v/8f+.5f));
            float d=Mathf.Abs(v)-tip;
            if(d<0)return default;
            v=Mathf.Sign(v)*(tip+d*(1f+.72f*t*t));
            if(Mathf.Abs(v)>161f)return default;
        }
        const float shoulder=(748-521)/Scale;
        if(dx>shoulder)
        {
            float width=1-(dx-shoulder)/((BladeEnd+.834f)*Ppu-shoulder);
            if(width<=0 || Mathf.Abs(v)>29*width)return default;
            u=748;
            v/=width;
        }
        int x=Mathf.RoundToInt(u), y=Mathf.RoundToInt(v);
        var a=atlas[(1023-173-y)*1536+x];
        var b=atlas[(1023-503-y)*1536+x];
        // Retain the original coverage and the two atlas lighting passes.
        int alpha=r<113 ? 255 : Mathf.Clamp((a.r-4)*10,0,255);
        if(alpha==0)return default;
        int delta=Mathf.RoundToInt(.7f*(b.g-a.g));
        float shade=Mathf.InverseLerp(160f,24f,a.g+delta);
        delta+=Mathf.RoundToInt(26f*shade*shade*(3f-2f*shade));
        return new Color32((byte)Mathf.Clamp(a.r+delta,0,255),
            (byte)Mathf.Clamp(a.g+delta,0,255),(byte)Mathf.Clamp(a.b+delta,0,255),(byte)alpha);
    }

    // Pearl B. Compress the small reflections into two broad silver planes.
    // Filter only similar tones inside the metal, never the dial or coverage.
    static void PearlSilver(Color32[] pixels)
    {
        var source=(Color32[])pixels.Clone();
        bool Metal(int x,int y)
        {
            float dx=x-204+.5f,dy=PivotY+Height/2-814-y-.5f;
            return dx*dx+dy*dy>=103*103;
        }
        for(int y=0;y<Height;y++)
        for(int x=0;x<Width;x++)
        {
            int index=y*Width+x;
            var c=source[index];
            if(c.a==0 || !Metal(x,y))continue;
            float sum=0, total=0;
            for(int j=Math.Max(0,y-2);j<=Math.Min(Height-1,y+2);j++)
            for(int i=Math.Max(0,x-2);i<=Math.Min(Width-1,x+2);i++)
            {
                var n=source[j*Width+i];
                if(n.a==0 || !Metal(i,j))continue;
                float weight=(3-Math.Abs(i-x))*(3-Math.Abs(j-y))*n.a
                    *Mathf.Clamp01(1f-Math.Abs(n.g-c.g)/74f);
                sum+=weight*n.g;
                total+=weight;
            }
            float tone=sum/total;
            var shadow=Color32.Lerp(new(35,29,39,c.a),new(151,139,155,c.a),
                Mathf.SmoothStep(0,1,(tone-22)/96));
            var light=Color32.Lerp(new(223,214,222,c.a),new(255,250,248,c.a),
                Mathf.SmoothStep(0,1,(tone-190)/65));
            var pearl=Color32.Lerp(shadow,light,Mathf.SmoothStep(0,1,(tone-111)/87));
            pearl.a=c.a;
            pixels[index]=pearl;
        }
    }
    static Texture2D Frame()
    {
        using var input=typeof(KnightHud).Assembly.GetManifestResourceStream("HudSilver.png")
            ?? throw new InvalidDataException("Missing silver atlas");
        using var stream=new MemoryStream();
        input.CopyTo(stream);
        var atlas=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try
        {
            if(!ImageConversion.LoadImage(atlas,stream.ToArray(),false) ||
               atlas.width!=1536 || atlas.height!=1024)throw new InvalidDataException("HUD atlas size");
            var pixels=atlas.GetPixels32();
            var output=new Color32[Width*Height];
            // Supersample coverage in premultiplied space, so the metal
            // never inherits a black fringe from the sheet background.
            for(int y=0;y<Height;y++)
            for(int x=0;x<Width;x++)
            {
                int red=0,green=0,blue=0,alpha=0;
                for(int i=0;i<4;i++)
                {
                    var c=Silver(pixels,x-204+.25f+.5f*(i&1),PivotY+Height/2-814-y-.25f-.5f*(i>>1));
                    red+=c.r*c.a; green+=c.g*c.a; blue+=c.b*c.a; alpha+=c.a;
                }
                if(alpha==0)continue;
                var pixel=new Color32((byte)(red/alpha),(byte)(green/alpha),
                    (byte)(blue/alpha),(byte)((alpha+2)/4));
                output[y*Width+x]=pixel;
            }
            PearlSilver(output);
            var frame=new Texture2D(Width,Height,TextureFormat.RGBA32,false){name="KC Nail C"};
            frame.SetPixels32(output);
            frame.Apply(false,false);
            return frame;
        }
        finally{UnityEngine.Object.Destroy(atlas);}
    }

    // Save cards use a separate 226x173 image, with the dial at (119,96)
    // measured from the bottom. End the guard before the first health mask.
    static Sprite Profile(Texture2D frame)
    {
        const int w=508,h=389;
        var buffer=new Color32[w*h];
        var source=frame.GetPixels32();
        for(int y=0;y<Height;y++)
        for(int x=0;x<204+150;x++)
        {
            var c=source[y*Width+x];
            float dx=x+.5f-204,dy=Mathf.Abs(y+.5f-185);
            if(dx>0 && c.a!=0)
            {
                // Keep the circular rim and a short faceted point, without the HUD blade.
                float rim=113f-Mathf.Sqrt(dx*dx+dy*dy);
                float point=150f-dx-dy*(1.32f-.007f*Mathf.Min(dy,50f));
                c.a=(byte)Mathf.RoundToInt(c.a*Mathf.Clamp01(.5f+Mathf.Max(rim,point)));
            }
            buffer[(y+38)*w+x+64]=c;
        }
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false)
            {name="KC Pearl Profile",hideFlags=HideFlags.HideAndDontSave};
        tex.SetPixels32(buffer);
        tex.Apply(false,true);
        var sprite=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f),144,0,SpriteMeshType.FullRect);
        sprite.hideFlags=HideFlags.HideAndDontSave;
        return sprite;
    }

    internal static void Install(HudFrameData hud,BepInEx.Logging.ManualLogSource log)
    {
        try
        {
            var frame=Frame();
            var data=Tk2dUtil.CreateTk2dSpriteCollection(sprites:new[]{frame},
                spriteCenters:new[]{new Vector2(PivotX-250,Height/2)},pixelsPerUnit:Ppu);
            UnityEngine.Object.DontDestroyOnLoad(data.gameObject);
            tk2dSpriteAnimationClip Clip(string suffix,bool idle=false)=>new() {
                name="KC Nail C "+suffix, fps=20,
                frames=[data.CreateFrame(frame.name)],
                wrapMode=idle ? tk2dSpriteAnimationClip.WrapMode.Loop : tk2dSpriteAnimationClip.WrapMode.Once
            };
            var enter=Clip("Equip");
            var start=Clip("Start");
            var idle=Clip("Idle",true);
            var exit=Clip("Exit");
            hud.ProfileIcon=hud.SteelProfileIcon=Profile(frame);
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
