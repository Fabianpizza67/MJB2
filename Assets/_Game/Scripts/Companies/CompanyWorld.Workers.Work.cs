using System;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>The work of the town workers: what they make next, one stored change per piece, and filling the shelves. What they cost is in CompanyWorld.Workers.cs.</summary>
    public sealed partial class CompanyWorld
    {
        /// <summary>
        /// The sign is turned and it is within the hours. A company that only keeps its goods in a building needs no cash register for this, and a farm without a
        /// building has hours for its fields.
        /// </summary>
        private bool WorkHours(Company c)
        {
            if (c.frozen || c.closed)
            {
                return false;
            }
            return c.premises != null ? c.premises.open && WithinHours(c.premises) : c.Can(Ability.Farms) && Between(Workers.field_from_hour, Workers.field_until_hour);
        }

        private void WorkersSecond()
        {
            workIn -= 1f;
            if (workIn <= 0f)
            {
                workIn = WorkStep;
                WorkerStep(WorkStep);
            }
        }

        /// <summary>
        /// A piece of the day for all town workers. The time comes from the running server, so while it is off nothing is made; with nobody of the company
        /// online they are slower.
        /// </summary>
        public void WorkerStep(float seconds)
        {
            foreach (Company c in companies.Values)
            {
                if (c.workers.hired && (WorkHours(c) || Helps(c)))
                {
                    double time = seconds * (Attended(c) ? 1d : Workers.offline_speed_percent / 100d);
                    if (time > 0d)
                    {
                        Work(c, time);
                    }
                }
            }
        }

        private void Work(Company c, double time)
        {
            TownWorkers w = c.workers;
            string today = Today;
            if (w.day != today)
            {
                // Midnight settles the day before; until then its bill is not mixed with today.
                if (w.cents > 0d)
                {
                    return;
                }
                w.day = today;
            }
            w.why = string.Empty;
            // Selling at the stall of the market is work too, also while the building is closed.
            double worked = Helps(c) ? time : 0d;
            if (WorkHours(c))
            {
                worked = Math.Max(worked, Make(c, time));
                worked = Math.Max(worked, Carry(c, time));
                if (c.Can(Ability.Farms) && WorkersFarm != null)
                {
                    worked = Math.Max(worked, Math.Min(time, WorkersFarm(c, (float)(time / 60d)) * 60d));
                }
            }
            if (worked <= 0d)
            {
                return;
            }
            w.seconds += worked;
            w.cents += WorkerDayCents(c) * worked / (Workers.day_hours * 3600d);
            w.unsaved += worked;
            if (w.unsaved >= SaveEvery)
            {
                LifeChange change = new LifeChange();
                WriteWorkers(change, c);
                life.Store(change);
            }
        }

        /// <summary>How much of a plain thing is in the crates; better ones count too, but what is made from them is still plain.</summary>
        private int AnyInCrates(Company c, string item)
        {
            return InCrates(c, item) + InCrates(c, item + ".2") + InCrates(c, item + ".3");
        }

        private int OnShelves(Company c, string item)
        {
            int n = 0;
            for (int i = 0; i < c.fittings.Count; i++)
            {
                for (int p = 0; Displays(c.fittings[i].kind) && p < c.fittings[i].places.Length; p++)
                {
                    StockPlace s = c.fittings[i].places[p];
                    n += s != null && s.item == item ? s.amount : 0;
                }
            }
            return n;
        }

        /// <summary>Why this cannot be made now, or null.</summary>
        private string WhyNotMake(Company c, WorkerRecipe r)
        {
            for (int i = 0; i < r.needs.Length; i++)
            {
                if (AnyInCrates(c, r.needs[i].item) < r.needs[i].number)
                {
                    return "waiting: there is not enough " + (Items.Find(r.needs[i].item)?.name ?? r.needs[i].item).ToLowerInvariant() + " in the crates.";
                }
            }
            return InCrates(c, r.product) + OnShelves(c, r.product) >= Workers.most_stock ? "waiting: there is enough of everything." : CrateRoom(c, r.product) < r.amount ? "waiting: the storage crates are full." : null;
        }

        /// <summary>What there is least of comes first.</summary>
        private WorkerRecipe NextRecipe(Company c)
        {
            WorkerRecipe best = null;
            int least = int.MaxValue;
            for (int i = 0; i < Workers.recipes.Length; i++)
            {
                WorkerRecipe r = Workers.recipes[i];
                ItemDef def = r.company == c.type.id && r.needs.Length > 0 ? Items.Find(r.product) : null;
                if (def == null || def.police || def.contraband)
                {
                    continue;
                }
                string no = WhyNotMake(c, r);
                int there = InCrates(c, r.product) + OnShelves(c, r.product);
                if (no != null)
                {
                    c.workers.why = no;
                }
                else if (there < least)
                {
                    best = r;
                    least = there;
                }
            }
            return best;
        }

        /// <summary>Returns the seconds in which something was being made.</summary>
        private double Make(Company c, double time)
        {
            TownWorkers w = c.workers;
            double left = time;
            while (left > 0d)
            {
                if (w.recipe == null || WhyNotMake(c, w.recipe) != null)
                {
                    w.recipe = NextRecipe(c);
                    w.busy = 0d;
                    if (w.recipe == null)
                    {
                        break;
                    }
                }
                double needs = Math.Max(1d, w.recipe.minutes * 60d - w.busy);
                if (left < needs)
                {
                    w.busy += left;
                    left = 0d;
                    break;
                }
                left -= needs;
                Finish(c, w.recipe);
                w.recipe = null;
            }
            return time - left;
        }

        /// <summary>One stored change: the ingredients leave the crates and the product arrives there.</summary>
        private void Finish(Company c, WorkerRecipe r)
        {
            LifeChange change = new LifeChange();
            for (int i = 0; i < r.needs.Length; i++)
            {
                int left = r.needs[i].number;
                for (int star = 1; star <= 3 && left > 0; star++)
                {
                    string item = star == 1 ? r.needs[i].item : r.needs[i].item + "." + star;
                    int part = Math.Min(left, InCrates(c, item));
                    if (part > 0)
                    {
                        TakeFromCrates(change, c, item, part, out _);
                        left -= part;
                    }
                }
            }
            PutInCrates(change, c, r.product, r.amount, Marks.Fresh(Items.Find(r.product), life.Now()));
            c.workers.made += r.amount;
            WriteWorkers(change, c);
            life.Store(change);
            Floored(c);
        }

        /// <summary>Fills a shelf that is half empty from the crates, one place at a time. Returns the seconds that took.</summary>
        private double Carry(Company c, double time)
        {
            TownWorkers w = c.workers;
            double each = Workers.minutes_per_shelf * 60d;
            double left = time;
            while (left > 0d && NextShelf(c, out Fitting f, out int place, out string item))
            {
                double needs = each - w.carrying;
                if (left < needs)
                {
                    w.carrying += left;
                    return time;
                }
                left -= needs;
                w.carrying = 0d;
                FillFromCrates(c, f, place, item);
            }
            return time - left;
        }

        private bool NextShelf(Company c, out Fitting shelf, out int place, out string item)
        {
            shelf = null;
            place = 0;
            item = null;
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; Displays(f.kind) && f.placed && p < f.places.Length; p++)
                {
                    StockPlace s = f.places[p];
                    if (s != null && s.price > 0 && s.amount * 2 <= MostAt(f, s.item) && InCrates(c, s.item) > 0)
                    {
                        shelf = f;
                        place = p;
                        item = s.item;
                        return true;
                    }
                }
            }
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; Stores(f.kind) && f.placed && p < f.places.Length; p++)
                {
                    StockPlace s = f.places[p];
                    if (s != null && s.amount > 0 && ForShelf(c, s.item) && !HasShelf(c, s.item) && FreePlace(c, s.item, out shelf, out place))
                    {
                        item = s.item;
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>Where goods for customers are: shelves, racks, and the places of a showroom.</summary>
        private static bool Displays(FittingKind kind)
        {
            return kind == FittingKind.Shelf || kind == FittingKind.Showroom || kind == FittingKind.ClothesRack;
        }

        private static bool FreePlace(Company c, string item, out Fitting shelf, out int place)
        {
            for (int i = 0; i < c.fittings.Count; i++)
            {
                shelf = c.fittings[i];
                for (place = 0; Displays(shelf.kind) && shelf.placed && Suits(shelf.kind, item) && place < shelf.places.Length; place++)
                {
                    if (shelf.places[place] == null)
                    {
                        return true;
                    }
                }
            }
            shelf = null;
            place = 0;
            return false;
        }

        /// <summary>A shop sells everything the town buys; a kitchen only puts out what town workers make, never its ingredients.</summary>
        private bool ForShelf(Company c, string item)
        {
            if (MarketPrice(item) <= 0)
            {
                return false;
            }
            for (int i = 0; c.Can(Ability.Cooks) && i < Workers.recipes.Length; i++)
            {
                if (Workers.recipes[i].company == c.type.id && Workers.recipes[i].product == item)
                {
                    return true;
                }
            }
            return !c.Can(Ability.Cooks);
        }

        private static bool HasShelf(Company c, string item)
        {
            for (int i = 0; i < c.fittings.Count; i++)
            {
                for (int p = 0; Displays(c.fittings[i].kind) && c.fittings[i].placed && p < c.fittings[i].places.Length; p++)
                {
                    if (c.fittings[i].places[p] != null && c.fittings[i].places[p].item == item)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
