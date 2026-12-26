using System;
using BepInEx.Logging;
using GlobalEnums;
using HutongGames.PlayMaker;
using Needleforge.Attacks;
using Needleforge.Data;
using Silksong.FsmUtil;
using UnityEngine;

namespace KnightCrest.Combat;

// Installs extra branches only on the crest-specific entry provided by Needleforge.
internal sealed class PairedArts
{
    private readonly ManualLogSource log;
    private readonly CrestData crestOwner;
    private readonly ReleaseTicket ticket = new();
    private readonly ArtEffects effects;
    private HeroController? capturedHero;
    internal PairedArts(CrestData crest, ManualLogSource logger)
    {
        crestOwner=crest;
        log=logger;
        effects=new ArtEffects();
    }
    internal Vector2 GreatScale { private get; set; }
    private readonly DashGrace grace=new();
    // Some environmental callbacks supply no attacking object. Limit the
    // fallback to the active paired group or an enabled great-slash hitbox.
    private GameObject? artGroup;
    private Collider2D? greatHit;
    internal bool ArtLive => (artGroup && artGroup!.activeInHierarchy) ||
        (greatHit && greatHit!.isActiveAndEnabled);
    private bool tracking;
    private HeroController? sprinter;
    private int lastSprint;
    private float sprintVx;
    private int dashBegin, strikeAt;
    private float dashX, launchX;
    private int airDirection, airBegin, carryDirection;
    private float airX, airVx;
    internal void RecordAirLaunch(HeroController h,bool air)
    {
        airDirection=air ? (h.cState.facingRight?1:-1) : 0;
        if(!air)return;
        airBegin=NowMs;
        airX=h.Body.position.x;
    }
    private static int NowMs => Mathf.RoundToInt(Time.time*1000);
    private static bool Allowed(HeroController hc)
    {
        var s=hc.cState;
        return hc.playerData.hasDash && !s.backDashing && !s.isHarpoonDashing && !s.superDashing &&
            !s.dead && !s.transitioning && !s.hazardDeath && !s.hazardRespawning &&
            !s.recoiling && !s.recoilingLeft && !s.recoilingRight;
    }
    internal void Track(HeroController? hc,bool charged)
    {
        if(!charged || hc is null || !hc) { grace.Clear(); sprinter=null; tracking=false; return; }
        var s=hc.cState;
        if(s.onGround || s.touchingWall || s.wallSliding || s.wallScrambling || !Allowed(hc))airDirection=0;
        bool dash=ArtRules.InDash(s.dashing,s.airDashing,s.isSprinting,s.backDashing,s.isHarpoonDashing,s.superDashing);
        if(dash && !tracking){dashBegin=NowMs;dashX=hc.Body.position.x;}
        tracking=dash;
        if(!s.onGround || !Allowed(hc) || dash || hc!=sprinter) sprinter=null;
        if(s.isSprinting && s.onGround && Allowed(hc)) { sprinter=hc; lastSprint=NowMs; }
        grace.Observe(hc.GetInstanceID(),NowMs,dash,s.airDashing,Allowed(hc));
    }
    internal void Clear() { ticket.Clear(); capturedHero=null; sprinter=null; grace.Clear(); airDirection=0; }
    internal void Accept(HeroController hc, float timer, bool accepted)
    {
        if(!accepted || !crestOwner.IsEquipped || !hc) { Clear(); return; }
        int age=grace.Consume(hc.GetInstanceID(),NowMs,Allowed(hc),out bool wasAir);
        int direction=airDirection;
        int sprintAge=hc.cState.isSprinting?0:(sprinter==hc?NowMs-lastSprint:-1);
        Clear();
        var s=hc.cState;
        var keys=InputHandler.Instance.inputActions;
        bool dash=ArtRules.InDash(s.dashing,s.airDashing,s.isSprinting,s.backDashing,s.isHarpoonDashing,s.superDashing);
        bool vertical=keys.Up.IsPressed || keys.Down.IsPressed;
        bool reverse=s.facingRight?keys.Left.IsPressed:keys.Right.IsPressed;
        sprintVx=DashArt.SprintCarry(!dash && !vertical && !reverse && s.onGround && Allowed(hc),
            s.facingRight,hc.Body.linearVelocity.x,sprintAge);
        bool buffered=!dash && age>=0 && !vertical && sprintVx==0;
        var art=ArtRules.OnRelease(true,true,timer,hc.playerData.hasDash,dash || buffered || sprintVx!=0,vertical,ChargeAccess.Limit(hc));
        if(dash && art==Art.DashSlash)OroShade.Commit(hc);
        strikeAt=dash ? (tracking?dashBegin:NowMs)+DashArt.StrikeMs : NowMs+(sprintVx!=0?DashArt.SprintLeadMs:0);
        launchX=tracking && sprintVx==0?dashX:hc.Body.position.x;
        carryDirection=0;
        if(art==Art.DashSlash && (s.airDashing || (buffered && wasAir)) &&
           DashArt.ContinueAir(direction,s.facingRight,s.onGround || s.touchingWall || reverse,
               hc.Body.linearVelocity.x,hc.Body.position.x-airX,NowMs-airBegin))
        {
            launchX=airX;
            strikeAt=airBegin+DashArt.StrikeMs;
            carryDirection=direction;
            airVx=Mathf.Clamp(hc.Body.linearVelocity.x,-DashArt.Speed,DashArt.Speed);
        }
        tracking=false;
        capturedHero=hc;
        ticket.Capture(art,Time.time,keys.Up.IsPressed,keys.Down.IsPressed);
    }
    public void Connect(PlayMakerFSM fsm,FsmState entry,GameObject root)
    {
        var hero=HeroController.instance;
        var runner=new PairedAction(hero,crestOwner,effects,root,log);
        artGroup=runner.Group;
        const string special="KC PAIRED";
        const string basic="KC GREAT SLASH";
        var specialState=fsm.AddState("KnightCrest Paired Arts");
        specialState.AddAction(runner);
        specialState.AddTransition("FINISHED","Set Finished");
        entry.AddTransition(special,specialState.Name);
        entry.AddTransition(basic,"Antic");
        entry.AddMethod(() => {
            bool rise=ticket.Rise;
            var art=capturedHero==hero ? ticket.Consume(Time.time) : Art.None;
            Clear();
            if(art==Art.DashSlash || art==Art.CycloneSlash)
            {
                runner.Selected=art;
                runner.Rise=rise;
                runner.StrikeAt=strikeAt;
                runner.LaunchX=launchX;
                runner.SprintVx=sprintVx;
                runner.AirDirection=carryDirection;
                runner.AirVx=airVx;
                fsm.Fsm.Event(special);
                return;
            }
            if(crestOwner.Moveset.ChargedSlash?.Steps is { Length: >0 } steps)
            {
                var stats=BlueTools.ArtStats(Art.GreatSlash);
                steps[0].DamageMult=stats.damage;
                steps[0].Scale=Vector2.Scale(GreatScale,stats.range);
            }
            var great=crestOwner.Moveset.ConfigGroup?.ChargeSlash?.transform;
            greatHit=great?.Find("Knight Great Slash")?.GetComponent<PolygonCollider2D>();
            InkField.Arm(great);
            GreatVoice.Attach(crestOwner.Moveset.ConfigGroup?.ChargeSlash?.transform);
            fsm.Fsm.Event(basic);
        });
    }

