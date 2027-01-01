using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Island;

namespace CityGame.Companies
{
    /// <summary>What people see at a stall of the market: a free one to rent, goods to buy and pay for on the spot, and the buttons of who works there.</summary>
    public sealed partial class CompanyWorld
    {
        private string AtStall(LifePlayer player, string arg)
        {
            return !int.TryParse(arg, out int i) || i < 0 || i >= stalls.Length ? "That is not here." : AtStall(player.client, i, MarketPlan.Reach) ? life.Blocked(player.client) : "Walk up to the stall first.";
        }

        private string HoursOf()
        {
            return Market.from_hour == Market.until_hour ? "all day" : "from " + Market.from_hour + " to " + Market.until_hour + " o'clock";
        }

        private MenuPage StallPage(LifePlayer player, string arg)
        {
            int i = int.Parse(arg);
            MarketStall s = stalls[i];
            MenuPage page = new MenuPage { title = MarketPlan.NameOf(i) };
            if (s == null)
            {
                page.text = "This stall is free. It costs " + Money.Format(Market.rent_per_day_cents) + " a day from the account of a company: the first day now, then every midnight. The market is open " + HoursOf()
                    + ". People of the town buy here while somebody of the company stands at the stall, or while it has town workers.";
                foreach (Company c in With(player.owner, Rights.Manage))
                {
                    if (!c.closed && !c.frozen)
                    {
                        page.Button("Rent it for " + c.name, "rent " + c.id, true);
                    }
                }
                return page.rows.Count > 0 ? page : page.Line("Only for people with a company. You can start one at the town hall.");
            }
            Company o = s.company;
            page.title = o.name + " on the market";
            Basket basket = BasketOf(player.client);
            if (basket != null && basket.stall == s)
            {
                page.text = "In your basket: " + basket.Things + " things, " + Money.Format(basket.Total) + ".";
                page.Button("Pay with your bank card", "card");
                page.Button("Pay with cash", "cash");
                page.Button("Put everything back", "back");
            }
            else
            {
                LifePlayer seller = SellerAt(s);
                page.text = !StallOpen(s) ? "Closed. The market is open " + HoursOf() + "." : seller != null && seller != player ? life.NameOf(seller.owner) + " helps you today." : "Take what you want and pay here.";
            }
            if (StallOpen(s))
            {
                GoodsRows(page, player, s.table);
            }
            if (Runs(player, o))
            {
                page.Button("Fill the stall and set prices", "fill");
            }
            if (o.Works(player.owner))
            {
                page.Button(player.duty == o.Duty ? "Stop working" : "Start working", player.duty == o.Duty ? "stop" : "start");
            }
            if (o.May(player.owner, Rights.Manage))
            {
                page.Button("Give the stall back", "leave", true);
            }
            return page;
        }

        private string StallAct(LifePlayer player, string arg, string act, string typed)
        {
            int i = int.Parse(arg);
            if (act.StartsWith("rent ", StringComparison.Ordinal))
            {
                Company c = FromArg(act.Substring(5));
                return c == null ? null : RentStall(player, c, i) ?? "The stall is yours. Fill it from your pockets or with a crate, and stand here to sell.";
            }
            MarketStall s = stalls[i];
            if (s == null)
            {
                return "This stall is free again.";
            }
            Company o = s.company;
            Basket basket = BasketOf(player.client);
            switch (act)
            {
                case "card":
                case "cash": return basket != null && basket.stall == s ? Checkout(player, o, act == "cash") : "Your basket is empty.";
                case "back":
                    EmptyBasket(player.client, null);
                    return "You put everything back.";
                case "number":
                    NextCount(player);
                    return null;
                case "fill":
                    life.GoTo("shelf:" + o.id + "." + s.table.id);
                    return null;
                case "start": return StartWork(player, o);
                case "stop": return player.duty == o.Duty ? life.ClockOut(player) : null;
                case "leave": return LeaveStall(player, s);
            }
            return act.StartsWith("take ", StringComparison.Ordinal) && int.TryParse(act.Substring(5), out int place) ? TakeGoods(player, o, s.table, place, player.buyCount) : null;
        }

        private void BackToStall(Fitting table)
        {
            MarketStall s = StallOf(table);
            if (s != null)
            {
                life.GoTo("stall:" + s.index);
            }
        }

        /// <summary>Lines about the stalls of a company in the Company app.</summary>
        private void StallRows(MenuPage page, Company c)
        {
            for (int i = 0; i < stalls.Length; i++)
            {
                if (stalls[i] != null && stalls[i].company == c)
                {
                    int things = 0;
                    foreach (StockPlace s in stalls[i].table.places)
                    {
                        things += s != null ? s.amount : 0;
                    }
                    page.Line(MarketPlan.NameOf(i) + ": " + things + " things, " + Money.Format(Market.rent_per_day_cents) + " at midnight, open " + HoursOf() + (Helped(stalls[i]) ? ". Town workers sell there now." : "."));
                }
            }
        }

        // ---------------------------------------------------------------- what everybody sees

        /// <summary>How a stall looks to the players.</summary>
        public StallLook LookOf(int stall)
        {
            MarketStall s = stalls[stall];
            StallLook look = new StallLook { stall = (byte)stall, name = string.Empty, items = new short[MarketPlan.Places], amounts = new short[MarketPlan.Places], prices = new int[MarketPlan.Places] };
            if (s == null)
            {
                return look;
            }
            look.rented = true;
            look.helped = Helped(s);
            look.name = s.company.name;
            look.icon = (byte)s.company.icon;
            look.colour = (byte)s.company.colour;
            look.colourB = (byte)s.company.colourB;
            for (int p = 0; p < s.table.places.Length; p++)
            {
                StockPlace g = s.table.places[p];
                if (g != null)
                {
                    look.items[p] = (short)(Items.Find(g.item).index + 1);
                    look.amounts[p] = (short)Math.Min(g.Free, short.MaxValue);
                    look.prices[p] = (int)g.price;
                }
            }
            return look;
        }

        // ---------------------------------------------------------------- for admins

        private string AllStalls()
        {
            List<string> rows = new List<string>();
            for (int i = 0; i < stalls.Length; i++)
            {
                MarketStall s = stalls[i];
                int things = 0;
                long worth = 0;
                for (int p = 0; s != null && p < s.table.places.Length; p++)
                {
                    StockPlace g = s.table.places[p];
                    things += g != null ? g.amount : 0;
                    worth += g != null ? g.amount * g.price : 0;
                }
                rows.Add(i + 1 + "\t" + (s == null ? "free" : s.company.name + "\t" + life.Person(s.company.owner).username + "\t" + things + " things for " + Money.Format(worth) + "\tpaid for " + s.rentDay + "\t"
                    + (!StallOpen(s) ? "closed" : SellerAt(s) != null ? "sells: " + life.NameOf(SellerAt(s).owner) : Helped(s) ? "town workers sell" : "nobody there")));
            }
            return string.Join("\n", rows);
        }

        private string FreeStall(string by, string number)
        {
            MarketStall s = int.TryParse(number, out int i) ? Stall(i - 1) : null;
            if (s == null)
            {
                return "Use: freestall <number of a rented stall>. stalls shows them.";
            }
            string name = s.company.name;
            EndStall(s, "The town took " + MarketPlan.NameOf(s.index) + " back");
            life.TellOwner(s.company.owner, "The town took the stall of " + name + " on the market back. What lay on it stands in crates at the front door.");
            life.LogAdmin(by, "freestall " + number + " (" + name + ")");
            return "Stall " + number + " of " + name + " is free. Its goods stand in crates at the front door of the company.";
        }
    }
}
