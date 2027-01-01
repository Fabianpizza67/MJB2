using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Companies
{
    /// <summary>The wholesale desk in the harbour office: crates of what the supermarket sells, to take along or brought to the shop.</summary>
    public sealed partial class CompanyWorld
    {
        private void AddWholesaleMenus()
        {
            life.AddMenu("import", (p, a) => life.CanReach(p.client, DeskKind.Wholesale) ? life.Blocked(p.client) : "Walk up to the wholesale desk first.", ImportPage, ImportAct);
            life.AddMenu("importpieces", (p, a) => life.CanReach(p.client, DeskKind.Wholesale) ? life.Blocked(p.client) : "Walk up to the wholesale desk first.", PieceImportPage, PieceImportAct);
            life.AddMenu("wholesale", (p, a) => life.CanReach(p.client, DeskKind.Wholesale) ? life.Blocked(p.client) : "Walk up to the wholesale desk first.", WholesalePage, WholesaleAct);
        }

        private int CrateSize(ItemDef def)
        {
            return def.clothes != null ? Fashion.crate_pieces : IsPiece(def.id) ? Furnish.import_pieces : def.stack == 1 ? 1 : def.crate > 0 ? def.crate : Rules.wholesale_crate_items;
        }

        private int CratesLeft(Company c, string item)
        {
            int had = c.bought.TryGetValue(item, out CratesBought b) && b.day == Today ? b.crates : 0;
            return Math.Max(0, Rules.wholesale_crates_per_day - had);
        }

        private MenuPage WholesalePage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Wholesale" };
            string[] parts = arg.Split('.');
            Company c = FromArg(parts[0]);
            if (c == null || !c.May(player.owner, Rights.Order))
            {
                page.text = "Goods by the crate are only for companies. Plain furniture is for everybody.";
                page.Button("Sell a crate to the harbour", "export");
                page.Button("Furniture for your home", "go harbourhome");
                foreach (Company mine in With(player.owner, Rights.Order))
                {
                    page.Button("Order for " + mine.name, "for " + mine.id);
                }
                return page.rows.Count > 2 ? page : page.Line("You do not order for a company. You can start one at the town hall.");
            }
            bool bring = parts.Length > 1;
            page.title = "Wholesale for " + c.name;
            page.text = "In the account: " + Money.Format(Funds(c)) + ". " + (bring ? "Brought to the storage crates of your shop for " + Rules.delivery_percent.ToString("0.#") + "% more, in about "
                + Math.Max(1, (int)Math.Round(Rules.delivery_minutes)) + " minutes." : "You take the goods along yourself.");
            page.Button(bring ? "Change to: take it along" : "Change to: bring it to the shop (+" + Rules.delivery_percent.ToString("0.#") + "%)", "how");
            if (c.Can(Ability.Dresses))
            {
                page.Button("Clothes: choose the kind and the colour", "clothes");
            }
            if (c.Can(Ability.Builds))
            {
                page.Button("Finished furniture, " + Furnish.import_pieces + " of the same at a time", "pieces");
            }
            for (int i = 0; i < Items.All.Length; i++)
            {
                ItemDef def = Items.All[i];
                if (def.clothes == null && !IsPiece(def.id) && WhyNotImport(c, def) == null)
                {
                    page.Item(CrateSize(def) + " x " + def.name + "   " + Money.Format(CrateCost(def, bring)) + "   (" + CratesLeft(c, def.id) + " crates left today)", "buy " + def.id, def);
                }
            }
            if (c.boxes[1].Count > 0)
            {
                page.Line("Ready for you: " + BoxText(c, 1));
                page.Button("Take what fits in your pockets", "take");
                foreach (KeyValuePair<string, Pile> pair in c.boxes[1])
                {
                    if (Items.Find(pair.Key).big)
                    {
                        page.Item("Take a crate of " + Items.Find(pair.Key).name.ToLowerInvariant() + " (" + pair.Value.amount + " here)", "crate " + pair.Key, Items.Find(pair.Key));
                    }
                }
            }
            for (int i = 0; i < c.orders.Count; i++)
            {
                page.Line("On its way: " + ItemService.Amount(c.orders[i].item, c.orders[i].amount));
            }
            return page.Button("Back", "back");
        }

        /// <summary>One crate, with the delivery when it is brought.</summary>
        public long CrateCost(ItemDef def, bool bring)
        {
            long goods = WholesalePrice(def.id) * CrateSize(def);
            return goods + (bring ? CompanyRules.Part(goods, Rules.delivery_percent) : 0);
        }

        private string WholesaleAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "export")
            {
                life.GoTo("export");
                return null;
            }
            if (act.StartsWith("for ", StringComparison.Ordinal))
            {
                life.GoTo("wholesale:" + act.Substring(4));
                return null;
            }
            if (act == "go harbourhome")
            {
                life.GoTo("harbourhome");
                return null;
            }
            string[] parts = arg.Split('.');
            Company c = FromArg(parts[0]);
            if (c == null || act == "back")
            {
                life.GoTo("wholesale");
                return null;
            }
            bool bring = parts.Length > 1;
            if (act == "how")
            {
                life.GoTo("wholesale:" + c.id + (bring ? string.Empty : ".b"));
                return null;
            }
            if (act == "clothes" && c.Can(Ability.Dresses))
            {
                life.GoTo("import:" + c.id + (bring ? ".b" : ".a"));
                return null;
            }
            if (act == "pieces" && c.Can(Ability.Builds))
            {
                life.GoTo("importpieces:" + c.id + (bring ? ".b" : ".a"));
                return null;
            }
            if (!c.May(player.owner, Rights.Order))
            {
                return null;
            }
            return act == "take" ? EmptyBox(player, c, 1, false) : act.StartsWith("crate ", StringComparison.Ordinal) ? life.Freight.PackBox(player, c, act.Substring(6)) : act.StartsWith("buy ", StringComparison.Ordinal) ? BuyCrate(player, c, act.Substring(4), bring) : null;
        }

        public string BuyCrate(LifePlayer player, Company c, string item, bool bring)
        {
            ItemDef def = Items.Find(item);
            if (!c.May(player.owner, Rights.Order) || def == null)
            {
                return "That is not sold here.";
            }
            string not = WhyNotImport(c, def);
            if (not != null)
            {
                return not;
            }
            if (c.frozen || c.closed)
            {
                return c.closed ? ClosedText(c) : "The town froze this company.";
            }
            if (bring && (c.premises == null || !c.Has(FittingKind.Crate, true)))
            {
                return "To have it brought, rent a building first: it comes with storage.";
            }
            if (CratesLeft(c, item) <= 0)
            {
                return "That was all for " + c.name + " today. Tomorrow there is more.";
            }
            // Only what the harbour has: an own design is made somewhere else, by who may use it.
            return item != def.id ? "That is not sold here." : PayCrate(player, c, item, CrateCost(def, bring), bring, "Wholesale: " + def.name.ToLowerInvariant(), out _);
        }

        /// <summary>A crate that may be bought: the account of the company pays, and it comes, or waits at the harbour.</summary>
        private string PayCrate(LifePlayer player, Company c, string item, long cents, bool bring, string reason, out bool paid)
        {
            paid = false;
            ItemDef def = Items.Find(item);
            LifeChange change = new LifeChange();
            Ready(c.Account);
            if (!Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, cents, reason, change))
            {
                return NotEnough(c, cents) + " Put money in with the bank app.";
            }
            paid = true;
            string today = Today;
            if (!c.bought.TryGetValue(item, out CratesBought had) || had.day != today)
            {
                c.bought[item] = had = new CratesBought { day = today };
            }
            had.crates++;
            change.Write(LifeTables.Bought, c.id, item, today, had.crates);
            int number = CrateSize(def);
            if (bring)
            {
                CompanyOrder order = new CompanyOrder { id = nextOrder++, item = item, amount = number, paid = cents, at = life.Now(), due = life.Now().AddMinutes(Rules.delivery_minutes) };
                c.orders.Add(order);
                change.Write(LifeTables.Orders, order.id, c.id, item, number, cents, order.at, order.due);
            }
            else
            {
                AddToBox(change, c, 1, item, number, Marks.Fresh(def, life.Now()));
            }
            Book(change, c, "wholesale", -cents, 0, player.owner, ItemService.Amount(item, number) + (bring ? ", brought" : string.Empty));
            CompanyDay day = DayOf(c.id, today);
            day.wholesale += cents;
            WriteDay(change, day);
            life.Store(change);
            Refresh(c);
            return bring ? "Ordered. It comes to your shop in about " + Math.Max(1, (int)Math.Round(Rules.delivery_minutes)) + " minutes." : def.big ? "It is ready. Take it along in a crate." : "Your crate is ready. Take what fits in your pockets; the rest waits here.";
        }

        private readonly List<CompanyOrder> arrived = new List<CompanyOrder>();

        /// <summary>Deliveries that are due: in the crates of the shop, and what does not fit waits at the harbour.</summary>
        private void OrdersSecond()
        {
            TakenSecond();
            foreach (Company c in companies.Values)
            {
                if (c.orders.Count == 0)
                {
                    continue;
                }
                arrived.Clear();
                for (int i = 0; i < c.orders.Count; i++)
                {
                    if (life.Now() >= c.orders[i].due)
                    {
                        arrived.Add(c.orders[i]);
                    }
                }
                for (int i = 0; i < arrived.Count; i++)
                {
                    Arrive(c, arrived[i]);
                }
            }
        }

        private void Arrive(Company c, CompanyOrder order)
        {
            LifeChange change = new LifeChange();
            int fresh = Marks.Fresh(Items.Find(order.item), life.Now());
            int fits = c.premises != null ? Math.Min(order.amount, CrateRoom(c, order.item)) : 0;
            if (fits > 0)
            {
                PutInCrates(change, c, order.item, fits, fresh);
            }
            AddToBox(change, c, 1, order.item, order.amount - fits, fresh);
            c.orders.Remove(order);
            change.Delete(LifeTables.Orders, order.id);
            life.Store(change);
            Floored(c);
            Refresh(c);
            life.TellOwner(c.owner, "Delivery for " + c.name + ": " + ItemService.Amount(order.item, order.amount)
                + (fits == order.amount ? " in the storage crates." : ". " + (order.amount - fits) + " did not fit and wait at the wholesale desk."));
        }
    }
}