    // The original FSM owns control, gravity changes and restoration. A forced
    // transition (including global CANCEL) always ends our owned hitboxes.
    private sealed class PairedAction : FsmStateAction
    {
        private readonly HeroController hero;
        private readonly CrestData crestOwner;
        private readonly ManualLogSource log;
        private readonly GameObject group;
        internal GameObject Group=>group;
        private readonly ChargedAttack.Step dash,spin;
        private readonly Vector2 dashScale,spinScale;
        private ChargedAttack.Step? currentHit;
        private ArtClock? clock;
        private float start;
        private int inputFrame;
        private bool recovering;
        private readonly CyclonePose pose=new();
        private MatoLift? lift;
        private MatoWind? wind;
        private bool mato;
        internal int StrikeAt;
        internal float LaunchX, SprintVx, AirVx;
        internal int AirDirection;
        private float strikePhysicsTime;
        private bool movingRelease;
        private readonly CycloneEffect? cyclone;
        internal Art Selected;
        internal bool Rise;
        internal PairedAction(HeroController hc,CrestData crest,ArtEffects assets,GameObject root,ManualLogSource logger)
        {
            hero=hc;crestOwner=crest;log=logger;
            group=new GameObject("KC Secondary Arts");
            group.SetActive(false);
            group.transform.SetParent(root.transform,false);
            ArtImbuement.Mark(group);
            dash=assets.MakeStep(false); spin=assets.MakeStep(true);
            dashScale=dash.Scale; spinScale=spin.Scale;
            var blade=dash.CreateGameObject(group,hero);
            SheoView.Track(blade.GetComponent<tk2dSpriteAnimator>());
            if(dash.Sound && dash.Sound!.name=="KC Great Core")blade.AddComponent<GreatVoice>();
            var pulse=spin.CreateGameObject(group,hero);
            cyclone=CycloneEffect.Create(root.transform,pulse);
        }
        public override void OnEnter()
        {
            // Snapshot once for the entire cast, including every extra pulse.
            var stats=BlueTools.ArtStats(Selected);
            bool spinning=Selected==Art.CycloneSlash;
            var hit=spinning ? spin : dash;
            hit.DamageMult=stats.damage;
            hit.Scale=Vector2.Scale(spinning ? spinScale : dashScale,stats.range);
            if(spinning)cyclone?.SetRange(stats.range);
            mato=spinning && BlueTools.MatoEquipped();
            clock=new ArtClock(Selected);
            start=Time.time;
            movingRelease=Selected==Art.DashSlash && StrikeAt>NowMs;
#if KC_DASH_QA
            if(Selected==Art.DashSlash)log.LogInfo($"DashQA enter air={!hero.cState.onGround} carry={AirDirection} lead={StrikeAt-NowMs} x={hero.Body.position.x:F3} dx={hero.Body.position.x-LaunchX:F3} vx={hero.Body.linearVelocity.x:F2} native={hero.DASH_SPEED}/{hero.AIR_DASH_TIME}");
#endif
            // The vanilla art FSM can zero horizontal speed on entry. Transfer
            // once only, leaving collisions and recovery in control afterwards.
            if(movingRelease && AirDirection!=0 && hero && Allowed(hero) &&
                !hero.cState.onGround && !hero.cState.touchingWall && !hero.cState.wallSliding &&
                hero.cState.facingRight==(AirDirection>0) && hero.Body.linearVelocity.x==0)
                hero.Body.linearVelocity=new Vector2(AirVx,hero.Body.linearVelocity.y);
            if(movingRelease && SprintVx!=0 && hero && Allowed(hero) && hero.cState.onGround &&
                hero.cState.facingRight==(SprintVx>0))
            {
                var body=hero.Body;
                var v=body.linearVelocity;
                if(v.x*SprintVx>=0)
                {
                    body.linearVelocity=new Vector2(SprintVx,v.y);
                    OroShade.Sprint(hero,StrikeAt-NowMs);
                }
            }
            inputFrame=Time.frameCount;
            recovering=false;
            if(Selected==Art.CycloneSlash && hero)
            {
                pose.Begin(hero,log);
            }
            try { BeginPose(); Step(); } catch (Exception e) { log.LogError(e); Finish(); }
        }
        private void BeginPose()
        {
            if(Selected==Art.DashSlash && hero && NowMs<StrikeAt)
            {
                var view=hero.GetComponent<tk2dSpriteAnimator>();
                if(view && view.library && view.CurrentClip?.name!="Dash" && view.library.GetClipByName("Dash")!=null)
                    view.Play("Dash");
            }
            if (Selected==Art.CycloneSlash && hero)
            {
                pose.Windup();
            }
        }
        public override void OnUpdate() => Step();
        private void Step()
        {
            try
            {
                if(clock==null || !hero || !group || !crestOwner.IsEquipped){Finish();return;}
                var state=hero.cState;
                if(state.dead || state.transitioning || state.hazardDeath || state.hazardRespawning ||
                    state.recoiling || state.recoilingLeft || state.recoilingRight)
                {
                    Finish(); return;
                }
                if(state.isPaused || Time.timeScale<=0) return;
                var keys=InputHandler.Instance.inputActions;
                bool down=Time.frameCount!=inputFrame && keys.Attack.WasPressed;
                inputFrame=Time.frameCount;
                int ms=Mathf.RoundToInt(1000*(Time.time-start));
                if(lift!=null && lift.JumpRequested(hero,keys.Jump.WasPressed,ms))
                {
                    Finish();return;
                }
                bool waiting=false;
                if(Selected==Art.DashSlash)
                {
                    var body=hero.Body;
                    var velocity=body.linearVelocity;
                    int leftMs=StrikeAt-NowMs;
                    float remaining=DashArt.Travel-Mathf.Abs(body.position.x-LaunchX);
                    waiting=leftMs>0 && clock.Delivered==0 && remaining>DashArt.Speed*Time.fixedDeltaTime*.28f;
                    if(AirDirection!=0 && (state.touchingWall || state.wallSliding || state.wallScrambling ||
                        velocity.x*AirDirection<=0 || state.facingRight!=(AirDirection>0)))
                    {
                        waiting=false;
                        movingRelease=false;
                        StrikeAt=NowMs;
                    }
                    if(waiting)
                        body.linearVelocity=new Vector2(DashArt.Coast(velocity.x,remaining,Time.fixedDeltaTime),velocity.y);
                }
                var cue=clock.Tick(ms,waiting || state.dashing || state.airDashing,down);
                if(Selected==Art.DashSlash && cue!=Cue.Abort && clock.Delivered>0)
                {
                    var body=hero.Body;
                    var velocity=body.linearVelocity;
                    if(cue==Cue.DashStrike)
                    {
                        strikePhysicsTime=Time.fixedTime;
#if KC_DASH_QA
                        log.LogInfo($"DashQA strike ms={ms} dx={body.position.x-LaunchX:F3} vx={velocity.x:F2}");
#endif
                    }
                    float vx=movingRelease && cue!=Cue.End
                        ? DashArt.Recover(velocity.x,Time.fixedTime-strikePhysicsTime,Time.fixedDeltaTime) : 0;
                    body.linearVelocity=new Vector2(vx,velocity.y);
                }
                if(cue==Cue.Abort || cue==Cue.End)
                {
                    if(cue==Cue.End && Selected==Art.DashSlash && currentHit==dash)DashVisual.Fade(dash,hero.Body.transform);
                    Finish(); return;
                }
                bool airborne=!state.onGround || (lift!=null && lift.AboveFloor(hero));
                if(Selected==Art.CycloneSlash && (!clock.InRecovery || airborne))
                {
                    var rb=hero.Body;
                    var v=rb.linearVelocity;
                    bool left=keys.Left.IsPressed, right=keys.Right.IsPressed;
                    if(!airborne)
                    {
                        float axis=(right?1f:0f)-(left?1f:0f);
                        float ground=Mathf.MoveTowards(v.x,axis*(clock.Extra>0?2.5f:4f),60f*Time.deltaTime);
                        rb.linearVelocity=new Vector2(ground,v.y);
                    }
                    else
                    {
                        // Stay facing the starting direction while steering.
                        float missing=rb.gravityScale>0f ? 0f : Mathf.Abs(Physics2D.gravity.y*hero.DEFAULT_GRAVITY);
                        float terminal=hero.GetMaxFallVelocity();
                        var target=new Vector2(CycloneAir.Horizontal(left,right),
                            CycloneAir.Vertical(v.y,terminal,missing,Time.deltaTime,clock.Braking));
                        rb.linearVelocity=target;
                    }
                }
                if(cue==Cue.Pulse || cue==Cue.DashStrike)
                {
                    if(currentHit?.GameObject) currentHit!.EndAttack();
                    group.SetActive(true);
                    currentHit=cue==Cue.Pulse?spin:dash;
                    var anim=hero.GetComponent<tk2dSpriteAnimator>();
                    if(cue==Cue.DashStrike)
                    {
                        if(anim && anim.library)
                        {
                            if(anim.library.GetClipByName("Slash_Charged")!=null)anim.Play("Slash_Charged");
                        }
                    }
                    else
                    {
                        if(!currentHit.GameObject)throw new InvalidOperationException("Missing cyclone pulse");
                        if(clock.Delivered==1)
                        {
                            if(Rise && mato)lift=MatoLift.Launch(hero);
                            if(lift!=null)
                            {
                                if(!wind)wind=MatoWind.Create(group.transform.parent,currentHit.GameObject,hero);
                                wind?.Begin();
                            }
                            pose.Spin(lift!=null);
                            cyclone?.Start(lift!=null);
                        }
                        cyclone?.HidePulse();
                    }
                    currentHit.StartAttack();
                    if(cue==Cue.DashStrike && currentHit.GameObject)OroShade.Strike(hero,currentHit.GameObject!);
                    if(cue==Cue.Pulse)cyclone?.HidePulse();
                }
                if(Selected==Art.CycloneSlash)
                {
                    if(lift!=null)wind?.Draw(ms-ArtClock.Windup);
                    if(lift!=null && !clock.InRecovery)pose.Glide();
                    if(clock.InRecovery && !recovering)pose.Recover();
                }
                if(Selected==Art.CycloneSlash && clock.InRecovery && !recovering)
                {
                    recovering=true;
                    StopHit();
                    cyclone?.Recover();
                }
                if(Selected==Art.CycloneSlash && recovering && ms>=clock.EndTime-50)
                    cyclone?.FinishTail();
            }
            catch(Exception e)
            {
                log.LogError(e);
                Finish();
            }
        }
        private void StopHit()
        {
            var last=currentHit;
            currentHit=null;
            try { if(last?.GameObject)last!.EndAttack(); }
            finally { if(group) group.SetActive(false); }
        }
        public override void OnExit()
        {
#if KC_DASH_QA
            if(Selected==Art.DashSlash && hero)log.LogInfo($"DashQA end dx={hero.Body.position.x-LaunchX:F3} hits={clock?.Delivered}");
#endif
            if(Selected==Art.DashSlash)OroShade.Stop("exit");
            lift?.Stop();lift=null;
            if(Selected==Art.CycloneSlash){pose.End();wind?.Stop();cyclone?.Stop();}
            clock=null;
            StopHit();
        }
    }
}
