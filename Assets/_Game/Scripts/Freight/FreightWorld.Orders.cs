using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>
    /// Offers and orders between companies. Whatever is on offer can be ordered at once by every company. The money of an order waits in the escrow account and leaves it once: to the supplier for what is packed,
    /// to whoever drives for what arrives, and all the rest back to where it came from.
    /// </summary>
    public sealed partial class FreightWorld
    {
        private readonly Dictionary<long, Dictionary<string, long>> offers = new Dictionary<long, Dictionary<string, long>>();
        private readonly HashSet<(long, long)> deals = new HashSet<(long, long)>();
        private readonly Dictionary<long, (long start, long km)> prices = new Dictionary<long, (long, long)>();
        private readonly Dictionary<string, (string day, int amount)> harbour = new Dictionary<string, (string, int)>();

        private void LoadTrade(LifeData data)
        {
            foreach (LifeRow r in data.Rows(FreightTables.Offers))
            {
                if (Items.Find(r.Text(1)) != null)
                {
                    OffersOf(r.Long(0))[r.Text(1)] = r.Long(2);
                }
            }
            foreach (LifeRow r in data.Rows(FreightTables.Deals))
            {
                deals.Add((r.Long(0), r.Long(1)));
            }
            foreach (LifeRow r in data.Rows(FreightTables.Carriers))
            {
                prices[r.Long(0)] = (r.Long(1), r.Long(2));
            }
            foreach (LifeRow r in data.Rows(FreightTables.Harbour))
            {
                harbour[r.Text(0)] = (r.Text(1), r.Int(2));
            }
        }

        private string NameOf(long company)
        {
            Company c = Companies.Find(company);
            return c != null ? c.name : "a company that is gone";
        }

        /// <summary>Also for a company that is gone: its account stays, so no money gets lost.</summary>
        private static string AccountOf(long company)
        {
            string account = WalletAccounts.ForShop(Company.AccountPrefix + company);
            CompanyWorld.Ready(account);
            return account;
        }

        public Dictionary<string, long> OffersOf(long company)
        {
            if (!offers.TryGetValue(company, out Dictionary<string, long> list))
            {
                offers[company] = list = new Dictionary<string, long>();
            }
            return list;
        }

        public string Offer(LifePlayer player, Company c, string item, string typed)
        {
            ItemDef def = Items.Find(item);
            if (!c.May(player.owner, Rights.Prices | Rights.Order) || def == null || def.police || def.illegal || def.contraband || def.id == Papers.PaperWorld.Item)
            {
                return "You cannot offer that.";
            }
            LifeChange change = new LifeChange();
            Dictionary<string, long> list = OffersOf(c.id);
            if (typed == "0")
            {
                list.Remove(item);
                change.Delete(FreightTables.Offers, c.id, item);
                life.Store(change);
                return def.name + " is not on offer any more.";
            }
            if (!Money.TryParseEuros(typed, out long cents) || cents < 1 || cents > life.config.company.max_price_cents)
            {
                return "Type a price for one, like 0.35, or 0 to stop.";
            }
            if (!list.ContainsKey(item) && list.Count >= Rules.most_offers)
            {
                return "That is enough: " + Rules.most_offers + " offers.";
            }
            list[item] = cents;
            change.Write(FreightTables.Offers, c.id, item, cents);
            life.Store(change);
            return def.name + " is on offer for " + Money.Format(cents) + " each.";
        }

        // ---------------------------------------------------------------- who knows whom

        private static (long, long) Pair(long a, long b)
        {
            return a < b ? (a, b) : (b, a);
        }

        /// <summary>Regular suppliers: a deal from before, a signed supply contract, or the same owner. They only come first in the list; nobody needs it to order.</summary>
        public bool Deal(long a, long b)
        {
            Company one = Companies.Find(a);
            Company other = Companies.Find(b);
            return one != null && other != null && a != b && (deals.Contains(Pair(a, b)) || one.owner == other.owner || life.Papers.Supplies(a, b));
        }

        // ---------------------------------------------------------------- ordering

        /// <summary>The building of a company, or its first field when it has none.</summary>
        private Vector3 PlaceOf(Company c)
        {
            if (c == null)
            {
                return Vector3.zero;
            }
            List<IGoodsStore> stores = Stores(c);
            return stores.Count > 0 ? stores[0].Place : Vector3.zero;
        }

        /// <summary>By road it is about a third longer than straight.</summary>
        public float Km(Company from, Company to)
        {
            return Vector3.Distance(PlaceOf(from), PlaceOf(to)) * 1.3f / 1000f;
        }

        /// <summary>What the way costs, or -1 when it is not possible.</summary>
        public long Fee(FreightWay way, long carrier, long posted, Company seller, Company buyer)
        {
            float km = Km(seller, buyer);
            switch (way)
            {
                case FreightWay.Fetch: return 0;
                case FreightWay.Board: return posted >= 0 && posted <= Rules.most_posted_cents ? posted : -1;
                case FreightWay.Courier: return (long)Math.Round(life.TownRules.Number(CourierRule)) + (long)Math.Round(Rules.courier_km_cents * (double)km);
                default:
                    Company c = Companies.Find(carrier);
                    return c != null && !c.closed && !c.frozen && c.Can(Ability.Delivers) && prices.TryGetValue(carrier, out (long start, long km) p) ? p.start + (long)Math.Round(p.km * (double)km) : -1;
            }
        }

        /// <summary>Goods can be brought to it: a building always has storage, and a field too.</summary>
        private bool Receives(Company c)
        {
            return Stores(c).Count > 0;
        }

        private float TimeFor(FreightWay way)
        {
            return way == FreightWay.Fetch || way == FreightWay.Courier ? Rules.fetch_hours : Rules.answer_hours;
        }

        public string Buy(LifePlayer player, Company buyer, Company seller, string item, int amount, FreightWay way, long carrier, long posted)
        {
            if (buyer == null || seller == null || !buyer.May(player.owner, Rights.Order))
            {
                return "You may not order for this company.";
            }
            if (buyer == seller)
            {
                return "That is your own company.";
            }
            if (!OffersOf(seller.id).TryGetValue(item, out long unit) || amount < 1 || amount > Rules.most_order_items)
            {
                return "Order 1 to " + Rules.most_order_items + " of something that is on offer.";
            }
            if (buyer.closed || buyer.frozen || seller.closed || seller.frozen)
            {
                return "One of the two companies is closed or frozen now.";
            }
            if (buyer.owed.Count > 0)
            {
                return "First the pay that is still owed must be paid.";
            }
            int open = 0;
            foreach (FreightOrder o in orders.Values)
            {
                open += o.buyer == buyer.id ? 1 : 0;
            }
            if (open >= Rules.most_orders)
            {
                return "First let some orders end: there are " + open + ".";
            }
            if (way != FreightWay.Fetch && !Receives(buyer))
            {
                return "To have it brought, " + buyer.name + " needs a building or a field: rent one at the town hall.";
            }
            long fee = Fee(way, carrier, posted, seller, buyer);
            if (fee < 0)
            {
                return "That way of delivery is not possible now.";
            }
            LifeChange change = new LifeChange();
            CompanyWorld.Ready(CompanyWorld.Escrow);
            long all = unit * amount + fee;
            string what = Goods(item, amount);
            // An order at the owner's other company is just another way to take money out.
            string kept = seller.owner == buyer.owner ? Companies.KeptForPay(buyer, all) : null;
            if (kept != null)
            {
                return kept;
            }
            if (!CompanyWorld.Move(AccountOf(buyer.id), MoneyKind.Bank, CompanyWorld.Escrow, MoneyKind.Bank, all, "Order: " + what, change))
            {
                return buyer.name + " does not have " + Money.Format(all) + " in its account.";
            }
            FreightOrder f = new FreightOrder
            {
                id = nextOrder++, seller = seller.id, buyer = buyer.id, item = item, amount = amount, unit = unit, way = way, carrier = way == FreightWay.Carrier ? carrier : 0, fee = fee,
                state = FreightState.Accepted, made = life.Now(), due = life.Now().AddHours(TimeFor(way))
            };
            orders.Add(f.id, f);
            Write(change, f);
            Companies.BookFreight(change, buyer.id, "order", -all, player.owner, what + " from " + seller.name + (fee > 0 ? ", delivery " + Money.Format(fee) : string.Empty));
            life.Store(change);
            bool left = way == FreightWay.Courier && Depart(f);
            int missing = amount - StockOf(seller, item);
            string sold = buyer.name + " orders " + what + " for " + Money.Format(unit * amount) + ". ";
            life.TellOwner(seller.owner, sold + (left ? "The courier of the town took it, and it is paid." : way == FreightWay.Courier ? "The courier takes it when all of it is there: " + missing + " to go."
                : "Pack " + CratesText(item, amount) + ", or let the driver do it: the marker shows where."));
            Changed(f);
            string next = left ? " The courier brings it in about " + Minutes(f) + " minutes." : way == FreightWay.Courier ? " The courier leaves when " + seller.name + " has all of it: " + missing + " to go."
                : way == FreightWay.Fetch ? " Fetch it at " + seller.name + ": the marker shows the way." : way == FreightWay.Board ? " Every driver can take it now." : " The drivers of " + NameOf(carrier) + " can take it now.";
            return "Ordered: " + what + ". " + Money.Format(all) + " is set apart until it is there." + next;
        }

        private int Minutes(FreightOrder f)
        {
            return (int)Math.Max(1, Math.Ceiling((f.due - life.Now()).TotalMinutes));
        }

        /// <summary>The courier of the town leaves with everything at once, as soon as the supplier has it.</summary>
        private bool Depart(FreightOrder f)
        {
            Company seller = Companies.Find(f.seller);
            if (seller == null || seller.frozen || f.packed > 0)
            {
                return false;
            }
            List<IGoodsStore> from = Stores(seller);
            if (Suiting(from, f.item) < f.amount)
            {
                return false;
            }
            LifeChange change = new LifeChange();
            f.packed = TakeFor(change, from, f.item, f.amount, out string item, out int mark);
            // Better goods for the same price: the buyer gets what really left.
            f.item = item ?? f.item;
            f.mark = mark;
            PaySeller(change, f, f.packed);
            f.due = life.Now().AddMinutes(Rules.courier_minutes + Rules.courier_minutes_per_km * Km(seller, Companies.Find(f.buyer)));
            f.state = FreightState.Riding;
            Write(change, f);
            life.Store(change);
            for (int i = 0; i < from.Count; i++)
            {
                from[i].Changed();
            }
            Changed(f);
            return true;
        }

        private void Changed(FreightOrder f)
        {
            foreach (long id in new[] { f.seller, f.buyer, f.carrier })
            {
                Companies.ShowGoods(id);
            }
            if (f.driver != 0)
            {
                life.Notify(f.driver, LifeView.Phone);
            }
        }

        /// <summary>The supplier does not want to deliver this one: possible until something is handed over or somebody drives.</summary>
        public string Refuse(LifePlayer player, FreightOrder f)
        {
            Company seller = f != null ? Companies.Find(f.seller) : null;
            return seller == null || f.packed > 0 || f.driver != 0 || !seller.May(player.owner, Rights.Prices | Rights.Order) ? "That cannot be refused any more." : Close(f, "refused by the supplier");
        }

        public string Cancel(LifePlayer player, FreightOrder f)
        {
            Company buyer = f != null ? Companies.Find(f.buyer) : null;
            if (buyer == null || !buyer.May(player.owner, Rights.Order))
            {
                return "That is not your order.";
            }
            return f.Travelling > 0 || f.driver != 0 ? "It is on its way: too late to cancel." : Close(f, "cancelled");
        }

        /// <summary>The supplier gets the price for what leaves its storage.</summary>
        private void PaySeller(LifeChange change, FreightOrder f, int pieces)
        {
            long cents = f.unit * pieces;
            string what = ItemService.Amount(f.item, pieces);
            CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, AccountOf(f.seller), MoneyKind.Bank, cents, "Supply: " + what, change);
            Companies.BookFreight(change, f.seller, "supply", cents, 0, what + " to " + NameOf(f.buyer));
            Companies.BookBuying(change, f.buyer, cents);
            Companies.SettleOwed(change, f.seller);
        }

        private string DriverAccount(FreightOrder f)
        {
            return f.way == FreightWay.Carrier ? AccountOf(f.carrier) : life.OpenAccount(f.driver);
        }

        /// <summary>
        /// The end of an order, however it goes: everything that waits for it leaves the escrow account in one stored change, and the order is gone. What is
        /// still on the way counts as lost, and belongs to who paid the guarantee.
        /// </summary>
        public string Close(FreightOrder f, string why)
        {
            if (!orders.Remove(f.id))
            {
                return "That is over already.";
            }
            LifeChange change = new LifeChange();
            int gone = f.Travelling;
            if (gone > 0)
            {
                f.lost += gone;
                PayLoss(change, f, gone);
            }
            foreach (Crate c in crates.Values)
            {
                if (c.freight == f.id)
                {
                    // What stood ready was never paid, so it stays with the supplier.
                    c.company = IsReady(c, f) ? f.seller : f.carrier;
                    c.freight = 0;
                    Write(change, c);
                    CrateChanged?.Invoke(c.id, c);
                }
            }
            long earned = f.way == FreightWay.Fetch ? 0 : f.fee * f.arrived / f.amount;
            string what = Goods(f.item, f.amount);
            if (earned > 0 && f.way == FreightWay.Courier)
            {
                CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, earned, "Courier: " + what, change);
            }
            else if (earned > 0)
            {
                CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, DriverAccount(f), MoneyKind.Bank, earned, "Delivery: " + what, change);
                if (f.way != FreightWay.Carrier)
                {
                    life.Tax.Earned(f.driver, earned, change);
                }
                Companies.BookFreight(change, f.carrier, "delivery", earned, f.driver, what + " to " + NameOf(f.buyer));
                Companies.SettleOwed(change, f.carrier);
            }
            long deposit = f.guarantee;
            if (f.guarantee > 0)
            {
                CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, DriverAccount(f), MoneyKind.Bank, f.guarantee, "Deposit back", change);
                Companies.BookFreight(change, f.carrier, "guarantee", f.guarantee, f.driver, "Deposit back");
            }
            long back = f.unit * f.Open + f.fee - earned;
            if (back > 0)
            {
                CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, AccountOf(f.buyer), MoneyKind.Bank, back, "Order: money back", change);
                Companies.BookFreight(change, f.buyer, "order back", back, 0, what + ": " + why);
            }
            change.Delete(FreightTables.Freights, f.id);
            life.Store(change);
            Changed(f);
            Company buyer = Companies.Find(f.buyer);
            Company seller = Companies.Find(f.seller);
            string text = "Order of " + what + " " + why + ": " + f.arrived + " arrived, " + f.lost + " lost" + (f.Open > 0 ? ", " + f.Open + " not sent" : string.Empty) + ".";
            if (buyer != null)
            {
                life.TellOwner(buyer.owner, text);
            }
            if (seller != null && f.Open > 0 && (buyer == null || seller.owner != buyer.owner))
            {
                life.TellOwner(seller.owner, text);
            }
            if (f.driver != 0 && (buyer == null || buyer.owner != f.driver))
            {
                life.TellOwner(f.driver, text + (earned > 0 ? " You earned " + Money.Format(earned) + "." : string.Empty) + (deposit > 0 ? " Your deposit of " + Money.Format(deposit) + " is back." : string.Empty));
            }
            LifeWorld.Log("Freight " + f.id + " (" + what + ", " + NameOf(f.seller) + " to " + NameOf(f.buyer) + ") " + why + ".");
            return text;
        }

        private readonly List<FreightOrder> over = new List<FreightOrder>();

        private void OrdersTick()
        {
            over.Clear();
            foreach (FreightOrder f in orders.Values)
            {
                Company seller = Companies.Find(f.seller);
                Company buyer = Companies.Find(f.buyer);
                bool dead = (seller == null || seller.closed || buyer == null || buyer.closed) && f.Travelling == 0;
                if (dead || life.Now() >= f.due)
                {
                    over.Add(f);
                }
            }
            foreach (FreightOrder f in orders.Values)
            {
                if (f.way == FreightWay.Courier && f.state == FreightState.Accepted && !over.Contains(f) && Depart(f))
                {
                    TellCourier(f);
                }
            }
            for (int i = 0; i < over.Count; i++)
            {
                FreightOrder f = over[i];
                if (f.way == FreightWay.Courier && f.state == FreightState.Riding)
                {
                    Arrive(f);
                }
                else
                {
                    Close(f, f.state == FreightState.Riding ? "was too late" : f.way == FreightWay.Fetch ? "was not fetched in time" : f.way == FreightWay.Courier ? "could not be sent in time" : "found no driver in time");
                }
            }
        }

        private void TellCourier(FreightOrder f)
        {
            Company buyer = Companies.Find(f.buyer);
            Company seller = Companies.Find(f.seller);
            if (buyer != null)
            {
                life.TellOwner(buyer.owner, "The courier left " + NameOf(f.seller) + " with your " + Goods(f.item, f.amount) + ". About " + Minutes(f) + " minutes.");
            }
            if (seller != null)
            {
                life.TellOwner(seller.owner, "The courier took " + Goods(f.item, f.amount) + " for " + NameOf(f.buyer) + ". It is paid.");
            }
        }

        /// <summary>The courier of the town brings it, whatever is there: what does not fit waits at the wholesale desk.</summary>
        private void Arrive(FreightOrder f)
        {
            Company buyer = Companies.Find(f.buyer);
            int pieces = f.Travelling;
            LifeChange change = new LifeChange();
            if (buyer != null && pieces > 0)
            {
                int left = pieces;
                List<IGoodsStore> to = Stores(buyer);
                for (int i = 0; i < to.Count && left > 0; i++)
                {
                    int part = Math.Min(left, to[i].Room(f.item));
                    left -= part > 0 && to[i].Put(change, f.item, part, f.mark) ? part : 0;
                }
                CompanyWorld.AddToBox(change, buyer, 1, f.item, left, f.mark);
                f.arrived += pieces;
                Write(change, f);
                life.Store(change);
                for (int i = 0; i < to.Count; i++)
                {
                    to[i].Changed();
                }
            }
            Close(f, "delivered by the courier");
        }
    }
}
