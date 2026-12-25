using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>A town person who walks through a shop where players are near. Its basket is set apart like that of a player.</summary>
    public sealed class ShopVisit
    {
        public int id;
        public Company company;
        public Fitting shelf;
        public Fitting register;
        public int seed;
        public Basket basket;
        public double paysAt;
    }

    /// <summary>
    /// Town people who buy in player shops. All of them together have a budget per day, spread over the hours; open shops share it with the supermarket by
    /// how good their prices and choice are, and one shop never gets more than its own limit. Near players they are seen walking in; elsewhere the same
    /// purchase happens at once. Both go through the same code, only take what is on the shelf, and are written in the books.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const float StepSeconds = 30f;
        private const float SeenFrom = 45f;

        /// <summary>The most a shop keeps in wishes when nothing suits: about one good basket.</summary>
        private const double MostAppetite = 3000d;
        private const int MostVisits = 3;

        /// <summary>How busy the hours of the day are.</summary>
        private static readonly float[] Busy = { 0f, 0f, 0f, 0f, 0f, 0f, 0.2f, 0.6f, 1f, 1.5f, 2f, 2.2f, 2.4f, 2f, 1.8f, 1.8f, 2.2f, 2.4f, 1.6f, 1f, 0.7f, 0.4f, 0.2f, 0f };

        private readonly List<ShopVisit> visits = new List<ShopVisit>();
        private readonly List<Company> open = new List<Company>();
        private readonly List<float> pulls = new List<float>();
        private readonly List<bool> manned = new List<bool>();
        private float demandIn = StepSeconds;
        private int nextVisit = 1;

        /// <summary>Somebody walks into a shop (true), or turns around because it closed (false).</summary>
        public event Action<ShopVisit, bool> VisitChanged;

        /// <summary>Players are near a shop. Replaceable for the self-tests.</summary>
        public Func<IslandBuilding, bool> Watched;

        public IReadOnlyList<ShopVisit> Visits => visits;

        private bool PlayersNear(IslandBuilding b)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                Vector3? at = life.Where(life.Players[i].client);
                if (at.HasValue && (at.Value - b.Origin).sqrMagnitude < SeenFrom * SeenFrom)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- the numbers that the town can change

        public const string TownEuros = "town_spend_euros";
        public const string ShopEuros = "town_spend_shop_euros";
        public const string OwnerEuros = "town_spend_owner_euros";
        public const string OfflinePercent = "offline_customers_percent";

        private void AddTownRules()
        {
            life.TownRules.Add(TownEuros, "The most that all town people together spend in player shops on a day, in euros", 0d, 1000000d, () => Rules.npc_city_cents_per_day / 100d);
            life.TownRules.Add(ShopEuros, "The most of that in one shop", 0d, 1000000d, () => Rules.npc_shop_cents_per_day / 100d);
            life.TownRules.Add(OwnerEuros, "The most of that in all companies of one owner together", 0d, 1000000d, () => Rules.npc_owner_cents_per_day / 100d);
            life.TownRules.Add(OfflinePercent, "Customers in percent of normal while the owner and all staff are offline", 0d, 100d, () => Rules.offline_customers_percent);
            life.TownRules.Add(WorkersAllowed, "Companies can hire town workers: 1 yes, 0 no", 0d, 1d, () => 1d);
            life.TownRules.Add(WorkerEuros, "What a full day of town workers costs at least, in euros", 0d, 100000d, () => Rules.workers.day_cents / 100d);
        }

        private long CityBudget => (long)Math.Round(life.TownRules.Get(TownEuros) * 100d);
        private long ShopBudget => (long)Math.Round(life.TownRules.Get(ShopEuros) * 100d);
        private long OwnerBudget => (long)Math.Round(life.TownRules.Get(OwnerEuros) * 100d);

        // ---------------------------------------------------------------- is somebody of the company here

        private sealed class Around
        {
            public double first;
            public double last;
        }

        /// <summary>Seconds that always count, so a server that hesitates for a moment does not forget how long people are here.</summary>
        private const double ShortGrace = 10d;

        /// <summary>Who is online, or was a moment ago. Only in memory: after a restart everybody is new.</summary>
        private readonly Dictionary<long, Around> around = new Dictionary<long, Around>();

        /// <summary>A lost connection does not cost customers: it counts as here for some minutes, but never longer than somebody really was here.</summary>
        private double GraceOf(Around a)
        {
            return Math.Max(ShortGrace, Math.Min(Rules.offline_after_minutes * 60d, a.last - a.first));
        }

        private void SeeWho()
        {
            double now = life.Clock();
            for (int i = 0; i < life.Players.Count; i++)
            {
                long who = life.Players[i].owner;
                if (!around.TryGetValue(who, out Around a))
                {
                    around.Add(who, a = new Around { first = now, last = now });
                }
                else if (now - a.last > GraceOf(a))
                {
                    a.first = now;
                }
                a.last = now;
            }
        }

        private bool IsAround(long account)
        {
            return life.Player(life.ClientOf(account)) != null || around.TryGetValue(account, out Around a) && life.Clock() - a.last <= GraceOf(a);
        }

        /// <summary>The owner or somebody who works here is online, or was until a moment ago.</summary>
        public bool Attended(Company c)
        {
            if (IsAround(c.owner))
            {
                return true;
            }
            for (int i = 0; i < c.staff.Count; i++)
            {
                if (c.staff[i].state == StaffState.Works && IsAround(c.staff[i].account))
                {
                    return true;
                }
            }
            return false;
        }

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
            return (long)(ShopBudget * life.TownRules.Get(OfflinePercent) / 100d) - (aloneSpent.TryGetValue(c.id, out long spent) ? spent : 0);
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

        private void DemandSecond()
        {
            SeeWho();
            for (int i = visits.Count - 1; i >= 0; i--)
            {
                if (life.Clock() >= visits[i].paysAt)
                {
                    ShopVisit v = visits[i];
                    visits.RemoveAt(i);
                    TownPays(v.company, v.basket);
                }
            }
            demandIn -= 1f;
            if (demandIn <= 0f)
            {
                demandIn = StepSeconds;
                DemandStep(StepSeconds);
            }
        }

        /// <summary>What all town people spent in player shops on a day.</summary>
        public long TownSpent(string day)
        {
            long sum = 0;
            foreach (CompanyDay d in days.Values)
            {
                sum += d.day == day ? d.npc : 0;
            }
            for (int i = 0; day == Today && i < visits.Count; i++)
            {
                sum += visits[i].basket.Total;
            }
            return day == Today ? sum + Promised(null, 0) : sum;
        }

        private long ShopLeft(Company c)
        {
            long left = ShopBudget - DayOf(c.id, Today).npc;
            for (int i = 0; i < visits.Count; i++)
            {
                left -= visits[i].company == c ? visits[i].basket.Total : 0;
            }
            return left - Promised(c, 0);
        }

        /// <summary>
        /// How much people like to go to a shop: 1 is as much as the supermarket. Low prices, choice and stars count; what is dearer than the town finds it worth
        /// counts for nothing.
        /// </summary>
        public float Pull(Company c)
        {
            float sum = 0f;
            Dictionary<string, float> seen = new Dictionary<string, float>();
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; f.kind == FittingKind.Shelf && f.placed && p < f.places.Length; p++)
                {
                    StockPlace s = f.places[p];
                    long market = s != null && s.Free > 0 && s.price > 0 ? MarketPrice(s.item) : 0;
                    if (market <= 0 || s.price > market)
                    {
                        continue;
                    }
                    // The same thing with other stars is not more choice: only the best offer of it counts.
                    float likes = (0.12f + (market - s.price) / (float)market) * StarPull(s.item);
                    string plain = WithoutStars(s.item);
                    float before = seen.TryGetValue(plain, out float had) ? had : 0f;
                    if (likes > before)
                    {
                        seen[plain] = likes;
                        sum += likes - before;
                    }
                }
            }
            return Mathf.Min(sum, 2f);
        }

        /// <summary>The wishes that belong to a piece of the day, shared by the shops that are open.</summary>
        public void DemandStep(float seconds)
        {
            float all = 0f;
            for (int i = 0; i < Busy.Length; i++)
            {
                all += Busy[i];
            }
            float busy = Busy[Mathf.Clamp(Mathf.FloorToInt(Hour()), 0, 23)] * Busy.Length / all;
            long city = CityBudget;
            double budget = city * (double)seconds / 86400d * busy;
            float alone = life.TownRules.Number(OfflinePercent) / 100f;
            open.Clear();
            pulls.Clear();
            manned.Clear();
            float sum = 1f;
            foreach (Company c in companies.Values)
            {
                float pull = IsOpen(c) ? Pull(c) : 0f;
                if (pull > 0f)
                {
                    open.Add(c);
                    // Who does not come because nobody is there goes to the supermarket, not to another shop.
                    bool here = Attended(c);
                    pulls.Add(here ? pull : pull * alone);
                    manned.Add(here);
                    sum += pull;
                }
            }
            if (open.Count == 0 || budget <= 0d)
            {
                return;
            }
            long cityLeft = city - TownSpent(Today);
            for (int i = 0; i < open.Count; i++)
            {
                Company c = open[i];
                c.appetite = Math.Min(MostAppetite, c.appetite + budget * pulls[i] / sum);
                long most = Math.Min(Math.Min((long)c.appetite, OwnerLeft(c)), Math.Min(manned[i] ? ShopLeft(c) : Math.Min(ShopLeft(c), AloneLeft(c)), cityLeft));
                Basket basket = most > 0 ? Wish(c, most) : null;
                if (basket == null)
                {
                    continue;
                }
                c.appetite -= basket.Total;
                cityLeft -= basket.Total;
                if (!manned[i])
                {
                    aloneSpent[c.id] = (aloneSpent.TryGetValue(c.id, out long spent) ? spent : 0) + basket.Total;
                }
                IslandBuilding b = ShopFloor.Of(c.premises.building);
                if (visits.Count >= MostVisits || !(Watched != null ? Watched(b) : PlayersNear(b)) || !Send(c, b, basket))
                {
                    TownPays(c, basket);
                }
            }
        }

        /// <summary>One to three things that fit in the budget and are not dearer than in the supermarket, set apart. Null when nothing suits.</summary>
        private Basket Wish(Company c, long most)
        {
            Basket basket = null;
            int wants = 1 + life.random.Next(3);
            for (int n = 0; n < wants; n++)
            {
                Fitting shelf = null;
                int place = 0;
                double best = 0d;
                for (int i = 0; i < c.fittings.Count; i++)
                {
                    Fitting f = c.fittings[i];
                    for (int p = 0; f.kind == FittingKind.Shelf && f.placed && p < f.places.Length; p++)
                    {
                        StockPlace s = f.places[p];
                        long market = s != null && s.Free > 0 && s.price > 0 && s.price <= most ? MarketPrice(s.item) : 0;
                        if (market == 0 || s.price > market)
                        {
                            continue;
                        }
                        double luck = life.random.NextDouble() * (0.2d + (market - s.price) / (double)market) * StarPull(s.item);
                        if (shelf == null || luck > best)
                        {
                            best = luck;
                            shelf = f;
                            place = p;
                        }
                    }
                }
                if (shelf == null)
                {
                    break;
                }
                StockPlace taken = shelf.places[place];
                basket = basket ?? new Basket { company = c };
                basket.lines.Add(new BasketLine { fitting = shelf, place = place, item = taken.item, amount = 1, price = taken.price });
                taken.reserved++;
                most -= taken.price;
            }
            return basket;
        }

        private bool Send(Company c, IslandBuilding b, Basket basket)
        {
            Fitting register = c.fittings.Find(f => f.kind == FittingKind.Register && f.placed);
            if (register == null)
            {
                return false;
            }
            ShopVisit v = new ShopVisit { id = nextVisit++, company = c, shelf = basket.lines[0].fitting, register = register, seed = life.random.Next(30000), basket = basket };
            v.paysAt = life.Clock() + ShopFloor.Length(ShopFloor.Visit(b, v.shelf, v.register, out _)) / 1.3f + 5d;
            visits.Add(v);
            Floored(c);
            VisitChanged?.Invoke(v, true);
            return true;
        }

        /// <summary>A town person pays for what was set apart. When the shop was frozen in the meantime everything goes back.</summary>
        private void TownPays(Company c, Basket basket)
        {
            LifeChange change = new LifeChange();
            Ready(c.Account);
            if (c.frozen || c.premises == null || !Move(WalletAccounts.External, MoneyKind.Bank, c.Account, MoneyKind.Bank, basket.Total, "Shop: town people", change))
            {
                Release(basket);
                Floored(c);
                return;
            }
            TownSpends(c, basket.Total);
            Sold(change, c, basket, 0, true, 0, "a customer");
            life.Store(change);
        }

        /// <summary>Whoever is in a shop turns around and puts everything back. Null for all shops.</summary>
        private void EndVisits(Company c)
        {
            for (int i = visits.Count - 1; i >= 0; i--)
            {
                if (c == null || visits[i].company == c)
                {
                    ShopVisit v = visits[i];
                    visits.RemoveAt(i);
                    Release(v.basket);
                    VisitChanged?.Invoke(v, false);
                }
            }
        }
    }
}
