using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>How much the people of the town spend in a day: in one shop, at one owner, and where nobody of the company is.</summary>
    public sealed partial class CompanyWorld
    {
        // ---------------------------------------------------------------- the numbers that the town can change

        public const string TownEuros = "town_spend_euros";
        public const string ShopEuros = "town_spend_shop_euros";
        public const string KnownEuros = "town_spend_known_shop_euros";
        public const string OwnerEuros = "town_spend_owner_euros";
        public const string OfflinePercent = "offline_customers_percent";

        private void AddTownRules()
        {
            life.TownRules.Add(TownEuros, "The most that all town people together spend in player shops on a day, in euros", 0d, 1000000d, () => Rules.npc_city_cents_per_day / 100d);
            life.TownRules.Add(ShopEuros, "The most of that in one new shop", 0d, 1000000d, () => Rules.npc_shop_cents_per_day / 100d);
            life.TownRules.Add(KnownEuros, "The most of that in a shop that people know (after a week with customers)", 0d, 1000000d, () => Rules.npc_shop_known_cents_per_day / 100d);
            life.TownRules.Add(OwnerEuros, "The most of that in all companies of one owner together", 0d, 1000000d, () => Rules.npc_owner_cents_per_day / 100d);
            life.TownRules.Add(OfflinePercent, "Customers in percent of normal while the owner and all staff are offline", 0d, 100d, () => Rules.offline_customers_percent);
            life.TownRules.Add(WorkersAllowed, "Companies can hire town workers: 1 yes, 0 no", 0d, 1d, () => 1d);
            life.TownRules.Add(WorkerEuros, "What a full day of town workers costs at least, in euros", 0d, 100000d, () => Rules.workers.day_cents / 100d);
        }

        private long CityBudget => (long)Math.Round(life.TownRules.Get(TownEuros) * 100d);

        /// <summary>What town people spend in this shop on a day at most. It grows with the days on which they bought something there.</summary>
        public long ShopBudget(Company c)
        {
            long first = (long)Math.Round(life.TownRules.Get(ShopEuros) * 100d);
            long known = Math.Max(first, (long)Math.Round(life.TownRules.Get(KnownEuros) * 100d));
            int need = Rules.npc_known_after_days;
            return need <= 0 ? known : first + (long)((known - first) * Math.Min(1d, KnownDays(c) / (double)need));
        }

        /// <summary>The days before today with customers from the town.</summary>
        public int KnownDays(Company c)
        {
            string today = Today;
            if (c.knownOn != today)
            {
                c.knownOn = today;
                c.knownDays = 0;
                foreach (CompanyDay d in days.Values)
                {
                    c.knownDays += d.company == c.id && d.npc > 0 && string.CompareOrdinal(d.day, today) < 0 ? 1 : 0;
                }
            }
            return c.knownDays;
        }

        private long OwnerBudget => (long)Math.Round(life.TownRules.Get(OwnerEuros) * 100d);

        // ---------------------------------------------------------------- limits per owner, and while nobody is here

        private readonly Dictionary<long, long> ownerSpent = new Dictionary<long, long>();
        private readonly Dictionary<long, long> aloneSpent = new Dictionary<long, long>();
        private string spentDay = string.Empty;

        /// <summary>
        /// What town people spent today per owner. Also companies that were stopped today count, so stopping one and starting a new one does not begin the
        /// day again; after a restart of the server only the companies that still exist are known.
        /// </summary>
        private Dictionary<long, long> OwnersToday()
        {
            string today = Today;
            if (spentDay != today)
            {
                spentDay = today;
                ownerSpent.Clear();
                aloneSpent.Clear();
                foreach (CompanyDay d in days.Values)
                {
                    Company c = d.day == today && d.npc > 0 ? Find(d.company) : null;
                    if (c != null)
                    {
                        ownerSpent[c.owner] = (ownerSpent.TryGetValue(c.owner, out long before) ? before : 0) + d.npc;
                        // What came while nobody was there is not written down apart: after a restart all of it counts, never less.
                        aloneSpent[c.id] = d.npc;
                    }
                }
            }
            return ownerSpent;
        }

        private long OwnerLeft(Company c)
        {
            long left = OwnerBudget - (OwnersToday().TryGetValue(c.owner, out long spent) ? spent : 0);
            for (int i = 0; i < visits.Count; i++)
            {
                left -= visits[i].company.owner == c.owner ? visits[i].basket.Total : 0;
            }
            return left - Promised(null, c.owner);
        }

        private void TownSpends(Company c, long cents)
        {
            Dictionary<long, long> owners = OwnersToday();
            owners[c.owner] = (owners.TryGetValue(c.owner, out long spent) ? spent : 0) + cents;
        }

        /// <summary>While nobody of the company is here also the most of a day is only that small part.</summary>
        private long AloneLeft(Company c)
        {
            OwnersToday();
            return (long)(ShopBudget(c) * life.TownRules.Get(OfflinePercent) / 100d) - (aloneSpent.TryGetValue(c.id, out long spent) ? spent : 0);
        }

        /// <summary>1, 2 or 3.</summary>
        private static int StarsOf(string item)
        {
            ItemDef def = Items.Find(item);
            return def != null ? def.star : 1;
        }

        private static string WithoutStars(string item)
        {
            ItemDef def = Items.Find(item);
            return def != null ? def.plain : item;
        }

        private float StarPull(string item)
        {
            return 1f + Rules.npc_star_percent / 100f * (StarsOf(item) - 1);
        }
    }
}
