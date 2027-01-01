using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Characters;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Pictures;

namespace CityGame.Clothing
{
    /// <summary>
    /// The Clothes designer app of the phone. "designs": the own ones; "designs:new.2.1": choosing what to draw on; "designs:market" and "designs:old"; and one
    /// design: "design:12", or "design:12.3" for having pieces made for company 3. Drawing is in a window of the computer itself (see ClothEditor).
    /// </summary>
    public sealed partial class DesignWorld
    {
        private const int MostShown = 60;

        private void AddMenus()
        {
            life.AddMenu("designs", null, ListPage, (p, a, act, t) => ListAct(a, act));
            life.AddMenu("design", (p, a) => WhyNotSee(p, a), OnePage, OneAct);
        }

        private static long IdIn(string arg, int part = 0)
        {
            string[] parts = (arg ?? string.Empty).Split('.');
            return parts.Length > part && long.TryParse(parts[part], NumberStyles.None, CultureInfo.InvariantCulture, out long id) ? id : 0;
        }

        private string WhyNotSee(LifePlayer player, string arg)
        {
            Design d = Find(IdIn(arg));
            return d != null && (MayUse(player.owner, d) || d.rightCents > 0) ? null : "That design is not there.";
        }

        private List<Company> ShopsOf(long owner, bool own)
        {
            List<Company> list = life.Companies.With(owner, Rights.Order);
            list.RemoveAll(c => !c.Can(Ability.Dresses) || own && c.owner != owner);
            return list;
        }

        private static void Row(MenuPage page, Design d, string more)
        {
            page.rows.Add(new MenuRow { text = d.name + " (" + d.Kind.name.ToLowerInvariant() + ")" + more, act = "go design:" + d.id, picture = d.id });
        }

        private string Note(Design d)
        {
            return !Shown(d) ? "   hidden: reported" : d.rightCents > 0 ? "   right to use: " + Money.Format(d.rightCents) : string.Empty;
        }

        private MenuPage ListPage(LifePlayer player, string arg)
        {
            if (arg.StartsWith("new", StringComparison.Ordinal))
            {
                return NewPage(arg);
            }
            MenuPage page = new MenuPage { title = "Clothes designer" };
            if (arg == "market")
            {
                page.title = "Designs for sale";
                page.text = "From other players. You pay once, and may then have as many pieces made for your clothing shops as you like.";
                List<Design> sale = ForSale(player.owner);
                for (int i = 0; i < sale.Count && i < MostShown; i++)
                {
                    Row(page, sale[i], "   " + Money.Format(sale[i].rightCents) + "   from " + life.NameOf(sale[i].owner));
                }
                return (sale.Count == 0 ? page.Line("Nobody sells the right to a design now.") : page).Button("Back", "go designs");
            }
            if (arg == "old")
            {
                page.title = "Hidden designs";
                foreach (Design d in Of(player.owner, true))
                {
                    Row(page, d, string.Empty);
                }
                return page.Button("Back", "go designs");
            }
            List<Design> own = Of(player.owner);
            bool shop = ShopsOf(player.owner, true).Count > 0;
            page.text = own.Count + " of at most " + Rules.most_designs + " designs. Drawing is free. " + (shop ? "You pay when you have pieces made for your shop." : "To get a piece, order it at the counter of a clothing shop.");
            page.Button("Make a new design", "go designs:new");
            page.Button("Go on with a design that is not finished", "client:drafts");
            for (int i = 0; i < own.Count; i++)
            {
                Row(page, own[i], Note(own[i]));
            }
            List<Design> bought = Bought(player.owner);
            if (bought.Count > 0)
            {
                page.Line("From others, and you may use them:");
            }
            for (int i = 0; i < bought.Count && i < MostShown; i++)
            {
                Row(page, bought[i], "   from " + life.NameOf(bought[i].owner));
            }
            page.Button("Designs of others that are for sale", "go designs:market");
            if (Of(player.owner, true).Count > 0)
            {
                page.Button("Hidden designs", "go designs:old");
            }
            return page;
        }

        /// <summary>"new", "new.2" (a part of the body) and "new.2.1" (a kind).</summary>
        private static MenuPage NewPage(string arg)
        {
            string[] parts = arg.Split('.');
            MenuPage page = new MenuPage { title = "A new design", text = "What do you want to draw on?" };
            int slot = (int)IdIn(arg, 1);
            if (parts.Length < 2 || slot >= ClothesCatalog.SlotNames.Length)
            {
                for (int i = 0; i < ClothesCatalog.SlotNames.Length; i++)
                {
                    page.Button(ClothesCatalog.SlotNames[i], "go designs:new." + i);
                }
                return page.Button("Back", "go designs");
            }
            ClothesKind kind = parts.Length > 2 ? ClothesCatalog.At((ClothesSlot)slot, (int)IdIn(arg, 2)) : null;
            if (kind == null)
            {
                foreach (ClothesKind k in ClothesCatalog.Kinds)
                {
                    if ((int)k.slot == slot)
                    {
                        page.Item(k.name, "go designs:new." + slot + "." + k.number, Items.Find(ClothesCatalog.ItemOf(k, k.colours[0])));
                    }
                }
                return page.Button("Back", "go designs:new");
            }
            page.title = kind.name;
            page.text = "Which colour is under it? Where you draw nothing, this colour stays.";
            for (int i = 0; i < kind.colours.Length; i++)
            {
                string item = ClothesCatalog.ItemOf(kind, kind.colours[i]);
                page.Item(ColourOf(item), "client:design " + item, Items.Find(item));
            }
            return page.Button("Back", "go designs:new." + slot);
        }

