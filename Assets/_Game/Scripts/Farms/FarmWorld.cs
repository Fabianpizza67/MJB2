using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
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

        public int RoomIn(FarmField f)
        {
            return Math.Max(0, Rules.store_most - f.Stored);
        }

        /// <summary>Puts as much as fits at the gate and says how much that was.</summary>
        private int PutAway(LifeChange change, FarmField f, ItemDef def, int amount, int mark = 0)
        {
            amount = Math.Min(amount, RoomIn(f));
            if (amount <= 0 || def == null)
            {
                return 0;
            }
            mark = mark == 0 ? Marks.Fresh(def, life.Now()) : mark;
            if (!f.store.TryGetValue(def.id, out FarmPile pile))
            {
                f.store[def.id] = pile = new FarmPile();
            }
            pile.mark = Marks.Join(pile.amount, pile.mark, amount, mark);
            pile.amount += amount;
            change.Write(LifeTables.FarmStore, f.index, def.id, pile.amount, pile.mark);
            return amount;
        }

        private static bool TakeAway(LifeChange change, FarmField f, string item, int amount, out int mark)
        {
            mark = 0;
            if (amount <= 0 || !f.store.TryGetValue(item, out FarmPile pile) || pile.amount < amount)
            {
                return false;
            }
            mark = pile.mark;
            pile.amount -= amount;
            if (pile.amount == 0)
            {
                f.store.Remove(item);
                change.Delete(LifeTables.FarmStore, f.index, item);
            }
            else
            {
                change.Write(LifeTables.FarmStore, f.index, item, pile.amount, pile.mark);
            }
            return true;
        }

        // ---------------------------------------------------------------- renting

        public string Rent(LifePlayer player, Company c, int index)
        {
            FarmField f = Field(index);
            if (f == null || c == null || !c.May(player.owner, Rights.Office))
            {
                return "That is not your company.";
            }
            if (!c.Can(Ability.Farms))
            {
                return "Only a farm can rent a field.";
            }
            if (f.company != 0)
            {
                return "Somebody was faster: this field is rented.";
            }
            if (c.frozen || c.closed)
            {
                return c.name + " cannot rent anything now.";
            }
            if (Of(c).Count >= Rules.most_fields)
            {
                return "One farm can rent at most " + Rules.most_fields + " fields.";
            }
            LifeChange change = new LifeChange();
            f.company = c.id;
            f.rentDay = DutchTime.Day(life.Now());
            f.unpaid = 1;
            Clean(f);
            if (!PayRent(c, f, change) || f.unpaid > 0)
            {
                f.company = 0;
                f.unpaid = 0;
                return c.name + " does not have " + Money.Format(Rules.rent_per_day_cents) + " in its account for the first day.";
            }
            Done(f, change);
            return PolderPlan.Name(index) + " is yours for " + Money.Format(Rules.rent_per_day_cents) + " a day.";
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

        /// <summary>Pays as many open days as there is money for.</summary>
        private bool PayRent(Company c, FarmField f, LifeChange change)
        {
            long each = Rules.rent_per_day_cents;
            int days = each <= 0 ? f.unpaid : (int)Math.Min(f.unpaid, CompanyWorld.Funds(c) / each);
            if (days <= 0)
            {
                return false;
            }
            CompanyWorld.Ready(WalletAccounts.Government);
            string place = PolderPlan.Name(f.index);
            if (!CompanyWorld.Move(c.Account, MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, each * days, "Rent " + place, change))
            {
                return false;
            }
            f.unpaid -= days;
            life.Companies.Book(change, c, "rent", -each * days, 0, 0, place + (days > 1 ? ", " + days + " days" : string.Empty));
            life.Companies.BookTown(change, "rent", each * days, c.id, place);
            return true;
        }

        /// <summary>The field goes back to the town. The harvest at the gate goes to the storage in the town hall.</summary>
        public void GiveUp(FarmField f, string why)
        {
            Company c = CompanyOf(f);
            LifeChange change = new LifeChange();
            foreach (KeyValuePair<string, FarmPile> pile in new List<KeyValuePair<string, FarmPile>>(f.store))
            {
                int amount = pile.Value.amount;
                if (TakeAway(change, f, pile.Key, amount, out int mark) && c != null)
                {
                    CompanyWorld.AddToBox(change, c, 0, pile.Key, amount, mark);
                }
            }
            f.company = 0;
            f.unpaid = 0;
            Clean(f);
            if (c != null)
            {
                life.Companies.Book(change, c, "left", 0, 0, 0, why);
            }
            Done(f, change);
            LifeWorld.Log("Farm: " + PolderPlan.Name(f.index) + ": " + why + ".");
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
                if (Grow(fields[i], change) | GoOff(fields[i], change) || store && fields[i].crop.Length > 0)
                {
                    Done(fields[i], change);
                }
            }
        }

        private void NewDay(string today)
        {
            for (int i = 0; i < fields.Length; i++)
            {
                FarmField f = fields[i];
                Company c = CompanyOf(f);
                if (f.company == 0)
                {
                    continue;
                }
                if (c == null || c.closed)
                {
                    GiveUp(f, "The company is closed");
                    continue;
                }
                int due = CompanyWorld.DaysBetween(f.rentDay, today);
                if (due <= 0)
                {
                    continue;
                }
                LifeChange change = new LifeChange();
                f.rentDay = today;
                f.unpaid += Math.Min(due, 31);
                PayRent(c, f, change);
                Done(f, change);
                if (f.unpaid >= Rules.rent_unpaid_days)
                {
                    GiveUp(f, "Lost: " + f.unpaid + " days of rent were not paid");
                    life.TellOwner(c.owner, c.name + " lost " + PolderPlan.Name(i) + ": the rent was not paid. The harvest is in the storage at the town hall.");
                }
                else if (f.unpaid > 0)
                {
                    life.TellOwner(c.owner, c.name + " could not pay the rent of " + PolderPlan.Name(i) + " (" + f.unpaid + " of " + Rules.rent_unpaid_days + " days).");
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

        /// <summary>What lay at the gate too long is only waste.</summary>
        private bool GoOff(FarmField f, LifeChange change)
        {
            int now = Marks.Minute(life.Now());
            List<string> old = null;
            foreach (KeyValuePair<string, FarmPile> pile in f.store)
            {
                if (pile.Value.mark > 0 && pile.Value.mark <= now && pile.Key != Items.Spoiled)
                {
                    (old = old ?? new List<string>()).Add(pile.Key);
                }
            }
            for (int i = 0; old != null && i < old.Count; i++)
            {
                int amount = f.store[old[i]].amount;
                TakeAway(change, f, old[i], amount, out _);
                PutAway(change, f, Items.Find(Items.Spoiled), amount);
            }
            return old != null;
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

        /// <summary>Animals only make something while they are fed and there is room at the gate. They never die.</summary>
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
            int whole = (int)Math.Min(f.made + 0.0001d, Rules.store_most);
            if (whole <= 0)
            {
                return false;
            }
            f.made = Math.Max(0d, f.made - whole);
            int put = PutAway(change, f, Items.WithStars(crop.item, f.fed > now ? 2 : 1), whole);
            f.made = put < whole ? 0d : f.made;
            return put > 0;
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
