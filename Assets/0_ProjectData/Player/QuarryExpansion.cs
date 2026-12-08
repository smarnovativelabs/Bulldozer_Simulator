using System;
using DG.Tweening;
using UnityEngine;
using Bulldozer.Player.Persistence;

namespace Bulldozer.Player
{
    // Copper Ridge gate. While locked: a camera-facing lock board, dimmed deposits and a
    // toast when the player walks up. The first time it is open: a one-time camera shot
    // while the gate sinks. No new materials, lights or particles.
    [DefaultExecutionOrder(-50)]
    public sealed class QuarryExpansion : MonoBehaviour
    {
        public MinerEquipment equipment;
        [Tooltip("Gate root: blocker wall plus barrier. Lowered and hidden once the ridge opens.")]
        public GameObject gate;
        public MineableRock[] deposits;
        public TMPro.TMP_Text sign;
        [Header("Locked presentation")]
        [Tooltip("Board above the gate that turns to face the camera. Hidden once the ridge is open.")]
        public Transform lockBoard;
        public TMPro.TMP_Text lockStatus;
        [Tooltip("Locked deposits are dimmed with a per-renderer property block (no new materials).")]
        public Color lockedTint=new Color(.5f,.5f,.54f,1);
        [Tooltip("Walking this close to the gate while it is locked shows a toast.")]
        public float noticeRadius=4.5f;
        [Header("Unlock reveal")]
        public QuarryCameraGuidance cameraGuidance;
        [Tooltip("Where the one-time reveal shot looks: between the gate and the deposits.")]
        public Vector3 revealFocus=new Vector3(21.25f,0,4.5f);
        public float gateDrop=2.6f;

        static readonly int BaseColor=Shader.PropertyToID("_BaseColor");
        bool open,revealPending,near;
        float nextNotice,revealDeadline;
        Transform view;

        public bool Open=>open;
        public bool RevealPending=>revealPending;
        public static string LockedStatus(MiningSnapshot s)=>s.copperRidgeUnlocked?"OPENS NEXT EXCAVATION":
            "FINISH EXCAVATION 3  ("+Math.Min(3,s.roundIndex+(s.roundBonusClaimed?1:0))+"/3)";

        void Start()
        {
            var state=equipment.State;
            open=QuarryProgressionRules.AreaAvailable(state);
            revealPending=open&&cameraGuidance&&(state.guidanceSeenMask&QuarryCameraGuidance.CopperRidge)==0;
            gate.SetActive(!open||revealPending);
            var block=open?null:new MaterialPropertyBlock();
            foreach(var rock in deposits)
            {
                if(!rock)continue;
                rock.enabled=open;
                foreach(var collider in rock.GetComponentsInChildren<Collider>())collider.enabled=open;
                if(!open)foreach(var r in rock.GetComponentsInChildren<Renderer>())
                {
                    var material=r.sharedMaterial;if(!material||!material.HasProperty(BaseColor))continue;
                    block.SetColor(BaseColor,material.GetColor(BaseColor)*lockedTint);r.SetPropertyBlock(block);
                }
            }
            if(sign){sign.gameObject.SetActive(open);sign.text="COPPER RIDGE\n6 DEPOSITS";}
            if(lockBoard)lockBoard.gameObject.SetActive(!open);
            if(lockStatus&&!open)lockStatus.text=LockedStatus(state);
            revealDeadline=Time.unscaledTime+30;
        }

        void Update()
        {
            if(revealPending){TryReveal();return;}
            if(open||!equipment||!gate)return;
            Vector3 d=equipment.transform.position-gate.transform.position;d.y=0;float distance=d.magnitude;
            if(distance>noticeRadius+2.5f){near=false;return;}
            if(near||distance>noticeRadius)return;
            near=true;
            if(Time.unscaledTime<nextNotice||!Bulldozer.UI.QuarryGameUI.Instance)return;
            nextNotice=Time.unscaledTime+15;
            Bulldozer.UI.QuarryGameUI.Instance.Notify("LOCKED: "+LockedStatus(equipment.State));
        }

        void LateUpdate()
        {
            if(!lockBoard||!lockBoard.gameObject.activeSelf)return;
            if(!view){var main=Camera.main;if(!main)return;view=main.transform;}
            lockBoard.rotation=view.rotation;
        }

        void TryReveal()
        {
            if(cameraGuidance.TryShow(QuarryCameraGuidance.CopperRidge,revealFocus,"COPPER RIDGE OPEN","Six copper deposits are ready past the east gate."))
            {
                revealPending=false;
                var t=gate.transform;
                t.DOMoveY(t.position.y-gateDrop,1f).SetDelay(2f).SetEase(Ease.InBack).SetUpdate(true).SetLink(gate)
                    .OnComplete(()=>gate.SetActive(false));
            }
            else if(Time.unscaledTime>revealDeadline){revealPending=false;gate.SetActive(false);}
        }
    }
}
