using System;
using System.Collections.Generic;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>
    /// What the dealer at the docks has. He remembers what was sold, forgets it slowly, and wants to have enough for a few days of that, between a least and
    /// a most. Every hour a part of what is missing comes in; of what is too much he gets rid of one. The hours that the server was off count too.
    /// </summary>
    public sealed class DockStock
    {
        private const int MostSteps = 1000;

        private sealed class Shelf
        {
            public string item;
            public int amount;

            /// <summary>Sold, with less weight the longer ago it was.</summary>
            public double demand;
            public DateTime at;
        }

        private readonly LifeWorld life;
        private readonly Dictionary<string, Shelf> shelves = new Dictionary<string, Shelf>();

        private DockRules Rules => life.config.docks;

        public DockStock(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(CrimeTables.DockStock))
            {
                shelves[r.Text(0)] = new Shelf { item = r.Text(0), amount = Math.Max(0, r.Int(1)), demand = Math.Max(0d, r.Double(2)), at = r.Time(3) ?? DateTime.UtcNow };
            }
        }

        public int Amount(string item)
        {
            return Of(item).amount;
        }

        /// <summary>How many he wants to have now.</summary>
        public int Wanted(string item)
        {
            return Wanted(Of(item));
        }

        private int Wanted(Shelf shelf)
        {
            DockGood good = Rules.Of(shelf.item);
            return Mathf.Clamp((int)Math.Round(shelf.demand * Rules.stock_days / Rules.memory_days), good.least, good.most);
        }

        private Shelf Of(string item)
        {
            if (!shelves.TryGetValue(item, out Shelf shelf))
            {
                // As if just enough had been sold until now.
                DockGood good = Rules.Of(item);
                shelves[item] = shelf = new Shelf { item = item, amount = good.start, demand = good.start * Rules.memory_days / Math.Max(0.01d, Rules.stock_days), at = life.Now() };
            }
            CatchUp(shelf);
            return shelf;
        }

        private void CatchUp(Shelf shelf)
        {
            TimeSpan step = TimeSpan.FromMinutes(Rules.restock_minutes);
            int steps = 0;
            while (shelf.at + step <= life.Now() && steps++ < MostSteps)
            {
                shelf.at += step;
                shelf.demand *= Math.Exp(-step.TotalDays / Rules.memory_days);
                int wanted = Wanted(shelf);
                if (shelf.amount < wanted)
                {
                    shelf.amount += Mathf.CeilToInt((wanted - shelf.amount) * Rules.restock_percent * 0.01f);
                }
                else if (shelf.amount > wanted)
                {
                    shelf.amount--;
                }
            }
            if (steps > MostSteps)
            {
                // Longer than anybody remembers.
                shelf.at = life.Now();
            }
        }

        /// <summary>For an admin who tests it: the next new goods come now.</summary>
        public void Pass(List<string> items, float minutes, LifeChange change)
        {
            for (int i = 0; i < items.Count; i++)
            {
                Shelf shelf = Of(items[i]);
                shelf.at = shelf.at.AddMinutes(-minutes);
                CatchUp(shelf);
                Write(shelf, change);
            }
        }

        /// <summary>One is sold over the counter.</summary>
        public void Sell(string item, LifeChange change)
        {
            Shelf shelf = Of(item);
            shelf.amount = Math.Max(0, shelf.amount - 1);
            shelf.demand += 1d;
            Write(shelf, change);
        }

        /// <summary>Somebody wants one that is not there: that counts as a sale, or he would never have more of it.</summary>
        public void Ask(string item, LifeChange change)
        {
            Shelf shelf = Of(item);
            shelf.demand += 1d;
            Write(shelf, change);
        }

        /// <summary>He bought one from a player.</summary>
        public void Add(string item, LifeChange change)
        {
            Shelf shelf = Of(item);
            shelf.amount = Math.Min(shelf.amount + 1, Math.Max(shelf.amount, Rules.Of(item).most));
            Write(shelf, change);
        }

        private static void Write(Shelf shelf, LifeChange change)
        {
            change.Write(CrimeTables.DockStock, shelf.item, shelf.amount, Math.Round(shelf.demand, 4), shelf.at);
        }
    }
}
