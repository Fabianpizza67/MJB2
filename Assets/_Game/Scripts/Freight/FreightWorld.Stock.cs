using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>
    /// The goods of a company are in the crates that stand in and at its building, or at the gate of its field. There is no other storage: kitchens, shops,
    /// hired workers and farms take from these crates and put things in them. Furniture with places of its own (a rack, a fridge) is counted by the company.
    /// </summary>
    public sealed partial class FreightWorld
    {
        private readonly List<Crate> wanted = new List<Crate>();

        /// <summary>This crate is part of what its company has at hand at this place. Goods that are packed for an order are not.</summary>
        public static bool AtHand(Crate c, in CrateDoor at)
        {
            return c.place == CratePlace.Ground && c.freight == 0 && c.company != 0
                && (at.field >= 0 ? CrateSpots.AtField(at.field, c.at) : at.number != 0 && (c.inside == at.number || c.inside == 0 && CrateSpots.AtBuilding(at.building, c.at)));
        }

        /// <summary>How many of something stand ready at a building or a field of a company.</summary>
        public int AtHand(long company, in CrateDoor at, string item)
        {
            List<Crate> list = Of(ofCompany, company);
            int n = 0;
            for (int i = 0; i < list.Count; i++)
            {
                n += list[i].item == item && AtHand(list[i], at) ? list[i].amount : 0;
            }
            return n;
        }

        /// <summary>Everything that stands ready there, added to what is in the list.</summary>
        public void CountAtHand(long company, in CrateDoor at, SortedDictionary<string, int> into)
        {
            List<Crate> list = Of(ofCompany, company);
            for (int i = 0; i < list.Count; i++)
            {
                if (AtHand(list[i], at))
                {
                    into.TryGetValue(list[i].item, out int n);
                    into[list[i].item] = n + list[i].amount;
                }
            }
        }

        /// <summary>
        /// Takes goods out of the crates at a place, as part of a change, and says when they go off. First what stands outside, then the crates that are nearly
        /// empty. Gives the number that was there.
        /// </summary>
        internal int TakeAtHand(LifeChange change, long company, in CrateDoor at, string item, int amount, ref int mark)
        {
            wanted.Clear();
            List<Crate> list = Of(ofCompany, company);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].item == item && AtHand(list[i], at))
                {
                    wanted.Add(list[i]);
                }
            }
            wanted.Sort(FirstUsed);
            int taken = 0;
            for (int i = 0; i < wanted.Count && taken < amount; i++)
            {
                Crate c = wanted[i];
                int part = Math.Min(amount - taken, c.amount);
                mark = Marks.Join(taken, mark, part, c.mark);
                taken += part;
                Use(change, c, part);
            }
            wanted.Clear();
            return taken;
        }

        private static int FirstUsed(Crate a, Crate b)
        {
            int order = (a.inside != 0).CompareTo(b.inside != 0);
            order = order != 0 ? order : a.amount.CompareTo(b.amount);
            order = order != 0 ? order : b.at.y.CompareTo(a.at.y);
            return order != 0 ? order : a.id.CompareTo(b.id);
        }

        /// <summary>A crate on the ground with less in it. An empty one is gone, and what stood on it comes down.</summary>
        private void Use(LifeChange change, Crate c, int part)
        {
            Vector3 from = c.at;
            bool empty = part >= c.amount;
            Lessen(change, c, part);
            if (empty)
            {
                Settle(change, c, from);
            }
            else
            {
                CrateChanged?.Invoke(c.id, c);
            }
        }

        /// <summary>
        /// Something that is made or harvested here: into a crate of the same that has room, else in a new one, against the back wall when there is a free
        /// place, else outside the door.
        /// </summary>
        internal void PutAtHand(LifeChange change, Company company, in CrateDoor at, string item, int amount, int mark)
        {
            int most = Math.Max(1, CrateMost(item));
            List<Crate> list = Of(ofCompany, company.id);
            for (int i = 0; i < list.Count && amount > 0; i++)
            {
                Crate c = list[i];
                int part = Math.Min(amount, most - c.amount);
                if (part <= 0 || c.item != item || !AtHand(c, at))
                {
                    continue;
                }
                c.mark = Marks.Join(c.amount, c.mark, part, mark);
                c.amount += part;
                amount -= part;
                Write(change, c);
                CrateChanged?.Invoke(c.id, c);
            }
            while (amount > 0)
            {
                int part = Math.Min(amount, most);
                if (!CrateSpots.Inside(at, company.fittings, life.Housing.PiecesAt(at.number), Near(at.Place, 60f), IsFlat(item) ? CrateSpots.FlatTall : CrateSpots.Tall, out Vector3 spot))
                {
                    Deliver(change, at, company.id, 0, item, amount, mark, true);
                    return;
                }
                amount -= part;
                Crate c = Make(change, item, part, mark, company.id, 0, CratePlace.Ground, 0, spot, at.Yaw);
                CrateChanged?.Invoke(c.id, c);
            }
        }

        /// <summary>A crate goes in the piles beside a door, as part of a change. What stood on it comes down.</summary>
        private void ToDoor(LifeChange change, Crate c, in CrateDoor door, bool waits)
        {
            Vector3? from = c.place == CratePlace.Ground ? c.at : (Vector3?)null;
            int pile = 0;
            List<Crate> around = new List<Crate>(Near(door.Place, 40f));
            around.Remove(c);
            Stand(change, c, CrateSpots.Next(door, around, CrateSpots.TallOf(c), ref pile), door.Yaw, true);
            if (waits && c.Outside)
            {
                c.since = null;
                Write(change, c);
            }
            if (from.HasValue)
            {
                Settle(change, c, from.Value);
            }
            CrateChanged?.Invoke(c.id, c);
        }

        /// <summary>
        /// A company leaves its building: its crates go to the door where it gets its goods from now on, and what anybody else has standing inside goes outside
        /// the same door. Both wait there for their owner.
        /// </summary>
        internal void MoveOut(LifeChange change, Company company, int building)
        {
            CrateDoor old = CrateSpots.Of(HomeBook.Work + building);
            CrateDoor to = DoorWithout(company);
            foreach (Crate c in AllOf(company.id))
            {
                if (AtHand(c, old) || c.place == CratePlace.Ground && c.inside == old.number)
                {
                    ToDoor(change, c, to, true);
                }
            }
            Clear(change, old, null);
        }

        /// <summary>Crates that stand in a home or a building go outside its door and wait there: all of them, or those that the question says.</summary>
        internal void Clear(LifeChange change, in CrateDoor door, Predicate<Crate> which)
        {
            List<Crate> inside = new List<Crate>(Near(door.Place, 60f));
            for (int i = 0; i < inside.Count; i++)
            {
                if (inside[i].inside == door.number && (which == null || which(inside[i])))
                {
                    ToDoor(change, inside[i], door, true);
                }
            }
        }

        /// <summary>The goods that a company left at a field.</summary>
        internal void LeaveField(LifeChange change, Company company, int field)
        {
            CrateDoor old = new CrateDoor(field);
            foreach (Crate c in AllOf(company.id))
            {
                if (AtHand(c, old))
                {
                    ToDoor(change, c, DoorOf(company), true);
                }
            }
        }

        /// <summary>The company is gone for good: what it still had belongs to this person now.</summary>
        /// <param name="fittings">Only its shelves, registers and the like: those are worth nothing at the auction.</param>
        internal void ToPerson(LifeChange change, long company, long person, bool fittings = false)
        {
            foreach (Crate c in AllOf(company))
            {
                if (c.freight == 0 && (!fittings || CityGame.Companies.FittingItem.Is(c.item)))
                {
                    c.company = 0;
                    c.freight = -person;
                    c.since = null;
                    Write(change, c);
                    CrateChanged?.Invoke(c.id, c);
                }
            }
        }

        /// <summary>Takes away every crate of a company that stands somewhere, and gives back what was in them: for the auction.</summary>
        internal List<Crate> Collected(LifeChange change, long company)
        {
            List<Crate> gone = new List<Crate>();
            foreach (Crate c in AllOf(company))
            {
                if (c.place == CratePlace.Ground && c.freight == 0)
                {
                    Vector3 from = c.at;
                    Remove(change, c);
                    Settle(change, c, from);
                    gone.Add(c);
                }
            }
            return gone;
        }

        /// <summary>Crates of a company that stand on the ground somewhere else than at its building and its fields.</summary>
        public int Elsewhere(Company company)
        {
            int n = 0;
            List<Crate> list = Of(ofCompany, company.id);
            List<int> fields = life.Farms.FieldsOf(company.id);
            CrateDoor shop = company.premises != null ? CrateSpots.Of(HomeBook.Work + company.premises.building) : default;
            for (int i = 0; i < list.Count; i++)
            {
                bool here = company.premises != null && AtHand(list[i], shop);
                for (int f = 0; !here && f < fields.Count; f++)
                {
                    here = AtHand(list[i], new CrateDoor(fields[f]));
                }
                n += !here && list[i].place == CratePlace.Ground && list[i].freight == 0 ? 1 : 0;
            }
            return n;
        }

        /// <summary>Out of an own crate into the pockets, without carrying it first.</summary>
        public string Grab(LifePlayer player, long id, int most)
        {
            Crate c = Find(id);
            Vector3? here = life.Where(player.client);
            string no = life.Blocked(player.client);
            if (no != null || c == null || c.place != CratePlace.Ground || !here.HasValue || (here.Value - c.at).sqrMagnitude > ItemService.DropReach * ItemService.DropReach)
            {
                return no ?? "It is not here.";
            }
            if (!MayGrab(player, c))
            {
                return "That is not yours.";
            }
            ItemDef def = Items.Find(c.item);
            Pack pack = life.Items.PackOf(player.owner);
            int part = Math.Min(Math.Min(c.amount, most), pack.Room(def));
            if (part <= 0)
            {
                return def.big ? "That is too big for your pockets." : "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            pack.Put(def, part, change, Characters.DesignItem.Mark(c.item, c.mark));
            Use(change, c, part);
            life.Items.Done(player.owner, change);
            return ItemService.Amount(c.item, part) + " in your pockets.";
        }

        /// <summary>A crate of spoiled food goes in the bin, so a wrong click never costs good things.</summary>
        private string Bin(LifePlayer player, long id)
        {
            Crate c = Find(id);
            Vector3? here = life.Where(player.client);
            if (c == null || c.item != Items.Spoiled || c.place != CratePlace.Ground || !MayGrab(player, c) || !here.HasValue || (here.Value - c.at).sqrMagnitude > ItemService.DropReach * ItemService.DropReach)
            {
                return "That is not possible.";
            }
            LifeChange change = new LifeChange();
            int n = c.amount;
            Use(change, c, n);
            life.Store(change);
            return Said(n + " spoiled things are in the bin.");
        }

        /// <summary>Own goods, of this person or of a company where they may take from the stock, that are not packed for somebody.</summary>
        private bool MayGrab(LifePlayer player, Crate c)
        {
            return c.piece == 0 && (OwnerOf(c) != 0 ? Household(player.owner, OwnerOf(c)) : c.freight == 0 && Companies.Find(c.company) != null && Companies.Find(c.company).May(player.owner, Rights.Restock | Rights.Farm));
        }
    }
}
