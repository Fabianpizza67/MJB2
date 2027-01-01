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
    /// Furniture and moving boxes. A piece is always at exactly one place: in a home, or in the storage of the town (number 0). What is in it goes with
    /// it. Nothing here makes a second one: a piece only changes its number, and it is written in the same change as the reason for it.
    /// </summary>
    public sealed partial class HousingWorld
    {
        public const int Storage = 0;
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

        /// <summary>Everything somebody has in the storage of the town.</summary>
        public List<HomePiece> StoredBy(long account)
        {
            List<HomePiece> list = new List<HomePiece>();
            foreach (HomePiece p in pieces.Values)
            {
                if (p.number == Storage && p.owner == account)
                {
                    list.Add(p);
                }
            }
            return list;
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

        // ---------------------------------------------------------------- the storage of the town

        /// <summary>A piece leaves its home for the storage. What somebody else keeps in it goes in a box of their own.</summary>
        private void ToStorage(HomePiece p, LifeChange change)
        {
            if (p.only != 0 && p.only != p.owner)
            {
                BoxUp(p, change);
            }
            Unlink(p, change);
            if (p.number >= HomeBook.First)
            {
                // What stands on it stays behind in its boxes, unless it goes too.
                TakeOff(p, change);
                HomeAt(p.number).pieces.Remove(p);
                pendingPieces.Add(p.number);
            }
            p.number = Storage;
            p.state = PieceState.Boxed;
            p.due = null;
            p.only = 0;
            Write(change, p);
            AskFee(p.owner, change);
        }

        private void AskFee(long account, LifeChange change)
        {
            HomePerson person = PersonOf(account);
            if (!person.storeOwed)
            {
                person.storeOwed = true;
                Write(change, person);
            }
        }

        /// <summary>The things of a private closet go in a box in the storage; the closet itself stays.</summary>
        private void BoxUp(HomePiece p, LifeChange change)
        {
            long whose = p.only;
            p.only = 0;
            Write(change, p);
            if (!p.HasThings)
            {
                return;
            }
            HomePiece box = NewPiece(whose, Storage, FurnitureBook.MovingBox, change);
            MoveThings(p, box, change);
            AskFee(whose, change);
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

        /// <summary>The storage brings things to a home, as many as fit there. Without a home of their own somebody gets the loose things in the starter apartment.</summary>
        private string Fetch(LifePlayer player, int number)
        {
            List<HomePiece> stored = StoredBy(player.owner);
            Home h = Room(number);
            HomePiece starter = h == null ? StarterBox(player.owner) : null;
            if (stored.Count == 0 || h != null && !h.Lives(player.owner) || h == null && starter == null)
            {
                return "There is nothing to bring.";
            }
            int room = h != null ? MostPieces(h) - h.pieces.Count : 0;
            if (h != null && room <= 0)
            {
                return "There is no room for more furniture here.";
            }
            if (h == null && !stored.Exists(p => p.HasThings))
            {
                return "Furniture does not fit in a starter apartment. It waits here until you have another home.";
            }
            LifeChange change = new LifeChange();
            HomePerson person = PersonOf(player.owner);
            if (person.storeOwed)
            {
                string no = life.Companies.PlayerPays(player, Rules.storage_fee_cents, player.payCash, WalletAccounts.Government, "Storage of the town", change, out _);
                if (no != null)
                {
                    return no;
                }
                life.Companies.BookTown(change, "storage", Rules.storage_fee_cents, 0, "Storage");
                person.storeOwed = false;
                Write(change, person);
            }
            bool all = true;
            for (int i = 0; i < stored.Count; i++)
            {
                HomePiece p = stored[i];
                if (h == null)
                {
                    all &= MoveThings(p, starter, change);
                    if (p.item == FurnitureBook.MovingBox && !p.HasThings)
                    {
                        Remove(p, change);
                    }
                }
                else if (i < room)
                {
                    p.number = number;
                    p.state = PieceState.Boxed;
                    h.pieces.Add(p);
                    Write(change, p);
                }
                else
                {
                    all = false;
                }
            }
            life.Store(change);
            if (h != null)
            {
                PiecesChanged?.Invoke(number);
            }
            return (h != null ? "The storage brought your things to " + h.Address + "." : "Your things are in the box in your apartment.") + (all ? string.Empty : " Not all of it fits. The rest waits here.");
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

        /// <summary>True when there was something in the box.</summary>
        private bool StarterToStorage(HomePerson person, int number, LifeChange change)
        {
            foreach (HomePiece p in new List<HomePiece>(pieces.Values))
            {
                if (p.owner == person.account && HomeBook.IsStarter(p.number))
                {
                    if (!p.HasThings)
                    {
                        Remove(p, change);
                        return false;
                    }
                    p.number = Storage;
                    Write(change, p);
                    person.storeOwed = true;
                    return true;
                }
            }
            return false;
        }
    }
}
