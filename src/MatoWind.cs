using UnityEngine;
using static KnightCrest.Combat.WindOrbit;

namespace KnightCrest.Combat;

internal sealed class MatoWind : MonoBehaviour
{
    private const int Segments=10;
    private sealed class Surface
    {
        internal readonly Mesh mesh;
        internal readonly MeshRenderer renderer;
        internal readonly Vector3[] vertices;
        internal readonly Color32[] colors;

        internal Surface(MatoWind host,Renderer body,int order,string label,int rows,int cols,int count=1)
        {
            var go=new GameObject(label){layer=host.gameObject.layer};
            go.transform.SetParent(host.transform,false);
            renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=host.ink;
            renderer.sortingLayerID=body.sortingLayerID;
            renderer.sortingOrder=body.sortingOrder+order;
            mesh=new Mesh{name=label};
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            vertices=new Vector3[rows*cols*count];
            colors=new Color32[vertices.Length];
            var indices=new int[(rows-1)*(cols-1)*6*count];
            int k=0;
            for(int n=0;n<count;n++)
            for(int i=0;i<rows-1;i++)
            for(int j=0;j<cols-1;j++)
            {
                int v=(n*rows+i)*cols+j;
                indices[k++]=v;indices[k++]=v+1;indices[k++]=v+cols;
                indices[k++]=v+cols;indices[k++]=v+1;indices[k++]=v+cols+1;
            }
            mesh.MarkDynamic();
            mesh.vertices=vertices;
            mesh.triangles=indices;
        }
        internal void Upload()
        {
            mesh.vertices=vertices;
            mesh.colors32=colors;
            mesh.RecalculateBounds();
        }
    }

    private Material ink=null!;
    private Surface petals=null!;
    private bool playing;
    private float elapsed,released;
    private Matrix4x4 releaseSpace;

    internal static MatoWind? Create(Transform parent,GameObject blade,HeroController hero)
    {
        var shader=Shader.Find("Sprites/Default");
        if(!shader || !shader.isSupported)shader=Shader.Find("UI/Default");
        if(!shader || !shader.isSupported){Debug.LogWarning("KC wind shader unavailable");return null;}
        var go=new GameObject("KC Mato wind"){layer=blade.layer};
        go.SetActive(false);
        go.transform.SetParent(parent,false);
        try
        {
            var w=go.AddComponent<MatoWind>();
            var body=hero.GetComponent<Renderer>();
            if(!body)body=blade.GetComponent<Renderer>();
            w.ink=new Material(shader){mainTexture=Texture2D.whiteTexture};
            w.petals=new Surface(w,body,2,"KC crimson petals",Segments+1,3,Petals);
            return w;
        }
        catch(System.Exception e)
        {
            Destroy(go);
            Debug.LogWarning($"KC wind unavailable {e.Message}");
            return null;
        }
    }

    internal void Begin()
    {
        playing=true;
        elapsed=0;
        gameObject.SetActive(true);
    }

    internal void Stop()
    {
        if(!playing)return;
        playing=false;
        released=Time.time;
        releaseSpace=transform.localToWorldMatrix;
    }

    internal void Draw(int ms)
    {
        if(!playing)return;
        elapsed=ms*.001f;
        Scatter(0,PetalAlpha(elapsed,0));
    }

    private void LateUpdate()
    {
        if(playing)return;
        float age=Time.time-released;
        if(age>=Afterglow){gameObject.SetActive(false);return;}
        Scatter(age,PetalAlpha(elapsed,age));
    }

    private void Scatter(float age,float alpha)
    {
        // Release in world space so a jump or facing change cannot drag the petals.
        var space=playing?Matrix4x4.identity:transform.worldToLocalMatrix*releaseSpace;
        int k=0;
        for(int i=0;i<Petals;i++)
        {
            float t=elapsed+age;
            float a=Angle(i,elapsed,age);
            float c=Mathf.Cos(a),s=Mathf.Sin(a);
            var center=new Vector3(c*(4.85f+age*2),Center+s*(1.18f+age)+.1f*Mathf.Sin(13*t+i)-age*age*6,0);
            var along=new Vector3(-s,.34f*c+.17f*Mathf.Sin(12*t+i),0).normalized;
            var across=new Vector3(-along.y,along.x,0);
            float roll=.68f+.32f*Mathf.Sin(t*21+i);
            byte opacity=(byte)(alpha*(222-32*s));
            for(int j=0;j<=Segments;j++)
            {
                float u=j/(float)Segments;
                float f=Mathf.Sin(Mathf.PI*u);
                var mid=center+along*((u-.5f)*.29f)+across*(f*.043f);
                var half=across*(roll*f*.062f);
                petals.vertices[k]=space.MultiplyPoint3x4(mid-half);
                petals.colors[k++]=new Color32(100,12,38,opacity);
                petals.vertices[k]=space.MultiplyPoint3x4(mid);
                petals.colors[k++]=new Color32(222,51,66,opacity);
                petals.vertices[k]=space.MultiplyPoint3x4(mid+half);
                petals.colors[k++]=new Color32(160,19,41,opacity);
            }
        }
        petals.Upload();
    }

    private void OnDestroy()
    {
        if(petals!=null)Destroy(petals.mesh);
        if(ink)Destroy(ink);
    }
}
