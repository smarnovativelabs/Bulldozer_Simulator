using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

namespace Bulldozer.Player
{
    // Two reusable virtual cameras; no extra rendering cameras, art, lights or particles.
    [DefaultExecutionOrder(300)]
    public sealed class QuarryCameraGuidance : MonoBehaviour
    {
        public const int Refinery=1,Workbench=2,Wheelbarrow=4,PlayerIntro=8,CopperRidge=16;
        public QuarryGuidance guide;
        public QuarryWheelbarrow cart;
        public float blendSeconds=.65f,holdSeconds=2f;
        [Min(1)] public float introRevealSeconds=3f;
        [Min(.5f)] public float introReturnSeconds=1.3f;
        [Header("Cinematic feel")]
        [Tooltip("Hint shots keep drifting (orbit + slow push-in) instead of holding still.")]
        public float hintOrbitDegrees=7f,hintPushIn=.45f;
        [Tooltip("Optional black bars that slide in while a shot plays.")]
        public RectTransform letterboxTop,letterboxBottom;
        public float letterboxHeight=120;
        [Tooltip("HUD controls faded out while a shot plays (joystick, bag, upgrades).")]
        public CanvasGroup[] hideDuringShot;
        [Tooltip("Hint blends lengthen with travel distance so far targets glide instead of whip.")]
        public float blendPerMetre=.06f,maxBlendSeconds=1.8f;
        float shotBlend;
        float bars;Vector3 hintAim,hintOffset;
        public float LetterboxAmount=>bars;
        public bool Playing {get;private set;}
        public int ActiveCue {get;private set;}
        public int ShotsStarted {get;private set;}
        MinerCamera follow;
        Camera output;
        CinemachineBrain brain;
        CinemachineCamera home,focus;
        Vector3 homePosition;
        Quaternion homeRotation;
        float began,nextPoll,readyAt,returnAt;
        bool returning,introPending,introPrepared;
        Vector3 introStart,introEnd,introAim,introArc;

