using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Characters;
using CityGame.Clothing;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>Clothing shops and designs of players: having pieces made for the shop, paying a designer for the right to use one, and making one piece for a customer.</summary>
    public sealed partial class CompanyWorld
    {
        /// <summary>Some pieces of a design for the shop, in one colour of the kind. They come like goods from the harbour.</summary>
        public string MakePieces(LifePlayer player, Company c, Design d, string item)
        {
            if (c == null || d == null || !c.May(player.owner, Rights.Order) || !c.Can(Ability.Dresses))
            {
                return "Only a clothing shop can have clothes made.";
            }
            if (!life.Designs.MayUse(c.owner, d))
            {
                return "The owner of " + c.name + " may not use this design.";
            }
            ItemDef def = Items.Find(item);
            if (def == null || def.id != item || def.clothes != d.Kind)
            {
                return "It is not made in that colour.";
            }
            if (!life.Designs.Shown(d))
            {
                return "Somebody reported this design. No pieces can be made until an admin has looked at it.";
            }
            if (c.frozen || c.closed)
            {
                return c.closed ? ClosedText(c) : "The town froze this company.";
            }
            if (c.premises == null || !c.Has(FittingKind.Crate, true))
            {
                return "Rent a building first: it comes with storage for the pieces.";
            }
            string key = d.Piece(item);
            if (CratesLeft(c, key) <= 0)
            {
                return "That was all for " + c.name + " today. Tomorrow more can be made.";
            }
            string answer = PayCrate(player, c, key, WholesalePrice(key) * Fashion.crate_pieces, true, "Clothes made: " + Items.NameOf(key, 0, true), out bool paid);
            if (paid)
            {
                LifeChange change = new LifeChange();
                life.Designs.Count(change, d, Fashion.crate_pieces);
                life.Store(change);
            }
            return answer;
        }

        /// <summary>The right to use a design, from the account of a shop to the bank account of who drew it, also when that player is not here. Null when paid.</summary>
        internal string PayDesigner(Company c, Design d, long cents, long buyer, LifeChange change)
        {
            if (c.frozen || c.closed)
            {
                return c.closed ? ClosedText(c) : "The town froze this company.";
            }
            string to = life.OpenAccount(d.owner);
            Ready(c.Account);
            if (!Move(c.Account, MoneyKind.Bank, to, MoneyKind.Bank, cents, "Right to use a design: " + Cut(d.name), change))
            {
                return NotEnough(c, cents) + " Put money in with the bank app.";
            }
            Book(change, c, "design", -cents, 0, buyer, "Right to use the design \"" + d.name + "\"");
            return null;
        }

        private static string Cut(string name)
        {
            return name.Length > 30 ? name.Substring(0, 30) : name;
        }

        /// <summary>Every own design that hangs here can be looked at closely, and reported.</summary>
        private void DesignRows(MenuPage page, Fitting f)
        {
            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < f.places.Length; i++)
            {
                int design = f.places[i] != null && f.places[i].amount > 0 ? DesignItem.Of(f.places[i].item) : 0;
                Design d = design != 0 && seen.Add(design) ? life.Designs.Find(design) : null;
                if (d != null && life.Designs.Shown(d))
                {
                    page.rows.Add(new MenuRow { text = "Look at the design \"" + d.name + "\", or report it", act = "go picture:" + d.id + ":world", picture = d.id });
                }
            }
        }

        // ---------------------------------------------------------------- one piece for a customer: "ownmade:company.register"

        /// <summary>What a shop asks for one piece of somebody's own design.</summary>
        public long OwnMadeCents(Design d)
        {
            return Math.Max(1, CompanyRules.Part(Fashion.Of(d.Kind).cents, Fashion.design_order_percent));
        }

        private void OwnMadeRow(MenuPage page, LifePlayer player, Company c)
        {
            if (c.Can(Ability.Dresses))
            {
                page.Button("Have a piece made of your own design", "ownmade");
            }
        }

        private MenuPage OwnMadePage(LifePlayer player, string arg)
        {
            Read(arg, out Company c, out Fitting f, out _);
            MenuPage page = new MenuPage { title = "Your own design", text = "The shop makes one piece for you, in the colour that you drew it on. You pay here and get it at once." };
            string no = WhyNoOwnMade(c, f);
            if (no != null)
            {
                return page.Line(no).Button("Back", "back");
            }
            List<Design> own = life.Designs.Of(player.owner);
            for (int i = 0; i < own.Count; i++)
            {
                if (life.Designs.Shown(own[i]))
                {
                    long cents = OwnMadeCents(own[i]);
                    page.rows.Add(new MenuRow { text = own[i].name + " (" + own[i].Kind.name.ToLowerInvariant() + ")   " + Money.Format(cents), act = "make " + own[i].id + " " + cents, sure = true, picture = own[i].id });
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("You have no design yet. Draw one with the Clothes designer app on your phone. That is free.");
            }
            return page.Button("Back", "back");
        }

        private string WhyNoOwnMade(Company c, Fitting f)
        {
            return f.kind != FittingKind.Register || !c.Can(Ability.Dresses) ? "That is not done here." : !IsOpen(c) ? "The shop is closed." : c.frozen ? "The town froze this company: nothing can be sold now." : WhyNoCashier(c);
        }

        private string OwnMadeAct(LifePlayer player, string arg, string act, string typed)
        {
            Read(arg, out Company c, out Fitting f, out _);
            string[] parts = act.Split(' ');
            if (parts[0] != "make" || parts.Length != 3)
            {
                life.GoTo("till:" + c.id + "." + f.id);
                return null;
            }
            Design d = long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long id) ? life.Designs.Find(id) : null;
            string no = WhyNoOwnMade(c, f);
            if (no != null || d == null || d.owner != player.owner)
            {
                return no ?? "A shop only makes your own designs for you.";
            }
            if (!life.Designs.Shown(d))
            {
                return "Somebody reported this design. No pieces can be made until an admin has looked at it.";
            }
            long cents = OwnMadeCents(d);
            if (parts[2] != cents.ToString(CultureInfo.InvariantCulture))
            {
                return "The price changed just now. Look at it again.";
            }
            string key = d.Piece(d.item);
            ItemDef def = Items.Find(d.item);
            Pack pack = life.Items.PackOf(player.owner);
            if (pack.Room(def) < 1)
            {
                return "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            no = PlayerPays(player, cents, player.payCash, c.Account, "Shop: " + c.name, change, out bool card);
            if (no != null)
            {
                return no;
            }
            // The customer paid more than the piece costs, so this is always there.
            long cost = Math.Min(cents, WholesalePrice(key));
            Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, cost, "Clothes made: " + def.name.ToLowerInvariant(), change);
            Book(change, c, "wholesale", -cost, 0, player.owner, "One piece made for a customer");
            CompanyDay day = DayOf(c.id, Today);
            day.wholesale += cost;
            pack.Put(def, 1, change, DesignItem.Mark(key, 0));
            life.Designs.Count(change, d, 1);
            HelpedByWorker(change, c);
            Earned(change, c, cents, card ? Money.CardFee(cents) : 0, false, player.owner, ItemService.Amount(key, 1) + " to " + life.NameOf(player.owner));
            life.Items.Done(player.owner, change);
            return "Paid " + Money.Format(cents) + (card ? " by card" : " in cash") + ". Your " + def.name.ToLowerInvariant() + " is in your pockets. Put it on in a fitting room, or at your wardrobe.";
        }
    }
}
