using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>What is on the shelves and in the crates: filling, taking back and prices.</summary>
    public sealed partial class CompanyWorld
    {
        private void AddStockMenus()
        {
            life.AddMenu("shelf", AtFitting, ShelfPage, ShelfAct);
            life.AddMenu("place", AtPlace, PlacePage, PlaceAct);
        }

        /// <summary>Arguments like "12.34" (company, fitting), "12.34.b" (as a customer) and "12.34.5" (a place on it).</summary>
        private bool Read(string arg, out Company c, out Fitting f, out string more)
        {
            string[] parts = arg.Split('.');
            c = parts.Length >= 2 ? FromArg(parts[0]) : null;
            f = c != null && IdOf(parts[1], out long id) ? c.FittingOf(id) : null;
            more = parts.Length > 2 ? parts[2] : string.Empty;
            return f != null;
        }

        private string AtFitting(LifePlayer player, string arg)
        {
            bool known = Read(arg, out Company c, out Fitting f, out _);
            if (known && f.kind == FittingKind.Stall)
            {
                MarketStall s = StallOf(f);
                return s == null ? "That is not here any more." : AtStall(player.client, s.index, MarketPlan.Reach) ? life.Blocked(player.client) : "Walk up to the stall first.";
            }
            if (!known || !f.placed || c.premises == null)
            {
                return "That is not here any more.";
            }
            Vector3? at = life.Where(player.client);
            Vector3 place = ShopFloor.World(ShopFloor.Of(c.premises.building), f, 0f);
            if (!at.HasValue || !InShop(player.client, c) || new Vector2(at.Value.x - place.x, at.Value.z - place.z).magnitude > ShopFloor.Reach)
            {
                return "Walk up to it first.";
            }
            return life.Blocked(player.client);
        }

        private string AtPlace(LifePlayer player, string arg)
        {
            string no = AtFitting(player, arg);
            if (no != null)
            {
                return no;
            }
            Read(arg, out Company c, out Fitting f, out string more);
            return !int.TryParse(more, out int place) || place < 0 || place >= f.places.Length ? "That is not here any more."
                : c.May(player.owner, Rights.Restock) || c.May(player.owner, Rights.Prices) ? null : "Only for people who work here.";
        }

        /// <summary>Customers take the goods from here themselves.</summary>
        private static bool Hand(FittingKind kind)
        {
            return kind == FittingKind.Shelf || kind == FittingKind.ClothesRack;
        }

        private static bool Runs(LifePlayer player, Company c)
        {
            return c.May(player.owner, Rights.Restock) || c.May(player.owner, Rights.Prices);
        }

        private MenuPage ShelfPage(LifePlayer player, string arg)
        {
            Read(arg, out Company c, out Fitting f, out string more);
            if (f.kind == FittingKind.Showroom)
            {
                return ShowroomPage(player, c, f, more == "b");
            }
            if (ShopFloor.IsMannequin(f.kind))
            {
                return MannequinPage(player, c, f, more);
            }
            if (Hand(f.kind) && (more == "b" || !Runs(player, c)))
            {
                return GoodsPage(player, c, f);
            }
            MenuPage page = new MenuPage { title = (ShopFloor.NameOf(f.kind) + " - ") + c.name };
            if (Stores(f.kind))
            {
                life.Freight.StoreRows(page, player, c);
            }
            if (!Runs(player, c))
            {
                return page.rows.Count > 0 ? page : page.Line("Only for people who work here.");
            }
            page.text = Sells(f.kind) ? "Choose a place to fill it or to set the price." : f.kind == FittingKind.Fridge ? "Food keeps longer in here. Shelves can be filled from it." : "Goods for later. Shelves can be filled from here.";
            for (int i = 0; i < f.places.Length; i++)
            {
                StockPlace s = f.places[i];
                ItemDef def = s != null ? Items.Find(s.item) : null;
                string text = i + 1 + ".  " + (def == null ? "empty" : Items.NameOf(s.item) + "   " + s.amount + (Sells(f.kind) ? "   " + Money.Format(s.price) : string.Empty));
                if (def == null)
                {
                    page.Button(text, "place " + i);
                }
                else
                {
                    page.Item(text, "place " + i, s.item);
                }
            }
            if (Hand(f.kind))
            {
                page.Button("Buy something from here", "buy");
            }
            if (f.kind == FittingKind.Stall)
            {
                page.Button("Back to the front of the stall", "stall");
            }
            return page;
        }

        private string ShelfAct(LifePlayer player, string arg, string act, string typed)
        {
            Read(arg, out Company c, out Fitting f, out string more);
            if (f.kind == FittingKind.Showroom)
            {
                return ShowroomAct(player, c, f, more == "b", act);
            }
            if (ShopFloor.IsMannequin(f.kind))
            {
                return MannequinAct(player, c, f, more, act);
            }
            if (life.Freight.StoreAct(player, act, out string freight))
            {
                return freight;
            }
            if (act.StartsWith("go picture:", StringComparison.Ordinal))
            {
                life.GoTo(act.Substring(3));
                return null;
            }
            if (act.StartsWith("take ", StringComparison.Ordinal) && int.TryParse(act.Substring(5), out int place))
            {
                return TakeGoods(player, c, f, place, player.buyCount);
            }
            if (act == "number")
            {
                NextCount(player);
            }
            else if (act == "stall")
            {
                BackToStall(f);
            }
            else if (act.StartsWith("place ", StringComparison.Ordinal))
            {
                life.GoTo("place:" + c.id + "." + f.id + "." + act.Substring(6));
            }
            else if (act == "buy")
            {
                life.GoTo("shelf:" + c.id + "." + f.id + ".b");
            }
            else if (act == "back")
            {
                life.GoTo("shelf:" + c.id + "." + f.id);
            }
            return null;
        }

        // ---------------------------------------------------------------- one place

        private int MostAt(Fitting f, string item)
        {
            return f.kind == FittingKind.Showroom ? Furnish.showroom_amount : Stores(f.kind) ? CrateMost(item) : f.kind == FittingKind.Shelf ? Rules.shelf_place_amount : f.kind == FittingKind.ClothesRack ? Fashion.rack_place_amount : f.kind == FittingKind.Stall ? Market.place_amount : Rules.crate_place_amount;
        }

        private MenuPage PlacePage(LifePlayer player, string arg)
        {
            Read(arg, out Company c, out Fitting f, out string more);
            int place = int.Parse(more);
            StockPlace s = f.places[place];
            bool shelf = Hand(f.kind) || f.kind == FittingKind.Showroom;
            bool sells = Sells(f.kind);
            MenuPage page = new MenuPage { title = "Place " + (place + 1) };
            Pack pack = life.Items.PackOf(player.owner);
            if (s != null)
            {
                ItemDef def = Items.Find(s.item);
                page.text = Items.NameOf(s.item) + ": " + s.amount + " of at most " + MostAt(f, s.item) + (s.reserved > 0 ? ", " + s.reserved + " in a basket" : string.Empty) + "."
                    + (sells ? "\nPrice: " + Money.Format(s.price) + ". " + Hint(s.item) : string.Empty);
                int with = CountNew(pack, s.item);
                if (with > 0)
                {
                    page.Item("Put here from your pockets (you have " + with + ")", "put " + s.item, s.item);
                }
                if ((shelf || Stores(f.kind)) && Ready(c, f, s.item) > 0)
                {
                    page.Item("Fill up from the crates (" + Ready(c, f, s.item) + " there)", "fill " + s.item, def);
                }
                if (s.Free > 0 && def.big)
                {
                    page.Line(f.kind == FittingKind.Showroom ? "To move this, put it back in crates first, and carry one." : "To move this, pack it in a crate: Freight on your phone.");
                }
                else if (s.Free > 0)
                {
                    page.Item("Take 1 in your pockets", "one", def);
                    page.Item("Take as many as fit in your pockets", "all", def);
                }
                if (s.item == Items.Spoiled && s.Free > 0)
                {
                    page.Button("Throw it all away", "bin");
                }
                if (f.kind == FittingKind.Showroom && s.Free > 0)
                {
                    page.Button("Put all of it back in crates", "store");
                }
                if (s.amount == 0)
                {
                    page.Button("Use this place for something else", "clear");
                }
                if (sells && c.May(player.owner, Rights.Prices))
                {
                    page.input = "New price, like 1.25";
                    page.Button("Set this price for " + Items.NameOf(s.item, 0, true) + (HasStall(c) ? " in the shop and on the market" : " in the whole shop"), "typed price");
                    if (def.clothes != null && DesignItem.Of(s.item) == 0)
                    {
                        page.Button("Set this price for every colour of " + def.clothes.name.ToLowerInvariant(), "typed allprice");
                    }
                }
                return page.Button("Back", "back");
            }
            page.text = "Empty. What goes here?";
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < pack.Size; i++)
            {
                ItemDef def = Items.Find(pack.ItemAt(i));
                if (def != null && Suits(f.kind, def.id) && !def.police && !def.illegal && !def.contraband && def.use != "read" && (def.clothes == null || ClothesMark.Wear(pack.MarkAt(i)) == 0) && seen.Add(KeyAt(pack, i)))
                {
                    page.Item("From your pockets: " + ItemService.Amount(KeyAt(pack, i), CountNew(pack, KeyAt(pack, i))), "put " + KeyAt(pack, i), KeyAt(pack, i));
                }
            }
            bool filled = shelf || Stores(f.kind);
            foreach (KeyValuePair<string, int> pair in filled ? AtHand(c) : new SortedDictionary<string, int>())
            {
                if (Suits(f.kind, pair.Key) && Ready(c, f, pair.Key) > 0)
                {
                    page.Item("From the crates: " + ItemService.Amount(pair.Key, Ready(c, f, pair.Key)), "fill " + pair.Key, pair.Key);
                }
            }
            if (f.kind == FittingKind.Showroom)
            {
                return ModelRows(player, page).Button("Back", "back");
            }
            if (page.rows.Count == 0)
            {
                page.Line("You have nothing with you that can go here" + (filled ? ", and there are no crates with it." : "."));
            }
            return page.Button("Back", "back");
        }

        /// <summary>What the owner should know to choose a price.</summary>
        private string Hint(string item)
        {
            long market = MarketPrice(item);
            long buy = WholesalePrice(item);
            return market == 0 ? "Town people do not buy this." : (buy > 0 ? "Wholesale " + Money.Format(buy) + ", town " : "Town ") + "people pay at most " + Money.Format(market) + ". Cheaper sells faster.";
        }

        private string PlaceAct(LifePlayer player, string arg, string act, string typed)
        {
            Read(arg, out Company c, out Fitting f, out string more);
            int place = int.Parse(more);
            if (Housing.HousingWorld.PickGroup(player, act))
            {
                return null;
            }
            if (act == "back")
            {
                life.GoTo("shelf:" + c.id + "." + f.id);
                return null;
            }
            if (act == "typed allprice")
            {
                return f.places[place] == null ? null : SetPriceOfKind(player, c, f.places[place].item, typed);
            }
            if (act == "typed price")
            {
                return f.places[place] == null ? null : SetPrice(player, c, f.places[place].item, typed);
            }
            if (!c.May(player.owner, Rights.Restock))
            {
                return "You may set prices, but not move the goods.";
            }
            if (act.StartsWith("put ", StringComparison.Ordinal))
            {
                return PutGoods(player, c, f, place, act.Substring(4), int.MaxValue);
            }
            if (act.StartsWith("model ", StringComparison.Ordinal))
            {
                return ShowModel(c, f, place, act.Substring(6));
            }
            if (act.StartsWith("fill ", StringComparison.Ordinal))
            {
                return FillFromCrates(c, f, place, act.Substring(5));
            }
            if (act == "bin")
            {
                return ThrowAway(c, f, place);
            }
            if (act == "store")
            {
                return BackInCrates(c, f, place);
            }
            if (act == "clear" && f.places[place] != null && f.places[place].amount == 0)
            {
                f.places[place] = null;
                LifeChange change = new LifeChange();
                WritePlace(change, f, place);
                life.Store(change);
                Floored(c);
                return null;
            }
            return act == "one" || act == "all" ? TakeBack(player, c, f, place, act == "one" ? 1 : int.MaxValue) : null;
        }

        /// <summary>Goods from the pockets on a shelf or in a crate: as many as there are and as fit.</summary>
        public string PutGoods(LifePlayer player, Company c, Fitting f, int place, string item, int most)
        {
            ItemDef def = Items.Find(item);
            Pack pack = life.Items.PackOf(player.owner);
            StockPlace s = f.places[place];
            if (def == null || pack.Count(def.id) == 0 || !Suits(f.kind, item) || s != null && s.item != item)
            {
                return "That does not go here.";
            }
            // The number of a paper says which one it is: on a pile with others it would become another paper.
            string no = def.police || def.illegal || def.contraband || def.use == "read" ? "That cannot be sold." : life.Items.Keep(player.client, def);
            no = no ?? (def.clothes != null ? WhyNotNew(pack, item, ref most) : null);
            int part = Math.Min(Math.Min(pack.Count(def.id), most), MostAt(f, item) - (s != null ? s.amount : 0));
            if (no != null || part <= 0)
            {
                return no ?? "This place is full.";
            }
            LifeChange change = new LifeChange();
            if (!TakeNew(pack, item, part, change, out int mark))
            {
                return "You do not have that.";
            }
            AddTo(c, f, place, item, part, mark);
            WritePlace(change, f, place);
            life.Items.Done(player.owner, change);
            Floored(c);
            return ItemService.Amount(item, part) + (Sells(f.kind) ? (f.kind == FittingKind.Stall ? " on the stall for " : f.kind == FittingKind.ClothesRack ? " on the rack for " : " on the shelf for ") + Money.Format(f.places[place].price) + " each." : f.kind == FittingKind.Fridge ? " in the fridge." : " in the rack.");
        }

        /// <summary>Puts goods on a place. The mark is the one they have outside a fridge.</summary>
        internal void AddTo(Company c, Fitting f, int place, string item, int amount, int mark)
        {
            StockPlace s = f.places[place];
            if (s == null)
            {
                f.places[place] = s = new StockPlace { item = item, price = Sells(f.kind) ? FirstPrice(c, item) : 0 };
            }
            s.mark = Marks.Join(s.amount, s.mark, amount, MarkIn(f, mark));
            s.amount += amount;
        }

        /// <summary>The price something already has in this shop, or a little under the supermarket.</summary>
        private long FirstPrice(Company c, string item)
        {
            for (int i = 0; i < c.fittings.Count; i++)
            {
                for (int p = 0; Sells(c.fittings[i].kind) && p < c.fittings[i].places.Length; p++)
                {
                    StockPlace s = c.fittings[i].places[p];
                    if (s != null && s.item == item && s.price > 0)
                    {
                        return s.price;
                    }
                }
            }
            long market = MarketPrice(item);
            return market > 0 ? Math.Max(1, CompanyRules.Part(market, 90f)) : item == Items.Spoiled ? 0 : 100;
        }

        /// <summary>How many of something can be moved to this fitting: for a rack or a fridge only what stands in crates, not what lies in another rack.</summary>
        private int Ready(Company c, Fitting f, string item)
        {
            return Stores(f.kind) ? InLoose(c, item) : InCrates(c, item);
        }

        private string FillFromCrates(Company c, Fitting f, int place, string item)
        {
            StockPlace s = f.places[place];
            if (!Hand(f.kind) && f.kind != FittingKind.Showroom && !Stores(f.kind) || !Suits(f.kind, item) || s != null && s.item != item)
            {
                return null;
            }
            int part = Math.Min(Ready(c, f, item), MostAt(f, item) - (s != null ? s.amount : 0));
            if (part <= 0)
            {
                return s != null && s.amount >= MostAt(f, item) ? "This place is full." : "The crates have none left.";
            }
            LifeChange change = new LifeChange();
            TakeFromCrates(change, c, item, part, out int mark);
            AddTo(c, f, place, item, part, mark);
            WritePlace(change, f, place);
            life.Store(change);
            Floored(c);
            return ItemService.Amount(item, part) + (f.kind == FittingKind.Showroom ? " ready to sell." : f.kind == FittingKind.ClothesRack ? " on the rack." : f.kind == FittingKind.Fridge ? " in the fridge." : f.kind == FittingKind.Crate ? " in the rack." : " on the shelf.");
        }

        public string TakeBack(LifePlayer player, Company c, Fitting f, int place, int most)
        {
            StockPlace s = f.places[place];
            ItemDef def = s != null ? Items.Find(s.item) : null;
            int part = def == null ? 0 : Math.Min(Math.Min(most, s.Free), life.Items.PackOf(player.owner).Room(def));
            if (part <= 0)
            {
                return s != null && s.Free > 0 ? "Your pockets are full." : "There is nothing to take.";
            }
            LifeChange change = new LifeChange();
            life.Items.PackOf(player.owner).Put(def, part, change, DesignItem.Mark(s.item, MarkOut(f, s.mark)));
            s.amount -= part;
            WritePlace(change, f, place);
            life.Items.Done(player.owner, change);
            Floored(c);
            return ItemService.Amount(s.item, part) + " in your pockets.";
        }

        public string SetPrice(LifePlayer player, Company c, string item, string typed)
        {
            if (!c.May(player.owner, Rights.Prices))
            {
                return "You may not change prices.";
            }
            if (!Money.TryParseEuros(typed, out long cents) || cents < 1 || cents > Rules.max_price_cents)
            {
                return "Type a price from " + Money.Format(1) + " to " + Money.Format(Rules.max_price_cents) + ".";
            }
            LifeChange change = new LifeChange();
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; Sells(f.kind) && p < f.places.Length; p++)
                {
                    if (f.places[p] != null && f.places[p].item == item)
                    {
                        f.places[p].price = cents;
                        WritePlace(change, f, p);
                    }
                }
            }
            if (change.Empty)
            {
                return "There is none of that on the shelves.";
            }
            life.Store(change);
            Floored(c);
            life.Notify(player.owner, LifeView.Phone);
            return Items.NameOf(item) + " costs " + Money.Format(cents) + " now.";
        }
    }
}
