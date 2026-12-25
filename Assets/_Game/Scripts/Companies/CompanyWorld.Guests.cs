using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Kitchen;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>Somebody at a table who waits for a plate, or somebody who ordered by phone and comes to the counter for it.</summary>
    public sealed class GuestOrder
    {
        public int id;
        public Company company;

        /// <summary>Null for an order by phone.</summary>
        public Fitting table;

        /// <summary>The dish without stars.</summary>
        public string dish;

        /// <summary>What is set apart on the shelf, from the moment that a worker has the plate. Null before that.</summary>
        public Basket basket;
        public ulong carrier = ulong.MaxValue;

        /// <summary>The player who ordered it by phone; 0 for people of the town.</summary>
        public long customer;
        public double since;
        public double until;
    }

    /// <summary>
    /// Guests at the tables and orders by phone, for owners who switched that on. A guest wants a dish that lies on the counter, a worker takes the plate and
    /// brings it, and only then the guest pays, once, through the same code as every other sale. An order by phone can also be for a dish that still has to be
    /// made. Nobody comes when nobody works.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private const int MostPhoneOrders = 3;

        private readonly List<GuestOrder> guests = new List<GuestOrder>();
        private int nextGuest = 1;

        public IReadOnlyList<GuestOrder> Guests => guests;

        public string SetWay(Company c, int way, bool on)
        {
            CompanyKitchen k = KitchenOf(c);
            k.ways = on ? k.ways | way : k.ways & ~way;
            LifeChange change = new LifeChange();
            WriteKitchen(change, c);
            life.Store(change);
            for (int i = guests.Count - 1; !on && i >= 0; i--)
            {
                if (guests[i].company == c && (guests[i].table == null) == (way == CompanyKitchen.Phone))
                {
                    SendAway(guests[i], null);
                }
            }
            return null;
        }

        /// <summary>Somebody is at work there now: no guests without anybody to serve them.</summary>
        private bool Staffed(Company c)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                if (p.duty == c.Duty || p.owner == c.owner && InShop(p.client, c))
                {
                    return true;
                }
            }
            return false;
        }

        private GuestOrder At(Fitting table)
        {
            return guests.Find(g => g.table == table);
        }

        private void GuestsSecond()
        {
            for (int i = guests.Count - 1; i >= 0; i--)
            {
                GuestOrder g = guests[i];
                if (g.company.premises == null || g.company.closed || life.Clock() > g.until || g.table != null && !g.table.placed)
                {
                    SendAway(g, "A guest waited too long and left.");
                }
                else if (g.carrier != ulong.MaxValue && (!InShop(g.carrier, g.company, 1f) || life.Blocked(g.carrier) != null))
                {
                    PutBack(g);
                }
            }
            EatersSecond();
            foreach (Company c in companies.Values)
            {
                int ways = kitchens.TryGetValue(c.id, out CompanyKitchen k) ? k.ways : 0;
                if (ways == 0 || !IsOpen(c) || !Staffed(c))
                {
                    continue;
                }
                if ((ways & CompanyKitchen.Tables) != 0 && c.Can(Ability.Serves))
                {
                    for (int i = 0; i < c.fittings.Count; i++)
                    {
                        Fitting t = c.fittings[i];
                        if (t.kind == FittingKind.Table && t.placed && !Taken(t) && life.random.NextDouble() < 1d / Kitchens.guest_every_seconds)
                        {
                            GuestComes(c, t);
                        }
                    }
                }
                if ((ways & CompanyKitchen.Phone) != 0 && c.Can(Ability.Cooks) && life.random.NextDouble() < 1d / Kitchens.phone_every_seconds)
                {
                    GuestComes(c, null);
                }
            }
        }

        /// <summary>A guest sits down or phones. Null when there is nothing for them, or the town spent enough for today.</summary>
        public GuestOrder GuestComes(Company c, Fitting table)
        {
            long left = GuestMoney(c);
            string dish = null;
            if (table != null)
            {
                int seen = 0;
                for (int i = 0; i < c.fittings.Count; i++)
                {
                    Fitting f = c.fittings[i];
                    for (int p = 0; f.kind == FittingKind.Shelf && f.placed && p < f.places.Length; p++)
                    {
                        if (Suits(f.places[p], null) && TablePrice(f.places[p].price) <= left && life.random.Next(++seen) == 0)
                        {
                            dish = Items.Find(f.places[p].item).plain;
                        }
                    }
                }
            }
            else
            {
                int waiting = 0;
                for (int i = 0; i < guests.Count; i++)
                {
                    waiting += guests[i].company == c && guests[i].table == null && guests[i].customer == 0 ? 1 : 0;
                }
                Recipe r = Recipes.All[life.random.Next(Recipes.All.Length)];
                dish = waiting < MostPhoneOrders && (r.known || KitchenOf(c).shared.Contains(r.id) || RecipesOf(c.owner).Contains(r.id)) && MarketPrice(r.id) > 0 && MarketPrice(r.id) <= left ? r.id : null;
            }
            if (dish == null)
            {
                return null;
            }
            GuestOrder g = new GuestOrder { id = nextGuest++, company = c, table = table, dish = dish, since = life.Clock() };
            g.until = g.since + (table != null ? Kitchens.guest_waits_seconds : Kitchens.phone_waits_seconds);
            guests.Add(g);
            if (table != null)
            {
                SitDown(g);
            }
            TellStaff(c, (table != null ? "A guest at a table would like " : "Order by phone: ") + ItemService.Amount(dish, 1) + (table != null ? ". Take the plate at the register." : ". Hand it over at the register when it lies on a shelf."));
            Floored(c);
            return g;
        }

        /// <summary>What town people can still spend here today: the least of what is left for the shop, for its owner and for the whole town.</summary>
        private long GuestMoney(Company c)
        {
            return Math.Min(Math.Min(ShopLeft(c), OwnerLeft(c)), CityBudget - TownSpent(Today));
        }

        private long PriceOf(GuestOrder g)
        {
            return g.basket != null ? g.basket.Total : g.table != null ? TablePrice(MarketPrice(g.dish)) : MarketPrice(g.dish);
        }

        /// <summary>What guests who wait now will still pay. The limits of a day count with it, or every table could spend the same last money.</summary>
        private long Promised(Company shop, long owner)
        {
            long sum = 0;
            for (int i = 0; i < guests.Count; i++)
            {
                GuestOrder g = guests[i];
                sum += g.customer == 0 && (shop == null || g.company == shop) && (owner == 0 || g.company.owner == owner) ? PriceOf(g) : 0;
            }
            return sum;
        }

        private void TellStaff(Company c, string text)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                if (p.duty == c.Duty || p.owner == c.owner && InShop(p.client, c))
                {
                    life.Tell(p.client, text);
                }
            }
        }

        /// <summary>A place on a shelf with something that was cooked (or this dish) that town people would pay for.</summary>
        private bool Suits(StockPlace s, string dish)
        {
            ItemDef def = s != null && s.Free > 0 && s.price > 0 && s.price <= MarketPrice(s.item) ? Items.Find(s.item) : null;
            return def != null && (dish == null ? Recipes.Find(def.plain) != null : def.plain == dish);
        }

        private long TablePrice(long price)
        {
            return price + CompanyRules.Part(price, Kitchens.table_extra_percent);
        }

        /// <summary>Sets one of the dish apart on the shelf, the best first. False when there is none.</summary>
        private bool SetApart(GuestOrder g)
        {
            Fitting best = null;
            int place = 0;
            long most = GuestMoney(g.company) + PriceOf(g);
            for (int i = 0; i < g.company.fittings.Count; i++)
            {
                Fitting f = g.company.fittings[i];
                for (int p = 0; f.kind == FittingKind.Shelf && f.placed && p < f.places.Length; p++)
                {
                    if (Suits(f.places[p], g.dish) && (g.table != null ? TablePrice(f.places[p].price) : f.places[p].price) <= most && (best == null || Items.Find(f.places[p].item).star > Items.Find(best.places[place].item).star))
                    {
                        best = f;
                        place = p;
                    }
                }
            }
            if (best == null)
            {
                return false;
            }
            StockPlace s = best.places[place];
            g.basket = new Basket { company = g.company };
            g.basket.lines.Add(new BasketLine { fitting = best, place = place, item = s.item, amount = 1, price = g.table != null ? TablePrice(s.price) : s.price });
            s.reserved++;
            return true;
        }

        private void PutBack(GuestOrder g)
        {
            if (g.basket != null)
            {
                Release(g.basket);
            }
            ulong hands = g.carrier;
            g.basket = null;
            g.carrier = ulong.MaxValue;
            ShowHands(hands);
            Floored(g.company);
        }

        private void SendAway(GuestOrder g, string why)
        {
            PutBack(g);
            guests.Remove(g);
            if (g.table != null)
            {
                GetUp(g.company, g.table);
            }
            if (why != null)
            {
                TellStaff(g.company, why);
            }
        }

        /// <summary>The shop gives up its building or a shelf is moved: nobody keeps a plate from it.</summary>
        private void EndGuests(Company c)
        {
            for (int i = guests.Count - 1; i >= 0; i--)
            {
                if (guests[i].company == c)
                {
                    SendAway(guests[i], null);
                }
            }
            EndEaters(c);
        }

        // ---------------------------------------------------------------- at the register and at the table

        /// <summary>What the register shows about guests to the people who work there.</summary>
        private void GuestRows(MenuPage page, LifePlayer player, Company c)
        {
            OwnOrderRows(page, player, c);
            if (!HasKitchen(c) || !c.Works(player.owner) && c.owner != player.owner)
            {
                return;
            }
            for (int i = 0; i < guests.Count; i++)
            {
                GuestOrder g = guests[i];
                if (g.company == c && g.carrier == ulong.MaxValue && g.customer == 0)
                {
                    page.Item((g.table != null ? "Take the plate for a table: " : "Hand over the phone order: ") + ItemService.Amount(g.dish, 1), "guest " + g.id, Items.Find(g.dish));
                }
            }
            if (c.May(player.owner, Rights.Manage))
            {
                int ways = KitchenOf(c).ways;
                if (c.Can(Ability.Serves))
                {
                    page.Button("Guests at the tables: " + ((ways & CompanyKitchen.Tables) != 0 ? "yes" : "no"), "way " + CompanyKitchen.Tables);
                }
                page.Button("Orders by phone: " + ((ways & CompanyKitchen.Phone) != 0 ? "yes" : "no"), "way " + CompanyKitchen.Phone);
            }
        }

        private string GuestAct(LifePlayer player, Company c, string act)
        {
            string[] parts = act.Split(' ');
            if (parts.Length != 2 || !int.TryParse(parts[1], out int number) || !HasKitchen(c))
            {
                return null;
            }
            if (parts[0] == "way" && c.May(player.owner, Rights.Manage) && (number == CompanyKitchen.Tables || number == CompanyKitchen.Phone))
            {
                return SetWay(c, number, (KitchenOf(c).ways & number) == 0);
            }
            if (parts[0] == "fetch")
            {
                return Fetch(player, c, number);
            }
            if (parts[0] != "guest" || !c.Works(player.owner) && c.owner != player.owner)
            {
                return null;
            }
            GuestOrder g = guests.Find(o => o.id == number && o.company == c);
            if (g == null || g.carrier != ulong.MaxValue || g.customer != 0)
            {
                return "Somebody was faster.";
            }
            if (guests.Exists(o => o.carrier == player.client))
            {
                return "You already carry a plate. Bring it to its table first.";
            }
            if (g.table != null && (player.crate || player.parcel))
            {
                return "Your hands are full.";
            }
            if (!SetApart(g))
            {
                return "There is no " + Items.Find(g.dish).name.ToLowerInvariant() + " on the shelves for a fair price.";
            }
            if (g.table == null)
            {
                return PayGuest(g);
            }
            g.carrier = player.client;
            ShowHands(player.client);
            Floored(c);
            return "You have the plate. Bring it to the guest who would like " + ItemService.Amount(g.dish, 1) + ".";
        }

        /// <summary>The guest is gone from the list before the money moves, so nobody can pay twice.</summary>
        private string PayGuest(GuestOrder g)
        {
            guests.Remove(g);
            long total = g.basket.Total;
            string item = g.basket.lines[0].item;
            TownPays(g.company, g.basket);
            ShowHands(g.carrier);
            LifeChange change = new LifeChange();
            Soil(change, g.company, Kitchens.dirt_per_guest);
            life.Store(change);
            if (g.table != null && g.company.frozen)
            {
                GetUp(g.company, g.table);
            }
            else if (g.table != null)
            {
                Eats(g.company, g.table, item);
            }
            return g.company.frozen ? "The town froze this company: nothing can be sold now." : "The guest pays " + Money.Format(total) + ". Thank you!";
        }

        private MenuPage TablePage(LifePlayer player, string arg)
        {
            Read(arg, out Company c, out Fitting f, out _);
            MenuPage page = new MenuPage { title = "Table - " + c.name };
            GuestOrder g = At(f);
            if (g == null)
            {
                return page.Line(f.kind != FittingKind.Table ? "This is not a table." : f.served ? "Somebody is eating here." : Runs(player, c) ? "Nobody sits here. Guests come by themselves while the shop is open and there is food on a shelf." : "Nobody sits here. To eat something: take it from a shelf and pay at the cash register.");
            }
            page.text = "The guest would like " + ItemService.Amount(g.dish, 1) + ".";
            if (PlateFor(player.client, g) != null)
            {
                page.Button("Put the plate on the table", "serve");
            }
            else
            {
                page.Line(g.carrier == ulong.MaxValue ? "Take the plate at the register." : "Somebody is bringing it.");
            }
            return page;
        }

        private string TableAct(LifePlayer player, string arg, string act, string typed)
        {
            Read(arg, out _, out Fitting f, out _);
            GuestOrder g = At(f);
            GuestOrder mine = act == "serve" && g != null ? PlateFor(player.client, g) : null;
            if (mine == null)
            {
                return null;
            }
            GiveTo(mine, g);
            return PayGuest(g);
        }
    }
}
