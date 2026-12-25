using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>
    /// Offers, deals between companies and orders. The money of an order waits in the escrow account and leaves it once: to the supplier for what is packed,
    /// to whoever drives for what arrives, and all the rest back to where it came from.
    /// </summary>
    public sealed partial class FreightWorld
    {
        private readonly Dictionary<long, Dictionary<string, long>> offers = new Dictionary<long, Dictionary<string, long>>();
        private readonly HashSet<(long, long)> deals = new HashSet<(long, long)>();
        private readonly Dictionary<long, (long start, long km)> prices = new Dictionary<long, (long, long)>();
        private readonly Dictionary<string, (string day, int amount)> harbour = new Dictionary<string, (string, int)>();

        /// <summary>Who asked whom for a deal: only in memory, and only for a minute.</summary>
        private readonly Dictionary<long, (long company, long account, double until)> asked = new Dictionary<long, (long, long, double)>();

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
            if (!c.May(player.owner, Rights.Prices | Rights.Order) || def == null || def.police || def.id == Papers.PaperWorld.Item)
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

        // ---------------------------------------------------------------- the first deal, in person

        private static (long, long) Pair(long a, long b)
        {
            return a < b ? (a, b) : (b, a);
        }

        /// <summary>They made a deal in person, signed a supply contract together, or have the same owner.</summary>
        public bool Deal(long a, long b)
        {
            Company one = Companies.Find(a);
            Company other = Companies.Find(b);
            return one != null && other != null && a != b && (deals.Contains(Pair(a, b)) || one.owner == other.owner || life.Papers.Supplies(a, b));
        }

        public string AskDeal(LifePlayer player, Company c)
        {
            string no = life.Blocked(player.client);
            ulong other = life.InFrontOf(player.client);
            if (no != null || !c.May(player.owner, Rights.Order | Rights.Prices))
            {
                return no ?? "You may not do that for " + c.name + ".";
            }
            if (other == ulong.MaxValue || life.Player(other) == null)
            {
                return "Nobody is standing in front of you.";
            }
            long them = life.OwnerOf(other);
            if (Companies.With(them, Rights.Order | Rights.Prices).Count == 0)
            {
                return "They do not order or sell for a company.";
            }
            asked[them] = (c.id, player.owner, life.Clock() + 60d);
            life.Tell(other, life.NameOf(player.owner) + " wants a supply deal with " + c.name + ". Open Freight on your phone to answer.");
            life.Notify(them, LifeView.Phone);
            return "Asked. They answer on their phone, within a minute and close to you.";
        }

        public string AcceptDeal(LifePlayer player, Company mine)
        {
            string no = life.Blocked(player.client);
            if (no != null || !asked.TryGetValue(player.owner, out (long company, long account, double until) ask) || life.Clock() > ask.until)
            {
                return no ?? "That is too long ago. Let them ask again.";
            }
            Company other = Companies.Find(ask.company);
            Vector3? a = life.Where(player.client);
            ulong client = life.ClientOf(ask.account);
            Vector3? b = client != ulong.MaxValue ? life.Where(client) : null;
            if (other == null || other == mine || !mine.May(player.owner, Rights.Order | Rights.Prices))
            {
                return "That does not work.";
            }
            if (!a.HasValue || !b.HasValue || (a.Value - b.Value).sqrMagnitude > 25f)
            {
                return "The first deal is made in person: stand close to each other.";
            }
            asked.Remove(player.owner);
            (long, long) pair = Pair(mine.id, other.id);
            deals.Add(pair);
            LifeChange change = new LifeChange();
            change.Write(FreightTables.Deals, pair.Item1, pair.Item2, life.Now());
            Companies.BookFreight(change, mine.id, "deal", 0, player.owner, "Supply deal with " + other.name);
            Companies.BookFreight(change, other.id, "deal", 0, ask.account, "Supply deal with " + mine.name);
            life.Store(change);
            life.TellOwner(ask.account, "Deal: " + mine.name + " and " + other.name + " can order from each other by phone now.");
            return "Deal: " + mine.name + " and " + other.name + " can order from each other by phone now.";
        }

        // ---------------------------------------------------------------- ordering

        private static Vector3 PlaceOf(Company c)
        {
            return c != null && c.premises != null ? ShopFloor.Of(c.premises.building).Origin : Vector3.zero;
        }

        /// <summary>By road it is about a third longer than straight.</summary>
        public static float Km(Company from, Company to)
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

        private bool HasCrate(Company c)
        {
            return c.premises != null && c.Has(FittingKind.Crate, true);
        }

        public string Buy(LifePlayer player, Company buyer, Company seller, string item, int amount, FreightWay way, long carrier, long posted)
        {
            if (buyer == null || seller == null || !buyer.May(player.owner, Rights.Order))
            {
                return "You may not order for this company.";
            }
            if (!Deal(buyer.id, seller.id))
            {
                return "The first deal with a supplier is made in person: meet somebody of " + seller.name + ".";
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
            if (way != FreightWay.Fetch && !HasCrate(buyer))
            {
                return "To have it brought, " + buyer.name + " needs a building with a storage crate.";
            }
            long fee = Fee(way, carrier, posted, seller, buyer);
            if (fee < 0)
            {
                return "That way of delivery is not possible now.";
            }
            LifeChange change = new LifeChange();
            CompanyWorld.Ready(CompanyWorld.Escrow);
            long all = unit * amount + fee;
            string what = ItemService.Amount(item, amount);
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
                made = life.Now(), due = life.Now().AddHours(Rules.answer_hours)
            };
            orders.Add(f.id, f);
            Write(change, f);
            Companies.BookFreight(change, buyer.id, "order", -all, player.owner, what + " from " + seller.name + (fee > 0 ? ", delivery " + Money.Format(fee) : string.Empty));
            life.Store(change);
            life.TellOwner(seller.owner, buyer.name + " orders " + what + " for " + Money.Format(unit * amount) + ". Answer in Freight on your phone.");
            Changed(f);
            return "Ordered: " + what + ". " + Money.Format(all) + " is set apart until it is settled.";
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

        public string Accept(LifePlayer player, FreightOrder f)
        {
            Company seller = f != null ? Companies.Find(f.seller) : null;
            if (seller == null || f.state != FreightState.Asked || seller.frozen || !seller.May(player.owner, Rights.Prices | Rights.Order))
            {
                return seller != null && seller.frozen ? "The town froze this company." : "That cannot be accepted any more.";
            }
            LifeChange change = new LifeChange();
            Company buyer = Companies.Find(f.buyer);
            if (f.way == FreightWay.Courier)
            {
                string item = GoodEnough(i => Companies.InCrates(seller, i), f.item, f.amount);
                if (item == null)
                {
                    return "The courier takes everything at once: put " + ItemService.Amount(f.item, f.amount) + " in the storage crates of your building first.";
                }
                // Better goods for the same price: the buyer gets what really left.
                f.item = item;
                Companies.TakeStored(change, seller, f.item, f.amount, out int mark);
                f.mark = mark;
                f.packed = f.amount;
                PaySeller(change, f, f.amount);
                float minutes = Rules.courier_minutes + Rules.courier_minutes_per_km * Km(seller, buyer);
                f.due = life.Now().AddMinutes(minutes);
                f.state = FreightState.Riding;
            }
            else
            {
                f.state = FreightState.Accepted;
                f.due = life.Now().AddHours(f.way == FreightWay.Fetch ? Rules.fetch_hours : Rules.answer_hours);
            }
            Write(change, f);
            life.Store(change);
            Changed(f);
            if (buyer != null)
            {
                life.TellOwner(buyer.owner, seller.name + " accepts the order of " + ItemService.Amount(f.item, f.amount) + (f.way == FreightWay.Fetch ? ". You can fetch it there." : "."));
            }
            return "Accepted.";
        }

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
                    c.freight = 0;
                    c.company = f.carrier;
                    Write(change, c);
                    CrateChanged?.Invoke(c.id, c);
                }
            }
            long earned = f.way == FreightWay.Fetch ? 0 : f.fee * f.arrived / f.amount;
            string what = ItemService.Amount(f.item, f.amount);
            if (earned > 0 && f.way == FreightWay.Courier)
            {
                CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, earned, "Courier: " + what, change);
            }
            else if (earned > 0)
            {
                CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, DriverAccount(f), MoneyKind.Bank, earned, "Delivery: " + what, change);
                Companies.BookFreight(change, f.carrier, "delivery", earned, f.driver, what + " to " + NameOf(f.buyer));
                Companies.SettleOwed(change, f.carrier);
            }
            if (f.guarantee > 0)
            {
                CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, DriverAccount(f), MoneyKind.Bank, f.guarantee, "Guarantee back", change);
                Companies.BookFreight(change, f.carrier, "guarantee", f.guarantee, f.driver, "Guarantee back");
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
                life.TellOwner(f.driver, text + (earned > 0 ? " You earned " + Money.Format(earned) + "." : string.Empty));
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
            for (int i = 0; i < over.Count; i++)
            {
                FreightOrder f = over[i];
                if (f.way == FreightWay.Courier && f.state == FreightState.Riding)
                {
                    Arrive(f);
                }
                else
                {
                    Close(f, f.state == FreightState.Asked ? "was not answered" : f.state == FreightState.Riding ? "was too late" : "ended");
                }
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
                Companies.Receive(change, buyer, f.item, pieces, f.mark);
                f.arrived += pieces;
                Write(change, f);
                life.Store(change);
            }
            Close(f, "delivered by the courier");
        }
    }
}
