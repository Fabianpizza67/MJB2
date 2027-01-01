using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Freight;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>Furniture that comes and goes: unpacking a crate, deliveries to the front door, and the plain range of the harbour.</summary>
    public sealed partial class HousingWorld
    {
        private FurnitureRules Trade => life.config.furniture;

        private void AddBoxMenus()
        {
            life.AddMenu("harbourhome", AtHarbour, HarbourPage, HarbourAct);
            life.AddMenu("furniturestore", AtStore, StorePage, StoreAct);
        }

        // ---------------------------------------------------------------- into a home

        /// <summary>The crate with furniture that somebody carries and can put down where they are, or why not.</summary>
        private string Carried(LifePlayer player, out Crate c, out Home h)
        {
            h = null;
            c = life.Freight.CarriedBy(player.owner);
            if (c == null || !FreightWorld.IsFurniture(c.item) || c.amount != 1 || c.company != 0)
            {
                return "You carry no crate with furniture of your own.";
            }
            UnityEngine.Vector3? at = life.Where(player.client);
            int number = at.HasValue ? HomeBook.PlaceAt(at.Value) : 0;
            h = number >= HomeBook.First ? Room(number) : null;
            return number < HomeBook.First ? "Take it to your home or your company first." : h == null || !h.Lives(player.owner) ? HomeBook.IsWork(number) ? "That is not your company." : "You do not live there." : WhyFull(h) ?? life.Blocked(player.client);
        }

        private string WhyFull(Home h)
        {
            return PlacedIn(h) >= MostPieces(h) ? "There is no room for more furniture in " + h.Address + "." : null;
        }

        private static int PlacedIn(Home h)
        {
            int n = 0;
            for (int i = 0; i < h.pieces.Count; i++)
            {
                n += h.pieces[i].state == PieceState.Placed ? 1 : 0;
            }
            return n;
        }

        /// <summary>Why somebody cannot unpack what they carry where they are, or null.</summary>
        public string CanUnpack(LifePlayer player)
        {
            return Carried(player, out _, out _);
        }

        /// <summary>Their screen shows where what they carry would stand. Nothing changes until they choose a place.</summary>
        public string Unpack(LifePlayer player)
        {
            string no = Carried(player, out Crate c, out Home h);
            if (no != null)
            {
                return no;
            }
            HomePiece was = Piece(c.piece);
            HomePiece shown = new HomePiece { id = -c.id, number = h.number, owner = player.owner, item = c.item };
            if (was != null)
            {
                shown.colour = was.colour;
                shown.cloth = was.cloth;
                shown.picture = was.picture;
            }
            life.GoTo(string.Empty);
            PlacingWanted?.Invoke(player.client, shown);
            return WhereText(FurnitureBook.Of(c.item));
        }

        /// <summary>The crate in somebody's arms becomes a piece that stands in the home, in one stored change. Null when it was done.</summary>
        private string PlaceCrate(LifePlayer player, long id, float x, float y, float z, int turn)
        {
            string no = Carried(player, out Crate c, out Home h);
            if (no != null)
            {
                return no;
            }
            if (c.id != id)
            {
                return "You do not carry that any more.";
            }
            FurnitureDesign d = FurnitureBook.Of(c.item);
            HomePiece p = Piece(c.piece);
            no = WhyNoCamera(h, p, d) ?? HomeFloor.WhyNot(h.Spot, h.pieces, d, x, y, z, turn, 0) ?? SomebodyAt(h, d, x, y, z, turn);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            long owner = h.Lives(FreightWorld.OwnerOf(c)) ? FreightWorld.OwnerOf(c) : player.owner;
            if (p == null)
            {
                p = NewPiece(owner, h.number, c.item, change);
            }
            else
            {
                p.number = h.number;
                h.pieces.Add(p);
            }
            p.owner = owner;
            p.x = x;
            p.y = y;
            p.z = z;
            p.turn = turn;
            p.state = PieceState.Placed;
            Write(change, p);
            c.piece = 0;
            life.Freight.UseUp(player, c, change);
            life.Store(change);
            PiecesChanged?.Invoke(h.number);
            return null;
        }

        /// <summary>Why no furniture can be brought to this home for somebody, or null.</summary>
        public string WhyNotBring(long account, int number)
        {
            Home h = number >= HomeBook.First ? Room(number) : null;
            return h == null || !h.Lives(account) ? HomeBook.IsWork(number) ? "That is not your company." : "You do not live there." : null;
        }

        /// <summary>A delivery to a home, as part of the change that pays for it. The caller asked <see cref="WhyNotBring"/>.</summary>
        internal void Bring(long account, int number, string item, LifeChange change)
        {
            HomePiece p = NewPiece(account, number, item, change);
            p.state = PieceState.Coming;
            p.due = life.Now().AddMinutes(Trade.delivery_minutes);
            Write(change, p);
        }

        private readonly List<HomePiece> arrived = new List<HomePiece>();

        /// <summary>What arrives stands in a crate outside the front door, and waits there for its owner.</summary>
        private void DeliveriesSecond()
        {
            arrived.Clear();
            foreach (HomePiece p in pieces.Values)
            {
                if (p.state == PieceState.Coming && (!p.due.HasValue || p.due.Value <= life.Now()))
                {
                    arrived.Add(p);
                }
            }
            for (int i = 0; i < arrived.Count; i++)
            {
                HomePiece p = arrived[i];
                CrateDoor door = WhyNotBring(p.owner, p.number) == null ? CrateSpots.Of(p.number) : life.Freight.DoorOf(p.owner);
                LifeChange change = new LifeChange();
                life.Freight.Deliver(change, door, 0, p.owner, p.item, 1, 0, true, Pack(p, change));
                life.Store(change);
                life.TellOwner(p.owner, "Your " + FurnitureBook.NameOf(p.item).ToLowerInvariant() + " was delivered. The crate stands outside " + door.name + ".");
            }
            if (arrived.Count > 0)
            {
                arrived.Clear();
                TellRooms();
            }
        }

        // ---------------------------------------------------------------- what is in a crate

        /// <summary>The things in the closet or the box that is packed in a crate, for whoever may take them.</summary>
        internal void CratedRows(MenuPage page, long id)
        {
            HomePiece p = Piece(id);
            if (p == null || !p.HasThings)
            {
                return;
            }
            Spoil(p);
            for (int i = 0; i < p.things.Length; i++)
            {
                if (p.things[i] != null)
                {
                    page.Item("Take out: " + ItemService.Amount(p.things[i].item, p.things[i].amount), "thing " + i + " " + p.things[i].item, Items.Find(p.things[i].item));
                }
            }
        }

        /// <summary>Something out of a packed piece into the pockets. A moving box that is empty after that is thrown away with its crate.</summary>
        internal string TakeCrated(LifePlayer player, Crate c, string act)
        {
            HomePiece p = Piece(c.piece);
            string[] parts = act.Split(' ');
            if (p == null || parts.Length != 3 || !int.TryParse(parts[1], out int place))
            {
                return null;
            }
            string answer = TakeThing(player, p, place, parts[2]);
            if (p.item == FurnitureBook.MovingBox && !p.HasThings)
            {
                LifeChange change = new LifeChange();
                life.Freight.Empty(change, c);
                life.Store(change);
            }
            return answer;
        }

        /// <summary>A crate is gone for good, with the piece that was in it.</summary>
        internal void Lost(long id, LifeChange change)
        {
            HomePiece p = Piece(id);
            if (p != null && p.number == Packed)
            {
                Remove(p, change);
            }
        }

        /// <summary>There are things in this packed piece.</summary>
        internal bool HoldsThings(long id)
        {
            return Piece(id)?.HasThings ?? false;
        }

        // ---------------------------------------------------------------- out of a home

        private static void BoxRows(HomePiece p, MenuPage page)
        {
            if (p.item == FurnitureBook.MovingBox && !p.HasThings)
            {
                page.Button("Throw the empty box away", "throw");
            }
        }

        private string Throw(LifePlayer player, HomePiece p)
        {
            string no = MayMove(player, p) ?? (p.HasThings || p.item != FurnitureBook.MovingBox ? "That is not possible." : null);
            if (no != null)
            {
                return no;
            }
            int number = p.number;
            LifeChange change = new LifeChange();
            Remove(p, change);
            life.Store(change);
            PiecesChanged?.Invoke(number);
            life.GoTo("furnish:" + number);
            return "It is gone.";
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
            page.Button((now ? "Take the crate along in your arms: " : "Fetch it here: ") + Money.Format(price), verb + " 0 " + price, true);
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
            return "It comes to the front door of " + HomeBook.Address(home) + " in about " + Math.Max(1, (int)Math.Round(Trade.delivery_minutes)) + " minutes.";
        }
    }
}
