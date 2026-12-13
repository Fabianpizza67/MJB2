using System.Collections.Generic;

namespace CityGame.Shop
{
    /// <summary>A shelf slot an NPC could buy from (input for <see cref="ShopRules.PickNpcGoods"/>).</summary>
    public struct ShelfOffer
    {
        public int slot;
        public int count;
        public int priceCents;

        public ShelfOffer(int slot, int count, int priceCents)
        {
            this.slot = slot;
            this.count = count;
            this.priceCents = priceCents;
        }
    }

    /// <summary>Pure shop rules and numbers, kept free of Unity state so the self-tests can check them directly.</summary>
    public static class ShopRules
    {
        public const int SlotCapacity = 10;
        public const int BoxSize = 12;
        public const int MaxVisiblePerSlot = 6;
        public const int MaxBasketItems = 20;
        public const int MinPriceCents = 1;
        public const int MaxPriceCents = 100000;
        public const long NpcBudgetCents = 1500;
        public const int NpcMinItems = 1;
        public const int NpcMaxItems = 4;
        public const float AbandonSeconds = 10f;

        /// <summary>Customer ids at or above this belong to NPCs (players use their client id).</summary>
        public const ulong NpcIdBase = 1UL << 48;

        public static bool IsNpc(ulong customerId)
        {
            return customerId >= NpcIdBase && customerId != ShopController.NoClient;
        }

        public static ulong NpcCustomerId(ulong networkObjectId)
        {
            return NpcIdBase + networkObjectId;
        }

        /// <summary>How many item meshes to show for a stock count: 1 for 1 item, 6 for a full slot of 10.</summary>
        public static int VisibleCount(int stock)
        {
            if (stock <= 0)
            {
                return 0;
            }
            int visible = (stock * MaxVisiblePerSlot + SlotCapacity - 1) / SlotCapacity;
            return visible > MaxVisiblePerSlot ? MaxVisiblePerSlot : visible;
        }

        /// <summary>A slot accepts a good when it is free or already holds that good, and has room (baskets count too).</summary>
        public static bool CanStock(byte slotItem, int count, int reserved, byte item)
        {
            bool sameOrFree = slotItem == ItemCatalog.None || slotItem == item || count + reserved == 0;
            return item != ItemCatalog.None && sameOrFree && count + reserved < SlotCapacity;
        }

        /// <summary>New average price paid per item after adding one item bought for addedCost (rounded to whole cents).</summary>
        public static int AverageCost(int averageCost, int count, int addedCost)
        {
            if (count <= 0)
            {
                return addedCost;
            }
            long total = (long)averageCost * count + addedCost;
            long divisor = count + 1;
            return (int)((total + divisor / 2) / divisor);
        }

        public static long BoxCost(int importCostCents)
        {
            return (long)importCostCents * BoxSize;
        }

        public static bool IsValidPrice(long cents)
        {
            return cents >= MinPriceCents && cents <= MaxPriceCents;
        }

        public static long Total(IReadOnlyList<int> prices)
        {
            long total = 0;
            for (int i = 0; i < prices.Count; i++)
            {
                total += prices[i];
            }
            return total;
        }

        /// <summary>
        /// NPC shopping list: 1 to 4 random items that are in stock and together cost at most the budget.
        /// The same slot can be picked again while it still has stock. Returns the chosen slot indexes.
        /// </summary>
        public static List<int> PickNpcGoods(IReadOnlyList<ShelfOffer> offers, long budgetCents, System.Random random)
        {
            List<int> picks = new List<int>();
            int[] left = new int[offers.Count];
            for (int i = 0; i < offers.Count; i++)
            {
                left[i] = offers[i].count;
            }

            int wanted = random.Next(NpcMinItems, NpcMaxItems + 1);
            long remaining = budgetCents;
            List<int> candidates = new List<int>();
            for (int n = 0; n < wanted; n++)
            {
                candidates.Clear();
                for (int i = 0; i < offers.Count; i++)
                {
                    if (left[i] > 0 && offers[i].priceCents > 0 && offers[i].priceCents <= remaining)
                    {
                        candidates.Add(i);
                    }
                }
                if (candidates.Count == 0)
                {
                    break;
                }
                int chosen = candidates[random.Next(candidates.Count)];
                left[chosen]--;
                remaining -= offers[chosen].priceCents;
                picks.Add(offers[chosen].slot);
            }
            return picks;
        }
    }
}
