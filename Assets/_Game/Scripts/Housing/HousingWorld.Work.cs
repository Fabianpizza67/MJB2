using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Freight;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>
    /// Furniture in the rooms of companies. Every kind of company works the same: who may run it decorates the building that it rents. A piece stays of the
    /// player who brought it, and goes to their own front door when that player does not run the company any more, or the company leaves the building.
    /// </summary>
    public sealed partial class HousingWorld
    {
        private readonly Dictionary<int, Home> works = new Dictionary<int, Home>();
        private readonly Dictionary<int, long> crews = new Dictionary<int, long>();
        private readonly List<HomePiece> strays = new List<HomePiece>();

        /// <summary>The rooms of companies that had furniture since the start.</summary>
        public IEnumerable<Home> WorkPlaces => works.Values;

        private Home WorkAt(int number)
        {
            if (!works.TryGetValue(number, out Home work))
            {
                works.Add(number, work = new Home { number = number, since = life.Now() });
            }
            work.company = life.Companies?.At(number - HomeBook.Work);
            if (work.Spot != null)
            {
                work.Spot.fittings = work.company?.fittings;
            }
            return work;
        }

        /// <summary>A home or the room of a company, for everything about furniture. Null for a wrong number.</summary>
        private Home Room(int number)
        {
            return !HomeBook.IsWork(number) ? Look(number) : HomeBook.Of(number) != null ? WorkAt(number) : null;
        }

        private int MostPieces(Home h)
        {
            return HomeBook.IsWork(h.number) ? Trade.business_pieces : TypeOf(h).most_pieces;
        }

        /// <summary>The homes and companies to which somebody can have furniture brought.</summary>
        private List<Home> RoomsOf(long account)
        {
            List<Home> list = HomesOf(account);
            foreach (Company c in life.Companies.With(account, Rights.Manage))
            {
                if (c.premises != null)
                {
                    list.Add(WorkAt(HomeBook.Work + c.premises.building));
                }
            }
            return list;
        }

        /// <summary>Every few seconds, and when a company leaves a building: furniture of people who do not run the company goes to their own door.</summary>
        internal void WorkSecond()
        {
            foreach (HomePiece p in pieces.Values)
            {
                if (HomeBook.IsWork(p.number) && !WorkAt(p.number).Lives(p.owner))
                {
                    strays.Add(p);
                }
            }
            if (strays.Count > 0)
            {
                LifeChange change = new LifeChange();
                for (int i = 0; i < strays.Count; i++)
                {
                    int number = strays[i].number;
                    Out(strays[i], change);
                    life.TellOwner(strays[i].owner, "Your furniture from " + HomeBook.Address(number) + " stands " + Outside(strays[i].owner) + " now.");
                }
                strays.Clear();
                life.Store(change);
                TellRooms();
            }
            foreach (Home w in works.Values)
            {
                // Somebody came or went: others get the key to change things.
                long crew = CrewOf(WorkAt(w.number).company);
                if (w.pieces.Count > 0 && (!crews.TryGetValue(w.number, out long before) || before != crew))
                {
                    crews[w.number] = crew;
                    PiecesChanged?.Invoke(w.number);
                }
            }
        }

        private static long CrewOf(Company c)
        {
            long sum = c != null ? c.id * 31 + c.owner : 0;
            for (int i = 0; c != null && i < c.staff.Count; i++)
            {
                sum = sum * 31 + (c.May(c.staff[i].account, Rights.Manage) ? c.staff[i].account : 0);
            }
            return sum;
        }

        /// <summary>A shelf or table of the shop was moved or taken away: small things that stood on it go in a crate, in the same building when there is room.</summary>
        internal void FittingsMoved(int building)
        {
            int number = HomeBook.Work + building;
            if (!works.ContainsKey(number) || HomeBook.Of(number) == null)
            {
                return;
            }
            Home w = WorkAt(number);
            LifeChange change = null;
            for (int i = w.pieces.Count - 1; i >= 0; i--)
            {
                HomePiece p = w.pieces[i];
                if (p.state == PieceState.Placed && p.y > 0.005f && Furniture.FurnitureBook.Of(p.item).Small && HomeFloor.WhyNot(w.Spot, w.pieces, Furniture.FurnitureBook.Of(p.item), p.x, p.y, p.z, p.turn, p.id) != null)
                {
                    change = change ?? new LifeChange();
                    long piece = Pack(p, change);
                    life.Freight.SetAside(change, CrateSpots.Of(number), w.company.fittings, p.owner, p.item, piece);
                }
            }
            if (change != null)
            {
                life.Store(change);
                TellRooms();
            }
        }

        /// <summary>Why a fitting cannot stand there because of furniture, or null.</summary>
        internal string WhyNoFitting(int building, FittingKind kind, float x, float z, int turn)
        {
            return works.TryGetValue(HomeBook.Work + building, out Home w) ? HomeFloor.WhyNoFitting(w.pieces, kind, x, z, turn) : null;
        }

        /// <summary>A row on the page of a company.</summary>
        internal static string FurnishKey(int building)
        {
            return "furnish:" + (HomeBook.Work + building);
        }
    }
}
