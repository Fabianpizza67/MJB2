using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Freight;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>Furniture that comes and goes: unpacking a flat-pack box, taking one out of the home, deliveries, and the plain range of the harbour.</summary>
    public sealed partial class HousingWorld
    {
        private FurnitureRules Trade => life.config.furniture;

        private void AddBoxMenus()
        {
            life.AddMenu("harbourhome", AtHarbour, HarbourPage, HarbourAct);
        }

        // ---------------------------------------------------------------- into a home

        /// <summary>Why somebody cannot unpack what they carry where they are, or null.</summary>
        public string CanUnpack(LifePlayer player)
        {
            Crate c = life.Freight.CarriedBy(player.owner);
            if (c == null || !FreightWorld.IsFurniture(c.item) || c.amount != 1 || c.company != 0)
            {
                return "You carry no box with furniture of your own.";
            }
            UnityEngine.Vector3? at = life.Where(player.client);
            int number = at.HasValue ? HomeBook.At(at.Value) : 0;
            return number < HomeBook.First ? "Take it to your home first." : WhyNotBring(player.owner, number) ?? life.Blocked(player.client);
        }

        /// <summary>The crate becomes a piece in the home, in one stored change.</summary>
        public string Unpack(LifePlayer player)
        {
            string no = CanUnpack(player);
            if (no != null)
            {
                return no;
            }
            Crate c = life.Freight.CarriedBy(player.owner);
            LifeChange change = new LifeChange();
            HomePiece p = NewPiece(player.owner, HomeBook.At(life.Where(player.client).Value), c.item, change);
            life.Freight.UseUp(player, c, change);
            life.Store(change);
            life.GoTo(string.Empty);
            PlacingWanted?.Invoke(player.client, p);
            return "Choose a place on the floor.";
        }

        /// <summary>Why no furniture can go to this home for somebody, or null.</summary>
        public string WhyNotBring(long account, int number)
        {
            Home h = number >= HomeBook.First ? Look(number) : null;
            return h == null || !h.Lives(account) ? "You do not live there." : h.pieces.Count >= TypeOf(h).most_pieces ? "There is no room for more furniture in " + h.Address + "." : null;
        }

        /// <summary>A delivery to a home, as part of the change that pays for it. The caller asked <see cref="WhyNotBring"/>.</summary>
        internal void Bring(long account, int number, string item, LifeChange change)
        {
            HomePiece p = NewPiece(account, number, item, change);
            p.state = PieceState.Coming;
            p.due = life.Now().AddMinutes(Trade.delivery_minutes);
            Write(change, p);
        }

        /// <summary>Straight to the storage of the town.</summary>
        internal void KeepFor(long account, string item, LifeChange change)
        {
            NewPiece(account, Storage, item, change);
            AskFee(account, change);
        }

        private void DeliveriesSecond()
        {
            LifeChange change = null;
            foreach (HomePiece p in pieces.Values)
            {
                if (p.state == PieceState.Coming && (!p.due.HasValue || p.due.Value <= life.Now()))
                {
                    p.state = PieceState.Boxed;
                    p.due = null;
                    Write(change = change ?? new LifeChange(), p);
                    life.TellOwner(p.owner, "Your " + FurnitureBook.NameOf(p.item).ToLowerInvariant() + " was brought to " + HomeBook.Address(p.number) + ". Put it down with the Homes app.");
                }
            }
            if (change != null)
            {
                life.Store(change);
            }
        }

        // ---------------------------------------------------------------- out of a home

        private void BoxRows(LifePlayer player, HomePiece p, MenuPage page)
        {
            if (p.state != PieceState.Boxed || p.owner != player.owner)
            {
                return;
            }
            if (p.HasThings)
            {
                page.Line("There are things in it. Put it down and empty it to take it along.");
            }
            else if (p.item == FurnitureBook.MovingBox)
            {
                page.Button("Throw the empty box away", "throw");
            }
            else
            {
                page.Button("Pick up the box, to take it along", "carry");
            }
        }

        /// <summary>Null when it is something else.</summary>
        private string BoxAct(LifePlayer player, HomePiece p, string act)
        {
            if (act != "throw" && act != "carry")
            {
                return null;
            }
            bool box = p.item == FurnitureBook.MovingBox;
            string no = MayMove(player, p) ?? (p.state != PieceState.Boxed || p.owner != player.owner || p.HasThings || box != (act == "throw") ? "That is not possible." : box ? null : life.Freight.WhyNoBox(player));
            if (no != null)
            {
                return no;
            }
            int number = p.number;
            LifeChange change = new LifeChange();
            Remove(p, change);
            if (!box)
            {
                life.Freight.GiveBox(player, p.item, 1, 0, change);
            }
            life.Store(change);
            life.GoTo(box ? "furnish:" + number : string.Empty);
            return box ? "It is gone." : "You carry the box. The Freight app has what you can do with it.";
        }

        // ---------------------------------------------------------------- the harbour

        private string AtHarbour(LifePlayer player, string arg)
        {
            return life.CanReach(player.client, DeskKind.Wholesale) ? life.Blocked(player.client) : "Walk up to the wholesale desk first.";
        }

        public long HarbourPrice(FurnitureDesign d)
        {
            return d != null && d.basic ? Math.Max(1, CompanyRules.Part(life.config.goods.ValueOf(d.id), Trade.harbour_percent)) : 0;
        }

        private MenuPage HarbourPage(LifePlayer player, string arg)
        {
            FurnitureDesign d = arg.Length > 0 ? FurnitureBook.Of(arg) : null;
            MenuPage page = new MenuPage { title = "Furniture of the harbour" };
            if (HarbourPrice(d) == 0)
            {
                page.text = "Plain and dear, but always there. Furniture companies make nicer things for less.";
                foreach (FurnitureDesign o in FurnitureBook.All)
                {
                    if (HarbourPrice(o) > 0)
                    {
                        page.Item(o.name + "   " + Money.Format(HarbourPrice(o)), "see " + o.id, Items.Find(o.id));
                    }
                }
                return page.Button("Back", "go wholesale");
            }
            page.title = d.name;
            page.text = Money.Format(HarbourPrice(d)) + ". " + About(d, 1);
            BuyRows(player, page, "buy", HarbourPrice(d), true);
            return page.Button("Back", "go harbourhome");
        }

        /// <summary>What a piece is good for.</summary>
        internal static string About(FurnitureDesign d, int star)
        {
            return UnityEngine.Mathf.RoundToInt(d.width * 100f) + " by " + UnityEngine.Mathf.RoundToInt(d.depth * 100f) + " centimetres" + (d.SlotsFor(star) > 0 ? ", " + d.SlotsFor(star) + " places for things" : string.Empty)
                + (d.seats > 0 ? ", " + d.seats + (d.seats == 1 ? " seat" : " seats") : string.Empty) + ".";
        }

        /// <summary>The ways to get furniture: along in the arms, or brought to one of your homes. The price goes along with the choice.</summary>
        internal void BuyRows(LifePlayer player, MenuPage page, string verb, long price, bool now)
        {
            page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "with");
            page.Button((now ? "Take the box along: " : "Fetch it here: ") + Money.Format(price), verb + " 0 " + price, true);
            List<Home> homesOf = HomesOf(player.owner);
            for (int i = 0; i < homesOf.Count; i++)
            {
                if (WhyNotBring(player.owner, homesOf[i].number) == null)
                {
                    page.Button("Have it brought to " + homesOf[i].Address + ": " + Money.Format(price) + " + " + Money.Format(Trade.delivery_cents), verb + " " + homesOf[i].number + " " + price, true);
                }
            }
        }

        private string HarbourAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act.StartsWith("see ", StringComparison.Ordinal))
            {
                life.GoTo("harbourhome:" + act.Substring(4));
                return null;
            }
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            string[] parts = act.Split(' ');
            FurnitureDesign d = FurnitureBook.Of(arg);
            if (parts.Length != 3 || parts[0] != "buy" || !int.TryParse(parts[1], out int home) || !long.TryParse(parts[2], out long seen))
            {
                return Go(act);
            }
            long price = HarbourPrice(d);
            string no = price == 0 || d.id != arg ? "That is not sold here." : seen != price ? "The price has changed. Have another look." : home == 0 ? life.Freight.WhyNoBox(player) : WhyNotBring(player.owner, home);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            no = life.Companies.PlayerPays(player, price + (home != 0 ? Trade.delivery_cents : 0), player.payCash, WalletAccounts.External, "Harbour: " + d.name.ToLowerInvariant(), change, out _);
            if (no != null)
            {
                return no;
            }
            if (home == 0)
            {
                life.Freight.GiveBox(player, d.id, 1, 0, change);
            }
            else
            {
                Bring(player.owner, home, d.id, change);
            }
            life.Store(change);
            return home == 0 ? "You carry the box. Take it to your car or home." : BroughtText(home);
        }

        internal string BroughtText(int home)
        {
            return "It comes to " + HomeBook.Address(home) + " in about " + Math.Max(1, (int)Math.Round(Trade.delivery_minutes)) + " minutes.";
        }
    }
}
