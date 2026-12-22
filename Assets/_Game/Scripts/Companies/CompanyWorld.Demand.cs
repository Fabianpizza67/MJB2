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

        private void DemandSecond()
        {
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
            return sum;
        }

        private long ShopLeft(Company c)
        {
            long left = Rules.npc_shop_cents_per_day - DayOf(c.id, Today).npc;
            for (int i = 0; i < visits.Count; i++)
            {
                left -= visits[i].company == c ? visits[i].basket.Total : 0;
            }
            return left;
        }

        /// <summary>How much people like to go to a shop: 1 is as much as the supermarket. Cheap prices and choice count; what is too dear counts for nothing.</summary>
        public float Pull(Company c)
        {
            float sum = 0f;
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; f.kind == FittingKind.Shelf && f.placed && p < f.places.Length; p++)
                {
                    StockPlace s = f.places[p];
                    long market = s != null && s.Free > 0 && s.price > 0 ? MarketPrice(s.item) : 0;
                    if (market >= (s != null ? s.price : 0) && market > 0 && seen.Add(s.item))
                    {
                        sum += 0.12f + (market - s.price) / (float)market;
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
            double budget = Rules.npc_city_cents_per_day * (double)seconds / 86400d * busy;
            open.Clear();
            pulls.Clear();
            float sum = 1f;
            foreach (Company c in companies.Values)
            {
                float pull = IsOpen(c) ? Pull(c) : 0f;
                if (pull > 0f)
                {
                    open.Add(c);
                    pulls.Add(pull);
                    sum += pull;
                }
            }
            if (open.Count == 0 || budget <= 0d)
            {
                return;
            }
            long cityLeft = Rules.npc_city_cents_per_day - TownSpent(Today);
            for (int i = 0; i < open.Count; i++)
            {
                Company c = open[i];
                c.appetite = Math.Min(MostAppetite, c.appetite + budget * pulls[i] / sum);
                long most = Math.Min((long)c.appetite, Math.Min(ShopLeft(c), cityLeft));
                Basket basket = most > 0 ? Wish(c, most) : null;
                if (basket == null)
                {
                    continue;
                }
                c.appetite -= basket.Total;
                cityLeft -= basket.Total;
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
                        double luck = life.random.NextDouble() * (0.2d + (market - s.price) / (double)market);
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
