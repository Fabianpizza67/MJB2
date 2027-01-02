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
            life.AddMenu("crate", null, CratePage, (p, a, act, t) => act == "pick" ? PickFrom(p, Number(a, 0)) : act.StartsWith("thing ", StringComparison.Ordinal) ? FromCrate(p, Find(Number(a, 0)), act) : act == "bin" ? Bin(p, Number(a, 0)) : act == "one" || act == "all" ? Grab(p, Number(a, 0), act == "one" ? 1 : int.MaxValue) : Go(string.Empty));
        }

        /// <summary>With the crate in the arms the page has nothing more to say, and while it is open G would not put the crate down.</summary>
        private string PickFrom(LifePlayer player, long id)
        {
            string answer = PickUp(player, id);
            Crate c = Find(id);
            return c != null && c.place == CratePlace.Carried && c.holder == player.owner ? Said(answer) : answer;
        }

        /// <summary>Something out of a closet or a moving box that is packed: in the own arms, or an own crate that stands close by.</summary>
        private string FromCrate(LifePlayer player, Crate c, string act)
        {
            Vector3? here = life.Where(player.client);
            bool mine = c != null && here.HasValue && (c.place == CratePlace.Carried ? c.holder == player.owner : c.place == CratePlace.Ground && ClaimOf(player, c) == CrateClaim.Own && (here.Value - c.at).sqrMagnitude < ItemService.DropReach * ItemService.DropReach);
            return mine ? life.Blocked(player.client) ?? life.Housing.TakeCrated(player, c, act) : "It is not here.";
        }

        private string Said(string answer)
        {
            life.GoTo(string.Empty);
            return answer;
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
                    page.Button((store.Main ? "Give it to " : "Put what is in it on ") + store.Name, "empty");
                }
                page.Button("Put it down", "down");
                if (life.Housing.CanUnpack(player) == null)
                {
                    page.Button("Unpack it and choose a place", "unpack");
                }
                life.Housing.CratedRows(page, mine.piece);
                if (!Items.Find(mine.item).big)
                {
                    page.Button("Break it open and fill your pockets", "open", true);
                }
            }
            else
            {
                page.text = "Crates, orders between companies and deliveries. What to do next is in the corner of your screen, with a marker at the place.";
                Vector3? here = life.Where(player.client);
                foreach (Crate c in here.HasValue ? Near(here.Value, ItemService.DropReach) : None)
                {
                    if (page.rows.Count < 12)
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
                    page.Button("Pack a crate from the goods of " + store.Name, "pack");
                }
            }
            page.Button("Deliveries", "deliveries");
            foreach (Company c in Companies.With(player.owner, Rights.Order | Rights.Prices))
            {
                if (c.May(player.owner, Rights.Order))
                {
                    page.Button("Order something for " + c.name, "buy " + c.id);
                }
                page.Button(c.name + ": orders and offers" + (Waits(c) > 0 ? "   (" + Waits(c) + " to pack)" : string.Empty), "trade " + c.id);
            }
            return page;
        }

        private int Waits(Company c)
        {
            int n = 0;
            foreach (FreightOrder f in orders.Values)
            {
                n += f.seller == c.id && f.way != FreightWay.Courier && ToPack(f) > 0 ? 1 : 0;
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
                case "unpack":
                    life.GoTo(string.Empty);
                    return life.Housing.Build(player.client, true);
                case "cargo":
                case "pack":
                case "deliveries": return Go(act);
                default:
                    return act.StartsWith("pick ", StringComparison.Ordinal) ? PickUp(player, Number(act, 5))
                        : act.StartsWith("thing ", StringComparison.Ordinal) ? FromCrate(player, CarriedBy(player.owner), act)
                        : act.StartsWith("trade ", StringComparison.Ordinal) ? Go("cotrade:" + act.Substring(6))
                        : act.StartsWith("buy ", StringComparison.Ordinal) ? Go("cobuy:" + act.Substring(4)) : null;
            }
        }

        private MenuPage PackPage(LifePlayer player)
        {
            IGoodsStore store = StoreFor(player);
            MenuPage page = new MenuPage { title = "Pack a crate" };
            if (store == null)
            {
                return page.Line("There are no goods of a company near you.").Button("Back", "back");
            }
            page.text = "From the crates of " + store.Name + ". A full crate holds " + Rules.crate_items + ", or one box of furniture.";
            OrderRows(page, player, store);
            if (store.Company.May(player.owner, Handles))
            {
                foreach (KeyValuePair<string, int> pair in store.Goods)
                {
                    page.Item("Pack without an order: " + ItemService.Amount(pair.Key, Math.Min(pair.Value, CrateMost(pair.Key))) + "   (" + pair.Value + " there)", "pack " + pair.Key, Items.Find(pair.Key));
                }
            }
            else if (page.rows.Count == 0)
            {
                page.Line("Nothing here waits for you.");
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

        /// <summary>One row for every order that this person can pack a crate for at this storage.</summary>
        private void OrderRows(MenuPage page, LifePlayer player, IGoodsStore store)
        {
            foreach (FreightOrder f in orders.Values)
            {
                bool drives = Drives(player.owner, f);
                int open = drives ? f.Open : ToPack(f);
                if (store.Main && f.seller == store.Company.id && f.way != FreightWay.Courier && open > 0 && (drives || store.Company.May(player.owner, Handles)))
                {
                    page.Item((drives ? "Take a crate for " : "Pack a crate for ") + NameOf(f.buyer) + ": " + ItemService.Amount(f.item, Math.Min(open, CrateMost(f.item))) + "   (" + CratesText(f.item, open) + " to go)", "fetch " + f.id, Items.Find(f.item));
                }
            }
        }

        /// <summary>The same choices on the page of a field or of a rack, for somebody who presses E there instead of at the marker.</summary>
        public void StoreRows(MenuPage page, LifePlayer player, Company c)
        {
            IGoodsStore store = StoreFor(player);
            if (store == null || store.Company != c)
            {
                return;
            }
            Crate mine = CarriedBy(player.owner);
            if (mine != null)
            {
                page.Item("Put your crate down here: " + ItemService.Amount(mine.item, mine.amount), "freight empty", Items.Find(mine.item));
                return;
            }
            int before = page.rows.Count;
            OrderRows(page, player, store);
            for (int i = before; i < page.rows.Count; i++)
            {
                page.rows[i].act = "freight " + page.rows[i].act;
            }
            if (c.May(player.owner, Handles) && store.Goods.Count > 0)
            {
                page.Button("Pack a crate", "freight page");
            }
        }

        /// <summary>A choice of <see cref="StoreRows"/>. False when it is something else.</summary>
        public bool StoreAct(LifePlayer player, string act, out string answer)
        {
            answer = null;
            if (!act.StartsWith("freight ", StringComparison.Ordinal))
            {
                return false;
            }
            string what = act.Substring(8);
            if (what == "page")
            {
                life.GoTo("pack");
                return true;
            }
            answer = what == "empty" ? Empty(player, StoreFor(player)) : what.StartsWith("fetch ", StringComparison.Ordinal) ? Collect(player, Order(Number(what, 6)), StoreFor(player)) : null;
            return true;
        }

        private MenuPage CratePage(LifePlayer player, string arg)
        {
            Crate c = Find(Number(arg, 0));
            MenuPage page = new MenuPage { title = "Crate" };
            if (c == null || c.place != CratePlace.Ground)
            {
                return page.Line("It is gone.");
            }
            CrateClaim claim = ClaimOf(player, c);
            page.text = What(c) + " of " + Whose(c) + "." + (claim == CrateClaim.Theft ? " Taking it is theft." : claim == CrateClaim.Free ? " It stood here so long that anybody may have it." : claim == CrateClaim.Own ? string.Empty : " " + WhyNotTake(player, c));
            if (claim != CrateClaim.Wait && claim != CrateClaim.Closed)
            {
                page.Item("Pick it up", "pick", Items.Find(c.item));
            }
            if (claim == CrateClaim.Own && MayGrab(player, c) && !Items.Find(c.item).big)
            {
                page.Button("Take 1 in your pockets", "one");
                page.Button("Take as many as fit in your pockets", "all");
            }
            if (claim == CrateClaim.Own)
            {
                life.Housing.CratedRows(page, c.piece);
            }
            if (c.item == Items.Spoiled && claim == CrateClaim.Own && MayGrab(player, c))
            {
                page.Button("Throw it away", "bin");
            }
            return page.Button("Leave it", "leave");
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
            foreach (Crate c in Of(inCar, space.Value.vehicle))
            {
                page.Item("Take out: " + What(c) + " of " + Whose(c), "take " + c.id, Items.Find(c.item));
            }
            return page.Button("Back", "back");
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
