using UnityEngine;

namespace KnightCrest.Combat;

// World-space curves attached to the hero for scene lifetime only. Keep the
// launch point fixed even if the hero turns during recovery.
internal sealed class OroInk : MonoBehaviour
{
    const int Steps=20, Stride=(Steps+1)*2, Count=24;
    readonly Vector3[] vertices=new Vector3[Count*Stride];
    readonly Color32[] colors=new Color32[Count*Stride];
    Mesh mesh=null!;
    MeshRenderer surface=null!;
    Material material=null!;
    Vector3 origin;
    Matrix4x4 inverse;
    float sign;
    int cursor;

    internal static OroInk? Create(HeroController hero)
    {
        var shader=Shader.Find("Sprites/Default");
        var body=hero.GetComponent<Renderer>();
        if(!body || !shader || !shader.isSupported){Debug.LogWarning("KC Oro ink missing renderer or shader");return null;}
        var go=new GameObject("KC Oro ink"){layer=hero.gameObject.layer};
        go.transform.SetParent(hero.Body.transform,false);
        try
        {
            var fx=go.AddComponent<OroInk>();
            fx.material=new Material(shader){mainTexture=Texture2D.whiteTexture};
            fx.surface=go.AddComponent<MeshRenderer>();
            fx.surface.enabled=false;
            fx.surface.sharedMaterial=fx.material;
            fx.surface.sortingLayerID=body.sortingLayerID;
            fx.surface.sortingOrder=body.sortingOrder-1;
            fx.mesh=new Mesh{name="KC Oro wisps"};
            go.AddComponent<MeshFilter>().sharedMesh=fx.mesh;
            var tris=new int[Count*Steps*6];
            int k=0;
            for(int n=0;n<Count;n++)
            for(int j=0;j<Steps;j++)
            {
                int i=n*Stride+j*2;
                tris[k++]=i;tris[k++]=i+1;tris[k++]=i+2;
                tris[k++]=i+2;tris[k++]=i+1;tris[k++]=i+3;
            }
            fx.mesh.MarkDynamic();
            fx.mesh.vertices=fx.vertices;
            fx.mesh.triangles=tris;
            return fx;
        }
        catch{Destroy(go);throw;}
    }

    static Vector3 Center(HeroController h)=>h.Body.transform.position+Vector3.down*.32f;
    internal void Launch(HeroController h,float x)
    {
        origin=Center(h);
        origin.x=x;
        sign=h.cState.facingRight?1:-1;
    }
    static Vector3 Unit(float a)=>new(Mathf.Cos(a),Mathf.Sin(a),0);
    void Pair(Vector3 mid,Vector3 half,float alpha,bool rim=false)
    {
        byte a=(byte)(255*Mathf.Clamp01(alpha));
        vertices[cursor]=inverse.MultiplyPoint3x4(mid-half);
        colors[cursor++]=rim?new Color32(255,255,255,a):new Color32(5,3,12,a);
        vertices[cursor]=inverse.MultiplyPoint3x4(mid+half);
        colors[cursor++]=rim?new Color32(255,255,255,(byte)(a/4)):new Color32(23,16,36,a);
    }
    void Drop(Vector3 pos,float r,float opacity)
    {
        for(int j=0;j<=Steps;j++)
        {
            float a=Mathf.PI*j/Steps;
            Pair(pos+Vector3.right*(r*Mathf.Cos(a)),Vector3.up*(r*Mathf.Sin(a)),opacity);
        }
    }
    void Ring(Vector3 pos,float radius,float width,float opacity,float aspect)
    {
        for(int j=0;j<=Steps;j++)
        {
            var v=Unit(2*Mathf.PI*j/Steps);
            v.x*=aspect;
            Pair(pos+v*radius,v*width,opacity,true);
        }
    }
    void Burst(Vector3 center,float t,bool trail,bool ring)
    {
        float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,1,t));
        float length=Mathf.Clamp((center.x-origin.x)*sign+.48f,.45f,4.4f);
        if(!ring)Ring(origin,.35f+1.15f*Mathf.Sqrt(t),.075f*(1-t),fade,.45f);
        // Narrow white edges keep the black atlas readable in dark rooms.
        for(int i=0;i<(trail?2:5);i++)
        for(int j=0;j<=Steps;j++)
        {
            float u=j/(float)Steps;
            float wave=Mathf.Sin(6*u+i*2.2f-7*t);
            var p=Vector3.Lerp(center,origin,u);
            p.x=center.x-sign*u*length*(1-.1f*(i%3));
            if(trail)
            {
                float arc=Mathf.Sin(Mathf.PI*u);
                p.y+=(i==0?1:-1)*(.35f+.19f*arc-.28f*u)+wave*.13f;
                Pair(p,Vector3.up*(.055f*arc),fade*.64f,true);
                continue;
            }
            p.y+=(i-2)*(.1f+.24f*u)+wave*(.06f+.26f*u);
            float width=(.26f-.065f*Mathf.Abs(i-2))*(1-u)*(1+.28f*wave);
            Pair(p,Vector3.up*width,fade*.94f);
        }
        for(int i=0;i<16;i++)
        {
            float u=(i+.5f)/16;
            var p=Vector3.Lerp(center,origin,u)+Unit(i*2.4f)*(.24f+t*(.48f+.26f*(i%4)));
            Drop(p,(.045f+.027f*(i%5))*(1-t*.65f),fade);
        }
    }
    void Gather(Vector3 center,int left)
    {
        if(left<=0)
        {
            float t=-left/150f;
            Ring(center,.26f+.9f*t,.055f*(1-t),1-t,.85f);
            return;
        }
        float f=1-left/310f;
        for(int i=0;i<14;i++)
        {
            float u=Mathf.Clamp01((f-.05f*(i%6))/(1-.05f*(i%6)));
            var dir=Unit(i*2.4f+u*.94f);
            dir.y*=.77f;
            float r=(1.55f+.26f*(i%4))*(1-u*u)+.12f;
            Drop(center+dir*r,(.056f+.029f*(i%4))*(1-.42f*u),Mathf.Clamp01(u*5));
        }
    }
    internal void Render(HeroController hero,int age,int left,bool active,bool fallback,bool trail,bool ring)
    {
        bool burst=active && age>=0 && age<255;
        bool gather=fallback && left<=310 && left> -150;
        surface.enabled=burst || gather;
        if(!surface.enabled)return;
        cursor=0;
        inverse=transform.worldToLocalMatrix;
        var center=Center(hero);
        if(burst)Burst(center,age/255f,trail,ring);
        else Gather(center,left);
        System.Array.Clear(vertices,cursor,vertices.Length-cursor);
        mesh.vertices=vertices;
        mesh.colors32=colors;
        mesh.RecalculateBounds();
    }
    internal void Hide()=>surface.enabled=false;
    void OnDestroy()
    {
        if(mesh)Destroy(mesh);
        if(material)Destroy(material);
    }
}
