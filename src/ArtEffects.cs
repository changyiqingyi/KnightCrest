using GlobalEnums;
using Needleforge.Attacks;
using Silksong.UnityHelper.Util;
using UnityEngine;
using System;

namespace KnightCrest.Combat;

// Direction convention matches the local negative X axis of the crest's normal attack.
internal sealed class ArtEffects
{
    private const string Thrust="KC Linear", Orbit="KC Orbit";
    private readonly tk2dSpriteAnimation library;
    private readonly AudioClip dashAudio=BladeArc.GreatSweep();
    private readonly bool coreDash;
    private readonly AudioClip spinAudio=MakePulse();
    private static AudioClip MakePulse()
    {
        const int rate=44100;
        var samples=new float[rate*75/1000];
        var noise=new System.Random(512);
        double filtered=0;
        for(int i=0;i<samples.Length;i++)
        {
            double u=(double)i/samples.Length;
            filtered+=.28*(2*noise.NextDouble()-1-filtered);
            double env=Math.Sin(Math.PI*u);
            samples[i]=(float)(env*env*(.35*filtered+.065*Math.Sin(2*Math.PI*(31*u-14*u*u))));
        }
        var pulse=AudioClip.Create("KC Orbit Pulse",samples.Length,1,rate,false);
        pulse.SetData(samples,0);
        return pulse;
    }
    internal ArtEffects()
    {
        const int n=10, m=6;
        var textures=new Texture2D[n+m];
        var centers=new Vector2[n+m];
        for(int i=0;i<n+m;i++)
        {
            var spin=i>=n;
            var j=spin?i-n:i;
            var w=spin?256:448;
            var h=spin?144:96;
            int cx=spin?128:269;
            centers[i]=new Vector2(cx,h/2f);
            var tex=new Texture2D(w,h,TextureFormat.RGBA32,false)
            {name=(spin?Orbit:Thrust)+j,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[w*h];
            float phase=(j+.5f)/(spin?m:n);
            for(int k=0;k<pixels.Length;k++)
            {
                float x=(cx-k%w-.5f)/32f, y=(k/w+.5f-h*.5f)/32f;
                float power;
                if(spin)
                {
                    float a=x/3.84f,b=(y-.04f)/1.52f;
                    float r=(float)Math.Sqrt(a*a+b*b);
                    double theta=Math.Atan2(b,a)+phase*2*Math.PI;
                    float wave=(float)Math.Sin(2*theta);
                    float wall=.84f+.085f*wave;
                    power=Mathf.Clamp01(1-Math.Abs(r-wall)/(.1f+.07f*wave));
                    power+=.55f*Mathf.Clamp01(1-55*Math.Abs(r-wall+.20f));
                }
                else
                {
                    float u=x/(x>=0?8.10f:5.4f);
                    float length=Math.Min(1f,.42f+phase*4);
                    float f=Math.Max(0,1-Math.Abs(u)/length);
                    power=Mathf.Clamp01(1-Math.Abs(y-.12f*u)/(.02f+.55f*f*(1-phase)));
                    power+=.65f*f*Mathf.Clamp01(1-32*Math.Abs(y+.42f*f));
                    if(f==0)power=0;
                }
                float glow=Mathf.Clamp01(power)*Mathf.Clamp01((1-phase)*2);
                pixels[k]=new Color32(219,248,255,(byte)(255*glow));
            }
            tex.SetPixels32(pixels);tex.Apply(false,false);
            textures[i]=tex;
        }
        var data=Tk2dUtil.CreateTk2dSpriteCollection(sprites:textures,spriteCenters:centers,pixelsPerUnit:32f);
        UnityEngine.Object.DontDestroyOnLoad(data.gameObject);
        library=data.gameObject.AddComponent<tk2dSpriteAnimation>();
        tk2dSpriteAnimationClip Create(string key,int start,int count,int on,int off,float fps)
        {
            var frames=new tk2dSpriteAnimationFrame[count];
            for(int i=0;i<count;i++)
                frames[i]=data.CreateFrame(textures[start+i].name,triggerEvent:i==on||i==off);
            return new tk2dSpriteAnimationClip{name=key,fps=fps,frames=frames,wrapMode=tk2dSpriteAnimationClip.WrapMode.Once};
        }
        var source=DashVisual.Read();
        if(source!=null)SheoPaint.Prepare([source],true);
        coreDash=source!=null;
        library.clips=[source ?? Create(Thrust,0,n,1,6,40),Create(Orbit,n,m,1,5,80)];
    }
    internal ChargedAttack.Step MakeStep(bool spin)
    {
        Vector2[] arc=[new(-3.7f,0),new(-2.8f,1.05f),new(0,1.5f),new(2.8f,1.05f),
            new(3.7f,0),new(2.8f,-1.05f),new(0,-1.5f),new(-2.8f,-1.05f)];
        Vector2[] line=[new(-8.1f,.08f),new(-5,.55f),new(0,.77f),new(5.4f,.18f),
            new(5.4f,-.35f),new(0,-.72f),new(-5,-.48f)];
        var step=new ChargedAttack.Step {
            Name=spin?"KC Cyclone":"KC Dash Slash",AnimLibrary=library,AnimName=spin?Orbit:library.clips[0].name,
            DamageMult=spin?1.25f:2.5f, SilkGeneration=HitSilkGeneration.Full,
            Sound=spin?spinAudio:dashAudio, Scale=Vector2.one, KeepWorldPosition=false,
            Hitbox=spin?CycloneEffect.Outline(arc):line
        };
        if(!spin && coreDash)
        {
            line=DashVisual.Geometry() ?? new Vector2[]{
                new(-DashArt.Reach,0),new(-3,DashArt.Top),new(DashArt.Rear,.55f),
                new(DashArt.Rear,-.55f),new(-3,DashArt.Low)};
            step.Position=new Vector3(DashArt.X,DashArt.Y,step.Position.z);
            step.Scale=new Vector2(DashArt.Scale,DashArt.Scale);
            static Vector2 Local(Vector2 p)
            {
                var q=DashArt.Local(p.x,p.y);
                return new Vector2(q.x,q.y);
            }
            step.Hitbox=Array.ConvertAll(line,Local);
            step.TinkerHitbox=(Vector2[])step.Hitbox.Clone();
        }
        return step;
    }
}
