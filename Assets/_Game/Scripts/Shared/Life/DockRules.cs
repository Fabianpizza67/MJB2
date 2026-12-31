using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>How much of one thing the dealer at the docks begins with, and the least and the most he wants to have. Rounds count by the box.</summary>
    [Serializable]
    public sealed class DockGood
    {
        public string item;
        public int start = 6;
        public int least = 1;
        public int most = 20;
    }

    /// <summary>What the dealer at the docks has in stock and what he gets for somebody who asks: the "docks" block of life.config.json. His prices are elsewhere.</summary>
    [Serializable]
    public sealed class DockRules
    {
        [Rule(5d, 10080d, "Dealer at the docks: minutes between new goods")] public float restock_minutes = 60f;
        [Rule(1d, 100d, "Dealer at the docks: percent of what is missing that comes in at once")] public float restock_percent = 34f;
        [Rule(0.1d, 30d, "Dealer at the docks: he wants to have enough for this many days")] public float stock_days = 2f;
        [Rule(0.25d, 90d, "Dealer at the docks: days until he forgets what sold well")] public float memory_days = 5f;

        [Rule(0d, 1000d, "Dealer at the docks: percent on top of the price for getting something he does not have")] public float request_fee_percent = 60f;
        [Rule(1d, 10080d, "Dealer at the docks: minutes until something that was asked for is there")] public float request_minutes = 60f;
        [Rule(0d, 50d, "Dealer at the docks: percent that it can be earlier or later")] public float request_spread_percent = 15f;
        [Rule(0d, 20d, "Dealer at the docks: things that one person can have on the way")] public int requests_per_person = 2;

        public DockGood[] goods =
        {
            new DockGood { item = "knife", start = 5, least = 2, most = 15 }, new DockGood { item = "lockdrill", start = 2, least = 1, most = 8 },
            new DockGood { item = "rope", start = 6, least = 2, most = 20 }, new DockGood { item = "gloves", start = 8, least = 3, most = 25 },
            new DockGood { item = "dock_pistol", start = 3, least = 1, most = 8 }, new DockGood { item = "shotgun", start = 2, least = 1, most = 6 },
            new DockGood { item = "rifle", start = 1, least = 0, most = 4 }, new DockGood { item = "carbine", start = 0, least = 0, most = 3 },
            new DockGood { item = "ammo", start = 10, least = 4, most = 40 }, new DockGood { item = "shells", start = 8, least = 3, most = 30 },
            new DockGood { item = "rifle_rounds", start = 6, least = 2, most = 30 }, new DockGood { item = "grow_tent", start = 3, least = 1, most = 10 },
            new DockGood { item = "lab_table", start = 2, least = 1, most = 8 }
        };

        /// <summary>For everything that is not in the list, such as seeds.</summary>
        public DockGood others = new DockGood { item = string.Empty, start = 8, least = 3, most = 30 };

        public void Limit()
        {
            RuleFields.Limit(this);
            goods = goods ?? new DockGood[0];
            others = others ?? new DockGood();
            Limit(others);
            for (int i = 0; i < goods.Length; i++)
            {
                Limit(goods[i]);
            }
        }

        private static void Limit(DockGood good)
        {
            good.most = Mathf.Clamp(good.most, 0, 10000);
            good.least = Mathf.Clamp(good.least, 0, good.most);
            good.start = Mathf.Clamp(good.start, good.least, good.most);
        }

        public DockGood Of(string item)
        {
            for (int i = 0; i < goods.Length; i++)
            {
                if (goods[i].item == item)
                {
                    return goods[i];
                }
            }
            return others;
        }
    }
}
