using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>The end of a job: the pay, the deposit, giving up, and how much somebody earned today.</summary>
    public sealed partial class HaulWorld
    {
        private sealed class HaulDay
        {
            public string day;
            public long earned;
            public int jobs;
        }

        /// <summary>Person, or company below zero (see HaulTables.Company): only the last day.</summary>
        private readonly Dictionary<long, HaulDay> days = new Dictionary<long, HaulDay>();

        private string Today => DutchTime.Day(life.Now());

        private void LoadDays(LifeData data)
        {
            foreach (LifeRow r in data.Rows(HaulTables.Days))
            {
                if (!days.TryGetValue(r.Long(0), out HaulDay d) || string.CompareOrdinal(r.Text(1), d.day) > 0)
                {
                    days[r.Long(0)] = new HaulDay { day = r.Text(1), earned = r.Long(2), jobs = r.Int(3) };
                }
            }
        }

        public long EarnedToday(long who)
        {
            return days.TryGetValue(who, out HaulDay d) && d.day == Today ? d.earned : 0;
        }

        /// <summary>What a person, or a company, can still earn with the board today.</summary>
        public long RoomToday(long who)
        {
            return Math.Max(0, (who < 0 && Companies.Find(-who) != null ? Rules.company_day_most_cents : Rules.day_most_cents) - EarnedToday(who));
        }

        private string LeftToday(long who)
        {
            return "Today you can earn " + Money.Format(RoomToday(who)) + " more here.";
        }

        private static long Who(HaulJob j)
        {
            return j.company != 0 ? HaulTables.Company(j.company) : j.owner;
        }

        private string AccountOf(HaulJob j)
        {
            Company c = j.company != 0 ? Companies.Find(j.company) : null;
            string account = c != null && !c.closed ? c.Account : life.OpenAccount(j.owner);
            CompanyWorld.Ready(account);
            return account;
        }

        /// <summary>Everything arrived: the pay and the deposit, once.</summary>
        private string Deliver(HaulJob j)
        {
            long who = Who(j);
            long earned = Rules.Earned(j.pay, j.quality, j.secondsLeft);
            long capped = Math.Min(earned, RoomToday(who));
            long damage = HiredDamage(j);
            long back = Math.Max(0, Rules.Back(j.deposit, j.quality) - damage);
            LifeChange change = new LifeChange();
            string account = AccountOf(j);
            string reason = "Freight job: " + j.What;
            CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, account, MoneyKind.Bank, capped, reason, change);
            GiveBack(j, account, back, reason, change);
            if (j.company != 0)
            {
                Companies.BookFreight(change, j.company, "freight", capped + back, j.owner, reason + ", pay " + Money.Format(capped) + " and deposit " + Money.Format(back));
            }
            else if (capped > 0)
            {
                life.Tax.Earned(j.owner, capped, change);
            }
            HaulDay d = new HaulDay { day = Today, earned = EarnedToday(who) + capped, jobs = days.TryGetValue(who, out HaulDay old) && old.day == Today ? old.jobs + 1 : 1 };
            if (old != null && old.day != d.day)
            {
                change.Delete(HaulTables.Days, who, old.day);
            }
            days[who] = d;
            change.Write(HaulTables.Days, who, d.day, d.earned, d.jobs);
            string how = Mathf.FloorToInt(j.quality) + "% good, " + (j.secondsLeft >= 0f ? "in time" : Mathf.CeilToInt(-j.secondsLeft / 60f) + " min late");
            Log(change, "delivered", j, 0, capped, how + ", deposit back " + Money.Format(back));
            End(j, change);
            string text = earned <= 0 ? "They do not want it any more: too much is broken or gone bad." : "Delivered: " + how + ". You get " + Money.Format(capped) + (capped < earned ? " (the most for one day)" : string.Empty) + ".";
            text += back > 0 ? " Deposit back: " + Money.Format(back) + "." : string.Empty;
            return text + (damage > 0 ? " The damage to the hired things cost " + Money.Format(damage) + "." : string.Empty) + (RentedBy(j.owner) ? " Leave the hired ones here; the harbour fetches them." : string.Empty);
        }

        private bool RentedBy(long owner)
        {
            foreach (HaulRent r in rents.Values)
            {
                if (r.owner == owner)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The deposit leaves the box it was in: a part to who paid it, the rest to the harbour. Together always exactly the deposit.</summary>
        private static void GiveBack(HaulJob j, string account, long back, string reason, LifeChange change)
        {
            CompanyWorld.Ready(CompanyWorld.Escrow);
            CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, account, MoneyKind.Bank, back, reason + ", deposit back", change);
            CompanyWorld.Move(CompanyWorld.Escrow, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, j.deposit - back, reason + ", deposit kept", change);
        }

        /// <summary>The job ends and the load is gone, in the same change as its money.</summary>
        private void End(HaulJob j, LifeChange change)
        {
            LifePlayer player = life.Player(life.ClientOf(j.owner));
            if (j.carrying && player != null)
            {
                Hold(j, player, false);
            }
            jobs.Remove(j);
            change.Delete(HaulTables.Jobs, j.id);
            EndRents(j, change);
            life.Store(change);
            if (j.Stolen)
            {
                life.SetStolen(j.trailer, false, 0);
            }
            foreach (long id in new[] { j.trailer, j.lifter })
            {
                VehicleEntry car = Vehicle(id);
                if (car != null)
                {
                    ShowLoad(car);
                }
            }
            life.Notify(j.owner, LifeView.Task);
        }

        /// <summary>A job that ends without a delivery.</summary>
        private void Close(HaulJob j, string why, bool depositBack, long thief)
        {
            LifeChange change = new LifeChange();
            long back = depositBack ? j.deposit : 0;
            GiveBack(j, AccountOf(j), back, "Freight job: " + j.What, change);
            if (j.company != 0 && back > 0)
            {
                Companies.BookFreight(change, j.company, "freight", back, j.owner, "Freight job: deposit back, " + why);
            }
            Log(change, "ended", j, thief, back, why);
            End(j, change);
            life.TellOwner(j.owner, "Your freight job is over: " + why + "." + (back > 0 ? " Your deposit of " + Money.Format(back) + " is back." : j.deposit > 0 ? " The harbour keeps the deposit." : string.Empty));
        }

        private string GiveUp(HaulJob j)
        {
            if (j.Stolen)
            {
                Close(j, "the load was stolen", true, j.thief);
                return null;
            }
            Close(j, "given up", j.loaded == 0, 0);
            return null;
        }
    }
}