        void Start()
        {
            if(!guide)guide=GetComponent<QuarryGuidance>();
            if(!cart)cart=FindFirstObjectByType<QuarryWheelbarrow>();
            follow=guide.player.followCamera;
            output=follow?follow.GetComponent<Camera>():null;
            introPending=output&&(guide.equipment.State.guidanceSeenMask&PlayerIntro)==0;
            guide.player.IntroInputBlocked=introPending;
            readyAt=Time.unscaledTime+2;
            if(introPending)PrepareIntro();
        }
        bool ModalOpen=>Time.timeScale<=0||Bulldozer.UI.QuarryGameUI.BlocksInput||
            Bulldozer.Services.QuarryServiceOverlay.BlocksInput||
            (Bulldozer.UI.CommonUI.Instance&&Bulldozer.UI.CommonUI.Instance.BlocksGameplayInput);
        void Update()
        {
            if(introPending)
            {
                if(ModalOpen||guide.player.ExcavationInputBlocked)return;
                // The overview is already framed under the loading cover. Start its
                // clock only after loading/consent/connectivity UI releases control.
                var state=guide.equipment.Snapshot;
                state.guidanceSeenMask|=PlayerIntro;
                introPending=false;
                if(!guide.equipment.Commit(state)){Finish();return;}
                introPrepared=false;Playing=true;ActiveCue=PlayerIntro;ShotsStarted++;
                began=Time.unscaledTime;
                guide.ShowCameraHint("WELCOME TO YOUR QUARRY","Mine, refine and ship stone.  Tap to continue.");
                return;
            }
            if(Playing)
            {
                if(ModalOpen||guide.player.ExcavationInputBlocked)
                {
                    // A temporary overlay must not snap the camera back to gameplay.
                    began+=Time.unscaledDeltaTime;if(returning)returnAt+=Time.unscaledDeltaTime;
                    return;
                }
                bool skip=Time.unscaledTime-began>.35f&&
                    ((Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame)||
                    (Touchscreen.current!=null&&Touchscreen.current.primaryTouch.press.wasPressedThisFrame)||
                    (Keyboard.current!=null&&(Keyboard.current.spaceKey.wasPressedThisFrame||Keyboard.current.escapeKey.wasPressedThisFrame))||
                    (Gamepad.current!=null&&Gamepad.current.buttonSouth.wasPressedThisFrame));
                if(ActiveCue==PlayerIntro&&!returning){if(skip)Return();else{UpdateIntroPose();return;}}
                if(ActiveCue!=PlayerIntro)UpdateHintPose();
                if(!returning&&(skip||Time.unscaledTime-began>=shotBlend+holdSeconds))Return();
                if(returning&&Time.unscaledTime>=returnAt)Finish();
                return;
            }
            if(Time.unscaledTime<readyAt||Time.unscaledTime<nextPoll)return;
            nextPoll=Time.unscaledTime+.2f;
            if(!guide||!output||guide.player.InputBlocked||guide.player.IsMining||guide.player.Speed>.15f||guide.equipment.UsingWheelbarrow)return;
            var s=guide.equipment.State;
            if(!s.firstRefineryDeposit&&guide.equipment.IsFull)
                TryShow(Refinery,guide.production.inputZone.transform.position,"REFINERY INPUT","Drop your ore here to refine it.");
            // No camera cue for the parked cart: it pulled the camera next to the player the first time the cart was left.
            // The player has experienced mining and at least one unloading trip before this optional suggestion.
            if(!Playing&&s.firstRefineryDeposit&&s.taskRocks>=2&&s.damageLevel==0&&s.coins>=guide.equipment.DamageCost&&guide.upgrades)
                TryShow(Workbench,guide.upgrades.zone.transform.position,"PICKAXE UPGRADES","Tap UPGRADE anytime. A better pickaxe breaks rocks faster.");
        }
        void PrepareIntro()
        {
            EnsureCameras();
            follow.GetFollowPose(out homePosition,out homeRotation);
            home.transform.SetPositionAndRotation(homePosition,homeRotation);
            home.Lens=focus.Lens=LensSettings.FromCamera(output);
            var bounds=new Bounds(guide.player.transform.position,Vector3.zero);
            var state=guide.equipment.State;
            foreach(var rock in FindObjectsByType<MineableRock>(FindObjectsSortMode.None))
                if(rock.Available(state))bounds.Encapsulate(rock.transform.position);
            if(guide.production)
            {
                if(guide.production.inputZone)bounds.Encapsulate(guide.production.inputZone.bounds.center);
                if(guide.production.sellZone)bounds.Encapsulate(guide.production.sellZone.bounds.center);
            }
            introAim=bounds.center;introAim.y=guide.player.transform.position.y+.6f;
            float span=Mathf.Clamp(Mathf.Max(bounds.size.x,bounds.size.z),10,24);
            var viewRotation=Quaternion.Euler(48,follow.startYaw-12,0);
            float distance=Mathf.Max(13,span*.72f/Mathf.Tan(output.fieldOfView*Mathf.Deg2Rad*.5f));
            introStart=introAim+viewRotation*Vector3.back*distance;
            introEnd=introAim+viewRotation*Vector3.back*(distance*.82f)+viewRotation*Vector3.right*2.2f;
            introArc=viewRotation*Vector3.right*1.4f+Vector3.up*.8f;
            focus.transform.SetPositionAndRotation(introStart,Quaternion.LookRotation(introAim-introStart));
            home.Priority=10;focus.Priority=20;
            home.gameObject.SetActive(false);focus.gameObject.SetActive(true);
            guide.player.GuidanceInputBlocked=true;guide.player.CancelMining();
            brain.enabled=true;brain.ResetState();brain.ManualUpdate();
            home.gameObject.SetActive(true);
            introPrepared=true;returning=false;
        }
        // One continuous flight from the quarry overview down behind the miner: it eases in once and
        // eases out once, exactly onto the follow pose, so the camera never stops mid-shot.
        void UpdateIntroPose()
        {
            float raw=Mathf.Clamp01((Time.unscaledTime-began)/(introRevealSeconds+introReturnSeconds));
            float t=.5f-.5f*Mathf.Cos(raw*Mathf.PI);
            follow.GetFollowPose(out homePosition,out homeRotation);
            var approach=homePosition+homeRotation*Vector3.back*5f+Vector3.up*2.5f;
            var position=Bezier(introStart,introEnd+introArc,approach,homePosition,t);
            var pivot=guide.player.transform.position+Vector3.up*1.35f;
            var aim=Vector3.Lerp(introAim,pivot,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.85f,raw)));
            var look=Quaternion.LookRotation(aim-position);
            var rotation=Quaternion.Slerp(look,homeRotation,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.7f,1,raw)));
            focus.transform.SetPositionAndRotation(position,rotation);
            if(raw>=1){brain.ManualUpdate();Finish();}
        }
        static Vector3 Bezier(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){float u=1-t;return u*u*u*a+3*u*u*t*b+3*u*t*t*c+t*t*t*d;}
        // Hint shots slowly orbit and push in for their whole duration, so blends never meet a still camera.
        void UpdateHintPose()
        {
            float age=Time.unscaledTime-began,span=shotBlend*2+holdSeconds;
            float angle=(age/span-.5f)*hintOrbitDegrees;float push=Mathf.Clamp01(age/span)*hintPushIn;
            var offset=Quaternion.AngleAxis(angle,Vector3.up)*hintOffset;offset-=offset.normalized*push;
            focus.transform.SetPositionAndRotation(hintAim+offset,Quaternion.LookRotation(-offset));
        }
        void UpdateLetterbox()
        {
            float target=Playing||introPrepared?1:0;
            if(Mathf.Approximately(bars,target)&&(!letterboxTop||letterboxTop.gameObject.activeSelf==(bars>0)))return;
            bars=Mathf.MoveTowards(bars,target,Time.unscaledDeltaTime/.45f);float e=bars*bars*(3-2*bars);
            foreach(var bar in new[]{letterboxTop,letterboxBottom})
            {
                if(!bar)continue;bool on=bars>0;if(bar.gameObject.activeSelf!=on)bar.gameObject.SetActive(on);
                float sign=bar==letterboxTop?1:-1;bar.anchoredPosition=new Vector2(0,sign*letterboxHeight*(1-e));
            }
            if(hideDuringShot!=null)foreach(var group in hideDuringShot)if(group)group.alpha=1-e;
        }
        public bool TryShow(int cue,Vector3 destination,string title,string body)
        {
            if(!isActiveAndEnabled||Playing||introPrepared||!output||!guide||guide.player.InputBlocked||ModalOpen||
                (cue!=Refinery&&cue!=Workbench&&cue!=Wheelbarrow&&cue!=PlayerIntro&&cue!=CopperRidge))return false;
            var state=guide.equipment.State;
            if((state.guidanceSeenMask&cue)!=0)return false;
            if(cue==PlayerIntro)
            {
                introPending=true;guide.player.IntroInputBlocked=true;
                PrepareIntro();return true;
            }
            EnsureCameras();
            // State is the live save (read-only): mark the cue on a copy so a failed save changes nothing.
            var next=guide.equipment.Snapshot;next.guidanceSeenMask|=cue;
            // Persist before taking control; reloads cannot replay a paid-for/seen hint.
            if(!guide.equipment.Commit(next))return false;
            homePosition=output.transform.position;homeRotation=output.transform.rotation;
            home.transform.SetPositionAndRotation(homePosition,homeRotation);
            home.Lens=focus.Lens=LensSettings.FromCamera(output);
            Vector3 aim=destination+Vector3.up*.65f;
            Vector3 direction=guide.player.transform.position-destination;direction.y=0;
            // The ridge is walled on its west side: always frame it from the gate (south).
            if(direction.sqrMagnitude<1||cue==CopperRidge)direction=Vector3.back;
            // The ridge reveal frames the lowering gate and the deposits behind it from higher up.
            focus.transform.position=aim+direction.normalized*(cue==Refinery?5.5f:cue==CopperRidge?7f:4.5f)+Vector3.up*(cue==Refinery?5.5f:cue==CopperRidge?6f:1.8f);
            focus.transform.rotation=Quaternion.LookRotation(aim-focus.transform.position);
            shotBlend=Mathf.Clamp(blendSeconds+Vector3.Distance(homePosition,focus.transform.position)*blendPerMetre,blendSeconds,maxBlendSeconds);
            brain.DefaultBlend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut,shotBlend);
            hintAim=aim;hintOffset=focus.transform.position-aim;began=Time.unscaledTime;UpdateHintPose();
            home.gameObject.SetActive(true);focus.gameObject.SetActive(false);
            home.Priority=10;focus.Priority=20;

            guide.player.GuidanceInputBlocked=true;guide.player.CancelMining();
            if(guide.player.touchControls)guide.player.touchControls.Move=Vector2.zero;
            brain.enabled=true;brain.ResetState();brain.ManualUpdate();
            focus.gameObject.SetActive(true);
            Playing=true;returning=false;ActiveCue=cue;ShotsStarted++;began=Time.unscaledTime;
            guide.ShowCameraHint(title,body+"  Tap to continue.");
            return true;
        }
        void EnsureCameras()
        {
            if(brain)return;
            brain=output.gameObject.AddComponent<CinemachineBrain>();brain.enabled=false;
            brain.UpdateMethod=CinemachineBrain.UpdateMethods.ManualUpdate;
            brain.IgnoreTimeScale=true;
            brain.DefaultBlend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut,blendSeconds);
            home=MakeCamera("Guidance return camera");focus=MakeCamera("Guidance destination camera");
        }
        CinemachineCamera MakeCamera(string label)
        {
            var go=new GameObject(label);go.SetActive(false);go.transform.SetParent(transform,false);
            return go.AddComponent<CinemachineCamera>();
        }
        public void Skip(){if(Playing&&!returning)Return();}
        void Return()
        {
            returning=true;
            // Ground settling can move the player slightly while the overview runs.
            follow.GetFollowPose(out homePosition,out homeRotation);
            home.transform.SetPositionAndRotation(homePosition,homeRotation);
            float duration=ActiveCue==PlayerIntro?introReturnSeconds:Mathf.Max(blendSeconds,shotBlend);
            brain.DefaultBlend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut,duration);
            focus.Priority=0;returnAt=Time.unscaledTime+duration;
        }
        void LateUpdate(){if((Playing||introPrepared)&&brain&&(!Playing||!ModalOpen))brain.ManualUpdate();UpdateLetterbox();}
        public void Finish()
        {
            if(!Playing&&!introPrepared)return;
            if(ActiveCue==PlayerIntro)Bulldozer.Services.QuarryFunnel.Once("01_intro_done");
            Playing=false;introPrepared=false;introPending=false;ActiveCue=0;
            if(brain)brain.enabled=false;
            if(home)home.gameObject.SetActive(false);if(focus)focus.gameObject.SetActive(false);
            if(output)output.transform.SetPositionAndRotation(homePosition,homeRotation);

            if(brain)brain.DefaultBlend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut,blendSeconds);
            if(guide&&guide.player){guide.player.IntroInputBlocked=false;guide.player.GuidanceInputBlocked=false;guide.player.CancelMining();if(guide.player.touchControls)guide.player.touchControls.Move=Vector2.zero;}
            if(guide)guide.EndCameraHint();
            readyAt=Time.unscaledTime+3;
        }
        void OnApplicationPause(bool paused){if(paused)Finish();}
        void OnDisable(){introPending=false;if(guide&&guide.player)guide.player.IntroInputBlocked=false;Finish();}
        void OnDestroy(){if(brain)Destroy(brain);}
    }
}
