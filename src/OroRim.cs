using UnityEngine;

namespace KnightCrest.Combat;

// Read the live mesh each frame so the outline follows animation and skin
// changes. Only our renderers get the flash block; the player's is untouched.
internal sealed class OroRim : MonoBehaviour
{
    private static readonly Vector3[] Offsets={Vector3.up,Vector3.down,Vector3.left,Vector3.right};
    private readonly MeshFilter[] filters=new MeshFilter[4];
    private readonly MeshRenderer[] edges=new MeshRenderer[4];
    private MeshFilter source=null!;
    private Renderer body=null!;
    private MaterialPropertyBlock tint=null!;
    private Material? current;
    private bool logged;
    private OroGlow? glow;
    private float previous=-1;

    internal static OroRim? Create(tk2dSprite sprite)
    {
        var go=new GameObject("KC Oro rim"){layer=sprite.gameObject.layer};
        try
        {
            go.transform.SetParent(sprite.gameObject.transform,false);
            var fx=go.AddComponent<OroRim>();
            fx.source=sprite.GetComponent<MeshFilter>();
            fx.body=sprite.GetComponent<Renderer>();
            if(!fx.source || !fx.body)throw new System.InvalidOperationException("no body mesh");
            fx.tint=new MaterialPropertyBlock();
            for(int i=0;i<Offsets.Length;i++)
            {
                var edge=new GameObject("KC rim "+i){layer=go.layer};
                edge.transform.SetParent(go.transform,false);
                edge.transform.localPosition=Offsets[i]*.034f;
                fx.filters[i]=edge.AddComponent<MeshFilter>();
                fx.edges[i]=edge.AddComponent<MeshRenderer>();
                fx.edges[i].enabled=false;
            }
            fx.glow=OroGlow.Create(go,sprite);
            return fx;
        }
        catch(System.Exception e)
        {
            Destroy(go);
            Debug.LogWarning($"KC Oro rim fallback {e.Message}");
            return null;
        }
    }

    internal void Hide()
    {
        if(glow)glow!.Hide();
        if(previous<0)return;
        foreach(var edge in edges)if(edge)edge.enabled=false;
        previous=-1;
    }

    internal void Draw(float opacity,float light)
    {
        if(opacity<=0 || !body || !source || !body.enabled || body.forceRenderingOff)
        {Hide();return;}
        var mat=body.sharedMaterial;
        var mesh=source.sharedMesh;
        if(!mat || !mesh){Hide();return;}
        if(current!=mat)
        {
            current=mat;
            logged=false;
            previous=-1;
            foreach(var edge in edges){edge.enabled=false;edge.sharedMaterial=mat;}
        }
        if(glow)glow!.Draw(body,light);
        bool flash=mat.HasProperty("_FlashAmount") && mat.HasProperty("_FlashColor");
        if(!logged)
        {
            logged=true;
        }
        if(!flash)return;
        bool changed=previous!=opacity;
        if(changed)
        {
            tint.SetFloat("_FlashAmount",1);
            tint.SetColor("_FlashColor",Color.white);
            tint.SetColor("_Color",new Color(1,1,1,opacity));
        }
        for(int i=0;i<edges.Length;i++)
        {
            var edge=edges[i];
            if(filters[i].sharedMesh!=mesh)filters[i].sharedMesh=mesh;
            if(edge.sortingLayerID!=body.sortingLayerID)edge.sortingLayerID=body.sortingLayerID;
            if(edge.sortingOrder!=body.sortingOrder-1)edge.sortingOrder=body.sortingOrder-1;
            if(changed)edge.SetPropertyBlock(tint);
            if(!edge.enabled)edge.enabled=true;
        }
        previous=opacity;
    }
}
