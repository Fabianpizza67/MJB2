using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Freight;
using CityGame.Life;
using CityGame.World;
using UnityEngine;

namespace CityGame.Farms
{
    /// <summary>
    /// Server only: the fields of the polder. Companies rent them from the town. What grows is counted in real hours, better in a good season and in rain,
    /// and also over the time that the server was off. Whatever comes from a field first lies at its gate, and every change is one stored change.
    /// The other files have the work, the pages and the tools of the admins.
    /// </summary>
    public sealed partial class FarmWorld
    {
        private const double StoreEvery = 600d;

        private readonly LifeWorld life;
        private readonly FarmField[] fields = new FarmField[PolderPlan.Count];
        private readonly Dictionary<long, FarmTool> tools = new Dictionary<long, FarmTool>();
        private string settledDay;
        private double nextStore;
        private double nextGrow;

        /// <summary>A field looks different now.</summary>
        public event Action<int> Changed;

        /// <summary>How the weather helps, 1 is dry. Replaceable for the self-tests.</summary>
        public Func<float> Weather;

        public FarmWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            Weather = () => WeatherService.Current == null ? 1f : WeatherService.Current.IsStorm ? Rules.storm_percent / 100f : WeatherService.Current.IsRaining ? Rules.rain_percent / 100f : 1f;
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i] = new FarmField(i) { at = life.Now() };
            }
            foreach (LifeRow r in data.Rows(LifeTables.FarmFields))
            {
                FarmField f = Field(r.Int(0));
                if (f == null || life.Companies.Find(r.Long(1)) == null)
                {
                    continue;
                }
                f.company = r.Long(1);
                f.rentDay = r.Text(2);
                f.unpaid = r.Int(3);
                f.crop = Rules.Crop(r.Text(4)) != null ? r.Text(4) : string.Empty;
                f.seeds = Mathf.Clamp(r.Int(5), 0, PolderPlan.Cells);
                f.SetCells(r.Text(6));
                f.grown = Math.Max(0d, Math.Min(1d, r.Float(7)));
                f.hours = Math.Max(0d, r.Float(8));
                f.care = Math.Max(0d, r.Float(9));
                f.at = r.Time(10) ?? life.Now();
                f.ripe = r.Time(11);
                f.animals = Math.Max(0, r.Int(12));
                f.fed = r.Time(13);
                f.made = Math.Max(0d, r.Float(14));
            }
            foreach (LifeRow r in data.Rows(LifeTables.FarmStore))
            {
                FarmField f = Field(r.Int(0));
                if (f != null && f.company != 0 && r.Int(2) > 0 && Items.Find(r.Text(1)) != null)
                {
                    f.store[r.Text(1)] = new FarmPile { amount = r.Int(2), mark = r.Int(3) };
                }
            }
            AddPages();
            AddGuide();
            life.Companies.StoreFinders.Add(StoreNear);
            life.Companies.WorkersFarm = WorkFields;
        }

        private FarmRules Rules => life.config.farm;

        public IReadOnlyList<FarmField> Fields => fields;

        public FarmField Field(int index)
        {
            return index >= 0 && index < fields.Length ? fields[index] : null;
        }

        public List<FarmField> Of(Company c)
        {
            List<FarmField> list = new List<FarmField>();
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].company == c.id)
                {
                    list.Add(fields[i]);
                }
            }
            return list;
        }

        public Company CompanyOf(FarmField f)
        {
            return f.company != 0 ? life.Companies.Find(f.company) : null;
        }

        private void Write(LifeChange change, FarmField f)
        {
            if (f.company == 0)
            {
                change.Delete(LifeTables.FarmFields, f.index);
                return;
            }
            change.Write(LifeTables.FarmFields, f.index, f.company, f.rentDay, f.unpaid, f.crop, f.seeds, f.CellText(), Math.Round(f.grown, 5), Math.Round(f.hours, 4), Math.Round(f.care, 4),
                f.at, f.ripe, f.animals, f.fed, Math.Round(f.made, 5));
        }

        private void Done(FarmField f, LifeChange change)
        {
            Write(change, f);
            life.Store(change);
            Changed?.Invoke(f.index);
        }

        // ---------------------------------------------------------------- what lies at the gate

        /// <summary>The place at the gate where the crates of a field stand.</summary>
        private static CrateDoor GateOf(FarmField f)
        {
            return new CrateDoor(f.index);
        }

        /// <summary>How many things lie ready in crates at the gate.</summary>
        public int Stored(FarmField f)
        {
            int n = 0;
            foreach (KeyValuePair<string, int> pair in AtGate(f))
            {
                n += pair.Value;
            }
            return n;
        }

        /// <summary>What lies ready in crates at the gate, by name.</summary>
        public SortedDictionary<string, int> AtGate(FarmField f)
        {
            SortedDictionary<string, int> all = new SortedDictionary<string, int>(StringComparer.Ordinal);
            if (f.company != 0)
            {
                life.Freight.CountAtHand(f.company, GateOf(f), all);
            }
            return all;
        }

        /// <summary>Puts a harvest in the crates at the gate.</summary>
        private void PutAway(LifeChange change, FarmField f, ItemDef def, int amount, int mark = 0)
        {
            Company c = CompanyOf(f);
            if (amount > 0 && def != null && c != null)
            {
                life.Freight.PutAtHand(change, c, GateOf(f), def.id, amount, mark == 0 ? Marks.Fresh(def, life.Now()) : mark);
            }
        }

        private bool TakeAway(LifeChange change, FarmField f, string item, int amount, out int mark)
        {
            mark = 0;
            return amount > 0 && life.Freight.AtHand(f.company, GateOf(f), item) >= amount && life.Freight.TakeAtHand(change, f.company, GateOf(f), item, amount, ref mark) == amount;
        }

        /// <summary>Once: what lay at the gates in an older version, in crates at the same place. Gives the number of things.</summary>
        internal int EmptyOldStorage(LifeChange change)
        {
            int n = 0;
            for (int i = 0; i < fields.Length; i++)
            {
                Company c = CompanyOf(fields[i]);
                foreach (KeyValuePair<string, FarmPile> pile in fields[i].store)
                {
                    life.Freight.Deliver(change, c != null ? GateOf(fields[i]) : FreightWorld.HarbourDoor, c != null ? c.id : 0, 0, pile.Key, pile.Value.amount, pile.Value.mark, true);
                    change.Delete(LifeTables.FarmStore, i, pile.Key);
                    n += pile.Value.amount;
                }
                fields[i].store.Clear();
            }
            return n;
        }

        private void Clean(FarmField f)
        {
            f.crop = string.Empty;
            f.seeds = 0;
            f.SetAll(CellState.Rough);
            Rest(f);
            f.animals = 0;
            f.fed = null;
            f.made = 0d;
        }

        /// <summary>Growing starts from nothing.</summary>
        private void Rest(FarmField f)
        {
            f.grown = 0d;
            f.hours = 0d;
            f.care = 0d;
            f.ripe = null;
            f.at = life.Now();
        }

        // ---------------------------------------------------------------- time

        public void Second()
        {
            double clock = life.Clock();
            string today = DutchTime.Day(life.Now());
            if (today != settledDay)
            {
                settledDay = today;
                NewDay(today);
            }
            GuideSecond(clock);
            if (clock < nextGrow)
            {
                return;
            }
            nextGrow = clock + 5d;
            bool store = clock >= nextStore;
            nextStore = store ? clock + StoreEvery : nextStore;
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].company == 0)
                {
                    continue;
                }
                if (CompanyOf(fields[i]) == null)
                {
                    GiveUp(fields[i], "The company is gone");
                    continue;
                }
                LifeChange change = new LifeChange();
                if (Grow(fields[i], change) || store && fields[i].crop.Length > 0)
                {
                    Done(fields[i], change);
                }
            }
        }

        /// <summary>
        /// Before somebody does something with a field: counts the time until now and stores what that gave at once. If it stayed in memory, a crash would let
        /// the same milk and eggs come a second time.
        /// </summary>
        private void CatchUp(FarmField f)
        {
            LifeChange change = new LifeChange();
            if (Grow(f, change) || !change.Empty)
            {
                Done(f, change);
            }
        }

        /// <summary>Counts the time since the last look. True when something changed that everybody should see.</summary>
        private bool Grow(FarmField f, LifeChange change)
        {
            DateTime now = life.Now();
            double passed = Math.Max(0d, (now - f.at).TotalHours);
            CropEntry crop = Rules.Crop(f.crop);
            if (crop == null)
            {
                f.at = now;
                return false;
            }
            if (crop.kind == "animal")
            {
                return Produce(f, crop, change, now);
            }
            int before = Step(f);
            double rate = Math.Max(0.01d, crop.Month(DutchTime.FromUtc(now).Month) * Weather());
            if (f.ripe == null && f.Count(CellState.Sown) > 0)
            {
                double left = (1d - f.grown) * crop.hours / rate;
                double counted = Math.Min(passed, left);
                f.hours += counted;
                f.care += counted * rate;
                f.grown = passed >= left ? 1d : f.grown + counted * rate / crop.hours;
                if (passed >= left)
                {
                    f.ripe = now.AddHours(left - passed);
                    TellFarm(f, "The " + crop.id + " on " + PolderPlan.Name(f.index) + " is ripe. It stays good for about " + Mathf.RoundToInt(crop.ripe_hours) + " hours.");
                }
            }
            f.at = now;
            if (f.ripe.HasValue && (now - f.ripe.Value).TotalHours >= crop.ripe_hours)
            {
                Rot(f, crop);
                return true;
            }
            return Step(f) != before;
        }

        /// <summary>What can be seen from the road: ten steps of growing.</summary>
        public static int Step(FarmField f)
        {
            return f.ripe.HasValue ? 10 : (int)(f.grown * 9.99d);
        }

        private void Rot(FarmField f, CropEntry crop)
        {
            TellFarm(f, "The " + crop.id + " on " + PolderPlan.Name(f.index) + " was not harvested in time and has rotted.");
            if (crop.kind == "tree")
            {
                // The fruit falls; the trees start again.
                NextRound(f);
                return;
            }
            for (int i = 0; i < f.cells.Length; i++)
            {
                f.cells[i] = f.cells[i] == CellState.Sown ? CellState.Picked : f.cells[i];
            }
            f.crop = string.Empty;
            f.seeds = 0;
            Rest(f);
        }

        private void NextRound(FarmField f)
        {
            for (int i = 0; i < PolderPlan.Trees; i++)
            {
                f.cells[i] = CellState.Sown;
            }
            Rest(f);
        }

        /// <summary>Animals only make something while they are fed They never die.</summary>
        private bool Produce(FarmField f, CropEntry crop, LifeChange change, DateTime now)
        {
            DateTime until = f.fed.HasValue && f.fed.Value < now ? f.fed.Value : now;
            double hours = f.fed.HasValue ? Math.Max(0d, (until - f.at).TotalHours) : 0d;
            f.at = now;
            if (hours <= 0d || f.animals == 0)
            {
                return false;
            }
            f.made += hours * f.animals * crop.Month(DutchTime.FromUtc(now).Month) / crop.hours * crop.yield;
            // A little is added for the rounding of the hours.
            int whole = (int)Math.Min(f.made + 0.0001d, 1000000d);
            if (whole <= 0)
            {
                return false;
            }
            f.made = Math.Max(0d, f.made - whole);
            PutAway(change, f, Items.WithStars(crop.item, f.fed > now ? 2 : 1), whole);
            return true;
        }

        private void TellFarm(FarmField f, string text)
        {
            Company c = CompanyOf(f);
            if (c == null)
            {
                return;
            }
            life.TellOwner(c.owner, c.name + ": " + text);
            for (int i = 0; i < c.staff.Count; i++)
            {
                if (c.staff[i].state == StaffState.Works && (c.staff[i].rights & Rights.Farm) != 0)
                {
                    life.TellOwner(c.staff[i].account, c.name + ": " + text);
                }
            }
        }
    }
}
