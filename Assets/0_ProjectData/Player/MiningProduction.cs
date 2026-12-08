using System;
using System.Linq;
using UnityEngine;
using DG.Tweening;
using Bulldozer.Player.Persistence;
namespace Bulldozer.Player
{
    public sealed class MiningProduction : MonoBehaviour
    {
        public BoxCollider inputZone,outputZone,sellZone;
        public TMPro.TMP_Text inputLabel,outputLabel,truckLabel,refineryTimer,orderLabel;
        public Transform inputStack,outputStack,truckStack,truckVisual,loadingStack;
        public GameObject stackTemplate;
        public Mesh rawMesh,ingotMesh;
        public Light furnaceLight;
        public ProductionEffects effects;
        public TruckDelivery delivery,secondDelivery;
        public RewardCoinFeedback rewardFeedback;
        public Material[] stockMaterials;
        [Min(.1f)] public float secondsPerItem=.7f;
        // Hopper flight that precedes each processing countdown, and the short pauses
        // before a first item / first loaded block starts moving.
        // Player hand-offs (refinery input, output pickup, loading pad) and pad-to-truck moves
        // were tuned faster after playtest feedback that stacking felt slow.
        const float FeedSeconds=.2f, StartDelay=.12f, TruckFlightSeconds=.3f, TruckTransferInterval=.15f;
        const float HandOffInterval=.1f, HandOffFlightSeconds=.35f;
        // Truck bed pallet (local to the cargo root, which sits at the bed's rear-centre; the cab is +x).
        // Blocks show 1.6x larger in the truck and pack a tight 4 x 2 pallet from the cab backwards,
        // so even two blocks read as real cargo instead of small dots spread over a 2.7 m bed.
        [Header("Truck bed pallet")]
        public Vector2 truckPalletCenter=new Vector2(.1f,.2f);
        public Vector2 truckPalletSpacing=new Vector2(.44f,.6f);
        [Min(.5f)] public float truckItemScale=1.6f;
        const float RefinedHeight=.13f;
        public Vector3 TruckSlot(int index)
        {
            int cell=index%8,layer=index/8,column=cell/2,row=cell%2;
            // Tiny deterministic offsets keep the pallet hand-stacked without letting corners touch.
            float jx=((index*37)%5-2)*.006f,jz=((index*53)%5-2)*.006f;
            float half=RefinedHeight*truckItemScale*.5f;
            return new Vector3(truckPalletCenter.x+(1.5f-column)*truckPalletSpacing.x+jx,half+layer*RefinedHeight*truckItemScale,truckPalletCenter.y+(row-.5f)*truckPalletSpacing.y+jz);
        }
        MinerEquipment equipment; MinerController player;
        int[] shownInput,shownOutput,shownLoading;
        readonly int[][] shownTrucks=new int[2][];
        // Blocks still in the air per truck: their bed slot stays hidden until the flight lands.
        readonly int[] landing=new int[2];
        public int PendingTruckLandings=>landing[0]+landing[1];
        public int TruckLandings {get;private set;}
        readonly int[][] departingItems={Array.Empty<int>(),Array.Empty<int>()};
        int activeTruck;
        string[] quarryBlockIds;
        float poll,processing,transfer,inputReady,loadingReady,truckTransfer;
        bool feeding;
        float nextProgressSave;
        public int TruckCapacity=>QuarryBalance.OrderSize(equipment?equipment.TrucksCompleted:0);
        public float ProcessingSeconds=>secondsPerItem*QuarryBalance.ProcessingMultiplier(equipment?equipment.RoundIndex:0);
        public float ProcessingRemaining=>Mathf.Clamp(ProcessingSeconds+FeedSeconds-processing,0,ProcessingSeconds);
        public TruckDelivery ActiveTruck=>activeTruck==0?delivery:secondDelivery;
        TruckDelivery Truck(int index)=>index==0?delivery:secondDelivery;
        void Start()
        {
            player=FindFirstObjectByType<MinerController>();equipment=player.visual.GetComponent<MinerEquipment>();
            var initialState=equipment.Snapshot;
            quarryBlockIds=FindObjectsByType<MineableRock>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(r=>r.Available(initialState)).Select(r=>r.blockId).Where(id=>!string.IsNullOrEmpty(id)).Distinct().ToArray();
            Prewarm(inputStack);Prewarm(outputStack);Prewarm(truckStack);
            if(secondDelivery)Prewarm(secondDelivery.cargo);if(loadingStack)Prewarm(loadingStack);
            processing=equipment.RefineryInputCount>0?Mathf.Min(equipment.Snapshot.refiningSeconds,ProcessingSeconds+FeedSeconds):0;
            feeding=processing>0;
            inputReady=Time.time+(feeding?0:StartDelay);loadingReady=Time.time+StartDelay;Refresh();
        }
        void Prewarm(Transform root)
        {
            if(!root)return;
            while(root.childCount<8){var go=Instantiate(stackTemplate,root);go.name="Stored Item";go.SetActive(false);}
        }
        public static bool Contains(BoxCollider zone,Vector3 position)=>zone&&(zone.ClosestPoint(position)-position).sqrMagnitude<.001f;
        void Update()
        {
            if(!equipment)return;
            if(equipment.RefineryInputCount>0&&Time.time>=inputReady)
            {
                if(!feeding){feeding=true;if(effects)effects.Fly(equipment.State.refineryInput[0],inputStack.position,effects.hopper.position,null,FeedSeconds);Refresh();}
                processing+=Time.deltaTime;
                // Feed flight precedes the processing countdown.
                if(processing>=ProcessingSeconds+FeedSeconds&&ProcessOne()){processing=0;feeding=false;}
            }
            else if(equipment.RefineryInputCount==0){processing=0;feeding=false;}
            if(Time.unscaledTime>=nextProgressSave)
            {
                // Every 3 s (pause, focus loss and disable also save): fewer main-thread disk writes on low-end storage.
                nextProgressSave=Time.unscaledTime+3f;
                equipment.SaveRefiningProgress(processing);
            }
            // The realtime glow costs an extra per-pixel light pass, so it only runs while refining.
            if(furnaceLight){if(furnaceLight.enabled!=feeding)furnaceLight.enabled=feeding;if(feeding)furnaceLight.intensity=2.2f+Mathf.Sin(Time.time*14)*.3f;}
            transfer-=Time.deltaTime;
            if(transfer<=0&&!player.InputBlocked&&!player.IsMining)
            {
                transfer=HandOffInterval;
                Vector3 interaction=equipment.UsingWheelbarrow&&equipment.drops&&equipment.drops.carrierPickup?equipment.drops.carrierPickup.position:player.transform.position;
                interaction.y=player.transform.position.y;
                if(Contains(inputZone,interaction))DepositRaw();
                else if(Contains(outputZone,interaction))CollectOutput();
                else if(Contains(sellZone,interaction))LoadTruck();
            }
            truckTransfer-=Time.deltaTime;
            if(truckTransfer<=0&&Time.time>=loadingReady){truckTransfer=TruckTransferInterval;if(!TransferToTruck())TryDispatchFinalLoad();}
            poll-=Time.deltaTime;if(poll<=0){poll=.1f;Refresh();}
        }
        public bool DepositRaw()
        {
            // Polled while standing in the zone: check the live save before paying for a copy.
            var live=equipment.State;if(Array.FindIndex(live.items,id=>!MiningResources.Refined(id))<0)return false;
            var s=equipment.Snapshot;int i=Array.FindIndex(s.items,id=>!MiningResources.Refined(id));
            bool empty=s.refineryInput.Length==0;int id=s.items[i];s.refineryInput=s.refineryInput.Append(id).ToArray();s.items=s.items.Where((_,n)=>n!=i).ToArray();
            s.firstRefineryDeposit=true; // Same durable transaction: a failed deposit cannot unlock mining.
            if(!equipment.Commit(s))return false;Bulldozer.Services.QuarryFunnel.Once("05_first_refine_drop");
            QuarryGuidance.MarkLearned("refine");QuarryGuidance.MarkLearned("firstfull");
            if(empty)inputReady=Time.time+StartDelay;
            if(effects)effects.Fly(id,equipment.cargoRoot.position,inputStack.position,null,HandOffFlightSeconds);
            Bulldozer.UI.QuarryAudio.Play(Bulldozer.UI.QuarryAudio.Cue.Place,inputStack.position);StatusOnce("deposit","Stone placed on refinery input");return true;
        }
        public bool ProcessOne()
        {
            var s=equipment.Snapshot;if(s.refineryInput.Length==0)return false;
            int id=s.refineryInput[0]+6;s.refineryOutput=s.refineryOutput.Append(id).ToArray();s.refineryInput=s.refineryInput.Skip(1).ToArray();
            OptionalTaskRules.Refined(s);
            s.refiningSeconds=0;
            if(!equipment.Commit(s))return false;processing=0;feeding=false;
            if(effects)effects.Finished(id);Bulldozer.UI.QuarryAudio.Play(Bulldozer.UI.QuarryAudio.Cue.Ready,outputStack.position);
            if(s.refineryOutput.Length==1)StatusOnce("ready","Refined ore ready - collect from the output tray");return true;
        }
        void OnApplicationPause(bool paused){if(paused&&equipment)equipment.SaveRefiningProgress(processing);}
        void OnApplicationFocus(bool focused){if(!focused&&equipment)equipment.SaveRefiningProgress(processing);}
        void OnDisable(){if(equipment)equipment.SaveRefiningProgress(processing);}
        public bool CollectOutput()
        {
            if(equipment.IsFull||equipment.State.refineryOutput.Length==0)return false;var s=equipment.Snapshot;
            int id=s.refineryOutput[0];s.items=s.items.Append(id).ToArray();s.refineryOutput=s.refineryOutput.Skip(1).ToArray();
            if(!equipment.Commit(s))return false;QuarryGuidance.MarkLearned("collect");if(effects)effects.Fly(id,effects.tray.position,equipment.cargoRoot.position,equipment.cargoRoot,HandOffFlightSeconds);
            Bulldozer.UI.QuarryAudio.Play(Bulldozer.UI.QuarryAudio.Cue.Pickup,outputStack.position);Bulldozer.Services.QuarryFunnel.Once("06_first_collect");StatusOnce("collect","Finished stone collected - take it to LOADING");return true;
        }
        // The ground buffer accepts goods even when both vehicles are travelling.
        public bool LoadTruck()
        {
            var live=equipment.State;if(Array.FindIndex(live.items,MiningResources.Refined)<0)return false;
            var s=equipment.Snapshot;int i=Array.FindIndex(s.items,MiningResources.Refined);
            bool empty=s.loadingQueue.Length==0;int id=s.items[i];s.loadingQueue=s.loadingQueue.Append(id).ToArray();s.items=s.items.Where((_,n)=>n!=i).ToArray();
            if(!equipment.Commit(s))return false;QuarryGuidance.MarkLearned("load");if(empty)loadingReady=Time.time+StartDelay;
            if(effects)effects.Fly(id,equipment.cargoRoot.position,loadingStack.position,null,HandOffFlightSeconds);
            Bulldozer.UI.QuarryAudio.Play(Bulldozer.UI.QuarryAudio.Cue.Place,loadingStack.position);Bulldozer.Services.QuarryFunnel.Once("07_first_load");StatusOnce("load","Stone placed on loading pad");return true;
        }
        public bool TransferToTruck()
        {
            var live=equipment.State;if(live.loadingQueue.Length==0)return false;
            if(ActiveTruck&&ActiveTruck.IsBusy)
            {
                int other=1-activeTruck;if(live.truckItems.Length>0||!Truck(other)||Truck(other).IsBusy)return false;activeTruck=other;
            }
            var truck=ActiveTruck;if(!truck||truck.IsBusy)return false;
            var s=equipment.Snapshot;
            int id=s.loadingQueue[0];s.loadingQueue=s.loadingQueue.Skip(1).ToArray();s.truckItems=s.truckItems.Append(id).ToArray();
            int capacity=TruckCapacity;bool complete=s.truckItems.Length>=capacity;int payment=0;bool bonus=false;var loaded=s.truckItems;
            if(complete)
            {
                bonus=(s.trucksCompleted+1)%3==0;
                payment=QuarryBalance.DeliveryValue(s.truckItems,s.roundIndex)+(bonus?30:0);
                if(s.coins>int.MaxValue-payment||s.trucksCompleted==int.MaxValue)return false;
                s.coins+=payment;s.trucksCompleted++;s.truckItems=Array.Empty<int>();
                OptionalTaskRules.Delivered(s);
                QuarryProgressionRules.Delivered(s,loaded);
            }
            if(!equipment.Commit(s))return false;
            // Land on the exact bed slot this block will occupy, not the cargo root.
            int truckIndex=activeTruck,slot=loaded.Length-1;
            if(effects&&slot<8){landing[truckIndex]++;float scale=truckItemScale*truck.cargo.lossyScale.x/Mathf.Max(.0001f,effects.transform.lossyScale.x);
                effects.Fly(id,loadingStack.position,truck.cargo.TransformPoint(TruckSlot(slot)),null,TruckFlightSeconds,truck.cargo.rotation*TruckSlotRotation(slot),()=>Landed(truckIndex,slot,id),scale);}
            else Bulldozer.UI.QuarryAudio.Play(Bulldozer.UI.QuarryAudio.Cue.Place,truck.cargo.position);
            if(complete)
            {
                departingItems[activeTruck]=loaded;truck.loadedCount=loaded.Length;truck.orderCapacity=capacity;truck.Dispatch();Bulldozer.UI.QuarryAudio.Play(Bulldozer.UI.QuarryAudio.Cue.Delivery,truck.transform.position);
                Bulldozer.Services.QuarryFunnel.Once("08_first_delivery",payment);Bulldozer.Services.QuarryFunnel.Send("truck_delivered",payment);
                Status("Delivery +$"+payment+(bonus?" | 3-delivery bonus +$30!":""));
                // Orders only grow; say so when the next truck wants more blocks.
                if(TruckCapacity>capacity)Bulldozer.UI.QuarryGameUI.Instance?.Notify("BIGGER ORDERS - TRUCKS NOW TAKE "+TruckCapacity);
                if(rewardFeedback)rewardFeedback.PlayReward(truck.cargo.position,payment);
                if(Truck(1-activeTruck))activeTruck=1-activeTruck;
            }
            Refresh();return true;
        }
        public static Quaternion TruckSlotRotation(int index)=>Quaternion.Euler(0,((index*29)%5-2)*1.2f,0);
        // Touch-down: the slot block appears with a squash, the truck dips on its springs, dust puffs and the counter ticks.
        void Landed(int truckIndex,int slot,int id)
        {
            landing[truckIndex]=Mathf.Max(0,landing[truckIndex]-1);TruckLandings++;
            if(!this||!equipment)return;Refresh();
            var truck=Truck(truckIndex);if(!truck||!truck.cargo||!truck.cargo.gameObject.activeInHierarchy||slot>=truck.cargo.childCount)return;
            var item=truck.cargo.GetChild(slot);if(!item.gameObject.activeSelf)return;
            item.DOKill(true);item.localScale=Vector3.one*truckItemScale;item.DOPunchScale(new Vector3(.22f,-.3f,.22f)*truckItemScale,.3f,5,.6f).SetLink(item.gameObject);
            var body=truck.transform;body.DOKill(true);body.DOPunchScale(Vector3.Scale(body.localScale,new Vector3(.012f,-.035f,.012f)),.32f,4,.6f).SetLink(truck.gameObject);
            if(truck.counter){var label=truck.counter.transform;label.DOKill(true);label.DOPunchScale(label.localScale*.28f,.3f,5,.5f).SetLink(truck.gameObject);}
            if(equipment.drops)equipment.drops.LandingPuff(item.position,id);
            Bulldozer.UI.QuarryAudio.Play(Bulldozer.UI.QuarryAudio.Cue.Place,item.position);Bulldozer.UI.QuarryHaptics.Play(Bulldozer.UI.QuarryHaptics.Kind.Pickup);
        }
        void Status(string text)=>player.visual.GetComponent<MinerMining>().ShowStatus(text);
        // How-to messages are told once per install; rewards (delivery cash) still show every time.
        void StatusOnce(string key,string text){if(QuarryGuidance.MarkLearned("status_"+key))Status(text);}
        // Only the final exhausted-quarry load may leave below capacity. Commit payment
        // and removal together so restarting cannot sell the same material twice.
        public bool TryDispatchFinalLoad()
        {
            if(!equipment||quarryBlockIds==null||quarryBlockIds.Length==0)return false;
            var s=equipment.State;var truck=ActiveTruck;
            if(!truck||truck.IsBusy||s.truckItems.Length==0||s.items.Length>0||s.backpackItems.Length>0||s.barrowItems.Length>0||s.groundDrops.Length>0||s.refineryInput.Length>0||s.refineryOutput.Length>0||s.loadingQueue.Length>0)return false;
            if(!quarryBlockIds.All(id=>Array.IndexOf(s.depletedBlocks,id)>=0))return false;
            bool bonus=(s.trucksCompleted+1)%3==0;
            int payment=QuarryBalance.DeliveryValue(s.truckItems,s.roundIndex)+(bonus?30:0);
            if(s.coins>int.MaxValue-payment||s.trucksCompleted==int.MaxValue)return false;
            var loaded=s.truckItems;int capacity=TruckCapacity;
            s=equipment.Snapshot; // Checks above read the live save; the copy is taken only for a real dispatch.
            s.coins+=payment;s.trucksCompleted++;s.truckItems=Array.Empty<int>();
            OptionalTaskRules.Delivered(s);
            QuarryProgressionRules.Delivered(s,loaded);
            if(!equipment.Commit(s))return false;
            departingItems[activeTruck]=loaded;truck.loadedCount=loaded.Length;truck.orderCapacity=capacity;truck.Dispatch();Bulldozer.UI.QuarryAudio.Play(Bulldozer.UI.QuarryAudio.Cue.Delivery,truck.transform.position);
            Bulldozer.Services.QuarryFunnel.Once("08_first_delivery",payment);Bulldozer.Services.QuarryFunnel.Send("truck_delivered",payment);
            Status("Final delivery +$"+payment+(bonus?" | 3-delivery bonus +$30!":""));
            if(rewardFeedback)rewardFeedback.PlayReward(truck.cargo.position,payment);
            if(Truck(1-activeTruck))activeTruck=1-activeTruck;
            Refresh();return true;
        }
        void Refresh()
        {
            var s=equipment.State;
            inputLabel.text="REFINE\n"+s.refineryInput.Length+" RAW";
            outputLabel.text="COLLECT\n"+s.refineryOutput.Length+" READY";
            truckLabel.text="LOAD\n"+s.loadingQueue.Length+" QUEUED";
            if(refineryTimer)refineryTimer.text=s.refineryInput.Length==0?"ADD STONE":!feeding||processing<FeedSeconds?"FEEDING":MiningResources.Names[s.refineryInput[0]].ToUpperInvariant()+"\n"+ProcessingRemaining.ToString("0.0")+"s";
            if(orderLabel)orderLabel.text="DELIVERY BONUS "+(s.trucksCompleted%3)+"/3\n3 DELIVERIES = +$30";
            Stack(inputStack,feeding?s.refineryInput.Skip(1).ToArray():s.refineryInput,ref shownInput);
            Stack(outputStack,s.refineryOutput,ref shownOutput);Stack(loadingStack,s.loadingQueue,ref shownLoading);
            for(int i=0;i<2;i++)
            {
                var truck=Truck(i);if(!truck)continue;
                if(!truck.IsBusy)departingItems[i]=Array.Empty<int>();
                int[] items=truck.ShowDepartingCargo?departingItems[i]:i==activeTruck&&!truck.IsBusy?s.truckItems:Array.Empty<int>();
                Stack(truck.cargo,items,ref shownTrucks[i],true);
                int shownCount=Mathf.Min(items.Length,8);
                for(int k=0;k<shownCount&&k<truck.cargo.childCount;k++){bool show=k<shownCount-landing[i];var child=truck.cargo.GetChild(k).gameObject;if(child.activeSelf!=show)child.SetActive(show);}
                if(!truck.IsBusy){truck.loadedCount=items.Length;truck.orderCapacity=TruckCapacity;}
            }
        }
        void Stack(Transform root,int[] items,ref int[] shown,bool truckBed=false)
        {
            if(!root||shown!=null&&shown.SequenceEqual(items))return;shown=items;
            int visible=Mathf.Min(items.Length,8);
            for(int i=0;i<root.childCount;i++)
            {
                var item=root.GetChild(i);item.gameObject.SetActive(i<visible);if(i>=visible)continue;
                bool refined=MiningResources.Refined(items[i]);
                item.localPosition=truckBed?TruckSlot(i):new Vector3((i%2)*.28f,(i/4)*.17f,(i/2%2)*.37f);item.localScale=truckBed?Vector3.one*truckItemScale:Vector3.one;
                item.localRotation=truckBed?TruckSlotRotation(i):refined?Quaternion.identity:Quaternion.Euler(0,i*67+items[i]*23,0);
                item.GetComponent<MeshFilter>().sharedMesh=equipment.MeshForItem(items[i]);
                if(stockMaterials!=null&&stockMaterials.Length==12)item.GetComponent<Renderer>().sharedMaterial=stockMaterials[items[i]];
            }
        }
    }
}


