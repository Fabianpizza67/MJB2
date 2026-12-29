using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.World.Interiors;

namespace CityGame.Life
{
    /// <summary>The pay at midnight (Dutch time), for the town, the hospital, the chief of police and companies.</summary>
    public sealed partial class LifeWorld
    {
        // ---------------------------------------------------------------- pay

        /// <summary>
        /// Pays every day before today that was not settled yet: at midnight, and at the start for the days the server missed. The ledger row, the day and
        /// the money are one stored change, and the ledger has one row per person, job and day: nothing is ever paid twice.
        /// </summary>
        public int Settle(string today)
        {
            List<DutyDay> open = new List<DutyDay>();
            foreach (DutyDay day in duty.Values)
            {
                if (!day.paid && string.CompareOrdinal(day.day, today) < 0)
                {
                    open.Add(day);
                }
            }
            open.Sort((a, b) => a.day != b.day ? string.CompareOrdinal(a.day, b.day) : a.owner != b.owner ? a.owner.CompareTo(b.owner) : b.seconds.CompareTo(a.seconds));
            int paid = 0;
            for (int i = 0; i < open.Count; i++)
            {
                long cents = open[i].seconds >= config.jobs.minutes_needed * 60 ? PayDay(open[i], string.Empty) : 0;
                paid += cents > 0 ? 1 : 0;
                // Money that could not be moved stays open and is tried again the next time.
                if (!open[i].paid && cents >= 0)
                {
                    open[i].paid = true;
                    SaveDuty(open[i]);
                }
            }
            if (paid > 0)
            {
                Log("Daily pay: " + paid + " payment(s).");
            }
            return paid;
        }

        /// <summary>There is a day in this job that was worked long enough and is not settled yet.</summary>
        public bool HasOpenDuty(long owner, string job)
        {
            foreach (DutyDay day in duty.Values)
            {
                if (day.owner == owner && day.job == job && !day.paid && day.seconds >= config.jobs.minutes_needed * 60)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>A day of work for a company: paid from its account, or written down as owed. Either way the day is closed, in the same stored change.</summary>
        private long PayCompanyDay(DutyDay day)
        {
            string key = DutyKey(day.owner, day.job, day.day);
            LifeChange change = new LifeChange();
            bool owed = false;
            long cents = ledger.Contains(key) ? 0 : Companies.PayWage(day.job, day.owner, day.day, change, out owed);
            if (cents == 0)
            {
                return 0;
            }
            day.paid = true;
            ledger.Add(key);
            change.Write(LifeTables.Duty, day.owner, day.job, day.day, (int)day.seconds, true);
            Store(change);
            if (owed)
            {
                return 0;
            }
            TellOwner(day.owner, "Pay from " + Companies.OfDuty(day.job).name + ": " + Money.Format(cents) + ".");
            Notify(day.owner, LifeView.Phone);
            return cents;
        }

        private long PayDay(DutyDay day, string by)
        {
            if (CompanyWorld.IsDuty(day.job))
            {
                return PayCompanyDay(day);
            }
            string key = day.owner + "|" + day.day;
            long before = paidOn.TryGetValue(key, out long got) ? got : 0;
            // The hospital and the chief of police have their own pay, which does not stop at what the town pays others at most.
            long own = OwnPay(day.owner, day.job, day.day);
            // By hand an admin also pays a day that was too short.
            long cents = own > 0 ? own : Math.Min(Math.Max(config.jobs.pay_cents, config.jobs.PayFor(day.seconds)), config.jobs.daily_cap_cents - before);
            if (cents <= 0 || ledger.Contains(DutyKey(day.owner, day.job, day.day)))
            {
                return 0;
            }
            string account = OpenAccount(day.owner);
            LifeChange change = new LifeChange();
            if (!Wallets.Service.TryTransferBundled(WalletAccounts.External, MoneyKind.Bank, account, MoneyKind.Bank, cents, "Daily pay", change.money.Add))
            {
                Log("WARNING: the daily pay of " + Person(day.owner).username + " could not be paid.");
                return -1;
            }
            day.paid = true;
            CountPaid(day.owner, day.job, day.day, cents);
            change.Write(LifeTables.Duty, day.owner, day.job, day.day, (int)day.seconds, true);
            change.Write(LifeTables.Pay, day.owner, day.job, day.day, cents, Now(), by);
            Medical.Paid(day.owner, day.job, day.day, change);
            Police.Paid(day.owner, day.job, day.day, change);
            Tax.Earned(day.owner, cents, day.day, change);
            Store(change);
            TellOwner(day.owner, "Daily pay: " + Money.Format(cents) + " for your work as " + Jobs.Find(day.job).name.ToLowerInvariant() + ".");
            Notify(day.owner, LifeView.Phone);
            return cents;
        }

        /// <summary>The pay of a job that has its own, 0 for the others.</summary>
        private long OwnPay(long owner, string job, string day)
        {
            long hospital = Medical.PayFor(owner, job, day);
            return hospital > 0 ? hospital : Police.PayFor(owner, job);
        }

        /// <summary>The wallet of somebody, also when they are not here.</summary>
        public string OpenAccount(long owner)
        {
            ulong client = ClientOf(owner);
            if (client != ulong.MaxValue)
            {
                return WalletOf(client);
            }
            LifePerson person = Person(owner);
            string account = AccountOf(owner);
            OpenWallet(account, person.cashCents, person.bankCents);
            return account;
        }

        /// <summary>The wallet of an account that is not connected.</summary>
        public Func<long, string> AccountOf = WalletAccounts.ForAccount;
    }
}
