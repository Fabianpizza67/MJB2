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
        /// Farm work by town workers: the company, and the minutes they have now. Returns in how many of them there was something to do; only those are paid.
        /// Set by the farms.
        /// </summary>
        public Func<Company, float, float> WorkersFarm;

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
                + "They stop when something runs out, and are paid at midnight from the account of the company. While you and your staff are all offline they work at "
                + Workers.offline_speed_percent.ToString("0") + "% of their speed, and about " + life.TownRules.Number(OfflinePercent).ToString("0") + "% of the customers come.";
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
            for (int i = 0; i < Workers.recipes.Length; i++)
            {
                WorkerRecipe r = Workers.recipes[i];
                ItemDef def = r.company == c.type.id ? Items.Find(r.product) : null;
                if (def != null)
                {
                    page.Line(ItemService.Amount(r.product, r.amount) + ": from " + NeedText(r) + ", " + r.minutes.ToString("0.#") + " minutes");
                }
            }
            if (c.Can(Ability.Farms) && WorkersFarm != null)
            {
                page.Line("On the fields they plough and sow where you bought seed, harvest and pick what is ripe (always plain, for the gate), and feed hungry animals from the account.");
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
        private string Can(Company c)
        {
            return c.type.id == CompanyTypes.Delivery ? null : c.Can(Ability.Farms) && WorkersFarm != null ? "look after the fields and fill the shelves"
                : c.Can(Ability.Farms) ? "fill the shelves from the storage crates; the work on the fields stays with your own people" : c.Can(Ability.Cooks) && Array.Exists(Workers.recipes, r => r.company == c.type.id)
                ? "make these things and fill the shelves" : c.Can(Ability.Counter) ? "help customers at the counter and fill the shelves and racks from the storage crates"
                : c.Can(Ability.Builds) ? "fill the showroom from the storage crates; the workbench stays with your own people" : "fill the shelves from the storage crates";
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
            if (Helps(c))
            {
                return "selling on the market" + (WorkHours(c) && w.recipe != null ? " and making " + ItemService.Amount(w.recipe.product, w.recipe.amount) : string.Empty) + ".";
            }
            return !WorkHours(c) ? c.premises == null ? "at home, it is too early or too late for the fields." : "at home, " + c.name + " is closed." : w.recipe != null ? "making " + ItemService.Amount(w.recipe.product, w.recipe.amount) + "."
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
            Floored(c);
            LifeWorld.Log("Company " + c.id + " \"" + c.name + "\": town workers " + (on ? "hired" : "sent home") + " by " + life.NameOf(player.owner) + ".");
            return on ? c.premises != null ? "Town workers are hired. They work while " + c.name + " is open." : "Town workers are hired. They work on the fields from " + Workers.field_from_hour + " to "
                + Workers.field_until_hour + " o'clock." : "They went home." + (w.cents > 0d ? " What they did today is paid at midnight." : string.Empty);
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

        private string DescribeWorkers(Company c)
        {
            TownWorkers w = c.workers;
            return c.id + "  " + c.name + ", " + c.type.id + ": town workers " + (w.hired ? "hired" : "not hired") + ", " + Money.Format(WorkerDayCents(c)) + " for " + Workers.day_hours.ToString("0.#") + " hours of work"
                + "\nDay " + (w.day.Length > 0 ? w.day : "-") + ": " + WorkText(w) + ", to pay " + Money.Format((long)Math.Ceiling(w.cents - 0.0001d)) + (w.owed > 0 ? "\nOWED: " + Money.Format(w.owed) : string.Empty)
                + (w.hired ? "\nNow: " + Doing(c) : string.Empty) + "\nSomebody of the company is " + (Attended(c) ? "online" : "not online") + ".";
        }
    }
}
