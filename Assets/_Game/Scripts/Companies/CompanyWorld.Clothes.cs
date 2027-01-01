using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>Clothing shops: choosing kinds and colours at the harbour, dressing mannequins, and the fitting room. Racks work like shelves.</summary>
    public sealed partial class CompanyWorld
    {
        /// <summary>A mannequin counts when it wears at least so many things, and no more than so many mannequins count.</summary>
        private const int DressedThings = 3;
        private const int MostMannequins = 3;

        private ClothesRules Fashion => life.config.clothes;

        /// <summary>People save for a dear thing here and buy one at a time.</summary>
        private static bool SavesUp(Company c)
        {
            return c.Can(Ability.Builds) || c.Can(Ability.Dresses);
        }

        /// <summary>What counts as one thing to choose from: the same with other stars, or in another colour, is not more choice.</summary>
        private static string Choice(string item)
        {
            ClothesKind kind = ClothesCatalog.Of(item);
            return kind != null ? kind.id : WithoutStars(item);
        }

        /// <summary>How much more people like to walk in because of the mannequins: 1 is without.</summary>
        private float Dressed(Company c, Fitting stall)
        {
            int dressed = 0;
            for (int i = 0; stall == null && i < c.fittings.Count && dressed < MostMannequins; i++)
            {
                Fitting f = c.fittings[i];
                int things = 0;
                for (int p = 0; ShopFloor.IsMannequin(f.kind) && f.placed && p < f.places.Length; p++)
                {
                    things += f.places[p] != null ? 1 : 0;
                }
                dressed += things >= DressedThings ? 1 : 0;
            }
            return 1f + dressed * Fashion.mannequin_pull_percent / 100f;
        }

        /// <summary>Why a company cannot buy this at the harbour, or null.</summary>
        private string WhyNotImport(Company c, ItemDef def)
        {
            if (WholesalePrice(def.id) <= 0)
            {
                return "That is not sold here.";
            }
            if (def.clothes != null)
            {
                return c.Can(Ability.Dresses) ? null : "The harbour only sells clothes to clothing shops.";
            }
            if (IsPiece(def.id))
            {
                return c.Can(Ability.Builds) ? null : "The harbour only brings finished furniture to furniture companies.";
            }
            GoodsEntry goods = life.config.goods.Of(def.id);
            return goods != null && goods.grocer && !c.Can(Ability.Grocer) ? "The harbour only sells that to grocery shops. Order it from one." : null;
        }

        // ---------------------------------------------------------------- only new clothes are sold

        /// <summary>What is in this pocket, as a shop calls it: the number of an own design goes from the mark to the key.</summary>
        private static string KeyAt(Pack pack, int i)
        {
            string item = pack.ItemAt(i);
            return Items.Find(item)?.clothes != null ? DesignItem.With(item, ClothesMark.Design(pack.MarkAt(i))) : item;
        }

        /// <summary>How many somebody has that a shop can take: of clothes only new ones with the same design.</summary>
        private static int CountNew(Pack pack, string item)
        {
            if (Items.Find(item)?.clothes == null)
            {
                return pack.Count(item);
            }
            int fresh = 0;
            for (int i = 0; i < pack.Size; i++)
            {
                fresh += pack.ItemAt(i) != null && ClothesMark.Wear(pack.MarkAt(i)) == 0 && KeyAt(pack, i) == item ? pack.CountAt(i) : 0;
            }
            return fresh;
        }

        /// <summary>Sets how many new pieces there are at most. The answer says why there is nothing to put here.</summary>
        private static string WhyNotNew(Pack pack, string item, ref int most)
        {
            int fresh = CountNew(pack, item);
            most = Math.Min(most, fresh);
            return fresh == 0 ? "Somebody wore that already. Only new clothes can be sold." : null;
        }

        private static bool TakeNew(Pack pack, string item, int amount, LifeChange change, out int mark)
        {
            if (Items.Find(item).clothes == null)
            {
                return pack.Take(item, amount, change, out mark);
            }
            mark = 0;
            for (int i = 0; i < pack.Size && amount > 0; i++)
            {
                if (pack.ItemAt(i) != null && ClothesMark.Wear(pack.MarkAt(i)) == 0 && KeyAt(pack, i) == item)
                {
                    int part = Math.Min(amount, pack.CountAt(i));
                    pack.TakeFrom(i, part, change);
                    amount -= part;
                }
            }
            return amount == 0;
        }

        /// <summary>One price for all colours of a kind.</summary>
        private string SetPriceOfKind(LifePlayer player, Company c, string item, string typed)
        {
            ClothesKind kind = ClothesCatalog.Of(item);
            string answer = SetPrice(player, c, item, typed);
            for (int i = 0; kind != null && i < kind.colours.Length; i++)
            {
                SetPrice(player, c, ClothesCatalog.ItemOf(kind, kind.colours[i]), typed);
            }
            return kind != null && Money.TryParseEuros(typed, out long cents) && answer.Contains(" costs ") ? kind.name + " costs " + Money.Format(cents) + " in every colour now." : answer;
        }

        // ---------------------------------------------------------------- the harbour: "import:company.b.slot.kind", with "a" when the goods are taken along

        private static int PartOf(string[] parts, int at)
        {
            return parts.Length > at && int.TryParse(parts[at], NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : -1;
        }

        private MenuPage ImportPage(LifePlayer player, string arg)
        {
            string[] parts = arg.Split('.');
            Company c = FromArg(parts[0]);
            if (c == null || !c.May(player.owner, Rights.Order) || !c.Can(Ability.Dresses))
            {
                return new MenuPage { title = "Clothes", text = "The harbour only sells clothes to clothing shops." }.Button("Back", "back");
            }
            bool bring = parts.Length > 1 && parts[1] == "b";
            int slot = PartOf(parts, 2);
            ClothesKind kind = slot >= 0 && slot < ClothesCatalog.SlotNames.Length ? ClothesCatalog.At((ClothesSlot)slot, PartOf(parts, 3)) : null;
            MenuPage page = new MenuPage { title = "Clothes for " + c.name, text = "In the account: " + Money.Format(Funds(c)) + ". " + Fashion.crate_pieces + " of the same in a crate" + (bring ? ", brought to your shop." : ", to take along.") };
            if (slot < 0 || slot >= ClothesCatalog.SlotNames.Length)
            {
                for (int i = 0; i < ClothesCatalog.SlotNames.Length; i++)
                {
                    page.Button(ClothesCatalog.SlotNames[i], "in " + i);
                }
                return page.Button("Back", "back");
            }
            if (kind == null)
            {
                foreach (ClothesKind k in ClothesCatalog.Kinds)
                {
                    if ((int)k.slot == slot)
                    {
                        ItemDef first = Items.Find(ClothesCatalog.ItemOf(k, k.colours[0]));
                        page.Item(k.name + "   " + Money.Format(CrateCost(first, bring)) + " a crate   (sells for at most " + Money.Format(MarketPrice(first.id)) + ", lasts " + Fashion.Of(k).hours.ToString("0") + " hours)", "in " + k.number, first);
                    }
                }
                return page.Button("Back", "back");
            }
            page.title = kind.name;
            page.text = "One crate costs " + Money.Format(CrateCost(Items.Find(ClothesCatalog.ItemOf(kind, kind.colours[0])), bring)) + ". Town people pay at most " + Money.Format(Fashion.Of(kind).cents) + " for one. " + page.text;
            for (int i = 0; i < kind.colours.Length; i++)
            {
                ItemDef def = Items.Find(ClothesCatalog.ItemOf(kind, kind.colours[i]));
                string name = ClothesCatalog.ColourName(kind.colours[i]);
                page.Item(char.ToUpperInvariant(name[0]) + name.Substring(1) + "   (" + CratesLeft(c, def.id) + " crates left today)", "buy " + def.id, def);
            }
            return page.Button("Back", "back");
        }

        private string ImportAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = arg.Split('.');
            Company c = FromArg(parts[0]);
            if (c == null || !c.May(player.owner, Rights.Order) || !c.Can(Ability.Dresses))
            {
                life.GoTo("wholesale");
                return null;
            }
            bool bring = parts.Length > 1 && parts[1] == "b";
            if (act.StartsWith("in ", StringComparison.Ordinal) && int.TryParse(act.Substring(3), out int chosen) && parts.Length < 4)
            {
                life.GoTo("import:" + arg + (parts.Length < 2 ? ".a." : ".") + chosen);
            }
            else if (act.StartsWith("buy ", StringComparison.Ordinal))
            {
                return ClothesCatalog.Of(act.Substring(4)) == null ? null : BuyCrate(player, c, act.Substring(4), bring);
            }
            else if (act == "back")
            {
                life.GoTo(parts.Length > 2 ? "import:" + arg.Substring(0, arg.LastIndexOf('.')) : "wholesale:" + c.id + (bring ? ".b" : string.Empty));
            }
            return null;
        }

        // ---------------------------------------------------------------- mannequins: one place for every part of the body, never for sale

        private MenuPage MannequinPage(LifePlayer player, Company c, Fitting f, string more)
        {
            MenuPage page = new MenuPage { title = "Mannequin of " + c.name };
            bool runs = c.May(player.owner, Rights.Restock);
            if (runs && int.TryParse(more, out int place) && place >= 0 && place < f.places.Length)
            {
                return DressPage(page, player, c, f, place);
            }
            int things = 0;
            for (int i = 0; i < f.places.Length; i++)
            {
                StockPlace s = f.places[i];
                ItemDef def = s != null ? Items.Find(s.item) : null;
                things += def != null ? 1 : 0;
                string text = ClothesCatalog.SlotNames[i] + ": " + (def == null ? "nothing" : Items.NameOf(s.item) + PriceText(c, s.item));
                if (!runs && def != null)
                {
                    page.Line(text);
                }
                else if (runs && def != null)
                {
                    page.Item(text, "place " + i, s.item);
                }
                else if (runs)
                {
                    page.Button(text, "place " + i);
                }
            }
            if (!runs)
            {
                DesignRows(page, f);
            }
            page.text = runs ? "Dress it with new clothes. In the shop, a mannequin with " + DressedThings + " things or more brings more people from the town." : things > 0 ? "This is what it wears. Look for it on the racks." : "It wears nothing yet.";
            return page;
        }

        /// <summary>What a customer pays for the same thing on a rack, for the text at a mannequin.</summary>
        private static string PriceText(Company c, string item)
        {
            for (int i = 0; i < c.fittings.Count; i++)
            {
                for (int p = 0; c.fittings[i].kind == FittingKind.ClothesRack && p < c.fittings[i].places.Length; p++)
                {
                    StockPlace s = c.fittings[i].places[p];
                    if (s != null && s.item == item && s.price > 0)
                    {
                        return "   " + Money.Format(s.price) + (s.Free > 0 ? string.Empty : " (sold out)");
                    }
                }
            }
            return string.Empty;
        }

        private MenuPage DressPage(MenuPage page, LifePlayer player, Company c, Fitting f, int place)
        {
            page.title = ClothesCatalog.SlotNames[place] + " of the mannequin";
            StockPlace now = f.places[place];
            if (now != null)
            {
                page.text = "It wears: " + Items.NameOf(now.item) + ".";
                page.Button("Take it off and put it in the storage", "off " + place);
            }
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < c.fittings.Count; i++)
            {
                for (int p = 0; Stores(c.fittings[i].kind) && c.fittings[i].placed && p < c.fittings[i].places.Length; p++)
                {
                    StockPlace s = c.fittings[i].places[p];
                    ItemDef def = s != null && s.amount > 0 ? Items.Find(s.item) : null;
                    if (def?.clothes != null && (int)def.clothes.slot == place && seen.Add(s.item))
                    {
                        page.Item("From the storage crates: " + Items.NameOf(s.item), "crate " + s.item, s.item);
                    }
                }
            }
            seen.Clear();
            Pack pack = life.Items.PackOf(player.owner);
            for (int i = 0; i < pack.Size; i++)
            {
                ItemDef def = Items.Find(pack.ItemAt(i));
                if (def?.clothes != null && (int)def.clothes.slot == place && ClothesMark.Wear(pack.MarkAt(i)) == 0 && seen.Add(KeyAt(pack, i)))
                {
                    page.Item("From your pockets: " + Items.NameOf(KeyAt(pack, i)), "pocket " + KeyAt(pack, i), KeyAt(pack, i));
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("There is nothing in the storage crates or your pockets for this.");
            }
            return page.Button("Back", "back");
        }

        private string MannequinAct(LifePlayer player, Company c, Fitting f, string more, string act)
        {
            string key = "shelf:" + c.id + "." + f.id;
            if (act.StartsWith("go picture:", StringComparison.Ordinal))
            {
                life.GoTo(act.Substring(3));
                return null;
            }
            if (act == "back")
            {
                life.GoTo(key);
                return null;
            }
            if (!c.May(player.owner, Rights.Restock))
            {
                return null;
            }
            if (act.StartsWith("place ", StringComparison.Ordinal))
            {
                life.GoTo(key + "." + act.Substring(6));
                return null;
            }
            if (!int.TryParse(more, out int place) || place < 0 || place >= f.places.Length)
            {
                return null;
            }
            int space = act.IndexOf(' ');
            string from = space > 0 ? act.Substring(0, space) : string.Empty;
            return from == "off" ? Undress(c, f, place) : from == "crate" || from == "pocket" ? DressWith(player, c, f, place, act.Substring(space + 1), from == "pocket") : null;
        }

        private string Undress(Company c, Fitting f, int place)
        {
            StockPlace s = f.places[place];
            if (s == null)
            {
                return null;
            }
            if (CrateRoom(c, s.item) < s.amount)
            {
                return "The storage crates are full.";
            }
            LifeChange change = new LifeChange();
            f.places[place] = null;
            WritePlace(change, f, place);
            PutInCrates(change, c, s.item, s.amount, s.mark);
            life.Store(change);
            Floored(c);
            return Items.NameOf(s.item) + " is back in the storage.";
        }

        /// <summary>One new piece on the mannequin; what it wore goes back to the storage in the same change.</summary>
        private string DressWith(LifePlayer player, Company c, Fitting f, int place, string item, bool pocket)
        {
            ItemDef def = Items.Find(item);
            Pack pack = life.Items.PackOf(player.owner);
            if (def?.clothes == null || (int)def.clothes.slot != place)
            {
                return "That does not go there.";
            }
            int most = 1;
            if (pocket ? WhyNotNew(pack, item, ref most) != null : InCrates(c, item) < 1)
            {
                return "That is not there any more.";
            }
            StockPlace before = f.places[place];
            if (before != null && CrateRoom(c, before.item) < before.amount)
            {
                return "The storage crates are full.";
            }
            LifeChange change = new LifeChange();
            if (pocket)
            {
                TakeNew(pack, item, 1, change, out _);
            }
            else
            {
                TakeFromCrates(change, c, item, 1, out _);
            }
            if (before != null)
            {
                PutInCrates(change, c, before.item, before.amount, before.mark);
            }
            f.places[place] = new StockPlace { item = item, amount = 1 };
            WritePlace(change, f, place);
            if (pocket)
            {
                life.Items.Done(player.owner, change);
            }
            else
            {
                life.Store(change);
            }
            Floored(c);
            life.GoTo("shelf:" + c.id + "." + f.id);
            return "The mannequin wears it now: " + Items.NameOf(item, 0, true) + ".";
        }

        // ---------------------------------------------------------------- the fitting room

        private MenuPage FitRoomPage(LifePlayer player, string arg)
        {
            Read(arg, out Company c, out _, out _);
            MenuPage page = new MenuPage { title = "Fitting room", text = "Try on what is in your basket, or change into clothes that are yours." };
            if (player.uniform != 0)
            {
                return page.Line("Take off your work clothes first.");
            }
            Basket basket = BasketOf(player.client);
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; basket != null && basket.company == c && i < basket.lines.Count; i++)
            {
                ItemDef def = Items.Find(basket.lines[i].item);
                if (def.clothes != null && seen.Add(basket.lines[i].item))
                {
                    string item = basket.lines[i].item;
                    bool on = life.Clothing.Tries(player.client, item);
                    page.Item((on ? "Take off again: " : "Try on: ") + Items.NameOf(item) + "   " + Money.Format(basket.lines[i].price), (on ? "stop " : "try ") + item, item);
                }
            }
            life.Clothing.ChangeRows(page, player);
            if (page.rows.Count == 0)
            {
                page.Line("Take something from a rack first.");
            }
            if (c.May(player.owner, Rights.Manage))
            {
                page.Button("Fittings: put down, move, pick up", "fit");
            }
            return page;
        }

        private string FitRoomAct(LifePlayer player, string arg, string act, string typed)
        {
            Read(arg, out Company c, out Fitting f, out _);
            if (f.kind != FittingKind.FittingRoom)
            {
                return null;
            }
            if (act == "fit")
            {
                life.GoTo("fit:" + c.id);
                return null;
            }
            if (player.uniform != 0)
            {
                return "Take off your work clothes first.";
            }
            if (act.StartsWith("stop ", StringComparison.Ordinal))
            {
                life.Clothing.StopTrying(player.client, act.Substring(5));
                return "You hang it back over your arm.";
            }
            if (act.StartsWith("try ", StringComparison.Ordinal))
            {
                string item = act.Substring(4);
                Basket basket = BasketOf(player.client);
                return basket == null || basket.company != c || !basket.lines.Exists(l => l.item == item) ? "That is not in your basket any more." : life.Clothing.Try(player.client, item);
            }
            return life.Clothing.ChangeAct(player, act);
        }
    }
}
