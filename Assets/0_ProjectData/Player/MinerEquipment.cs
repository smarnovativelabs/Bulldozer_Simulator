using System;
using System.Linq;
using System.Collections;
using UnityEngine;
using Bulldozer.Player.Persistence;
namespace Bulldozer.Player
{
    public sealed class MinerEquipment : MonoBehaviour
    {
        public GameObject pickaxe;
        public Transform cargoRoot;
        public GameObject[] cargoSlots;
        public Mesh rawCargoMesh,ingotCargoMesh;
        public Mesh[] resourceMeshes;
        public Material[] resourceMaterials;
        public OreDropSystem drops;
        public Mesh MeshForItem(int id)=>resourceMeshes!=null && id>=0 && id<resourceMeshes.Length && resourceMeshes[id]?resourceMeshes[id]:MiningResources.Refined(id)?ingotCargoMesh:rawCargoMesh;
        [SerializeField] int cargoCount;
        Vector3[] slotPositions;
        MiningProgressStore progress;
        // Snapshot is a writable copy for Commit and costs a JSON round-trip. State is the live save, for reading only: never change it.
        public MiningSnapshot Snapshot=>progress.Current.Copy();
        public MiningSnapshot State=>progress.Current;
        public int CargoCount=>cargoCount;
        public int RefineryInputCount=>progress.Current.refineryInput.Length;
        public int RefineryOutputCount=>progress.Current.refineryOutput.Length;
        public int TrucksCompleted=>progress.Current.trucksCompleted;
        // Keep the serialized coins field for existing save compatibility.
        public int Cash=>progress?.Current.coins??0;
        public int RoundIndex=>progress?.Current.roundIndex??0;
        public int Coins=>Cash;
        public int DamageLevel=>progress?.Current.damageLevel??0;
        public int SpeedLevel=>progress?.Current.speedLevel??0;
        public int SpeedCost=>QuarryBalance.SpeedCost(SpeedLevel);
        public float MovementMultiplier=>.8f+SpeedLevel*.08f;
        public bool TryUpgradeSpeed()
        {
            if(progress==null||SpeedLevel>=5||Cash<SpeedCost)return false;
            var next=Snapshot;next.coins-=SpeedCost;next.speedLevel++;if(!Commit(next))return false;Bulldozer.Services.QuarryFunnel.Send("upgrade_speed",SpeedLevel);Bulldozer.Services.QuarryFunnel.Once("09_first_upgrade");return true;
        }
        public int CapacityLevel=>progress?.Current.capacityLevel??0;
        public bool CartUnlocked=>progress?.Current.wheelbarrowUnlocked??false;
        public int CartLevel=>progress?.Current.cartLevel??0;
        public int CartCost=>QuarryBalance.CartCost(CartLevel);
        public int CartCapacity=>QuarryBalance.CartCapacity(CartLevel);
        public bool TryUpgradeCart()
        {
            if(progress==null||!CartUnlocked||CartLevel>=QuarryBalance.CartMaxLevel||Cash<CartCost)return false;
            var next=Snapshot;next.coins-=CartCost;next.cartLevel++;if(!Commit(next))return false;Bulldozer.Services.QuarryFunnel.Send("upgrade_cart",CartLevel);return true;
        }
        public int Damage=>QuarryBalance.PickaxeDamage(DamageLevel);
        public int NextDamage=>QuarryBalance.PickaxeDamage(DamageLevel+1);
        public int DamageCost=>QuarryBalance.DamageCost(DamageLevel);
        public int CapacityCost=>QuarryBalance.CapacityCost(CapacityLevel);
        public string SaveError=>progress?.Error;
        public string SavePath=>progress?.Path;
        public bool UsingWheelbarrow=>progress?.Current.usingWheelbarrow??false;
        public bool WheelbarrowUnlocked=>progress?.Current.wheelbarrowUnlocked??false;
        public int Capacity=>UsingWheelbarrow?CartCapacity:5+CapacityLevel;
        public bool IsFull=>CargoCount>=Capacity;
        public bool MiningBlockedByCapacity=>IsFull&&!(progress?.Current.firstRefineryDeposit??false);
        public bool PickaxeVisible=>pickaxe&&pickaxe.activeInHierarchy;
        void OnEnable(){if(Application.isPlaying && progress==null)Awake();}
        void Awake()
        {
            progress=new MiningProgressStore(MiningProgressStore.DefaultPath);
            EnsureSlots(Mathf.Max(20,progress.Current.cargo));
            ApplyCargoCount(progress.Current.cargo);
            if(!string.IsNullOrEmpty(SaveError))Debug.LogWarning(SaveError,this);
        }
        void EnsureSlots(int count)
        {
            if(cargoSlots==null||cargoSlots.Length==0)return;
            int old=cargoSlots.Length;
            if(old<count)
            {
                Array.Resize(ref cargoSlots,count);
                for(int i=old;i<count;i++)
                {
                    cargoSlots[i]=Instantiate(cargoSlots[0],cargoSlots[0].transform.parent);
                    cargoSlots[i].name="Cargo Slot "+(i+1);
                    cargoSlots[i].transform.localPosition=new Vector3((i%2-.5f)*.25f,(i/2)*.17f,0);
                }
            }
            slotPositions=new Vector3[cargoSlots.Length];
            for(int i=0;i<cargoSlots.Length;i++)if(cargoSlots[i]){cargoSlots[i].transform.localPosition=new Vector3((i%2-.5f)*.25f,(i/2)*.17f,0);slotPositions[i]=cargoSlots[i].transform.localPosition;}
        }
        public void SetPickaxeVisible(bool visible){if(pickaxe)pickaxe.SetActive(visible);if(!visible)GetComponentInParent<MinerController>()?.CancelMining();}
        public void SetCargoCount(int count)
        {
            count=Mathf.Clamp(count,0,Capacity);
            if(progress!=null&&!progress.TryCommit(count,Coins))return;
            ApplyCargoCount(count);
        }
        void ApplyCargoCount(int count)
        {
            StopAllCoroutines();cargoCount=count;
            if(cargoSlots==null)return;
            for(int i=0;i<cargoSlots.Length;i++)if(cargoSlots[i])
            {
                var slot=cargoSlots[i];slot.SetActive(i<count&&!UsingWheelbarrow);
                if(slotPositions!=null)slot.transform.localPosition=slotPositions[i];
                if(i<count&&progress!=null)
                {
                    int id=progress.Current.items[i];
                    var filter=slot.GetComponent<MeshFilter>();if(filter && rawCargoMesh && ingotCargoMesh)filter.sharedMesh=MeshForItem(id);
                    var renderer=slot.GetComponent<Renderer>();
                    if(resourceMaterials!=null&&resourceMaterials.Length==12){renderer.sharedMaterial=resourceMaterials[id];renderer.SetPropertyBlock(null);}
                    else {var block=new MaterialPropertyBlock();block.SetColor("_BaseColor",MiningResources.Color(id));renderer.SetPropertyBlock(block);}
                }
            }
        }
        public bool Commit(MiningSnapshot state)
        {
            state.cargo=state.items.Length;
            if(!progress.TryCommit(state))return false;
            ApplyCargoCount(state.cargo);return true;
        }
        public bool IsBlockDepleted(string id)=>!string.IsNullOrEmpty(id)&&progress!=null&&Array.IndexOf(progress.Current.depletedBlocks,id)>=0;
        public int SavedRockDamage(string id)=>progress?.Current.damagedBlocks.FirstOrDefault(d=>d.id==id)?.damage??0;
        public bool SaveRockDamage(string id,int damage)
        {
            if(progress==null||string.IsNullOrEmpty(id)||damage<=0||IsBlockDepleted(id))return false;
            var next=Snapshot;
            next.damagedBlocks=next.damagedBlocks.Where(d=>d.id!=id).Append(new RockDamageState{id=id,damage=damage}).ToArray();
            return progress.TryCommit(next);
        }
        // Timer-only saves must not cancel cargo-flight animations or rebuild the inventory UI.
        public bool SaveRefiningProgress(float seconds)
        {
            if(progress==null)return false;
            // Called every few seconds and on pause: copy the save only when the value really changes.
            float value=progress.Current.refineryInput.Length>0?seconds:0;
            if(Mathf.Abs(value-progress.Current.refiningSeconds)<.001f)return true;
            var next=Snapshot;next.refiningSeconds=value;
            return progress.TryCommit(next);
        }
        // Star-clock save; timer-only like SaveRefiningProgress.
        public bool SaveShiftSeconds(float add)
        {
            if(progress==null||add<=0)return false;
            var next=Snapshot;next.shiftSeconds=Mathf.Min(next.shiftSeconds+add,1e6f);
            return progress.TryCommit(next);
        }
        public bool TryBreakIntoDrops(int item,string blockId,Vector3 center,bool tough=false)
        {
            if(UsingWheelbarrow||MiningBlockedByCapacity||progress==null||string.IsNullOrEmpty(blockId)||IsBlockDepleted(blockId)||item<0||item>=6)return false;
            var next=Snapshot;if(next.groundDrops.Length+3>OreDropSystem.PoolSize)return false;
            int n=next.groundDrops.Length;Array.Resize(ref next.groundDrops,n+3);
            for(int i=0;i<3;i++)next.groundDrops[n+i]=new GroundOreState{id=blockId+"/"+i,item=item,position=new Vector3(center.x+(i-1)*.30f,.13f,center.z+(i==1?.20f:-.20f))};
            next.depletedBlocks=next.depletedBlocks.Append(blockId).ToArray();
            next.damagedBlocks=next.damagedBlocks.Where(d=>d.id!=blockId).ToArray();
            OptionalTaskRules.Rock(next,item,tough);
            if(tough)QuarryProgressionRules.Add(next,QuarryContract.ToughRocks,1);
            if(!Commit(next))return false;
            if(drops)drops.Sync(next.groundDrops,center+Vector3.up*.6f,true);return true;
        }
        public bool TryCollectDrop(string id,Vector3 origin)
        {
            if(IsFull||progress==null)return false;var next=Snapshot;int index=Array.FindIndex(next.groundDrops,d=>d.id==id);if(index<0)return false;
            next.items=next.items.Append(next.groundDrops[index].item).ToArray();next.groundDrops=next.groundDrops.Where((_,i)=>i!=index).ToArray();
            if(UsingWheelbarrow)QuarryProgressionRules.Add(next,QuarryContract.CartPickup,1);
            if(!Commit(next))return false;
            if(drops)drops.Sync(next.groundDrops,Vector3.zero,false);
            Bulldozer.UI.QuarryAudio.Play(Bulldozer.UI.QuarryAudio.Cue.Pickup,origin);
            Bulldozer.Services.QuarryFunnel.Once("04_first_pickup");if(!UsingWheelbarrow&&cargoSlots[cargoCount-1])StartCoroutine(FlyToRack(cargoCount-1,origin));return true;
        }
        public bool TryCollect(Vector3 origin)=>TryCollect(0,origin,null);
        public bool TryCollect(int item,Vector3 origin,string blockId=null)
        {
            if(IsFull||progress==null||!MiningResources.Valid(item)||IsBlockDepleted(blockId))return false;
            var next=Snapshot;next.items=next.items.Append(item).ToArray();
            if(!string.IsNullOrEmpty(blockId))next.depletedBlocks=next.depletedBlocks.Append(blockId).ToArray();
            if(!Commit(next))return false;
            Bulldozer.Services.QuarryFunnel.Once("04_first_pickup");if(!UsingWheelbarrow&&cargoSlots[cargoCount-1])StartCoroutine(FlyToRack(cargoCount-1,origin));return true;
        }
        public bool TryUpgrade(bool capacity)
        {
            int level=capacity?CapacityLevel:DamageLevel,cost=capacity?CapacityCost:DamageCost;
            if(level>=(capacity?15:10)||Coins<cost)return false;
            var next=Snapshot;next.coins-=cost;if(capacity)next.capacityLevel++;else next.damageLevel++;
            if(!Commit(next))return false;Bulldozer.Services.QuarryFunnel.Send(capacity?"upgrade_rack":"upgrade_pickaxe",capacity?CapacityLevel:DamageLevel);Bulldozer.Services.QuarryFunnel.Once("09_first_upgrade");return true;
        }
        public bool TryDeposit(int coinsPerItem,out int earned)
        {
            earned=0;if(cargoCount<=0||coinsPerItem<=0||progress==null)return false;
            long payment=(long)cargoCount*coinsPerItem;if(payment>int.MaxValue-Coins)return false;
            var next=Snapshot;next.items=new int[0];next.coins+=(int)payment;
            if(!Commit(next))return false;earned=(int)payment;return true;
        }
        IEnumerator FlyToRack(int slot,Vector3 origin)
        {
            var item=cargoSlots[slot].transform;
            for(float t=0;t<1;t+=Time.deltaTime/.4f)
            {
                Vector3 destination=item.parent.TransformPoint(slotPositions[slot]);
                item.position=Vector3.Lerp(origin,destination,Mathf.SmoothStep(0,1,t))+Vector3.up*Mathf.Sin(t*Mathf.PI)*.4f;yield return null;
            }
            if(item)item.localPosition=slotPositions[slot];
        }
    }
}







