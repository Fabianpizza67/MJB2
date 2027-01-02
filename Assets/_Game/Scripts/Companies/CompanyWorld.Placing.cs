using System.Collections.Generic;
using CityGame.Freight;
using CityGame.Housing;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>
    /// The fittings on the floor of a shop, for build mode: out of a crate, somewhere else, or back into a crate. The same rules as for furniture, and
    /// checked here again after the player saw them.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private Fitting AnyFitting(long id, out Company company)
        {
            foreach (Company o in companies.Values)
            {
                Fitting f = o.FittingOf(id);
                if (f != null)
                {
                    company = o;
                    return f;
                }
            }
            company = null;
            return null;
        }

        /// <summary>The company in whose shop somebody stands and that they run, or null.</summary>
        private Company ShopAround(LifePlayer player)
        {
            Vector3? at = life.Where(player.client);
            int number = at.HasValue ? HomeBook.PlaceAt(at.Value) : 0;
            Company c = HomeBook.IsWork(number) ? At(number - HomeBook.Work) : null;
            return c != null && c.May(player.owner, Rights.Manage) ? c : null;
        }

        /// <summary>Puts a fitting somewhere, or moves one with all that is on it. A number below zero is that of a crate in the arms. Null when it was done.</summary>
        public string Place(ulong client, long fitting, float x, float z, int turn)
        {
            LifePlayer player = life.Player(client);
            if (player == null)
            {
                return null;
            }
            Company c;
            Fitting f;
            Crate crate = null;
            if (fitting < 0)
            {
                crate = life.Freight.CarriedBy(player.owner);
                c = ShopAround(player);
                string not = crate == null || crate.id != -fitting || !FittingItem.Is(crate.item) ? "You do not carry that any more." : c == null ? "Take it to the shop of your company first."
                    : crate.company != 0 && crate.company != c.id ? "That is not of " + c.name + "." : null;
                if (not != null)
                {
                    return not;
                }
                FittingItem.Is(crate.item, out FittingKind kind);
                f = new Fitting { kind = kind, places = new StockPlace[ShopFloor.PlacesOf(kind)] };
            }
            else
            {
                f = AnyFitting(fitting, out c);
            }
            if (f == null || c.premises == null || !ShopFloor.Stands(f.kind))
            {
                return "That is not possible here.";
            }
            IslandBuilding b = ShopFloor.Of(c.premises.building);
            string no = MayFit(player, c.id.ToString()) ?? WhyNotThere(c, b, f, x, z, turn);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            BuildStep step = new BuildStep { kind = BuildKind.Moved, fitting = true, x = f.x, z = f.z, turn = f.turn };
            if (crate != null)
            {
                f.id = nextFitting++;
                step.kind = BuildKind.Placed;
                step.crate = crate.id;
                c.fittings.Add(f);
                life.Freight.UseUp(player, crate, change);
            }
            step.id = f.id;
            bool was = f.placed;
            f.x = x;
            f.z = z;
            f.turn = turn;
            f.placed = true;
            WriteFitting(change, c, f);
            life.Store(change);
            if (was || crate != null)
            {
                life.Housing.Did(player, step);
            }
            Floored(c);
            Fronted(c.premises.building);
            life.Housing.FittingsMoved(c.premises.building);
            return null;
        }

        /// <summary>The number of the fitting that came out of a crate last.</summary>
        internal long LastFitting => nextFitting - 1;

        internal bool FittingStands(long id)
        {
            return AnyFitting(id, out _)?.placed ?? false;
        }

        /// <summary>Why the fitting in this crate cannot be put down where somebody is, or null.</summary>
        internal string WhyNoShop(LifePlayer player, Crate crate)
        {
            Company c = ShopAround(player);
            return c == null ? "Take it to the shop of your company first." : crate.company != 0 && crate.company != c.id ? "That is not of " + c.name + "." : null;
        }

        private string WhyNotThere(Company c, IslandBuilding b, Fitting f, float x, float z, int turn)
        {
            HomeSpot spot = HomeBook.Of(HomeBook.Work + c.premises.building);
            spot.crates = life.Freight.StandingIn(spot);
            string no = ShopFloor.WhyNot(b, c.fittings, f.kind, x, z, turn, f.id) ?? life.Housing.WhyNoFitting(c.premises.building, f.kind, x, z, turn)
                ?? (HomeFloor.InCrate(spot, ShopFloor.Box(f.kind, x, z, turn), 0f, WorkRooms.HeightOf(f.kind)) ? "A crate is in the way." : null);
            spot.crates = null;
            if (no != null)
            {
                return no;
            }
            int placed = 0;
            for (int i = 0; i < c.fittings.Count; i++)
            {
                placed += c.fittings[i].placed && ShopFloor.Stands(c.fittings[i].kind) ? 1 : 0;
            }
            if (!f.placed && placed >= ShopFloor.Most(b))
            {
                return "The shop is full: it has room for " + ShopFloor.Most(b) + " fittings.";
            }
            FloorBox foot = ShopFloor.Box(f.kind, x, z, turn);
            for (int i = 0; i < life.Players.Count; i++)
            {
                Vector3? at = life.Where(life.Players[i].client);
                Vector3 p = at.HasValue ? b.Local(at.Value) : Vector3.one * 1000f;
                if (Mathf.Abs(p.y) < 1.5f && foot.Cuts(new FloorBox(p.x, p.z, 0.6f, 0.6f, 0f)))
                {
                    return "Somebody is standing there.";
                }
            }
            return null;
        }

        /// <summary>A fitting goes in a crate, in the arms of who packs it. Null when it was done.</summary>
        public string PickUp(ulong client, long id)
        {
            LifePlayer player = life.Player(client);
            Fitting f = AnyFitting(id, out Company c);
            if (player == null || f == null || !f.placed || FittingItem.Of(f.kind) == null)
            {
                return "That one is not in the shop.";
            }
            string no = MayFit(player, c.id.ToString()) ?? (!f.Empty ? "Empty it first." : f.guest != 0 ? "A guest sits there." : life.Freight.WhyNoBox(player));
            if (no != null)
            {
                return no;
            }
            EndVisits(v => v.company == c && v.stall == null);
            LifeChange change = new LifeChange();
            Forget(change, c, f);
            Crate crate = life.Freight.GiveFitting(player, c, FittingItem.Of(f.kind), change);
            life.Store(change);
            life.Housing.Did(player, new BuildStep { kind = BuildKind.Packed, fitting = true, id = f.id, x = f.x, z = f.z, turn = f.turn, crate = crate.id });
            Floored(c);
            Fronted(c.premises.building);
            life.Housing.FittingsMoved(c.premises.building);
            return null;
        }

        /// <summary>A fitting that stands nowhere any more, with its places.</summary>
        private static void Forget(LifeChange change, Company c, Fitting f)
        {
            for (int i = 0; i < f.places.Length; i++)
            {
                if (f.places[i] != null)
                {
                    change.Delete(LifeTables.Stock, f.id, i);
                }
            }
            f.placed = false;
            c.fittings.Remove(f);
            change.Delete(LifeTables.Fittings, f.id);
        }

        /// <summary>The fittings of a company that stand nowhere go in crates at a door, as part of a change. How many that were.</summary>
        private int CrateFittings(LifeChange change, Company c, in CrateDoor door)
        {
            int n = 0;
            for (int i = c.fittings.Count - 1; i >= 0; i--)
            {
                Fitting f = c.fittings[i];
                string item = f.placed ? null : FittingItem.Of(f.kind);
                if (item != null)
                {
                    Forget(change, c, f);
                    life.Freight.Deliver(change, door, c.id, 0, item, 1, 0, true);
                    n++;
                }
            }
            return n;
        }

        /// <summary>For the self-tests: buys a fitting and has it ready as in versions before the crates, for <see cref="Place"/> with its number.</summary>
        internal string TestBuy(LifePlayer player, Company c, FittingKind kind)
        {
            List<Crate> before = new List<Crate>(life.Freight.Crates);
            string answer = BuyFitting(player, c, kind);
            foreach (Crate crate in new List<Crate>(life.Freight.Crates))
            {
                if (!before.Contains(crate) && FittingItem.Is(crate.item))
                {
                    LifeChange change = new LifeChange();
                    life.Freight.Empty(change, crate);
                    Fitting f = new Fitting { id = nextFitting++, kind = kind, places = new StockPlace[ShopFloor.PlacesOf(kind)] };
                    c.fittings.Add(f);
                    WriteFitting(change, c, f);
                    life.Store(change);
                }
            }
            return answer;
        }
    }
}
