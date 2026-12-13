using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Shop.EditorTools
{
    /// <summary>Edit-mode checks of the shop's pure rules: totals, stocking, NPC budget and the out-of-sight test.</summary>
    public static class SelfTestsShopRules
    {
        public static void Run()
        {
            SelfTests.Check(ShopRules.Total(new List<int> { 129, 129, 229 }) == 487, "basket total adds item prices");
            SelfTests.Check(ShopRules.Total(new List<int>()) == 0, "empty basket total is 0");
            SelfTests.Check(ShopRules.BoxCost(70) == 840, "a box of 12 at 0,70 costs 8,40");

            SelfTests.Check(ShopRules.VisibleCount(0) == 0 && ShopRules.VisibleCount(1) == 1 && ShopRules.VisibleCount(5) == 3
                            && ShopRules.VisibleCount(10) == 6, "visible meshes scale with stock, max 6");
            SelfTests.Check(ShopRules.CanStock(ItemCatalog.None, 0, 0, 2), "a free slot takes any good");
            SelfTests.Check(ShopRules.CanStock(2, 4, 0, 2) && !ShopRules.CanStock(2, 4, 0, 3), "a used slot only takes its own good");
            SelfTests.Check(!ShopRules.CanStock(2, 7, 3, 2), "reserved basket items count towards the capacity of 10");
            SelfTests.Check(ShopRules.AverageCost(70, 0, 80) == 80 && ShopRules.AverageCost(70, 1, 80) == 75
                            && ShopRules.AverageCost(70, 2, 71) == 70, "average paid per item rounds to whole cents");
            SelfTests.Check(ShopRules.IsValidPrice(1) && ShopRules.IsValidPrice(100000) && !ShopRules.IsValidPrice(0)
                            && !ShopRules.IsValidPrice(100001), "price range 0,01 - 1000,00");

            CheckNpcBudget();
            CheckSight();
        }

        private static void CheckNpcBudget()
        {
            List<ShelfOffer> offers = new List<ShelfOffer>
            {
                new ShelfOffer(0, 10, 229), new ShelfOffer(1, 2, 129), new ShelfOffer(2, 10, 79),
                new ShelfOffer(3, 1, 1499), new ShelfOffer(4, 5, 2000), new ShelfOffer(5, 3, 599)
            };
            bool withinBudget = true;
            bool countOk = true;
            bool stockOk = true;
            bool neverTooExpensive = true;
            for (int seed = 0; seed < 500; seed++)
            {
                List<int> picks = ShopRules.PickNpcGoods(offers, ShopRules.NpcBudgetCents, new System.Random(seed));
                long total = 0;
                int[] taken = new int[6];
                for (int i = 0; i < picks.Count; i++)
                {
                    ShelfOffer offer = offers[picks[i]];
                    total += offer.priceCents;
                    taken[picks[i]]++;
                    neverTooExpensive &= offer.priceCents <= ShopRules.NpcBudgetCents;
                }
                for (int i = 0; i < taken.Length; i++)
                {
                    stockOk &= taken[i] <= offers[i].count;
                }
                withinBudget &= total <= ShopRules.NpcBudgetCents;
                countOk &= picks.Count >= 1 && picks.Count <= ShopRules.NpcMaxItems;
            }
            SelfTests.Check(withinBudget, "NPC shopping never exceeds the 15,00 budget (500 random lists)");
            SelfTests.Check(countOk, "NPC takes 1 to 4 items when something affordable is in stock");
            SelfTests.Check(stockOk, "NPC never takes more than a slot has");
            SelfTests.Check(neverTooExpensive, "NPC never picks an item above its budget");

            List<ShelfOffer> nothingAffordable = new List<ShelfOffer> { new ShelfOffer(0, 5, 1501) };
            SelfTests.Check(ShopRules.PickNpcGoods(nothingAffordable, ShopRules.NpcBudgetCents, new System.Random(1)).Count == 0,
                "NPC buys nothing when everything is above budget");
            SelfTests.Check(ShopRules.PickNpcGoods(new List<ShelfOffer>(), ShopRules.NpcBudgetCents, new System.Random(1)).Count == 0,
                "NPC buys nothing from empty shelves");
        }

        private static void CheckSight()
        {
            Vector3 eye = new Vector3(0f, 1.65f, 0f);
            Quaternion forward = Quaternion.identity;
            Bounds ahead = new Bounds(new Vector3(0f, 1f, 20f), new Vector3(1f, 2f, 1f));
            Bounds behind = new Bounds(new Vector3(0f, 1f, -20f), new Vector3(1f, 2f, 1f));
            Vector3 side = Quaternion.Euler(0f, 60f, 0f) * Vector3.forward * 20f;
            Bounds wideSide = new Bounds(new Vector3(side.x, 1f, side.z), new Vector3(0.2f, 2f, 0.2f));
            Bounds farAhead = new Bounds(new Vector3(0f, 1f, 400f), new Vector3(1f, 2f, 1f));

            SelfTests.Check(PlayerSight.Sees(eye, forward, 70f, 16f / 9f, 300f, 0f, ahead), "frustum: a body straight ahead is seen");
            SelfTests.Check(!PlayerSight.Sees(eye, forward, 70f, 16f / 9f, 300f, 10f, behind), "frustum: a body behind is not seen");
            SelfTests.Check(!PlayerSight.Sees(eye, forward, 70f, 16f / 9f, 300f, 0f, wideSide)
                            && PlayerSight.Sees(eye, forward, 70f, 32f / 9f, 300f, 0f, wideSide),
                "frustum is aspect-aware: 60 degrees to the side is hidden on 16:9 (51) but seen on 32:9 (68)");
            SelfTests.Check(PlayerSight.Sees(eye, forward, 70f, 16f / 9f, 300f, 15f, wideSide), "the margin widens the view");
            SelfTests.Check(!PlayerSight.Sees(eye, forward, 70f, 16f / 9f, 300f, 10f, farAhead), "beyond the far plane counts as hidden");
        }
    }
}
