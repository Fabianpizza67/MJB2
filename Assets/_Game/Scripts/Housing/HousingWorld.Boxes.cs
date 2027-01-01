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
            life.AddMenu("furniturestore", AtStore, StorePage, StoreAct);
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
            int number = at.HasValue ? HomeBook.PlaceAt(at.Value) : 0;
            return number < HomeBook.First ? "Take it to your home or your company first." : WhyNotBring(player.owner, number) ?? life.Blocked(player.client);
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
            HomePiece p = NewPiece(player.owner, HomeBook.PlaceAt(life.Where(player.client).Value), c.item, change);
            life.Freight.UseUp(player, c, change);
            life.Store(change);
            life.GoTo(string.Empty);
            PlacingWanted?.Invoke(player.client, p);
            return WhereText(FurnitureBook.Of(p.item));
        }

        /// <summary>Why no furniture can go to this home for somebody, or null.</summary>
        public string WhyNotBring(long account, int number)
        {
            Home h = number >= HomeBook.First ? Room(number) : null;
            return h == null || !h.Lives(account) ? HomeBook.IsWork(number) ? "That is not your company." : "You do not live there." : h.pieces.Count >= MostPieces(h) ? "There is no room for more furniture in " + h.Address + "." : null;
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
                    life.TellOwner(p.owner, "Your " + FurnitureBook.NameOf(p.item).ToLowerInvariant() + " was brought to " + HomeBook.Address(p.number) + ". Put it down with the " + (HomeBook.IsWork(p.number) ? "Company" : "Homes") + " app.");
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
            return SalePage(player, arg, HarbourPrice, "Furniture of the harbour", "Plain and big things, dear but always there. Furniture companies make nicer things for less.", "harbourhome", "wholesale");
        }

        /// <summary>What a piece is good for.</summary>
        internal static string About(FurnitureDesign d, int star)
        {
            return UnityEngine.Mathf.RoundToInt(d.width * 100f) + " by " + UnityEngine.Mathf.RoundToInt(d.depth * 100f) + " centimetres" + (d.SlotsFor(star) > 0 ? ", " + d.SlotsFor(star) + " places for things" : string.Empty)
                + (d.seats > 0 ? ", " + d.seats + (d.Lies ? d.seats == 1 ? " person can lie in it" : " people can lie in it" : d.seats == 1 ? " seat" : " seats") : string.Empty)
                + (d.OnWall ? ", hangs on a wall" : d.OnCeiling ? ", hangs from the ceiling" : d.Small ? ", stands on a table or shelf" : string.Empty) + ".";
        }

        /// <summary>The ways to get furniture: along in the arms, or brought to one of your homes. The price goes along with the choice.</summary>
        internal void BuyRows(LifePlayer player, MenuPage page, string verb, long price, bool now)
        {
            page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "with");
            page.Button((now ? "Take the box along: " : "Fetch it here: ") + Money.Format(price), verb + " 0 " + price, true);
            List<Home> homesOf = RoomsOf(player.owner);
            for (int i = 0; i < homesOf.Count; i++)
            {
                if (WhyNotBring(player.owner, homesOf[i].number) == null)
                {
                    page.Button("Have it brought to " + (homesOf[i].company != null ? homesOf[i].company.name + ", " : string.Empty) + homesOf[i].Address + ": " + Money.Format(price) + " + " + Money.Format(Trade.delivery_cents), verb + " " + homesOf[i].number + " " + price, true);
                }
            }
        }

        private string HarbourAct(LifePlayer player, string arg, string act, string typed)
        {
            return SaleAct(player, arg, act, HarbourPrice, "harbourhome", "Harbour: ");
        }

        internal string BroughtText(int home)
        {
            return "It comes to " + HomeBook.Address(home) + " in about " + Math.Max(1, (int)Math.Round(Trade.delivery_minutes)) + " minutes.";
        }
    }
}
