using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bulldozer.Player
{
    [DefaultExecutionOrder(150)]
    public sealed class QuarryWheelbarrow : MonoBehaviour
    {
        public MinerController player;public MinerEquipment equipment;public Transform wheel,loadRoot,leftGrip,rightGrip;public Transform[] loadSlots;
        public UnityEngine.UI.Button actionButton;public TMPro.TMP_Text actionText,counter;
        public Material[] stockMaterials;public int unlockCost=60;
        [Header("Push responsiveness")]
        [Min(.02f)] public float accelerationTime = .16f;
        [Min(.02f)] public float brakingTime = .09f;
        [Min(.02f)] public float steeringTime = .10f;
        [Min(30f)] public float maxTurnSpeed = 315f;
        float turnVelocity;
        Transform chassis;Quaternion chassisRest,lastRotation;float engagement;float actionCooldown;
        readonly RaycastHit[] sweepHits = new RaycastHit[32];
        static readonly Vector3 CartExtents = new Vector3(.335f,.32f,.55f);
        const float CollisionSkin = .025f;
        Transform leftHand,rightHand;

        public float LeftGripError {get;private set;}
        public float RightGripError {get;private set;}
        public bool Pushing=>equipment&&equipment.UsingWheelbarrow;
        Transform backpackRoot;Vector3 dock,lastPlayer,lastWheel;float originalSpeed,saveAt,poll;BoxCollider bodyCollider;readonly Collider[] overlaps=new Collider[16];
        void Start()
        {
            LayoutLoad();
            backpackRoot=equipment.cargoRoot;dock=transform.position;originalSpeed=player.runSpeed;bodyCollider=GetComponent<BoxCollider>();
            equipment.drops.carrierPickup=loadRoot;chassis=wheel?wheel.parent:null;if(chassis)chassisRest=chassis.localRotation;
            var s=equipment.Snapshot;if(s.wheelbarrowUnlocked&&s.barrowPosition!=Vector3.zero)transform.position=s.barrowPosition;
            // Resume parked, retaining both inventories; never force a player into a moving carrier on load.
            if(s.usingWheelbarrow){s.barrowItems=s.items;s.items=s.backpackItems;s.backpackItems=Array.Empty<int>();s.usingWheelbarrow=false;equipment.Commit(s);}
            actionButton.onClick.AddListener(Interact);
            actionButton.onClick.AddListener(()=>Bulldozer.UI.QuarryGameUI.Instance?.feedback.Play());
            var animator=player.visual.GetComponent<Animator>();
            leftHand=animator.GetBoneTransform(HumanBodyBones.LeftHand);rightHand=animator.GetBoneTransform(HumanBodyBones.RightHand);
            lastPlayer=player.transform.position;lastWheel=transform.position;lastRotation=player.visual.rotation;Refresh();
        }
        // Bucket interior in cart-root space (measured on the Base mesh): floor y .50, rim y ~.68,
        // z .40..1.00. The tray is a V: about +-.20 wide at the floor, +-.30 at the rim. Two chunks across the
        // floor, three across at rim height, then a heap, so a full cart reads as a load mound and no chunk
        // pokes through the sloped sides or floats behind the tray.
        static readonly Vector3 LoadCentre = new Vector3(0, .50f, .65f);
        static readonly Vector3[] LoadLayout =
        {
            new Vector3(-.065f,.09f,-.18f),new Vector3(.065f,.09f,-.17f),
            new Vector3(-.065f,.09f,0),new Vector3(.065f,.09f,.01f),
            new Vector3(-.065f,.09f,.17f),new Vector3(.065f,.09f,.16f),
            new Vector3(-.13f,.18f,-.17f),new Vector3(.01f,.18f,-.16f),new Vector3(.13f,.18f,-.17f),
            new Vector3(-.13f,.18f,.02f),new Vector3(0,.19f,.03f),new Vector3(.12f,.18f,.02f),
            new Vector3(-.12f,.18f,.18f),new Vector3(.01f,.18f,.17f),new Vector3(.13f,.18f,.18f),
            new Vector3(-.10f,.27f,-.12f),new Vector3(.10f,.27f,-.10f),new Vector3(-.10f,.27f,.10f),new Vector3(.10f,.27f,.12f),
            new Vector3(0,.29f,-.01f),new Vector3(.02f,.35f,-.08f),new Vector3(-.02f,.36f,.06f),
        };
        // Pools one slot per possible item up front (cloned from the first scene slot), so any cart level shows its whole load.
        void LayoutLoad()
        {
            if(!loadRoot||loadSlots==null||loadSlots.Length==0||!loadSlots[0])return;
            int needed=Mathf.Max(loadSlots.Length,Mathf.Min(LoadLayout.Length,Persistence.QuarryBalance.CartCapacity(int.MaxValue)));
            if(needed>loadSlots.Length)
            {
                int old=loadSlots.Length;Array.Resize(ref loadSlots,needed);
                for(int i=old;i<needed;i++){var go=Instantiate(loadSlots[0].gameObject,loadRoot);go.name="Caddy cargo "+i;go.SetActive(false);loadSlots[i]=go.transform;}
            }
            // Straight under the cart root: the slim assembly's 0.88 x-scale would shear rotated chunks.
            loadRoot.SetParent(transform,false);loadRoot.localPosition=LoadCentre;loadRoot.localRotation=Quaternion.identity;loadRoot.localScale=Vector3.one;
            for(int i=0;i<loadSlots.Length&&i<LoadLayout.Length;i++)
            {
                loadSlots[i].localPosition=LoadLayout[i];
                loadSlots[i].localRotation=Quaternion.Euler(0,(i*67)%180-90,(i%3-1)*8); // varied yaw and a slight roll, no two neighbours alike
            }
        }
        public void Interact()
        {
            if(player.InputBlocked||player.IsMining||Time.time<actionCooldown)return;var s=equipment.Snapshot;float distance=Vector3.Distance(player.transform.position,transform.position);
            if(!s.wheelbarrowUnlocked)
            {
                if(distance>2.5f)return;
                // Same shared NOT ENOUGH CASH panel as every other purchase; its GET CASH button opens the store.
                if(s.coins<unlockCost){Bulldozer.UI.QuarryGameUI.Instance?.ShowLowCash(unlockCost-s.coins);return;}s.coins-=unlockCost;s.wheelbarrowUnlocked=true;s.barrowPosition=transform.position;if(!equipment.Commit(s))return;
            }
            else if(!Pushing&&distance>2.5f){s.barrowPosition=dock;if(equipment.Commit(s))transform.position=dock;Refresh();return;}
            s=equipment.Snapshot;
            if(!Pushing&&Blocked(CartPosition(),player.visual.rotation))
            {player.visual.GetComponent<MinerMining>().ShowStatus("Face clear ground before using the wheelbarrow");return;}
            if(!Pushing){s.backpackItems=s.items;s.items=s.barrowItems;s.barrowItems=Array.Empty<int>();s.usingWheelbarrow=true;}
            else{s.barrowItems=s.items;s.items=s.backpackItems;s.backpackItems=Array.Empty<int>();s.usingWheelbarrow=false;}
            s.barrowPosition=transform.position;if(!equipment.Commit(s))return;
            equipment.cargoRoot=Pushing?loadRoot:backpackRoot;equipment.SetPickaxeVisible(!Pushing);player.CancelMining();player.touchControls.Move=Vector2.zero;
            player.runSpeed=Pushing?2.5f:originalSpeed;bodyCollider.enabled=!Pushing;lastPlayer=player.transform.position;Refresh();
            player.ActiveWheelbarrow=Pushing?this:null;
            if(Pushing)Bulldozer.Services.QuarryFunnel.Once("cart_used");
            turnVelocity=0;
            lastRotation=player.visual.rotation;
            if(Pushing)transform.SetPositionAndRotation(CartPosition(),lastRotation);
            lastWheel=transform.position;equipment.drops.ResetPickupSweep();
            actionCooldown=Time.time+.35f;Bulldozer.UI.QuarryAudio.Play(Bulldozer.UI.QuarryAudio.Cue.Cart,transform.position);
            player.visual.GetComponent<MinerMining>().ShowStatus(Pushing?"Wheelbarrow ready - push over ore to collect":"Wheelbarrow parked - cargo kept inside");
            var dust=equipment.drops.dust;if(dust){var burst=new ParticleSystem.EmitParams();burst.position=transform.position+Vector3.up*.08f;burst.startSize=.3f;burst.startLifetime=.4f;burst.startColor=new Color(.65f,.59f,.48f,.35f);burst.velocity=Vector3.up*.25f;dust.Emit(burst,6);}
        }
        void Update()
        {
            if(Keyboard.current!=null&&Keyboard.current.fKey.wasPressedThisFrame)Interact();
            if(Time.time>=poll){poll=Time.time+.2f;Refresh();}
            if(Pushing&&Time.time>=saveAt){saveAt=Time.time+2;
                // Standing still while pushing writes nothing: the save copy and disk write only run after real movement.
                if((equipment.State.barrowPosition-transform.position).sqrMagnitude>.01f){var s=equipment.Snapshot;s.barrowPosition=transform.position;equipment.Commit(s);}}
        }
        void LateUpdate()
        {
            engagement=Mathf.MoveTowards(engagement,Pushing?1:0,Time.deltaTime*4);
            if(chassis)chassis.localRotation=Quaternion.AngleAxis(-4*engagement,Vector3.right)*chassisRest;
            if(Pushing)
            {
                Quaternion rotation=player.visual.rotation;Vector3 target=CartPosition();
                transform.SetPositionAndRotation(target,rotation);lastPlayer=player.transform.position;lastRotation=rotation;
                float distance=Vector3.Dot(transform.position-lastWheel,transform.forward);if(wheel)wheel.Rotate(Vector3.forward,distance/.18f*Mathf.Rad2Deg,Space.Self);lastWheel=transform.position;
            }
            if(engagement<=0)return;
            LeftGripError=Vector3.Distance(leftHand.position,leftGrip.position);RightGripError=Vector3.Distance(rightHand.position,rightGrip.position);
        }
        Vector3 CartPosition()=>CartPosition(player.transform.position,player.visual.rotation);
        Vector3 CartPosition(Vector3 playerPosition, Quaternion rotation)
        {
            Vector3 pos=playerPosition+rotation*Vector3.forward*.95f;pos.y=playerPosition.y+.05f;return pos;
        }
        // Resolve the cart before CharacterController.Move and camera follow. Never rewind the player.
        public Quaternion SmoothFacing(Vector3 direction, Quaternion current, float deltaTime)
        {
            if(direction.sqrMagnitude < .01f){turnVelocity=0;return current;}
            float target=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
            float remaining=Mathf.DeltaAngle(current.eulerAngles.y,target);
            float response=Mathf.Max(.02f,steeringTime);
            // Smooth angular velocity without SmoothDampAngle's loss of turn speed on long frames.
            float desired=Mathf.Clamp(remaining/response,-maxTurnSpeed,maxTurnSpeed);
            turnVelocity=Mathf.MoveTowards(turnVelocity,desired,maxTurnSpeed/response*deltaTime);
            float step=turnVelocity*deltaTime;
            if(Mathf.Sign(step)==Mathf.Sign(remaining)&&Mathf.Abs(step)>=Mathf.Abs(remaining))
            {step=remaining;turnVelocity=0;}
            return Quaternion.Euler(0,current.eulerAngles.y+step,0);
        }
        public void ConstrainMovement(ref Vector3 movement, ref Quaternion rotation)
        {
            Quaternion start=player.visual.rotation, safe=start;
            bool turnBlocked=false;
            int steps=Mathf.Max(1,Mathf.CeilToInt(Quaternion.Angle(start,rotation)/3f));
            for(int i=1;i<=steps;i++)
            {
                Quaternion candidate=Quaternion.Slerp(start,rotation,(float)i/steps);
                if(Blocked(CartPosition(player.transform.position,candidate),candidate))
                {
                    turnBlocked=true;
                    // Find the remaining safe angle instead of snapping between three-degree steps.
                    Quaternion blocked=candidate;
                    for(int refinement=0;refinement<5;refinement++)
                    {
                        Quaternion middle=Quaternion.Slerp(safe,blocked,.5f);
                        if(Blocked(CartPosition(player.transform.position,middle),middle))blocked=middle;
                        else safe=middle;
                    }
                    turnVelocity=0;
                    break;
                }
                safe=candidate;
            }
            rotation=safe;
            // A rectangular cart needs a little room for its outside corner when turning
            // parallel to a wall. Move away through the normal sweep/controller pipeline;
            // never teleport the player, rotate through the wall or exceed requested speed.
            float requestedDistance=movement.magnitude;
            Vector3 forward=start*Vector3.forward;
            if(turnBlocked&&requestedDistance>.00001f&&Vector3.Dot(movement/requestedDistance,forward)<.35f)
            {
                movement-=forward*Mathf.Min(.04f,requestedDistance*.45f);
                movement=Vector3.ClampMagnitude(movement,requestedDistance);
            }
            Vector3 origin=CartPosition(player.transform.position,rotation);
            Vector3 first=Sweep(origin,movement,rotation,out Vector3 normal);
            Vector3 remainder=movement-first;
            if(normal.sqrMagnitude>.01f)
            {
                normal.y=0;normal.Normalize();
                remainder=Vector3.ProjectOnPlane(remainder,normal);
                first+=Sweep(origin+first,remainder,rotation,out _);
            }
            movement=first;
        }
        Vector3 Sweep(Vector3 origin,Vector3 movement,Quaternion rotation,out Vector3 normal)
        {
            normal=Vector3.zero;float length=movement.magnitude;if(length<.00001f)return Vector3.zero;
            int count=Physics.BoxCastNonAlloc(origin+Vector3.up*.55f,CartExtents,movement/length,sweepHits,rotation,length+CollisionSkin,~0,QueryTriggerInteraction.Ignore);
            if(count==sweepHits.Length)return Vector3.zero;
            float allowed=length;
            for(int i=0;i<count;i++)
            {
                var hit=sweepHits[i];if(IsSelf(hit.collider))continue;
                float travel=Mathf.Max(0,hit.distance-CollisionSkin);
                if(travel<allowed){allowed=travel;normal=hit.normal;}
            }
            return movement*(allowed/length);
        }
        bool IsSelf(Collider other)=>other.transform.IsChildOf(player.transform)||other.transform.IsChildOf(transform);
        bool Blocked(Vector3 target,Quaternion rotation)
        {
            int n=Physics.OverlapBoxNonAlloc(target+Vector3.up*.55f,CartExtents+Vector3.one*CollisionSkin,overlaps,rotation,~0,QueryTriggerInteraction.Ignore);
            if(n==overlaps.Length)return true;
            for(int i=0;i<n;i++)if(!overlaps[i].transform.IsChildOf(player.transform)&&!overlaps[i].transform.IsChildOf(transform))return true;
            return false;
        }
        void Refresh()
        {
            var s=equipment.State;bool near=Vector3.Distance(player.transform.position,transform.position)<2.5f;
            actionButton.gameObject.SetActive(near||s.wheelbarrowUnlocked);actionButton.interactable=!player.InputBlocked;
            actionText.text=!s.wheelbarrowUnlocked?"UNLOCK CART  $"+unlockCost:Pushing?"PARK CART":near?"USE CART":"RECALL CART";
            var items=Pushing?s.items:s.barrowItems;
            counter.text=!s.wheelbarrowUnlocked?"QUARRY CADDY\n$"+unlockCost:"CADDY "+items.Length+"/"+equipment.CartCapacity;
            counter.gameObject.SetActive(near&&!Pushing);
            if(Camera.main)counter.transform.rotation=Camera.main.transform.rotation;
            for(int i=0;i<loadSlots.Length;i++){loadSlots[i].gameObject.SetActive(i<items.Length);if(i>=items.Length)continue;loadSlots[i].GetComponent<MeshFilter>().sharedMesh=equipment.MeshForItem(items[i]);loadSlots[i].GetComponent<MeshRenderer>().sharedMaterial=stockMaterials[items[i]];}
        }
        void OnDisable(){if(player){player.runSpeed=originalSpeed;if(player.ActiveWheelbarrow==this)player.ActiveWheelbarrow=null;}if(equipment&&backpackRoot)equipment.cargoRoot=backpackRoot;}
    }
}


