using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>The Freight app on the phone: what is near, orders and offers of a company, deliveries to take, and the desk of the harbour.</summary>
    public sealed partial class FreightWorld
    {
        private void AddCrateMenus()
        {
            life.AddMenu("freight", null, (p, a) => HomePage(p), (p, a, act, t) => HomeAct(p, act));
            life.AddMenu("pack", null, (p, a) => PackPage(p), (p, a, act, t) => PackAct(p, act, t));
            life.AddMenu("cargo", null, (p, a) => CargoPage(p), (p, a, act, t) => act.StartsWith("take ", StringComparison.Ordinal) ? Unload(p, Number(act, 5)) : Go("freight"));
            life.AddMenu("crate", null, CratePage, (p, a, act, t) => act == "pick" ? PickUp(p, Number(a, 0)) : Go(string.Empty));
        }

        private void AddOrderMenus()
        {
            life.AddMenu("cotrade", Mine, (p, a) => TradePage(p, CompanyOf(a, 0)), (p, a, act, t) => TradeAct(p, CompanyOf(a, 0), act, t));
            life.AddMenu("cooffer", Mine, (p, a) => OfferPage(CompanyOf(a, 0)), (p, a, act, t) => OfferAct(p, CompanyOf(a, 0), act, t));
            life.AddMenu("cosupply", Mine, (p, a) => SupplyPage(CompanyOf(a, 0), CompanyOf(a, 1)), SupplyAct);
            life.AddMenu("coorder", Mine, OrderPage, OrderAct);
        }

        private void AddRideMenus()
        {
            life.AddMenu("rides", null, (p, a) => RidesPage(p), (p, a, act, t) => RidesAct(p, act));
        }

        private void AddHarbourMenus()
        {
            life.AddMenu("export", (p, a) => life.CanReach(p.client, DeskKind.Wholesale) ? life.Blocked(p.client) : "Walk up to the wholesale desk first.", (p, a) => ExportPage(p),
                (p, a, act, t) => act.StartsWith("sell ", StringComparison.Ordinal) ? SellToHarbour(p, Companies.Find(Number(act, 5))) : Go("wholesale"));
        }

        private string Go(string key)
        {
            life.GoTo(key);
            return null;
        }

        private static long Number(string text, int from)
        {
            return long.TryParse(text.Substring(Math.Min(from, text.Length)), NumberStyles.None, CultureInfo.InvariantCulture, out long n) ? n : 0;
        }

        private Company CompanyOf(string arg, int part)
        {
            string[] parts = arg.Split('.');
            return part < parts.Length ? Companies.Find(Number(parts[part], 0)) : null;
        }

        private string Mine(LifePlayer player, string arg)
        {
            Company c = CompanyOf(arg, 0);
            return c != null && c.May(player.owner, Rights.Order | Rights.Prices) ? null : "That is not your company.";
        }

        private IGoodsStore StoreFor(LifePlayer player)
        {
            Vector3? here = life.Where(player.client);
            return here.HasValue ? Companies.StoreNear(here.Value, StoreReach) : null;
        }

        // ---------------------------------------------------------------- what is near

        private MenuPage HomePage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Freight" };
            Crate mine = CarriedBy(player.owner);
            CargoSpace? space = SpaceNear(player);
            IGoodsStore store = StoreFor(player);
            if (mine != null)
            {
                page.text = "You carry a crate with " + ItemService.Amount(mine.item, mine.amount) + " of " + Whose(mine) + ".";
                if (space.HasValue)
                {
                    page.Button("Load it into " + space.Value.name + " (" + InVehicle(space.Value.vehicle) + " of " + space.Value.room + ")", "load");
                }
                if (store != null)
                {
                    page.Button((store.Main ? "Empty it into the storage of " : "Put what is in it on ") + store.Name, "empty");
                }
                page.Button("Put it down", "down");
                if (life.Housing.CanUnpack(player) == null)
                {
                    page.Button("Unpack it here", "unpack");
                }
                if (!Items.Find(mine.item).big)
                {
                    page.Button("Break it open and fill your pockets", "open", true);
                }
            }
            else
            {
                page.text = "Stand near a crate, at the back of a vehicle or at a storage, and look here again.";
                Vector3? here = life.Where(player.client);
                foreach (Crate c in crates.Values)
                {
                    if (here.HasValue && c.place == CratePlace.Ground && (c.at - here.Value).sqrMagnitude < ItemService.DropReach * ItemService.DropReach)
                    {
                        page.Item("Pick up: " + ItemService.Amount(c.item, c.amount) + " of " + Whose(c), "pick " + c.id, Items.Find(c.item));
                    }
                }
                if (space.HasValue)
                {
                    page.Button("Cargo of " + space.Value.name + " (" + InVehicle(space.Value.vehicle) + " of " + space.Value.room + ")", "cargo");
                }
                if (store != null)
                {
                    page.Button((store.Main ? "Pack a crate from the storage of " : "Pack a crate from ") + store.Name, "pack");
                }
            }
            if (asked.TryGetValue(player.owner, out (long company, long account, double until) ask) && life.Clock() <= ask.until)
            {
                foreach (Company c in Companies.With(player.owner, Rights.Order | Rights.Prices))
                {
                    if (c.id != ask.company)
                    {
                        page.Button("Accept: supply deal between " + NameOf(ask.company) + " and " + c.name, "deal " + c.id);
                    }
                }
            }
            page.Button("Deliveries", "rides");
            foreach (Company c in Companies.With(player.owner, Rights.Order | Rights.Prices))
            {
                page.Button(c.name + ": orders and offers" + (Waits(c) > 0 ? "   (" + Waits(c) + " to answer)" : string.Empty), "trade " + c.id);
            }
            return page;
        }

        private int Waits(Company c)
        {
            int n = 0;
            foreach (FreightOrder f in orders.Values)
            {
                n += f.seller == c.id && f.state == FreightState.Asked ? 1 : 0;
            }
            return n;
        }

        private string HomeAct(LifePlayer player, string act)
        {
            switch (act)
            {
                case "load": return Load(player);
                case "empty": return Empty(player, StoreFor(player));
                case "down": return PutDown(player);
                case "open": return OpenUp(player);
                case "unpack": return life.Housing.Unpack(player);
                case "cargo":
                case "pack":
                case "rides": return Go(act);
                default:
                    return act.StartsWith("pick ", StringComparison.Ordinal) ? PickUp(player, Number(act, 5))
                        : act.StartsWith("trade ", StringComparison.Ordinal) ? Go("cotrade:" + act.Substring(6))
                        : act.StartsWith("deal ", StringComparison.Ordinal) && Companies.Find(Number(act, 5)) != null ? AcceptDeal(player, Companies.Find(Number(act, 5))) : null;
            }
        }

        private MenuPage CratePage(LifePlayer player, string arg)
        {
            Crate c = Find(Number(arg, 0));
            MenuPage page = new MenuPage { title = "Crate" };
            if (c == null || c.place != CratePlace.Ground)
            {
                return page.Line("It is gone.");
            }
            page.text = ItemService.Amount(c.item, c.amount) + " of " + Whose(c) + ".";
            return page.Item("Pick it up", "pick", Items.Find(c.item)).Button("Leave it", "leave");
        }

        private MenuPage CargoPage(LifePlayer player)
        {
            CargoSpace? space = SpaceNear(player);
            MenuPage page = new MenuPage { title = "Cargo" };
            if (!space.HasValue || !space.Value.open)
            {
                return page.Line(space.HasValue ? "It is locked." : "Stand at the back of a vehicle.").Button("Back", "back");
            }
            page.text = space.Value.name + ": " + InVehicle(space.Value.vehicle) + " of " + space.Value.room + " crates.";
            foreach (Crate c in crates.Values)
            {
                if (c.place == CratePlace.Vehicle && c.holder == space.Value.vehicle)
                {
                    page.Item("Take out: " + ItemService.Amount(c.item, c.amount) + " of " + Whose(c), "take " + c.id, Items.Find(c.item));
                }
            }
            return page.Button("Back", "back");
        }

        private MenuPage PackPage(LifePlayer player)
        {
            IGoodsStore store = StoreFor(player);
            MenuPage page = new MenuPage { title = "Pack a crate" };
            if (store == null)
            {
                return page.Line("There is no storage near you.").Button("Back", "back");
            }
            page.text = "From " + (store.Main ? "the storage of " : string.Empty) + store.Name + ". A crate holds " + Rules.crate_items + ", or one box of furniture.";
            foreach (FreightOrder f in orders.Values)
            {
                if (store.Main && f.seller == store.Company.id && Drives(player.owner, f) && f.Open > 0)
                {
                    page.Item("For " + NameOf(f.buyer) + ": " + ItemService.Amount(f.item, f.Open) + " to fetch", "fetch " + f.id, Items.Find(f.item));
                }
            }
            if (store.Company.May(player.owner, Handles))
            {
                foreach (KeyValuePair<string, int> pair in store.Goods)
                {
                    page.Item("Pack " + ItemService.Amount(pair.Key, Math.Min(pair.Value, CrateMost(pair.Key))) + " (" + pair.Value + " there)", "pack " + pair.Key, Items.Find(pair.Key));
                }
            }
            return page.Button("Back", "back");
        }

        private string PackAct(LifePlayer player, string act, string typed)
        {
            string answer = act.StartsWith("fetch ", StringComparison.Ordinal) ? Collect(player, Order(Number(act, 6)), StoreFor(player))
                : act.StartsWith("pack ", StringComparison.Ordinal) ? Pack(player, StoreFor(player), act.Substring(5), int.MaxValue) : null;
            life.GoTo("freight");
            return answer;
        }

        // ---------------------------------------------------------------- orders and offers of a company

        private string Line(FreightOrder f, bool buying)
        {
            string way = f.way == FreightWay.Fetch ? "fetched by the buyer" : f.way == FreightWay.Courier ? "by the courier of the town" : f.way == FreightWay.Board ? "posted for drivers" : "by " + NameOf(f.carrier);
            string state = f.state == FreightState.Asked ? "waits for an answer" : f.state == FreightState.Accepted ? "accepted" : "on its way";
            return ItemService.Amount(f.item, f.amount) + (buying ? " from " + NameOf(f.seller) : " for " + NameOf(f.buyer)) + ", " + Money.Format(f.unit * f.amount) + ", " + way + ": " + state
                + (f.packed > 0 ? ", " + f.arrived + " there" : string.Empty);
        }

        private MenuPage TradePage(LifePlayer player, Company c)
        {
            MenuPage page = new MenuPage { title = c.name + ": trade", text = "In the account: " + Money.Format(CompanyWorld.Funds(c)) + "." };
            foreach (FreightOrder f in orders.Values)
            {
                if (f.seller == c.id)
                {
                    page.Line(Line(f, false));
                    if (f.packed == 0 && f.driver == 0)
                    {
                        if (f.state == FreightState.Asked)
                        {
                            page.Button("Accept this order", "accept " + f.id);
                        }
                        page.Button("Refuse this order", "refuse " + f.id, true);
                    }
                }
                if (f.buyer == c.id)
                {
                    page.Line(Line(f, true));
                    if (f.Travelling == 0 && f.driver == 0)
                    {
                        page.Button("Cancel this order", "cancel " + f.id, true);
                    }
                }
            }
            page.Button("What we sell to companies (" + OffersOf(c.id).Count + ")", "offers");
            foreach (Company other in Companies.All)
            {
                if (OffersOf(other.id).Count > 0 && Deal(c.id, other.id))
                {
                    page.Button("Order from " + other.name, "supplier " + other.id);
                }
            }
            page.Button("Ask the person in front of you for a supply deal", "ask");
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
            if (act.StartsWith("accept ", StringComparison.Ordinal))
            {
                return Accept(player, f);
            }
            if (act.StartsWith("refuse ", StringComparison.Ordinal))
            {
                return Refuse(player, f);
            }
            if (act.StartsWith("cancel ", StringComparison.Ordinal))
            {
                return Cancel(player, f);
            }
            if (act.StartsWith("supplier ", StringComparison.Ordinal))
            {
                return Go("cosupply:" + c.id + "." + act.Substring(9));
            }
            switch (act)
            {
                case "offers": return Go("cooffer:" + c.id);
                case "ask": return AskDeal(player, c);
                case "typed start": return SetDelivery(player, c, true, typed);
                case "typed km": return SetDelivery(player, c, false, typed);
                default: return Go("freight");
            }
        }

        private MenuPage OfferPage(Company c)
        {
            MenuPage page = new MenuPage { title = "What " + c.name + " sells", text = "Other companies with a deal can order this. Type a price for one, then choose what it is for; 0 stops it.", input = "Price for one, like 0.35" };
            HashSet<string> seen = new HashSet<string>();
            foreach (KeyValuePair<string, long> pair in OffersOf(c.id))
            {
                seen.Add(pair.Key);
                page.Item(Items.Find(pair.Key).name + "   " + Money.Format(pair.Value) + "   (worth " + Money.Format(Companies.WorthOf(pair.Key)) + ")", "typed offer " + pair.Key, Items.Find(pair.Key));
            }
            IGoodsStore store = new PremisesStore(Companies, c);
            foreach (KeyValuePair<string, int> pair in store.Goods)
            {
                if (seen.Add(pair.Key))
                {
                    page.Item("New: " + Items.Find(pair.Key).name + " (worth " + Money.Format(Companies.WorthOf(pair.Key)) + ")", "typed offer " + pair.Key, Items.Find(pair.Key));
                }
            }
            for (int i = 0; i < Items.All.Length && c.Can(Ability.Farms); i++)
            {
                ItemDef def = Items.All[i];
                if (def.star == 1 && HarbourPrice(def.id) > 0 && seen.Add(def.id))
                {
                    page.Item("New: " + def.name + " (worth " + Money.Format(Companies.WorthOf(def.id)) + ")", "typed offer " + def.id, def);
                }
            }
            return page.Button("Back", "back");
        }

        private string OfferAct(LifePlayer player, Company c, string act, string typed)
        {
            return act.StartsWith("typed offer ", StringComparison.Ordinal) ? Offer(player, c, act.Substring(12), typed) : Go("cotrade:" + c.id);
        }

        private MenuPage SupplyPage(Company buyer, Company seller)
        {
            MenuPage page = new MenuPage { title = "Order" };
            if (seller == null || !Deal(buyer.id, seller.id))
            {
                return page.Line("There is no deal with them.").Button("Back", "back");
            }
            page.title = "Order from " + seller.name;
            foreach (KeyValuePair<string, long> pair in OffersOf(seller.id))
            {
                ItemDef def = Items.Find(pair.Key);
                page.Item(def.name + "   " + Money.Format(pair.Value) + " each", "item " + def.index, def);
            }
            return page.Button("Back", "back");
        }

        private string SupplyAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = arg.Split('.');
            return act.StartsWith("item ", StringComparison.Ordinal) && parts.Length > 1 ? Go("coorder:" + parts[0] + "." + parts[1] + "." + act.Substring(5) + "." + CrateMost(Items.At((int)Number(act, 5))?.id)) : Go("cotrade:" + parts[0]);
        }

        private bool ReadOrder(string arg, out Company buyer, out Company seller, out ItemDef def, out int amount)
        {
            string[] parts = arg.Split('.');
            buyer = CompanyOf(arg, 0);
            seller = CompanyOf(arg, 1);
            def = parts.Length > 2 ? Items.At((int)Number(parts[2], 0)) : null;
            amount = parts.Length > 3 ? (int)Math.Min(Rules.most_order_items, Math.Max(1, Number(parts[3], 0))) : 1;
            return buyer != null && seller != null && def != null && OffersOf(seller.id).ContainsKey(def.id);
        }

        private MenuPage OrderPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Order" };
            if (!ReadOrder(arg, out Company buyer, out Company seller, out ItemDef def, out int amount))
            {
                return page.Line("That is not on offer any more.").Button("Back", "back");
            }
            long goods = OffersOf(seller.id)[def.id] * amount;
            float km = Km(seller, buyer);
            page.title = ItemService.Amount(def.id, amount);
            page.text = "From " + seller.name + " for " + Money.Format(goods) + ", " + km.ToString("0.0", CultureInfo.InvariantCulture) + " km away. The money is set apart, and goes to them when the goods leave their storage.";
            page.input = "Number, or an amount like 12.50";
            page.Button("Change the number", "typed amount");
            // What is on the page goes along with the choice: nobody pays a price that they have not seen.
            long unit = OffersOf(seller.id)[def.id];
            page.Button("Fetch it yourself: " + Money.Format(goods), "way 0 0 " + unit + " 0", true);
            foreach (Company c in Companies.All)
            {
                long fee = c.Can(Ability.Delivers) ? Fee(FreightWay.Carrier, c.id, 0, seller, buyer) : -1;
                if (fee >= 0)
                {
                    page.Button("Brought by " + c.name + ": " + Money.Format(goods) + " + " + Money.Format(fee), "way 1 " + c.id + " " + unit + " " + fee, true);
                }
            }
            page.Button("Post it for drivers, for the amount that you typed", "typed post " + unit, true);
            int minutes = Mathf.RoundToInt(Rules.courier_minutes + Rules.courier_minutes_per_km * km);
            long courier = Fee(FreightWay.Courier, 0, 0, seller, buyer);
            page.Button("Courier of the town, about " + minutes + " minutes: " + Money.Format(goods) + " + " + Money.Format(courier), "way 3 0 " + unit + " " + courier, true);
            return page.Button("Back", "back");
        }

        private const string NewPrice = "The price has changed. Have another look.";

        private string OrderAct(LifePlayer player, string arg, string act, string typed)
        {
            if (!ReadOrder(arg, out Company buyer, out Company seller, out ItemDef def, out int amount) || act == "back")
            {
                return Go("cotrade:" + arg.Split('.')[0]);
            }
            if (act == "typed amount")
            {
                return int.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0 && n <= Rules.most_order_items
                    ? Go("coorder:" + buyer.id + "." + seller.id + "." + def.index + "." + n) : "Type a number from 1 to " + Rules.most_order_items + ".";
            }
            string answer;
            string[] parts = act.Split(' ');
            long unit = OffersOf(seller.id)[def.id];
            if (parts.Length == 3 && parts[0] == "typed" && parts[1] == "post")
            {
                if (!Money.TryParseEuros(typed, out long posted))
                {
                    return "Type what a driver gets for it, like 12.50.";
                }
                if (Number(parts[2], 0) != unit)
                {
                    return NewPrice;
                }
                answer = Buy(player, buyer, seller, def.id, amount, FreightWay.Board, 0, posted);
            }
            else
            {
                if (parts.Length != 5 || parts[0] != "way" || !int.TryParse(parts[1], out int way) || way != 0 && way != 1 && way != 3)
                {
                    return null;
                }
                long carrier = Number(parts[2], 0);
                if (Number(parts[3], 0) != unit || Number(parts[4], 0) != Fee((FreightWay)way, carrier, 0, seller, buyer))
                {
                    return NewPrice;
                }
                answer = Buy(player, buyer, seller, def.id, amount, (FreightWay)way, carrier, 0);
            }
            life.GoTo("cotrade:" + buyer.id);
            return answer;
        }

        // ---------------------------------------------------------------- the board of deliveries

        private MenuPage RidesPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Deliveries", text = "Fetch the goods at the supplier and bring them to the buyer. The guarantee is the worth of the goods: it comes back when they arrive." };
            foreach (FreightOrder f in orders.Values)
            {
                string text = ItemService.Amount(f.item, f.amount) + ", " + NameOf(f.seller) + " to " + NameOf(f.buyer) + ", "
                    + Km(Companies.Find(f.seller), Companies.Find(f.buyer)).ToString("0.0", CultureInfo.InvariantCulture) + " km, pays " + Money.Format(f.fee);
                if (f.way != FreightWay.Fetch && Drives(player.owner, f))
                {
                    page.Line("Yours: " + text + ". " + Math.Max(0, Math.Ceiling((f.due - life.Now()).TotalMinutes)) + " minutes left, " + f.Open + " to fetch, " + f.Travelling + " on the way.");
                    if (f.packed == 0)
                    {
                        page.Button("Give this delivery back", "back " + f.id, true);
                    }
                }
                else if (f.state == FreightState.Accepted && (f.way == FreightWay.Board || f.way == FreightWay.Carrier && Companies.Find(f.carrier) != null && Companies.Find(f.carrier).May(player.owner, Rights.Drive)))
                {
                    page.Button(text + ", guarantee " + Money.Format(Each(f) * f.Open) + (f.way == FreightWay.Carrier ? " (for " + NameOf(f.carrier) + ")" : string.Empty), "ride " + f.id, true);
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("There is nothing to bring now.");
            }
            return page.Button("Back", "home");
        }

        private string RidesAct(LifePlayer player, string act)
        {
            return act.StartsWith("ride ", StringComparison.Ordinal) ? TakeRide(player, Order(Number(act, 5))) : act.StartsWith("back ", StringComparison.Ordinal) ? DropRide(player, Order(Number(act, 5))) : Go("freight");
        }

        private MenuPage ExportPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "The harbour buys", text = "A limited number of each a day, for a low price. Bring it by the crate." };
            Crate mine = CarriedBy(player.owner);
            Company owner = mine != null ? Companies.Find(mine.company) : null;
            if (owner != null && HarbourPrice(mine.item) > 0)
            {
                page.Item("Sell your crate: " + ItemService.Amount(mine.item, Math.Min(mine.amount, HarbourLeft(mine.item))) + " for " + Money.Format(HarbourPrice(mine.item)) + " each", "sell " + owner.id, Items.Find(mine.item));
            }
            for (int i = 0; i < Items.All.Length; i++)
            {
                ItemDef def = Items.All[i];
                if (def.star == 1 && HarbourPrice(def.id) > 0)
                {
                    page.Line(def.name + "   " + Money.Format(HarbourPrice(def.id)) + "   (" + HarbourLeft(def.id) + " more today)");
                }
            }
            return page.Button("Back", "back");
        }
    }
}
