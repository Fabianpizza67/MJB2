using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>
    /// Furniture and moving boxes. A piece is always at exactly one place: in a home, or packed in a crate (number 0) that has its number. What is in it goes
    /// with it. Nothing here makes a second one: a piece only changes its number, and it is written in the same change as the reason for it. Something without
    /// a colour, a picture or things in it needs no piece while it is packed: then the crate alone says what it is.
    /// </summary>
    public sealed partial class HousingWorld
    {
        /// <summary>The number of a piece that is packed in a crate.</summary>
        public const int Packed = 0;
        private readonly Dictionary<long, HomePiece> pieces = new Dictionary<long, HomePiece>();
        private long nextPiece = 1;

        private void LoadPieces(LifeData data)
        {
            foreach (LifeRow r in data.Rows(HousingTables.Pieces))
            {
                HomePiece p = new HomePiece
                {
                    id = r.Long(0), number = r.Int(1), owner = r.Long(2), item = r.Text(3), x = r.Float(4), z = r.Float(5), turn = r.Int(6), state = (PieceState)r.Int(7), only = r.Long(8), due = r.Time(9),
                    y = r.Float(10), colour = r.Int(11), cloth = r.Int(12), picture = r.Long(13), link = r.Long(14), on = r.Bool(15), channel = r.Long(16)
                };
                nextPiece = Math.Max(nextPiece, p.id + 1);
                FurnitureDesign d = FurnitureBook.Of(p.item);
                if (d == null)
                {
                    LifeWorld.Log("WARNING: furniture " + p.id + " is a \"" + p.item + "\", which this server does not know. It stays in the database.");
                    continue;
                }
                p.things = new StockPlace[d.SlotsFor(FurnitureBook.StarOf(p.item))];
                pieces.Add(p.id, p);
                if (p.number >= HomeBook.First)
                {
                    HomeAt(p.number).pieces.Add(p);
                }
            }
            foreach (LifeRow r in data.Rows(HousingTables.Things))
            {
                if (pieces.TryGetValue(r.Long(0), out HomePiece p) && r.Int(1) >= 0 && r.Int(1) < p.things.Length && Items.Find(r.Text(2)) != null && r.Int(3) > 0)
                {
                    p.things[r.Int(1)] = new StockPlace { item = r.Text(2), amount = r.Int(3), mark = r.Int(4) };
                }
            }
        }

        private static void Write(LifeChange change, HomePiece p)
        {
            change.Write(HousingTables.Pieces, p.id, p.number, p.owner, p.item, (double)p.x, (double)p.z, p.turn, (int)p.state, p.only, p.due, (double)p.y, p.colour, p.cloth, p.picture, p.link, p.on, p.channel);
        }

        private static void WriteThing(LifeChange change, HomePiece p, int place)
        {
            StockPlace s = p.things[place];
            if (s == null || s.amount <= 0)
            {
                p.things[place] = null;
                change.Delete(HousingTables.Things, p.id, place);
            }
            else
            {
                change.Write(HousingTables.Things, p.id, place, s.item, s.amount, s.mark);
            }
        }

        public HomePiece Piece(long id)
        {
            return pieces.TryGetValue(id, out HomePiece p) ? p : null;
        }

        private HomePiece NewPiece(long owner, int number, string item, LifeChange change)
        {
            HomePiece p = new HomePiece { id = nextPiece++, number = number, owner = owner, item = item, things = new StockPlace[FurnitureBook.Of(item).SlotsFor(FurnitureBook.StarOf(item))] };
            pieces.Add(p.id, p);
            if (number >= HomeBook.First)
            {
                HomeAt(number).pieces.Add(p);
            }
            Write(change, p);
            return p;
        }

        /// <summary>For the self-tests: furniture out of nothing. With a world it is stored too.</summary>
        internal HomePiece TestPiece(long owner, int number, string item, LifeChange change, LifeWorld store = null)
        {
            change = change ?? new LifeChange();
            HomePiece p = NewPiece(owner, number, item, change);
            store?.Store(change);
            return p;
        }

        // ---------------------------------------------------------------- into a crate

        /// <summary>Nothing about it is worth remembering: a new one is the same.</summary>
        private static bool Plain(HomePiece p)
        {
            return !p.HasThings && p.colour == 0 && p.cloth == 0 && p.picture == 0;
        }

        /// <summary>A piece leaves its place. Gives the number for the crate that it goes in now: 0 when the crate needs to know nothing but what it is.</summary>
        private long Pack(HomePiece p, LifeChange change)
        {
            Unlink(p, change);
            if (p.number >= HomeBook.First)
            {
                HomeAt(p.number).pieces.Remove(p);
                pendingPieces.Add(p.number);
            }
            p.number = Packed;
            p.state = PieceState.Crated;
            p.due = null;
            p.only = 0;
            p.tune = 0;
            p.on = true;
            p.x = p.y = p.z = 0f;
            p.turn = 0;
            if (Plain(p))
            {
                Remove(p, change);
                return 0;
            }
            Write(change, p);
            return p.id;
        }

        /// <summary>
        /// A piece goes in a crate at the front door of its owner. What somebody else keeps in it goes in a crate of their own. An empty moving box is gone.
        /// </summary>
        /// <param name="left">The home that its owner is leaving, 0 for none.</param>
        private void Out(HomePiece p, LifeChange change, int left = 0)
        {
            if (p.only != 0 && p.only != p.owner)
            {
                BoxUp(p, change, left);
            }
            bool gone = p.item == FurnitureBook.MovingBox && !p.HasThings;
            long piece = Pack(p, change);
            if (!gone)
            {
                life.Freight.Deliver(change, life.Freight.DoorAfter(p.owner, left), 0, p.owner, p.item, 1, 0, true, piece);
            }
        }

        /// <summary>The things of a private closet go in moving boxes at the door of whose they are; the closet itself stays.</summary>
        private void BoxUp(HomePiece p, LifeChange change, int left)
        {
            long whose = p.only;
            p.only = 0;
            Write(change, p);
            while (p.HasThings)
            {
                HomePiece box = NewPiece(whose, Packed, FurnitureBook.MovingBox, change);
                box.state = PieceState.Crated;
                Write(change, box);
                MoveThings(p, box, change);
                life.Freight.Deliver(change, life.Freight.DoorAfter(whose, left), 0, whose, box.item, 1, 0, true, box.id);
            }
        }

        /// <summary>"outside the front door of Marktstraat 1": where the things of somebody are who leaves a home.</summary>
        private string Outside(long account, int left = 0)
        {
            return "in crates outside " + life.Freight.DoorAfter(account, left).name;
        }

        /// <summary>
        /// Once, at the first start of the version with real crates: everything in the storage of the town, and what was still in its box in a home, goes in
        /// crates at the front door of its owner. How many pieces that were.
        /// </summary>
        internal int EmptyOldStorage(LifeChange change)
        {
            int n = 0;
            foreach (HomePiece p in new List<HomePiece>(pieces.Values))
            {
                if (p.number == Packed && p.state != PieceState.Crated || p.number >= HomeBook.First && p.state == PieceState.Boxed)
                {
                    n++;
                    Out(p, change);
                }
            }
            return n;
        }

        /// <summary>As much as fits. True when nothing is left behind.</summary>
        private static bool MoveThings(HomePiece from, HomePiece to, LifeChange change)
        {
            int free = 0;
            for (int i = 0; i < from.things.Length; i++)
            {
                if (from.things[i] == null)
                {
                    continue;
                }
                while (free < to.things.Length && to.things[free] != null)
                {
                    free++;
                }
                if (free == to.things.Length)
                {
                    return false;
                }
                to.things[free] = from.things[i];
                from.things[i] = null;
                WriteThing(change, to, free);
                WriteThing(change, from, i);
            }
            return true;
        }

        private void Remove(HomePiece p, LifeChange change)
        {
            for (int i = 0; i < p.things.Length; i++)
            {
                if (p.things[i] != null)
                {
                    change.Delete(HousingTables.Things, p.id, i);
                }
            }
            Unlink(p, change);
            pieces.Remove(p.id);
            if (p.number >= HomeBook.First)
            {
                HomeAt(p.number).pieces.Remove(p);
            }
            change.Delete(HousingTables.Pieces, p.id);
        }

        // ---------------------------------------------------------------- the box in a starter apartment

        /// <summary>The storage box in somebody's starter apartment, made when it is opened first. Null when they have no such apartment.</summary>
        public HomePiece StarterBox(long account)
        {
            Homes.SavedApartment home = locks?.OfOwner(account);
            if (home == null)
            {
                return null;
            }
            foreach (HomePiece p in pieces.Values)
            {
                if (p.owner == account && HomeBook.IsStarter(p.number))
                {
                    if (p.number != home.number)
                    {
                        // An admin gave them another apartment.
                        LifeChange moved = new LifeChange();
                        p.number = home.number;
                        Write(moved, p);
                        life.Store(moved);
                    }
                    return p;
                }
            }
            LifeChange change = new LifeChange();
            HomePiece box = NewPiece(account, home.number, FurnitureBook.MovingBox, change);
            life.Store(change);
            return box;
        }

        /// <summary>The apartment goes back: what is in its box goes to the front door of the new home. True when there was something in it.</summary>
        private bool EmptyStarter(HomePerson person, LifeChange change)
        {
            foreach (HomePiece p in new List<HomePiece>(pieces.Values))
            {
                if (p.owner == person.account && HomeBook.IsStarter(p.number))
                {
                    bool had = p.HasThings;
                    Out(p, change);
                    return had;
                }
            }
            return false;
        }
    }
}
