using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Freight;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>
    /// The goods of a company: what is in the crates in and at its building, and what is in its racks and fridges. Everything fits always: what finds no
    /// place in a rack stands in a crate.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private static CrateDoor ShopDoor(Company c)
        {
            return c.premises != null ? CrateSpots.Of(HomeBook.Work + c.premises.building) : default;
        }

        /// <summary>How many of something stand in crates on the ground, in the building and at its door.</summary>
        private int InLoose(Company c, string item)
        {
            return c.premises != null ? life.Freight.AtHand(c.id, ShopDoor(c), item) : 0;
        }

        /// <summary>How many of something the company has at hand: in crates, racks and fridges.</summary>
        public int InCrates(Company c, string item)
        {
            int n = InLoose(c, item);
            for (int i = 0; i < c.fittings.Count; i++)
            {
                for (int p = 0; Stores(c.fittings[i].kind) && c.fittings[i].placed && p < c.fittings[i].places.Length; p++)
                {
                    StockPlace s = c.fittings[i].places[p];
                    n += s != null && s.item == item ? s.amount : 0;
                }
            }
            return n;
        }

        /// <summary>Everything a company has at hand, by name.</summary>
        internal SortedDictionary<string, int> AtHand(Company c)
        {
            SortedDictionary<string, int> all = new SortedDictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < c.fittings.Count; i++)
            {
                for (int p = 0; Stores(c.fittings[i].kind) && c.fittings[i].placed && p < c.fittings[i].places.Length; p++)
                {
                    StockPlace s = c.fittings[i].places[p];
                    if (s != null && s.amount > 0)
                    {
                        all.TryGetValue(s.item, out int n);
                        all[s.item] = n + s.amount;
                    }
                }
            }
            if (c.premises != null)
            {
                life.Freight.CountAtHand(c.id, ShopDoor(c), all);
            }
            return all;
        }

        /// <summary>Puts goods away: food that goes off in a fridge with room, other goods in a rack where the same lies or that has a free place, the rest in crates.</summary>
        internal void PutInCrates(LifeChange change, Company c, string item, int amount, int mark)
        {
            bool cool = Items.Find(item).keeps > 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < c.fittings.Count; i++)
                {
                    Fitting f = c.fittings[i];
                    for (int p = 0; amount > 0 && Stores(f.kind) && f.placed && (cool || f.kind != FittingKind.Fridge) && p < f.places.Length; p++)
                    {
                        StockPlace s = f.places[p];
                        if (pass == 0 ? s == null || s.item != item : s != null)
                        {
                            continue;
                        }
                        int part = Math.Min(amount, CrateMost(item) - (s != null ? s.amount : 0));
                        if (part > 0)
                        {
                            AddTo(c, f, p, item, part, mark);
                            WritePlace(change, f, p);
                            amount -= part;
                        }
                    }
                }
            }
            if (amount > 0)
            {
                life.Freight.PutAtHand(change, c, life.Freight.DoorOf(c), item, amount, mark);
            }
        }

        /// <summary>Takes goods out of the crates and then out of the racks, and says when they go off. The caller has checked that they are there.</summary>
        internal void TakeFromCrates(LifeChange change, Company c, string item, int amount, out int mark)
        {
            mark = 0;
            int taken = c.premises != null ? life.Freight.TakeAtHand(change, c.id, ShopDoor(c), item, amount, ref mark) : 0;
            amount -= taken;
            for (int i = c.fittings.Count - 1; i >= 0; i--)
            {
                Fitting f = c.fittings[i];
                for (int p = f.places.Length - 1; amount > 0 && Stores(f.kind) && f.placed && p >= 0; p--)
                {
                    StockPlace s = f.places[p];
                    if (s == null || s.item != item)
                    {
                        continue;
                    }
                    int part = Math.Min(amount, s.amount);
                    mark = Marks.Join(taken, mark, part, MarkOut(f, s.mark));
                    taken += part;
                    s.amount -= part;
                    amount -= part;
                    if (s.amount == 0)
                    {
                        f.places[p] = null;
                    }
                    WritePlace(change, f, p);
                }
            }
        }

        // ---------------------------------------------------------------- once

        /// <summary>What older versions kept at the town hall, at the harbour and in the storage crates of a building, as crates at the front door. Gives the number of things.</summary>
        internal int EmptyOldStorage(LifeChange change)
        {
            int n = 0;
            foreach (Company c in companies.Values)
            {
                CrateDoor door = life.Freight.DoorOf(c);
                int had = n;
                for (int box = 0; box < c.boxes.Length; box++)
                {
                    foreach (KeyValuePair<string, Pile> pair in c.boxes[box])
                    {
                        life.Freight.Deliver(change, door, c.id, 0, pair.Key, pair.Value.amount, pair.Value.mark, true);
                        change.Delete(LifeTables.Boxes, c.id, box, pair.Key);
                        n += pair.Value.amount;
                    }
                    c.boxes[box].Clear();
                }
                for (int i = 0; i < c.fittings.Count; i++)
                {
                    Fitting f = c.fittings[i];
                    for (int p = 0; f.kind == FittingKind.Crate && p < f.places.Length; p++)
                    {
                        StockPlace s = f.places[p];
                        if (s == null)
                        {
                            continue;
                        }
                        life.Freight.Deliver(change, door, c.id, 0, s.item, s.amount, s.mark, true);
                        n += s.amount;
                        f.places[p] = null;
                        WritePlace(change, f, p);
                    }
                }
                n += CrateFittings(change, c, door);
                if (n > had)
                {
                    life.TellOwner(c.owner, "What " + c.name + " had in storage stands in crates outside now: at " + door.name + ". From now on everything is delivered like that, and your people take it from there.");
                }
            }
            return n;
        }
    }
}
