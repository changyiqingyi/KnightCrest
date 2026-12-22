using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
using GlobalEnums;

namespace KnightCrest.Combat;

// Room-local visuals. No physics bodies, terrain edits or persistent save objects.
internal static class InkField
{
    const int Wall=1<<(int)PhysLayers.TERRAIN, Enemy=1<<(int)PhysLayers.ENEMIES;
    static readonly RaycastHit2D[] contacts=new RaycastHit2D[32];
    static readonly int[] dyes={0xbd3f3f,0xc5a230,0x4971ff,0xad4e9f};
    static readonly List<Shot> shots=new();
    sealed class Dab
    {
        internal SpriteRenderer view=null!;
        internal Vector2 point,normal;
        internal float width;
    }
    // Chronological order inside a single sorting group so the newest paint
    // cannot jump in front of flying droplets or other foreground effects.
    static readonly List<Dab> marks=new(InkRules.Capacity);
    static Transform? surface;
    static readonly List<Fleck> flecks=new();
    static int variant,cursor,room;
    static GameObject? root;
    static Sprite? drop,neck;
    static readonly int[] wet={0xc63841,0xda921c,0x4069d7,0xaa3793};
    static readonly int[] swatches={19,22,20,26,27};
    static readonly Sprite[] stains=new Sprite[swatches.Length];
    static Collider2D? pending;
    static float deadline;
    static bool failed;
    static int layer,order,renderLayer;
    static readonly Sprite[] frames=new Sprite[InkArt.Frames];
    static readonly List<Burst> bursts=new();
    sealed class Burst
    {
        internal SpriteRenderer v=null!;
        internal Vector2 p,n;
        internal float born;
        internal int colour;
    }
    static float z;
    static Color Bright(int i)=>SheoPaint.Ink(SheoPalette.Cycle[i]);
    static int Face(HeroController h)=>h.cState.facingRight?1:-1;
    static bool Worn()=>ChargeAccess.Equipped && BlueTools.SheoEquipped();
    static void Error(Exception e)
    {
        failed=true;
        Debug.LogWarning($"KC Ink stopped {e}");
        Clear();
    }
    internal static void Arm(Transform? group)
    {
        try
        {
            pending=null;
            if(failed || !group || !Worn())return;
            pending=group!.Find("Knight Great Slash")?.GetComponent<PolygonCollider2D>();
            deadline=Time.time+.65f;
            if(!pending)Debug.LogWarning("KC Ink missing great collider");
        }
        catch(Exception e){Error(e);}
    }
    static void LoadOriginals()
    {
        if(!drop)drop=Original(5);
        if(!neck)neck=Shape(-1);
        for(int i=0;i<stains.Length;i++)if(!stains[i])stains[i]=Original(swatches[i]);
    }
    internal static void Preload()
    {
        try
        {
            LoadOriginals();
        }
        catch(Exception e){Debug.LogWarning($"KC Ink preload failed, retry on cast: {e}");}
    }
    static void Prepare(HeroController h)
    {
        if(root)return;
        root=new GameObject("KC Ink Field");
        room=SceneManager.GetActiveScene().handle;
        z=h.Body.transform.position.z-.02f;
        var r=h.GetComponent<Renderer>();
        layer=r?r.sortingLayerID:0;order=r?r.sortingOrder:0;
        renderLayer=r?r.gameObject.layer:0;
        LoadOriginals();
        for(int i=0;i<frames.Length;i++)if(!frames[i])frames[i]=Shape(i);
    }
    static SpriteRenderer View(string name,Sprite sprite,int depth)
    {
        var go=new GameObject(name){layer=renderLayer};
        go.transform.SetParent(root!.transform,false);
        var v=go.AddComponent<SpriteRenderer>();
        v.sprite=sprite;v.sortingLayerID=layer;v.sortingOrder=order+depth;
        return v;
    }
    static Sprite Original(int id)
    {
        string key=$"SheoInk.{id}.png";
        using var stream=typeof(InkField).Assembly.GetManifestResourceStream(key)
            ?? throw new InvalidOperationException(key);
        using var buffer=new System.IO.MemoryStream();
        stream.CopyTo(buffer);
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,false){name=key,hideFlags=HideFlags.HideAndDontSave};
        if(!ImageConversion.LoadImage(tex,buffer.ToArray(),true))
        {
            Object.Destroy(tex);
            throw new InvalidOperationException(key);
        }
        tex.wrapMode=TextureWrapMode.Clamp;
        tex.filterMode=FilterMode.Bilinear;
        // Preserve the transparent original canvas. The visible pigment spans 66 pixels.
        float unit=id==5?66:tex.width;
        var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),unit,0,SpriteMeshType.FullRect);
        sprite.name=key;
        sprite.hideFlags=HideFlags.HideAndDontSave;
        return sprite;
    }
    static Sprite Shape(int frame)
    {
        const int w=128,h=64;
        var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
        var pixels=new Color[w*h];
        for(int i=0;i<pixels.Length;i++)
        {
            float x=(i%w+.5f)/64-1,y=(i/w+.5f)/32-1;
            if(frame<0)
            {
                pixels[i]=new Color(.76f,.76f,.76f,InkArt.Neck(.5f*(x+1),y));
                continue;
            }
            float q=InkArt.Crown(x,(y+1)*.5f,frame);
            float value=.83f+.17f*Mathf.Clamp01(q*2);
            pixels[i]=new Color(value,value,value,Mathf.Clamp01(q*3.5f+.5f));
        }
        tex.SetPixels(pixels);tex.Apply(false,true);
        var sprite=Sprite.Create(tex,new Rect(0,0,w,h),new Vector2(.5f,.5f),w,0,SpriteMeshType.FullRect);
        sprite.hideFlags=HideFlags.HideAndDontSave;
        return sprite;
    }
    static void Place(SpriteRenderer v,Vector2 p,float angle,float w,float h,Color c)
    {
        var t=v.transform;
        t.SetPositionAndRotation(new Vector3(p.x,p.y,z),Quaternion.Euler(0,0,angle));
        // W08 projectile uses uniform pixels per visible unit. All other sprites are one unit wide.
        t.localScale=new Vector3(w,v.sprite==drop?h:h/v.sprite.bounds.size.y,1);
        v.color=c;v.enabled=true;
    }
    static float Angle(Vector2 d)=>Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg;
    // Sample only at impact. Stop at the first unsupported point, even if
    // another platform lies farther along the same plane.
    static float Extent(Vector2 p,Vector2 n,Vector2 dir,float limit)
    {
        var filter=new ContactFilter2D{useTriggers=false};filter.SetLayerMask(Wall);
        var start=p+n*.14f;
        bool OnFace(float d)
        {
            if(Physics2D.Raycast(start+dir*d,-n,filter,contacts,.20f)==0)return false;
            var hit=contacts[0];
            return InkRules.Supported(hit.distance,Vector2.Dot(hit.normal,n));
        }
        // Also stop at an inside corner if queries beginning inside a solid are disabled.
        if(Physics2D.Raycast(start,dir,filter,contacts,limit)>0)
            limit=Mathf.Max(0,contacts[0].distance-.035f);
        float lo=0;
        while(lo<limit)
        {
            float hi=Mathf.Min(limit,lo+.12f);
            if(OnFace(hi)){lo=hi;continue;}
            for(int k=0;k<4;k++)
            {
                float mid=(lo+hi)*.5f;
                if(OnFace(mid))lo=mid;else hi=mid;
            }
            return Mathf.Max(0,lo-.035f);
        }
        return limit;
    }
    static void Mark(Vector2 p,Vector2 normal,int colour,float width)
    {
        var tangent=new Vector2(normal.y,-normal.x);
        var cut=InkRules.Trim(Extent(p,normal,-tangent,width*.5f),Extent(p,normal,tangent,width*.5f));
        if(cut.width<.18f)return;
        p+=tangent*cut.shift;
        width=cut.width;
        if(!surface)
        {
            var holder=new GameObject("KC painted surfaces"){layer=renderLayer};
            surface=holder.transform;
            surface.SetParent(root!.transform,false);
            surface.position=new Vector3(p.x,p.y,z);
            var group=holder.AddComponent<UnityEngine.Rendering.SortingGroup>();
            group.sortingLayerID=layer;
            group.sortingOrder=order+1;
        }
        int match=-1;
        float nearest=float.PositiveInfinity;
        for(int i=marks.Count-1;i>=0;i--)
        {
            var old=marks[i];
            var delta=p-old.point;
            float along=Vector2.Dot(delta,tangent);
            if(Mathf.Abs(along)>=nearest || !InkRules.SameSpot(Vector2.Dot(normal,old.normal),
                Vector2.Dot(delta,normal),along,old.width,width))continue;
            match=i;nearest=Mathf.Abs(along);
        }
        int reuse=InkRules.Reuse(marks.Count,match);
        Dab dab;
        if(reuse<0)
        {
            dab=new Dab{view=View("KC pigment",stains[0],1)};
            dab.view.transform.SetParent(surface,false);
        }
        else
        {
            dab=marks[reuse];
            marks.RemoveAt(reuse);
        }
        var v=dab.view;
        var c=Color.Lerp(SheoPaint.Ink(dyes[colour]),Bright(colour),.58f);
        c.a=1;
        if(match>=0)v.color=c;
        else
        {
            dab.point=p;dab.normal=normal;dab.width=width;
            int index=variant%stains.Length;
            v.sprite=stains[index];
            int flip=(variant++&1)==0?1:-1;
            var (height,offset)=InkRules.Fit(swatches[index],width,v.sprite.bounds.size.y,normal.y);
            Place(v,p+normal*offset,Angle(normal)-90,flip*width,height,c);
        }
        marks.Add(dab);
        for(int i=reuse<0?marks.Count-1:reuse;i<marks.Count;i++)marks[i].view.sortingOrder=i;
    }
    sealed class Fleck
    {
        internal SpriteRenderer v=null!;
        internal Vector2 start,speed;
        internal float born;
        internal Color tint;
    }
    static void Splash(Vector2 p,Vector2 n,int colour)
    {
        Burst? b=null;
        foreach(var slot in bursts)if(!slot.v.enabled){b=slot;break;}
        if(b==null && bursts.Count<12)
        {
            b=new Burst{v=View("KC Impact",frames[0],3)};bursts.Add(b);
        }
        if(b!=null)
        {
            b.p=p;b.n=n;b.born=Time.time;b.colour=colour;b.v.enabled=true;
        }
        for(int i=-2;i<=2;i++)
        {
            if(flecks.Count<25)flecks.Add(new Fleck{v=View("KC paint spray",drop!,3)});
            var f=flecks[cursor];cursor=(cursor+1)%25;
            f.start=p;f.born=Time.time;f.tint=Bright(colour);f.v.enabled=true;
            f.speed=n*(3.8f-.85f*Mathf.Abs(i))+new Vector2(n.y,-n.x)*(1.65f*i);
        }
    }
    sealed class Shot
    {
        internal SpriteRenderer v=null!;
        internal SpriteRenderer tail=null!,satellite=null!;
        // A newly rented shot is live before its renderer has drawn anything.
        internal bool live;
        internal void Hide()
        {
            live=false;
            v.enabled=tail.enabled=satellite.enabled=false;
        }
        internal Vector2 p,velocity;
        internal float phase,born;
        internal int damage,colour;
    }
    static void Fire(int number)
    {

        Shot? s=null;
        foreach(var item in shots)if(!item.live){s=item;break;}
        if(s==null)
        {
            if(shots.Count>=12)return;
            s=new Shot{v=View("KC pigment shot",drop!,3),
                tail=View("KC Ink neck",neck!,2),satellite=View("KC Ink pin drop",drop!,2)};
            s.Hide();shots.Add(s);
        }
        var arc=InkRules.Launch(number,sideAtStrike);
        s.p=origin;
        s.velocity=new Vector2(arc.vx,arc.vy);
        // Catch up from the scheduled release on a slow frame using the same swept collision.
        s.phase=0;s.born=began+InkRules.Release(number);
        s.damage=damage;
        s.colour=InkRules.Colour(firstColour,number);
        s.v.gameObject.name="KC Ink Great";
        // Sweep the hidden part inside the blade as well. Never spawn behind
        // a close target, past terrain or inside a low ceiling.
        s.live=true;
        Travel(s,new Vector2(arc.x,arc.y));
    }
    static void Hit(GameObject source,Collider2D target,int damage,float direction)
    {
        var hit=new HitInstance{Source=source,AttackType=AttackTypes.Generic,IsHeroDamage=true,
            DamageDealt=damage,Multiplier=1,Direction=direction,IsFirstHit=true,
            SilkGeneration=HitSilkGeneration.None};
        HitTaker.Hit(target.gameObject,hit);
    }
    static void DrawShot(Shot s)
    {
        float age=Mathf.Max(0,Time.time-s.born),u=InkArt.Form(age);
        float stretch=InkArt.Stretch(s.velocity.magnitude)*.72f;
        float pull=1-Mathf.SmoothStep(0,1,u);
        float width=InkArt.Diameter*(1+stretch-.18f*pull);
        float height=InkArt.Diameter*(1-stretch-.35f*pull+.09f*Mathf.Sin(u*Mathf.PI));
        float angle=Angle(s.velocity);
        var tint=SheoPaint.Ink(wet[s.colour]);
        tint=Color.Lerp(tint,SheoPaint.Ink(dyes[s.colour])*.77f,pull*.58f);
        tint.a=1;
        Place(s.v,s.p,angle,width,height,tint);
        s.tail.enabled=s.satellite.enabled=false;
        if(u>=1)return;
        // Follow a short length of the previous ballistic path. No collision or damage.
        float lag=s.phase-InkRules.Phase(Mathf.Max(0,age-.046f));
        var back=s.velocity*lag+Vector2.up*(.5f*InkRules.Gravity*lag*lag);
        float length=back.magnitude;
        if(length<.04f)return;
        var dir=back/length;
        float pinch=Mathf.SmoothStep(0,1,(u-.32f)/.32f);
        if(pinch<1)
        {
            float tip=length*(1-.53f*pinch);
            Place(s.tail,s.p-dir*(tip*.5f),Angle(dir),tip,.48f*(1-pinch),tint);
        }
        if(u>.22f)
        {
            float size=.16f*Mathf.Sin(Mathf.PI*(u-.22f)/.78f);
            tint.a=1-Mathf.SmoothStep(0,1,(u-.72f)/.28f);
            Place(s.satellite,s.p-back+Vector2.down*(.13f*u*u),angle,size,size*.84f,tint);
        }
    }
    static void Fly(Shot s)
    {
        float age=Time.time-s.born;
        if(age>2){s.Hide();return;}
        float end=InkRules.Phase(age),span=end-s.phase;
        if(!s.live || span<=0)return;
        // Sweep the arc in short chords, even when a frame arrives late.
        int count=InkRules.Steps(span);
        float dt=span/count;
        s.phase=end;
        for(int i=0;i<count && s.live;i++)
        {
            var delta=s.velocity*dt+Vector2.down*(.5f*InkRules.Gravity*dt*dt);
            s.velocity.y-=InkRules.Gravity*dt;
            Travel(s,delta);
        }
    }
    static void Travel(Shot s,Vector2 delta)
    {
        var filter=new ContactFilter2D{useTriggers=true};filter.SetLayerMask(Wall|Enemy);
        int count=Physics2D.CircleCast(s.p,.145f,delta.normalized,filter,contacts,delta.magnitude);
        for(int i=0;i<count;i++)
        {
            var c=contacts[i];var target=c.collider;
            if(!target)continue;
            bool terrain=target.gameObject.layer==(int)PhysLayers.TERRAIN;
            if(terrain && target.isTrigger)continue;
            if(!terrain && !HitTaker.TryGetHealthManager(target.gameObject,out _) && target.GetComponentInParent<IHitResponder>()==null)continue;
            var n=terrain?c.normal:Vector2.up;
            var p=c.point;
            if(c.distance==0)p=s.p;
            Place(s.v,p,Angle(s.velocity),.5f,.34f,Bright(s.colour));
            s.Hide();
            Splash(p,n,s.colour);
            if(terrain)Mark(p,n,s.colour,2.36f);
            else
            {
                var floor=Floor(p,4.8f);
                if(floor.collider)Mark(floor.point,floor.normal,s.colour,1.9f);
                Hit(s.v.gameObject,target,s.damage,s.velocity.x>0?0:180);
            }
            return;
        }
        s.p+=delta;
        DrawShot(s);
    }
    static RaycastHit2D Floor(Vector2 p,float distance)
    {
        var filter=new ContactFilter2D{useTriggers=false};filter.SetLayerMask(Wall);
        return Physics2D.Raycast(p,Vector2.down,filter,contacts,distance)>0?contacts[0]:default;
    }

    static Vector2 origin;
    static int stage=3,sideAtStrike,firstColour,damage;
    static float began;
    static Collider2D? blade;
    static bool busy;
    internal static void Tick()
    {
        if(failed || (ReferenceEquals(root,null) && ReferenceEquals(pending,null)))return;
        try
        {
            var h=HeroController.UnsafeInstance;
            if(!h || h.cState==null || h.cState.dead || h.cState.transitioning ||
                (!ReferenceEquals(root,null) && (!root || SceneManager.GetActiveScene().handle!=room)))
            {Clear();return;}
            if(!pending && !busy){pending=null;return;}
            if(h.cState.isPaused || Time.timeScale<=0)return;
            if(!Worn())
            {
                pending=blade=null;stage=3;
                foreach(var s in shots)s.Hide();
                foreach(var b in bursts)b.v.enabled=false;
                foreach(var f in flecks)f.v.enabled=false;
                busy=false;return;
            }
            if(pending)
            {
                if(Time.time>deadline)pending=null;
                else if(pending!.enabled && pending.gameObject.activeInHierarchy)
                {
                    Prepare(h);
                    blade=pending;pending=null;
                    origin=h.Body.position;sideAtStrike=Face(h);
                    damage=InkRules.Damage(h.playerData.nailDamage);
                    firstColour=SheoView.NextInk;
                    began=Time.time;stage=0;
                }
            }
            if(stage<3)
            {
                if(!blade || !blade!.enabled || !blade.gameObject.activeInHierarchy)stage=3;
                while(InkRules.Due(stage,Time.time-began))Fire(stage++);
                if(stage==3)blade=null;
            }
            busy=stage<3;
            foreach(var shot in shots)if(shot.live){Fly(shot);busy=true;}
            foreach(var b in bursts)
            {
                if(!b.v.enabled)continue;
                int frame=InkArt.Frame(Time.time-b.born);
                if(frame>=frames.Length){b.v.enabled=false;continue;}
                busy=true;
                float t=frame/5f,spread=1-(1-t)*(1-t);
                float height=.79f+.31f*spread;
                var c=Bright(b.colour);c.a=1-.68f*t*t*t;
                b.v.sprite=frames[frame];
                Place(b.v,b.p+b.n*(height*.47f),Angle(b.n)-90,1.22f+1.05f*spread,height,c);
            }
            foreach(var f in flecks)
            {
                if(!f.v.enabled)continue;
                float t=Time.time-f.born;
                if(t>=.25f){f.v.enabled=false;continue;}
                busy=true;
                var c=f.tint;c.a=1-4*t;
                Place(f.v,f.start+f.speed*t+Vector2.down*(9*t*t),Angle(f.speed+Vector2.down*(18*t)),.21f,.115f,c);
            }
        }
        catch(Exception e){Error(e);}
    }
    internal static void Clear()
    {
        if(root)Object.Destroy(root);
        root=null;pending=null;busy=false;surface=null;variant=cursor=0;
        stage=3;blade=null;
        bursts.Clear();shots.Clear();marks.Clear();flecks.Clear();
        Array.Clear(contacts,0,contacts.Length);
    }
    internal static void Dispose()
    {
        Clear();
        foreach(var f in frames)if(f){Object.Destroy(f.texture);Object.Destroy(f);}
        Array.Clear(frames,0,frames.Length);
        foreach(var v in stains)if(v){Object.Destroy(v.texture);Object.Destroy(v);}
        Array.Clear(stains,0,stains.Length);
        if(drop){Object.Destroy(drop!.texture);Object.Destroy(drop);}
        if(neck){Object.Destroy(neck!.texture);Object.Destroy(neck);}
        drop=neck=null;
    }
}
