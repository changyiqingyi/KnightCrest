using UnityEngine;

namespace KnightCrest.Combat;

// Two local points of light, indexed by the live sprite rather than a timer.
// Unknown poses are hidden, including modded skins with different frame names.
internal sealed class OroGlow : MonoBehaviour
{
    private const int Steps=18, Rings=5, Count=Steps*Rings;
    private readonly Vector3[] points=new Vector3[Count*2];
    private readonly Color32[] colors=new Color32[Count*2];
    private static readonly float[] Radius={0,.66f,.94f,1.36f,2.25f};
    private static readonly byte[] Alpha={255,255,220,62,0};
    private Mesh mesh=null!;
    private MeshRenderer view=null!;
    private Material ink=null!;
    private tk2dSprite target=null!;
    private string? last;
    private float prior;

    internal static OroGlow? Create(GameObject parent,tk2dSprite sprite)
    {
        var shader=Shader.Find("Sprites/Default");
        if(!shader || !shader.isSupported)return null;
        var go=new GameObject("KC Oro eye light"){layer=parent.layer};
        try
        {
            go.transform.SetParent(parent.transform,false);
            var fx=go.AddComponent<OroGlow>();
            fx.target=sprite;
            fx.view=go.AddComponent<MeshRenderer>();
            fx.view.enabled=false;
            fx.ink=new Material(shader){mainTexture=Texture2D.whiteTexture};
            fx.view.sharedMaterial=fx.ink;
            fx.mesh=new Mesh{name="KC eye light"};
            fx.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=fx.mesh;
            var tris=new int[2*Steps*(Rings-1)*6];
            int k=0;
            for(int eye=0;eye<2;eye++)
            for(int r=0;r<Rings-1;r++)
            for(int i=0;i<Steps;i++)
            {
                int a=eye*Count+r*Steps+i,b=eye*Count+r*Steps+(i+1)%Steps;
                tris[k++]=a;tris[k++]=b;tris[k++]=a+Steps;
                tris[k++]=a+Steps;tris[k++]=b;tris[k++]=b+Steps;
            }
            fx.mesh.vertices=fx.points;
            fx.mesh.triangles=tris;
            return fx;
        }
        catch(System.Exception e){Destroy(go);Debug.LogWarning($"KC Oro glow skipped {e.Message}");return null;}
    }

    // Local centres and major-axis angles in degrees, before facing and scale.
    private static (float x,float y,float a,float u,float v,float b) Pose(string name)=>name switch
    {
        "Hornet_dash0000"=>(-.864f,-.705f,40,-1.161f,-.696f,113),
        "Hornet_dash0001"=>(-.838f,-.732f,35,-1.132f,-.705f,106),
        "Hornet_dash0002"=>(-.716f,-.803f,38,-1.007f,-.787f,105),
        "Hornet_dash0003"=>(-.725f,-.764f,40,-1.01f,-.75f,105),
        "Hornet_dash0004"=>(-.584f,-.382f,45,-.818f,-.352f,105),
        "Hornet_dash0005"=>(-.504f,-.214f,45,-.735f,-.169f,101),
        "Hornet_dash_air0000"=>(-.394f,-.635f,81,-.61f,-.73f,138),
        "Hornet_dash_air0001"=>(-.798f,-.656f,36,-1.016f,-.566f,89),
        "Hornet_dash_air0002" or "Hornet_dash_air0003"=>(-.608f,-.667f,55,-.844f,-.662f,110),
        "Hornet_dash_air0004"=>(-.634f,-.65f,55,-.87f,-.643f,110),
        "Hornet_dash_to_sprint"=>(-.338f,-.07f,40,-.594f,-.078f,111),
        "dash_to_run0000"=>(-.446f,-.298f,45,-.717f,-.327f,109),
        "dash_to_run0001"=>(-.321f,-.013f,42,-.59f,-.028f,105),
        "dash_to_run0002"=>(-.343f,.041f,39,-.615f,.046f,103),
        "dash_to_run0003"=>(-.311f,.087f,39,-.584f,.093f,103),
        "dash_to_run0004"=>(-.31f,.101f,38,-.582f,.113f,102),
        "to_idle_longer0000"=>(-.127f,.051f,46,-.404f,.052f,110),
        "to_idle_longer0001"=>(-.011f,.307f,45,-.287f,.328f,110),
        "to_idle_longer0002"=>(.002f,.33f,42,-.275f,.363f,106),
        "to_idle_longer0003" or "to_idle_longer0004" or "to_idle_longer0005"=>(.031f,.36f,43,-.247f,.38f,106),
        "attack_charge_slash0000"=>(.182f,-.227f,66,-.093f,-.316f,132),
        "attack_charge_slash0001"=>(-.982f,-.617f,52,0,0,0),
        "attack_charge_slash0002"=>(-.9f,-.65f,63,0,0,0),
        "Hornet_sprint0001"=>(-.637f,-.769f,56,0,0,0),
        "Hornet_sprint0002"=>(-.711f,-.687f,53,0,0,0),
        "Hornet_sprint0003"=>(-.681f,-.44f,48,0,0,0),
        "idle_to_run0000 1"=>(-.204f,.084f,45,-.48f,.082f,110),
        "idle_to_run0003 1"=>(-.542f,-.332f,48,-.805f,-.38f,113),
        "idle_to_run0004 1"=>(-.446f,-.111f,45,-.717f,-.137f,108),
        "air_into_sprint_fall0001"=>(-.71f,-.534f,50,-.987f,-.563f,114),
        "air_into_sprint_fall0002"=>(.026f,-.793f,118,0,0,0),
        "swim_idle_to_swim0000"=>(-.315f,.033f,41,-.585f,.023f,103),
        "swim_dash_sprint0000"=>(-.228f,-.227f,45,-.49f,-.203f,107),
        "swim_dash_sprint0001"=>(-.933f,-.545f,22,-1.127f,-.409f,80),
        _=>default
    };

    private void Spot(int offset,float x,float y,float angle,float width,float light)
    {
        var axis=new Vector3(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad));
        var minor=new Vector3(-axis.y,axis.x);
        for(int i=0;i<Steps;i++)
        {
            float phase=i*2*Mathf.PI/Steps;
            var ray=axis*(.105f*Mathf.Cos(phase))+minor*(width*Mathf.Sin(phase));
            for(int r=0;r<Rings;r++)
            {
                int j=offset+r*Steps+i;
                points[j]=new Vector3(x,y,-.002f)+ray*Radius[r];
                colors[j]=new Color32((byte)(r<3?255:207),(byte)(r<3?255:194),255,(byte)(Alpha[r]*light));
            }
        }
    }
    internal void Hide(){view.enabled=false;last=null;}
    internal void Draw(Renderer body,float light)
    {
        if(!target || light<=0){Hide();return;}
        var name=target.GetCurrentSpriteDef()?.name;
        if(string.IsNullOrEmpty(name)){Hide();return;}
        if(name==last && prior==light)return;
        var p=Pose(name!);
        last=name;prior=light;
        view.enabled=p.a!=0;
        if(!view.enabled)return;
        view.sortingLayerID=body.sortingLayerID;
        view.sortingOrder=body.sortingOrder+1;
        Spot(0,p.x,p.y,p.a,.062f,light);
        Spot(Count,p.u,p.v,p.b,.029f,p.b==0?0:light);
        mesh.vertices=points;mesh.colors32=colors;mesh.RecalculateBounds();
    }
    private void OnDestroy(){if(mesh)Destroy(mesh);if(ink)Destroy(ink);}
}