        private static string ColourOf(string item)
        {
            string name = ClothesCatalog.ColourName(ClothesCatalog.ColourOf(item));
            return char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        private string ListAct(string arg, string act)
        {
            if (act.StartsWith("go ", StringComparison.Ordinal))
            {
                life.GoTo(act.Substring(3));
            }
            return null;
        }

        private MenuPage OnePage(LifePlayer player, string arg)
        {
            Design d = Find(IdIn(arg));
            Company shop = life.Companies.Find(IdIn(arg, 1));
            if (shop != null)
            {
                return MakePage(player, d, shop);
            }
            bool own = d.owner == player.owner;
            MenuPage page = new MenuPage { title = d.name, picture = d.id };
            page.text = d.Kind.name + ", drawn on " + ColourOf(d.item).ToLowerInvariant() + ". " + (own ? "Pieces made: " + d.made + "." : "From " + life.NameOf(d.owner) + ".")
                + (Shown(d) ? string.Empty : " Somebody reported it: nobody sees it, and no pieces can be made until an admin has looked at it.");
            page.Button("See it on a body", "client:look " + d.Piece(d.item));
            if (MayUse(player.owner, d))
            {
                foreach (Company c in ShopsOf(player.owner, false))
                {
                    if (MayUse(c.owner, d))
                    {
                        page.Button("Have pieces made for " + c.name, "go design:" + d.id + "." + c.id);
                    }
                }
            }
            else
            {
                List<Company> shops = ShopsOf(player.owner, true);
                page.text += " The right to use it costs " + Money.Format(d.rightCents) + ", once, for all clothing shops of one owner.";
                foreach (Company c in shops)
                {
                    page.Button("Buy the right, paid by " + c.name + ": " + Money.Format(d.rightCents), "right " + c.id + " " + d.rightCents, true);
                }
                if (shops.Count == 0)
                {
                    page.Line("You need a clothing shop of your own to use it.");
                }
            }
            if (own)
            {
                if (ShopsOf(player.owner, true).Count == 0)
                {
                    page.Line("One piece for yourself: order it at the counter of a clothing shop.");
                }
                page.input = "Another name, or a price like 25";
                page.Button("Use this name", "typed name");
                page.Button(d.rightCents > 0 ? "Change what other shops pay for the right to use it" : "Let other shops use it for this price", "typed price");
                if (d.rightCents > 0)
                {
                    page.Button("Stop selling the right to use it", "stop");
                }
                page.Button(d.hidden ? "Put it back in my list" : "Hide it from my list", "hide");
                if (d.made == 0 && d.rights.Count == 0)
                {
                    page.Button("Throw it away", "delete", true);
                }
            }
            return page.Button("Back", "go designs" + (MayUse(player.owner, d) ? string.Empty : ":market"));
        }

        private MenuPage MakePage(LifePlayer player, Design d, Company c)
        {
            MenuPage page = new MenuPage { title = "Pieces for " + c.name, picture = d.id };
            string key = d.Piece(d.item);
            page.text = Rules.crate_pieces + " pieces cost " + Money.Format(life.Companies.WholesalePrice(key) * Rules.crate_pieces) + ", brought to your shop. Town people pay at most " + Money.Format(life.Companies.MarketPrice(key))
                + " for one. In the account: " + Money.Format(CompanyWorld.Funds(c)) + ".";
            page.Button("In " + ColourOf(d.item).ToLowerInvariant() + ", as you drew it", "make " + d.item);
            int[] colours = d.Kind.colours;
            for (int i = 0; i < colours.Length; i++)
            {
                string item = ClothesCatalog.ItemOf(d.Kind, colours[i]);
                if (item != d.item)
                {
                    page.Item("In " + ColourOf(item).ToLowerInvariant(), "make " + item, Items.Find(item));
                }
            }
            return page.Button("Back", "go design:" + d.id);
        }

        private string OneAct(LifePlayer player, string arg, string act, string typed)
        {
            Design d = Find(IdIn(arg));
            string[] parts = act.Split(' ');
            switch (parts[0])
            {
                case "typed": return act == "typed name" ? Rename(player.owner, d, typed) : act == "typed price" ? Offer(player.owner, d, typed ?? string.Empty) : null;
                case "stop": return Offer(player.owner, d, null);
                case "hide":
                    string not = Hide(player.owner, d, !d.hidden);
                    if (not == null)
                    {
                        life.GoTo("designs");
                    }
                    return not;
                case "delete":
                    string no = Delete(player.owner, d);
                    if (no == null)
                    {
                        life.GoTo("designs");
                    }
                    return no ?? "It is gone.";
                case "right": return parts.Length == 3 ? BuyRight(player, d, IdIn(parts[1]), IdIn(parts[2])) : null;
                case "make": return parts.Length == 2 ? life.Companies.MakePieces(player, life.Companies.Find(IdIn(arg, 1)), d, parts[1]) : null;
                default: return ListAct(arg, act);
            }
        }

        /// <summary>For the menu about a person: what they wear can be reported, when a player drew it.</summary>
        public void PersonRows(LifePlayer player, LifePlayer near, MenuPage page)
        {
            if (near == null || near == player || near.uniform != 0)
            {
                return;
            }
            WornClothes look = life.Clothing.Of(near.owner).Look();
            for (int i = 0; i < WornClothes.Slots && look.HasDesign; i++)
            {
                Design d = Find(look.Design((ClothesSlot)i));
                if (d != null && Shown(d) && d.owner != player.owner)
                {
                    page.rows.Add(new MenuRow { text = "Look at the design on their " + d.Kind.name.ToLowerInvariant() + ", or report it", act = "design " + d.id, picture = d.id });
                }
            }
        }
    }
}
