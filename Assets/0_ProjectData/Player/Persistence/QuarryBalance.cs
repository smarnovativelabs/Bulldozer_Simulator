using System;
using System.Collections.Generic;

namespace Bulldozer.Player.Persistence
{
    public static class QuarryBalance
    {
        static readonly int[] pickaxe={10,70,180,350,650,1100,1800,2800,4200,6000};
        static readonly int[] rack={15,45,90,150,240,360,520,750,1050,1450,1950,2600,3400,4400,5600};
        static readonly int[] speed={20,75,180,360,650};
        // Shift star times. Par is 120 s plus 7 s a rock (2 stars); gold is 65% of par (3 stars).
        // Editor bot (straight paths, no cart, buys upgrades): shift 1, 12 rocks = 113 s; shift 2, 24 rocks = 150 s.
        // Gold sits ~1.2x that, par ~1.9x, so a fast player earns 3 stars and a relaxed one 2. Retune after device playtests.
        public static int ShiftTargetSeconds(int rocks)=>120+7*Math.Max(rocks,1);
        public static int ShiftGoldSeconds(int rocks)=>(int)Math.Round(ShiftTargetSeconds(rocks)*.65);
        public static int DamageCost(int level)=>pickaxe[Math.Min(Math.Max(level,0),pickaxe.Length-1)];
        // Front-loaded pickaxe: the first upgrades double the damage, then +50%, then +1 per level.
        // A 16 HP late-shift rock takes 16 -> 8 -> 4 -> 3 swings over the first three upgrades.
        static readonly int[] damage={1,2,4,6,7,8,9,10,11,12,13};
        public static int PickaxeDamage(int level)=>damage[Math.Min(Math.Max(level,0),damage.Length-1)];
        // Truck orders only grow (never drop from 5 back to 2) and settle at 5 blocks.
        static readonly int[] orders={2,2,3,3,3,4,4,4,5};
        public static int OrderSize(int trucksCompleted)=>orders[Math.Min(Math.Max(trucksCompleted,0),orders.Length-1)];
        public static int CapacityCost(int level)=>rack[Math.Min(Math.Max(level,0),rack.Length-1)];
        public static int SpeedCost(int level)=>speed[Math.Min(Math.Max(level,0),speed.Length-1)];
        // Cart (wheelbarrow) capacity after it is bought: 12 ore, +2 per level, 22 at max.
        static readonly int[] cart={90,160,260,400,600};
        public const int CartMaxLevel=5;
        public static int CartCost(int level)=>cart[Math.Min(Math.Max(level,0),cart.Length-1)];
        public static int CartCapacity(int level)=>12+2*Math.Min(Math.Max(level,0),CartMaxLevel);
        public static int Profile(int round)=>round==0?0:1+(round-1)%3;
        public static int PremiumOre(int round)=>(round/3)%6;
        public static float ProcessingMultiplier(int round)=>Profile(round)==2?.8f:1f;
        public static string Shift(int round)
        {
            switch(Profile(round))
            {
                case 1:return "RICH VEINS: "+MiningResources.Names[PremiumOre(round)]+" +25%";
                case 2:return "QUICK SHIFT: refining 25% faster";
                case 3:return "TOUGH SEAM: delivery value +20%";
                default:return "FIRST SHIFT: earn your first pickaxe upgrade";
            }
        }
        // Round the premium once per delivery, so mixed cargo has consistent payouts.
        public static int DeliveryValue(IEnumerable<int> items,int round)
        {
            long hundredths=0;
            foreach(int item in items)
            {
                int rate=Profile(round)==3?120:Profile(round)==1&&item%6==PremiumOre(round)?125:100;
                hundredths+=(long)MiningResources.Prices[item%6]*rate;
            }
            return (int)Math.Min(int.MaxValue,(hundredths+50)/100);
        }
    }
}
