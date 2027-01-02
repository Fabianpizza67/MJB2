using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>The pages to offer and to order: a list of everything that companies sell, and one page with the amount, the crates and every way to get it.</summary>
    public sealed partial class FreightWorld
    {
        private const long PayStep = 250;

        private void AddOrderMenus()
        {
            life.AddMenu("cotrade", Mine, (p, a) => TradePage(p, CompanyOf(a, 0)), (p, a, act, t) => TradeAct(p, CompanyOf(a, 0), act, t));
            life.AddMenu("cooffer", Mine, (p, a) => OfferPage(CompanyOf(a, 0)), (p, a, act, t) => OfferAct(p, CompanyOf(a, 0), act, t));
            life.AddMenu("cobuy", Mine, (p, a) => BuyPage(CompanyOf(a, 0)), (p, a, act, t) => BuyAct(CompanyOf(a, 0), act));
            life.AddMenu("coorder", Mine, OrderPage, OrderAct);
        }

        private MenuPage TradePage(LifePlayer player, Company c)
        {
            MenuPage page = new MenuPage { title = c.name + ": trade", text = "In the account: " + Money.Format(CompanyWorld.Funds(c)) + "." };
            if (c.May(player.owner, Rights.Order))
            {
                page.Button("Order from other companies", "buy");
            }
            page.Button("What we sell to companies (" + OffersOf(c.id).Count + ")", "offers");
            foreach (FreightOrder f in orders.Values)
            {
                if (f.seller == c.id)
                {
                    page.Line("Sold: " + Goods(f.item, f.amount) + " to " + NameOf(f.buyer) + " for " + Money.Format(f.unit * f.amount) + ". " + Next(f));
                    if (f.packed == 0 && f.driver == 0)
                    {
                        page.Button("Do not deliver this order", "refuse " + f.id, true);
                    }
                }
                if (f.buyer == c.id)
                {
                    page.Line("Ordered: " + Goods(f.item, f.amount) + " from " + NameOf(f.seller) + " for " + Money.Format(f.unit * f.amount + f.fee) + ". " + Next(f));
                    if (f.Travelling == 0 && f.driver == 0)
                    {
                        page.Button("Cancel this order", "cancel " + f.id, true);
                    }
                }
            }
            if (c.Can(Ability.Delivers))
            {
                (long start, long km) p = prices.TryGetValue(c.id, out (long, long) had) ? had : (0L, 0L);
                page.Line("We deliver for " + Money.Format(p.start) + " and " + Money.Format(p.km) + " for each kilometre.");
                page.input = "Amount, like 7.50";
                page.Button("Set the start price", "typed start").Button("Set the price for a kilometre", "typed km");
            }
            return page.Button("Back", "back");
        }

        private string TradeAct(LifePlayer player, Company c, string act, string typed)
        {
            FreightOrder f = Order(act.IndexOf(' ') > 0 ? Number(act, act.IndexOf(' ') + 1) : 0);
            if (act.StartsWith("refuse ", StringComparison.Ordinal))
            {
                return Refuse(player, f);
            }
            if (act.StartsWith("cancel ", StringComparison.Ordinal))
            {
                return Cancel(player, f);
            }
            switch (act)
            {
                case "buy": return Go("cobuy:" + c.id);
                case "offers": return Go("cooffer:" + c.id);
                case "typed start": return SetDelivery(player, c, true, typed);
                case "typed km": return SetDelivery(player, c, false, typed);
                default: return Go("freight");
            }
        }

        private MenuPage OfferPage(Company c)
        {
            MenuPage page = new MenuPage { title = "What " + c.name + " sells", text = "Every company can order this right away. Type a price for one, then choose what it is for; 0 stops it.", input = "Price for one, like 0.35" };
            HashSet<string> seen = new HashSet<string>();
            foreach (KeyValuePair<string, long> pair in OffersOf(c.id))
            {
                seen.Add(pair.Key);
                page.Item(Items.Find(pair.Key).name + "   " + Money.Format(pair.Value) + "   (worth " + Money.Format(Companies.WorthOf(pair.Key)) + ", " + StockOf(c, pair.Key) + " there)", "typed offer " + pair.Key, Items.Find(pair.Key));
            }
            foreach (IGoodsStore store in Stores(c))
            {
                // Also what lies at the posts of a farm, when it is better than plain.
                foreach (KeyValuePair<string, int> pair in store.Goods)
                {
                    if (pair.Key != Items.Spoiled && seen.Add(pair.Key))
                    {
                        page.Item("New: " + Items.Find(pair.Key).name + "   (worth " + Money.Format(Companies.WorthOf(pair.Key)) + ")", "typed offer " + pair.Key, Items.Find(pair.Key));
                    }
                }
            }
            for (int i = 0; i < Items.All.Length && c.Can(Ability.Farms); i++)
            {
                ItemDef def = Items.All[i];
                if (def.star == 1 && HarbourPrice(def.id) > 0 && seen.Add(def.id))
                {
                    page.Item("New: " + def.name + "   (worth " + Money.Format(Companies.WorthOf(def.id)) + ")", "typed offer " + def.id, def);
                }
            }
            return page.Button("Back", "back");
        }

        private string OfferAct(LifePlayer player, Company c, string act, string typed)
        {
            return act.StartsWith("typed offer ", StringComparison.Ordinal) ? Offer(player, c, act.Substring(12), typed) : Go("cotrade:" + c.id);
        }

        /// <summary>Everything that other companies offer: regular suppliers first, then who is nearest.</summary>
        private MenuPage BuyPage(Company buyer)
        {
            MenuPage page = new MenuPage { title = "Order for " + buyer.name, text = "Everything that other companies sell. Choose something to see the crates and what it costs to get it." };
            List<Company> sellers = new List<Company>();
            foreach (Company c in Companies.All)
            {
                if (c != buyer && !c.closed && !c.frozen && OffersOf(c.id).Count > 0)
                {
                    sellers.Add(c);
                }
            }
            Dictionary<long, float> rank = new Dictionary<long, float>();
            foreach (Company c in sellers)
            {
                rank[c.id] = Km(c, buyer) - (Deal(buyer.id, c.id) ? 1000f : 0f);
            }
            sellers.Sort((a, b) => rank[a.id].CompareTo(rank[b.id]));
            foreach (Company c in sellers)
            {
                foreach (KeyValuePair<string, long> pair in OffersOf(c.id))
                {
                    ItemDef def = Items.Find(pair.Key);
                    page.Item(def.name + "   " + Money.Format(pair.Value) + " each   " + c.name + ", " + Kilometres(c, buyer) + ", " + StockOf(c, pair.Key) + " in stock", "item " + c.id + "." + def.index, def);
                }
            }
            return page.rows.Count > 0 ? page.Button("Back", "back") : page.Line("No other company offers anything now. The harbour always sells: see Wholesale.").Button("Back", "back");
        }

        private string Kilometres(Company from, Company to)
        {
            return Km(from, to).ToString("0.0", CultureInfo.InvariantCulture) + " km";
        }

        private string BuyAct(Company buyer, string act)
        {
            string[] parts = act.StartsWith("item ", StringComparison.Ordinal) ? act.Substring(5).Split('.') : new string[0];
            ItemDef def = parts.Length == 2 ? Items.At((int)Number(parts[1], 0)) : null;
            return def != null ? Go("coorder:" + buyer.id + "." + Number(parts[0], 0) + "." + def.index + "." + CrateMost(def.id)) : Go("cotrade:" + buyer.id);
        }

        /// <summary>Buyer, supplier, goods, number, and what a driver gets when it is posted (0 for the suggested amount).</summary>
        private bool ReadOrder(string arg, out Company buyer, out Company seller, out ItemDef def, out int amount, out long pay)
        {
            string[] parts = arg.Split('.');
            buyer = CompanyOf(arg, 0);
            seller = CompanyOf(arg, 1);
            def = parts.Length > 2 ? Items.At((int)Number(parts[2], 0)) : null;
            amount = parts.Length > 3 ? (int)Math.Min(Rules.most_order_items, Math.Max(1, Number(parts[3], 0))) : 1;
            pay = parts.Length > 4 ? Math.Min(Rules.most_posted_cents, Number(parts[4], 0)) : 0;
            bool good = buyer != null && seller != null && buyer != seller && def != null && OffersOf(seller.id).ContainsKey(def.id);
            if (good && pay <= 0)
            {
                // A bit less than the courier, rounded to half euros: a fair price for a player who drives.
                pay = Math.Max(500, Fee(FreightWay.Courier, 0, 0, seller, buyer) * 6 / 10 / 50 * 50);
            }
            return good;
        }

        private MenuPage OrderPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Order" };
            if (!ReadOrder(arg, out Company buyer, out Company seller, out ItemDef def, out int amount, out long pay))
            {
                return page.Line("That is not on offer any more.").Button("Back", "back");
            }
            long unit = OffersOf(seller.id)[def.id];
            long goods = unit * amount;
            int most = CrateMost(def.id);
            int stock = StockOf(seller, def.id);
            page.title = Goods(def.id, amount);
            page.text = "From " + seller.name + ", " + Kilometres(seller, buyer) + " away: " + Money.Format(unit) + " each, " + Money.Format(goods) + " together. A full crate holds " + most + ".\n"
                + (stock >= amount ? "They have " + stock + " now." : "They have " + stock + " now: the rest comes when they have more.");
            int room = 0;
            foreach (IGoodsStore store in Stores(buyer))
            {
                room += Math.Max(0, store.Room(def.id));
            }
            if (Receives(buyer) && room < amount)
            {
                page.text += "\nThere is room for " + room + " with you. What does not fit waits for you at the harbour.";
            }
            page.input = "Number, like 120";
            page.Button("Change the number to what I typed", "typed amount");
            if (amount < Rules.most_order_items)
            {
                page.Button("One crate more", "more");
            }
            if (amount > 1)
            {
                page.Button("One crate less", "less");
            }
            // What is on the page goes along with the choice: nobody pays a price that they have not seen.
            page.Line("How do you want to get " + CratesText(def.id, amount) + "? Choosing orders it.");
            page.Button("Fetch it yourself: " + Money.Format(goods) + " in total", "way 0 0 " + unit + " 0", true);
            foreach (Company c in Companies.All)
            {
                long fee = c.Can(Ability.Delivers) ? Fee(FreightWay.Carrier, c.id, 0, seller, buyer) : -1;
                if (fee >= 0)
                {
                    page.Button("Brought by " + c.name + ", " + Money.Format(fee) + ": " + Money.Format(goods + fee) + " in total", "way 1 " + c.id + " " + unit + " " + fee, true);
                }
            }
            int minutes = Mathf.RoundToInt(Rules.courier_minutes + Rules.courier_minutes_per_km * Km(seller, buyer));
            long courier = Fee(FreightWay.Courier, 0, 0, seller, buyer);
            page.Button("Courier of the town, " + Money.Format(courier) + ", about " + minutes + " minutes" + (stock < amount ? " after they have all of it" : string.Empty) + ": " + Money.Format(goods + courier) + " in total", "way 3 0 " + unit + " " + courier, true);
            page.Button("Any player who drives, " + Money.Format(pay) + ": " + Money.Format(goods + pay) + " in total", "way 2 0 " + unit + " " + pay, true);
            page.Button("Pay that driver " + Money.Format(PayStep) + " more", "pay " + (pay + PayStep));
            if (pay > PayStep)
            {
                page.Button("Pay that driver " + Money.Format(PayStep) + " less", "pay " + (pay - PayStep));
            }
            return page.Button("Back", "back");
        }

        private const string NewPrice = "The price has changed. Have another look.";

        private string OrderAct(LifePlayer player, string arg, string act, string typed)
        {
            if (!ReadOrder(arg, out Company buyer, out Company seller, out ItemDef def, out int amount, out long pay) || act == "back")
            {
                return Go("cobuy:" + arg.Split('.')[0]);
            }
            string key = "coorder:" + buyer.id + "." + seller.id + "." + def.index + ".";
            int most = CrateMost(def.id);
            switch (act)
            {
                case "typed amount":
                    return int.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0 && n <= Rules.most_order_items ? Go(key + n + "." + pay) : "Type a number from 1 to " + Rules.most_order_items + ".";
                case "more": return Go(key + Math.Min(Rules.most_order_items, (amount / most + 1) * most) + "." + pay);
                case "less": return Go(key + Math.Max(1, amount <= most ? amount / 2 : (amount - 1) / most * most) + "." + pay);
            }
            if (act.StartsWith("pay ", StringComparison.Ordinal))
            {
                return Go(key + amount + "." + Math.Max(PayStep, Number(act, 4)));
            }
            string[] parts = act.Split(' ');
            if (parts.Length != 5 || parts[0] != "way" || !int.TryParse(parts[1], out int way) || way < 0 || way > 3)
            {
                return null;
            }
            long carrier = Number(parts[2], 0);
            long posted = way == (int)FreightWay.Board ? Number(parts[4], 0) : 0;
            if (Number(parts[3], 0) != OffersOf(seller.id)[def.id] || Number(parts[4], 0) != Fee((FreightWay)way, carrier, posted, seller, buyer))
            {
                return NewPrice;
            }
            string answer = Buy(player, buyer, seller, def.id, amount, (FreightWay)way, carrier, posted);
            life.GoTo("cotrade:" + buyer.id);
            return answer;
        }
    }
}
