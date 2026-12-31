using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>The storage crates of a company: how much is in them, how much fits, putting in and taking out.</summary>
    public sealed partial class CompanyWorld
    {
        // ---------------------------------------------------------------- the crates in the back

        public int InCrates(Company c, string item)
        {
            int n = 0;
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

        internal int CrateRoom(Company c, string item)
        {
            int room = 0;
            for (int i = 0; i < c.fittings.Count; i++)
            {
                for (int p = 0; Stores(c.fittings[i].kind) && c.fittings[i].placed && p < c.fittings[i].places.Length; p++)
                {
                    StockPlace s = c.fittings[i].places[p];
                    room += s == null ? CrateMost(item) : s.item == item ? Math.Max(0, CrateMost(item) - s.amount) : 0;
                }
            }
            return room;
        }

        /// <summary>Puts goods in the crates; the caller has checked that they fit.</summary>
        internal void PutInCrates(LifeChange change, Company c, string item, int amount, int mark)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < c.fittings.Count; i++)
                {
                    Fitting f = c.fittings[i];
                    for (int p = 0; amount > 0 && Stores(f.kind) && f.placed && p < f.places.Length; p++)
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
        }

        /// <summary>Takes goods out of the crates, and says when they go off. The caller has checked that they are there.</summary>
        internal void TakeFromCrates(LifeChange change, Company c, string item, int amount, out int mark)
        {
            mark = 0;
            int taken = 0;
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
    }
}
