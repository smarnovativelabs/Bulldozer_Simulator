using System;
using System.Linq;

namespace Bulldozer.Player.Persistence
{
    // Pure transaction rules shared by gameplay and regression checks.
    public static class ExcavationRules
    {
        public static int Bonus(int roundIndex)=>50+Math.Min(roundIndex,10)*10;
        public static bool CargoSettled(MiningSnapshot s)=>s.items.Length==0&&s.backpackItems.Length==0&&s.barrowItems.Length==0&&s.groundDrops.Length==0&&s.refineryInput.Length==0&&s.refineryOutput.Length==0&&s.loadingQueue.Length==0&&s.truckItems.Length==0;
        public static bool Cleared(MiningSnapshot s,string[] ids)=>ids!=null&&ids.Length>0&&ids.All(id=>Array.IndexOf(s.depletedBlocks,id)>=0)&&CargoSettled(s);
        // 1 star for finishing, 2 under par time, 3 under gold time. The bonus grows with the stars.
        public static int Stars(float seconds,int rocks)=>seconds<=QuarryBalance.ShiftGoldSeconds(rocks)?3:seconds<=QuarryBalance.ShiftTargetSeconds(rocks)?2:1;
        public static int Bonus(int roundIndex,int stars){int b=Bonus(roundIndex);return stars>=3?b*2:stars==2?b*3/2:b;}
        // Older callers (editor checks) use the saved clock.
        public static bool TryComplete(MiningSnapshot s,string[] ids,out MiningSnapshot next)=>TryComplete(s,ids,s.shiftSeconds,out next);
        public static bool TryComplete(MiningSnapshot s,string[] ids,float seconds,out MiningSnapshot next)
        {
            seconds=Math.Max(0,seconds);int stars=Stars(seconds,ids==null?0:ids.Length),bonus=Bonus(s.roundIndex,stars);
            next=null;if(s.roundBonusClaimed||!Cleared(s,ids)||s.coins>int.MaxValue-bonus)return false;
            next=s.Copy();next.coins+=bonus;next.roundBonusClaimed=true;
            next.shiftSeconds=Math.Min(seconds,1e6f);next.lastStars=stars;next.starsTotal=s.starsTotal>int.MaxValue-3?int.MaxValue:s.starsTotal+stars;
            QuarryProgressionRules.Complete(next);return true;
        }
        public static bool TryAdvance(MiningSnapshot s,string[] ids,out MiningSnapshot next)
        {
            next=null;if(!s.roundBonusClaimed||!Cleared(s,ids)||s.roundIndex==int.MaxValue)return false;
            next=s.Copy();next.roundIndex++;next.roundBonusClaimed=false;next.shiftSeconds=0;next.depletedBlocks=Array.Empty<string>();next.refiningSeconds=0;
            next.damagedBlocks=Array.Empty<RockDamageState>();
            QuarryProgressionRules.ResetContract(next);
            // A new excavation starts on foot. Both inventories are already empty.
            next.usingWheelbarrow=false;next.barrowPosition=UnityEngine.Vector3.zero;OptionalTaskRules.Reset(next);return true;
        }
        // Every shift mixes in a few tough rocks so a pickaxe upgrade always has a visible use.
        // Round 0 hardens some starter rocks (never the 2-HP tutorial ones); later rounds pick ~1 in 5.
        public static bool Tough(int roundIndex,string id,int starterHealth)
        {
            if(string.IsNullOrEmpty(id))return false;
            uint hash=2166136261;unchecked{foreach(char c in id)hash=(hash^c)*16777619;hash^=(uint)(roundIndex+7)*2246822519;hash^=hash>>13;}
            return roundIndex==0?starterHealth>=6&&hash%2==0:hash%5==0;
        }
        public static int ToughHealth(int roundIndex)=>8+2*Math.Min(Math.Max(roundIndex,0),8);
        public static int Health(int original,int roundIndex,string id,bool easy)
        {
            if(roundIndex==0)return original;
            uint hash=2166136261;unchecked{foreach(char c in id)hash=(hash^c)*16777619;hash^=(uint)roundIndex*2654435761;}
            int seam=QuarryBalance.Profile(roundIndex)==3?2:0;
            return easy?2+(int)(hash%2):Math.Min(16,Math.Max(4,original)+(int)(hash%3)-1+Math.Min(roundIndex/3,4)+seam);
        }
    }
}
