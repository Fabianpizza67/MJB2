using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Companies;
using CityGame.Economy;

namespace CityGame.Life
{
    /// <summary>
    /// Server only: the tax on what somebody earns. Daily pay, wages, deliveries, the rent of a tenant and the profit that somebody takes out of a company count.
    /// Moving own money, loans, deposits and selling something do not. Every day has a part without tax, and only what is above it is taxed, in the same
    /// stored change as the money itself.
    /// </summary>
    public sealed class IncomeTax
    {
        public const string PercentRule = "income_tax_percent";
        public const string FreeRule = "income_tax_free_euros";
        public const string Reason = "Income tax";
        private const int DaysKept = 7;

        private sealed class Earning
        {
            public long cents;
            public long tax;
        }

        private readonly LifeWorld life;

        /// <summary>Per person the last days, the oldest first.</summary>
        private readonly Dictionary<long, SortedDictionary<string, Earning>> people = new Dictionary<long, SortedDictionary<string, Earning>>();

        public IncomeTax(LifeWorld life, LifeData data)
        {
            this.life = life;
            IncomeTaxRules rules = life.config.income_tax;
            life.TownRules.Add(PercentRule, "Income tax in percent, only on what somebody earns above the free part of a day", 0d, IncomeTaxRules.Most, () => rules.percent);
            life.TownRules.Add(FreeRule, "What somebody earns on a day without income tax, in euros", 0d, MoneyNumbers.MostEuros, () => rules.free_cents_per_day / 100d);
            foreach (LifeRow r in data.Rows(PayTables.IncomeDays))
            {
                DaysOf(r.Long(0))[r.Text(1)] = new Earning { cents = r.Long(2), tax = r.Long(3) };
            }
        }

        private SortedDictionary<string, Earning> DaysOf(long account)
        {
            if (!people.TryGetValue(account, out SortedDictionary<string, Earning> days))
            {
                days = new SortedDictionary<string, Earning>(StringComparer.Ordinal);
                people.Add(account, days);
            }
            return days;
        }

        /// <summary>What somebody earned on a day, and the tax on it.</summary>
        public long EarnedOn(long account, string day, out long tax)
        {
            Earning e = null;
            bool found = people.TryGetValue(account, out SortedDictionary<string, Earning> days) && days.TryGetValue(day, out e);
            tax = found ? e.tax : 0;
            return found ? e.cents : 0;
        }

        /// <summary>Money for work of today.</summary>
        public long Earned(long account, long cents, LifeChange change)
        {
            return Earned(account, cents, DutchTime.Day(life.Now()), change);
        }

        /// <summary>
        /// Counts what somebody earned and takes the tax from their bank account, as a part of the change that brought the money. Returns the tax.
        /// <paramref name="day"/> is the day of the work, also when the pay comes after midnight.
        /// </summary>
        public long Earned(long account, long cents, string day, LifeChange change)
        {
            if (account == 0 || cents <= 0)
            {
                return 0;
            }
            SortedDictionary<string, Earning> days = DaysOf(account);
            if (!days.TryGetValue(day, out Earning e))
            {
                days.Add(day, e = new Earning());
            }
            long free = (long)Math.Round(life.TownRules.Get(FreeRule) * 100d);
            double percent = life.TownRules.Get(PercentRule);
            long tax = IncomeTaxRules.On(cents, e.cents, free, percent);
            CompanyWorld.Ready(WalletAccounts.Government);
            if (tax > 0 && !CompanyWorld.Move(life.OpenAccount(account), MoneyKind.Bank, WalletAccounts.Government, MoneyKind.Bank, tax, Reason, change))
            {
                LifeWorld.Log("WARNING: the income tax of " + life.Person(account).username + " could not be taken.");
                tax = 0;
            }
            e.cents += cents;
            e.tax += tax;
            change.Write(PayTables.IncomeDays, account, day, e.cents, e.tax);
            while (days.Count > DaysKept)
            {
                string first = null;
                foreach (string d in days.Keys)
                {
                    first = d;
                    break;
                }
                days.Remove(first);
                change.Delete(PayTables.IncomeDays, account, first);
            }
            if (tax > 0)
            {
                life.Companies.BookTown(change, "income tax", tax, 0, life.NameOf(account));
                life.TellOwner(account, "Income tax: " + Money.Format(tax) + ", " + percent.ToString("0.#", CultureInfo.InvariantCulture) + "% of what you earned above " + Money.Format(free) + " on that day.");
            }
            return tax;
        }
    }
}
