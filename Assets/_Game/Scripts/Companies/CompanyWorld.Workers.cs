using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>The town people who work for one company while its switch is on.</summary>
    public sealed class TownWorkers
    {
        public bool hired;

        /// <summary>The day of the numbers below, which is settled at midnight.</summary>
        public string day = string.Empty;
        public double seconds;
        public double cents;
        public int made;

        /// <summary>Pay that was not there at midnight. They only come back when it is paid.</summary>
        public long owed;

        // Only in memory: what they are doing now.
        public WorkerRecipe recipe;
        public double busy;
        public double carrying;
        public double unsaved;
        public string why = string.Empty;

        public bool Unpaid => owed > 0 || cents > 0d;
        public long Bill => owed + (long)Math.Ceiling(cents - 0.0001d);
    }

    /// <summary>
    /// Town workers: a switch per company. They fill the shelves from the crates and make a few simple things from what is in the crates, slower than players
    /// and for more pay than the best role of the company. Only time in which there was something to do is paid. Nothing is made without ingredients: they
    /// leave the crates and the product arrives in one stored change. With the switch off nothing happens here.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        public const string WorkersAllowed = "town_workers";
        public const string WorkerEuros = "town_worker_euros";

        private const float WorkStep = 10f;
        private const double SaveEvery = 300d;

        private float workIn = WorkStep;

        /// <summary>
        /// Farm work by town workers: the company, and the minutes they work now. Says whether there was something to do; only then the time is paid. Set by the
        /// farms.
        /// </summary>
        public Func<Company, float, bool> WorkersFarm;

        private WorkerRules Workers => Rules.workers;

        private void AddWorkerMenus()
        {
            life.AddMenu("coworkers", For(Rights.Manage), WorkersPage, WorkersAct);
        }

        private void LoadWorkers(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.Workers))
            {
                TownWorkers w = Find(r.Long(0))?.workers;
                if (w != null)
                {
                    w.hired = r.Bool(1);
                    w.day = r.Text(2);
                    w.seconds = r.Int(3);
                    w.cents = r.Long(4);
                    w.made = r.Int(5);
                    w.owed = r.Long(6);
                }
            }
        }

        private static void WriteWorkers(LifeChange change, Company c)
        {
            TownWorkers w = c.workers;
            w.unsaved = 0d;
            change.Write(LifeTables.Workers, c.id, w.hired, w.day, (int)Math.Round(w.seconds), (long)Math.Ceiling(w.cents - 0.0001d), w.made, w.owed);
        }

        /// <summary>What a full day costs: always more than the best paid role.</summary>
        public long WorkerDayCents(Company c)
        {
            long best = 0;
            for (int i = 0; i < c.roles.Count; i++)
            {
                best = Math.Max(best, c.roles[i].pay);
            }
            return Math.Max((long)Math.Round(life.TownRules.Get(WorkerEuros) * 100d), CompanyRules.Part(best, Workers.over_best_role_percent));
        }

        private long WorkerHourCents(Company c)
        {
            return (long)Math.Ceiling(WorkerDayCents(c) / (double)Workers.day_hours);
        }

        // ---------------------------------------------------------------- the switch

        private MenuPage WorkersPage(LifePlayer player, string arg)
        {
            Company c = FromArg(arg);
            TownWorkers w = c.workers;
            MenuPage page = new MenuPage { title = "Town workers of " + c.name };
            page.text = "People of the town who work here without a player. They cost " + Money.Format(WorkerHourCents(c)) + " for an hour of work, more than your own people, are slower and only make simple things. "
                + "They stop when something runs out, and are paid at midnight from the account of the company.";
            if (w.owed > 0)
            {
                page.Line("They left because " + Money.Format(w.owed) + " could not be paid.");
            }
            else if (w.seconds > 0d)
            {
                page.Line("Today: " + WorkText(w) + ", for " + Money.Format(w.Bill) + ".");
            }
            if (w.hired)
            {
                page.Line("Now: " + Doing(c));
            }
            int things = 0;
            for (int i = 0; i < Workers.recipes.Length; i++)
            {
                WorkerRecipe r = Workers.recipes[i];
                ItemDef def = r.company == c.type.id ? Items.Find(r.product) : null;
                if (def != null)
                {
                    things++;
                    page.Line(ItemService.Amount(r.product, r.amount) + ": from " + NeedText(r) + ", " + r.minutes.ToString("0.#") + " minutes");
                }
            }
            string can = Can(c);
            page.Line(can != null ? "They would " + can + "." : "There is nothing they can do for this kind of company.");
            if (w.hired)
            {
                page.Button("Send the town workers home", "off");
            }
            else if (can != null)
            {
                page.Button(w.owed > 0 ? "Pay " + Money.Format(w.owed) + " and hire them again" : "Hire town workers", "on", true);
            }
            return page.Button("Back", "back");
        }

        /// <summary>What town workers do for this kind of company, or null for nothing.</summary>
        private static string Can(Company c)
        {
            return c.type.id == CompanyTypes.Delivery ? null : c.Can(Ability.Farms) ? "look after the fields and fill the shelves" : c.Can(Ability.Cooks) ? "make these things and fill the shelves" : "fill the shelves from the storage crates";
        }

        private static string NeedText(WorkerRecipe r)
        {
            string text = string.Empty;
            for (int i = 0; i < r.needs.Length; i++)
            {
                text += (i == 0 ? string.Empty : i == r.needs.Length - 1 ? " and " : ", ") + ItemService.Amount(r.needs[i].item, r.needs[i].number);
            }
            return text.Length > 0 ? text : "nothing";
        }

        private static string WorkText(TownWorkers w)
        {
            int minutes = (int)Math.Round(w.seconds / 60d);
            return minutes / 60 + " h " + (minutes % 60).ToString("00") + " min of work, " + w.made + " things made";
        }

        private string Doing(Company c)
        {
            TownWorkers w = c.workers;
            return !WorkHours(c) ? "at home, the shop is closed." : w.recipe != null ? "making " + ItemService.Amount(w.recipe.product, w.recipe.amount) + "."
                : string.IsNullOrEmpty(w.why) ? "nothing to do." : w.why;
        }

        private string WorkersAct(LifePlayer player, string arg, string act, string typed)
        {
            Company c = FromArg(arg);
            return act == "on" ? HireWorkers(player, c, true) : act == "off" ? HireWorkers(player, c, false) : BackTo(arg);
        }

        public string HireWorkers(LifePlayer player, Company c, bool on)
        {
            TownWorkers w = c.workers;
            if (!c.May(player.owner, Rights.Manage))
            {
                return "Only the boss and managers can do that.";
            }
            if (w.hired == on)
            {
                return on ? "They already work here." : "Nobody of the town works here.";
            }
            LifeChange change = new LifeChange();
            if (on)
            {
                if (Can(c) == null)
                {
                    return "There is nothing they can do for this kind of company.";
                }
                if (!life.TownRules.On(WorkersAllowed))
                {
                    return "The town has nobody for companies now.";
                }
                if (c.frozen || c.closed)
                {
                    return c.closed ? ClosedText(c) : "The town froze this company.";
                }
                if (w.owed > 0 && !PayBill(c, change, "before they came back"))
                {
                    return NotEnough(c, w.owed) + " They want what they still have to get first.";
                }
            }
            w.hired = on;
            w.recipe = null;
            w.why = string.Empty;
            WriteWorkers(change, c);
            Book(change, c, "workers", 0, 0, player.owner, on ? "Town workers hired by " + life.NameOf(player.owner) : "Town workers sent home by " + life.NameOf(player.owner));
            life.Store(change);
            Refresh(c);
            LifeWorld.Log("Company " + c.id + " \"" + c.name + "\": town workers " + (on ? "hired" : "sent home") + " by " + life.NameOf(player.owner) + ".");
            return on ? "Town workers are hired. They work while the shop is open." : "They went home." + (w.cents > 0d ? " What they did today is paid at midnight." : string.Empty);
        }

        // ---------------------------------------------------------------- pay

        /// <summary>Pays all that they still have to get, as part of a change. False (and nothing done) without enough money.</summary>
        private bool PayBill(Company c, LifeChange change, string what)
        {
            TownWorkers w = c.workers;
            long cents = w.Bill;
            if (c.frozen || Funds(c) < cents)
            {
                return false;
            }
            if (cents > 0 && !Move(c.Account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, cents, "Town workers: " + c.name, change))
            {
                return false;
            }
            if (cents > 0)
            {
                Book(change, c, "workers", -cents, 0, 0, "Town workers, " + what);
                CompanyDay total = DayOf(c.id, Today);
                total.wages += cents;
                WriteDay(change, total);
            }
            w.owed = 0;
            w.cents = 0d;
            w.seconds = 0d;
            w.made = 0;
            return true;
        }

        /// <summary>At midnight, after the own people and the rent: the day that is over. When it cannot be paid they leave, and the bill stays.</summary>
        private void PayWorkers(Company c, string today)
        {
            TownWorkers w = c.workers;
            if (!w.Unpaid || w.day == today)
            {
                return;
            }
            LifeChange change = new LifeChange();
            long cents = w.Bill;
            bool late = w.owed > 0 && w.cents <= 0d;
            if (PayBill(c, change, w.day + ": " + WorkText(w)))
            {
                if (late)
                {
                    life.TellOwner(c.owner, c.name + " paid the town workers the " + Money.Format(cents) + " they still had to get.");
                }
            }
            else if (late)
            {
                return;
            }
            else
            {
                w.owed = cents;
                w.cents = 0d;
                w.seconds = 0d;
                w.made = 0;
                w.hired = false;
                w.recipe = null;
                Book(change, c, "workers", 0, 0, 0, "Town workers left: their pay of " + Money.Format(cents) + " for " + w.day + " could not be paid");
                life.TellOwner(c.owner, "The town workers of " + c.name + " left: " + Money.Format(cents) + " could not be paid. They come back when that is paid.");
                LifeWorld.Log("Company " + c.id + " \"" + c.name + "\": the town workers left, " + cents + " cents could not be paid.");
            }
            WriteWorkers(change, c);
            life.Store(change);
            Refresh(c);
        }

        // ---------------------------------------------------------------- work

        /// <summary>The sign is turned and it is within the hours. A barn or a warehouse needs no cash register for this.</summary>
        private bool WorkHours(Company c)
        {
            return c.premises != null && c.premises.open && !c.frozen && !c.closed && WithinHours(c.premises);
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
                if (c.workers.hired && WorkHours(c))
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
            double worked = Make(c, time);
            worked = Math.Max(worked, Carry(c, time));
            if (c.Can(Ability.Farms) && WorkersFarm != null && WorkersFarm(c, (float)(time / 60d)))
            {
                worked = time;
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
                for (int p = 0; c.fittings[i].kind == FittingKind.Shelf && p < c.fittings[i].places.Length; p++)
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
                if (def == null || def.police)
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
                double needs = w.recipe.minutes * 60d - w.busy;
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
            Fitting free = null;
            int freePlace = 0;
            for (int i = 0; i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; f.kind == FittingKind.Shelf && f.placed && p < f.places.Length; p++)
                {
                    StockPlace s = f.places[p];
                    if (s == null)
                    {
                        freePlace = free == null ? p : freePlace;
                        free = free ?? f;
                    }
                    else if (s.price > 0 && s.amount * 2 <= MostAt(f) && InCrates(c, s.item) > 0)
                    {
                        shelf = f;
                        place = p;
                        item = s.item;
                        return true;
                    }
                }
            }
            for (int i = 0; free != null && i < c.fittings.Count; i++)
            {
                Fitting f = c.fittings[i];
                for (int p = 0; Stores(f.kind) && f.placed && p < f.places.Length; p++)
                {
                    StockPlace s = f.places[p];
                    if (s != null && s.amount > 0 && ForShelf(c, s.item) && !HasShelf(c, s.item))
                    {
                        shelf = free;
                        place = freePlace;
                        item = s.item;
                        return true;
                    }
                }
            }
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
                for (int p = 0; c.fittings[i].kind == FittingKind.Shelf && c.fittings[i].placed && p < c.fittings[i].places.Length; p++)
                {
                    if (c.fittings[i].places[p] != null && c.fittings[i].places[p].item == item)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private string DescribeWorkers(Company c)
        {
            TownWorkers w = c.workers;
            return c.id + "  " + c.name + ", " + c.type.id + ": town workers " + (w.hired ? "hired" : "not hired") + ", " + Money.Format(WorkerDayCents(c)) + " for " + Workers.day_hours.ToString("0.#") + " hours of work"
                + "\nDay " + (w.day.Length > 0 ? w.day : "-") + ": " + WorkText(w) + ", to pay " + Money.Format((long)Math.Ceiling(w.cents - 0.0001d)) + (w.owed > 0 ? "\nOWED: " + Money.Format(w.owed) : string.Empty)
                + (w.hired ? "\nNow: " + Doing(c) : string.Empty) + "\nSomebody of the company is " + (Attended(c) ? "online" : "not online") + ".";
        }
    }
}
