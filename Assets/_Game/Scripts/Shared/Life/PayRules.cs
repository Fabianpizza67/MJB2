using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What a new player begins with: the "start" block of life.config.json. People who are already here keep what they have.</summary>
    [Serializable]
    public sealed class StartRules
    {
        public int money_cents = 50000;

        /// <summary>The kind of the free old bike (granny, city, sport, electric); empty for none. The bike shop gives nothing for it.</summary>
        public string free_bike = "granny";

        public void Limit()
        {
            money_cents = Mathf.Clamp(money_cents, 0, 100000000);
            free_bike = free_bike ?? string.Empty;
        }
    }

    /// <summary>Jobs of the town and side jobs: the "jobs" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class JobRules
    {
        /// <summary>For a day of minutes_needed at work.</summary>
        public int pay_cents = 10000;

        /// <summary>For a day of full_minutes at work, and the most that somebody gets on a day from all these jobs together.</summary>
        public int daily_cap_cents = 20000;
        [Rule(1d, 1440d, "Jobs: minutes at work before a day is paid")] public int minutes_needed = 15;
        [Rule(1d, 1440d, "Jobs: minutes at work for the full pay of a day")] public int full_minutes = 60;
        public float idle_minutes = 5f;
        public int parcels_per_round = 3;

        /// <summary>The chief of police: the pay of the first day, what every day of work adds, and the most.</summary>
        public int police_chief_least_cents = 50000;
        public int police_chief_growth_cents = 2500;
        public int police_chief_most_cents = 85000;
        [Rule(0d, 365d, "Jobs: days of work as an officer before somebody can become chief of police")] public int police_chief_after_days = 7;
        [Rule(1d, 365d, "Jobs: a chief of police who does not work for this many days is an officer again")] public int police_chief_absent_days = 7;

        public void Limit()
        {
            pay_cents = Mathf.Clamp(pay_cents, 0, 10000000);
            daily_cap_cents = Mathf.Clamp(daily_cap_cents, 0, 10000000);
            minutes_needed = Mathf.Clamp(minutes_needed, 1, 1440);
            full_minutes = Mathf.Clamp(full_minutes, minutes_needed, 1440);
            idle_minutes = Mathf.Clamp(idle_minutes, 0.5f, 60f);
            parcels_per_round = Mathf.Clamp(parcels_per_round, 1, 6);
            police_chief_least_cents = Mathf.Clamp(police_chief_least_cents, 0, 10000000);
            police_chief_growth_cents = Mathf.Clamp(police_chief_growth_cents, 0, 10000000);
            police_chief_most_cents = Mathf.Clamp(police_chief_most_cents, police_chief_least_cents, 10000000);
            police_chief_after_days = Mathf.Clamp(police_chief_after_days, 0, 365);
            police_chief_absent_days = Mathf.Clamp(police_chief_absent_days, 1, 365);
        }

        /// <summary>What so many seconds at work are worth: nothing before minutes_needed, and then more up to the full pay.</summary>
        public long PayFor(double seconds)
        {
            if (seconds < minutes_needed * 60d)
            {
                return 0;
            }
            double part = full_minutes > minutes_needed ? Math.Min(1d, (seconds - minutes_needed * 60d) / ((full_minutes - minutes_needed) * 60d)) : 1d;
            // Whole euros: nobody wants to be paid 137.42.
            return Math.Min(daily_cap_cents, (long)Math.Floor((pay_cents + Math.Max(0, daily_cap_cents - pay_cents) * part) / 100d) * 100L);
        }

        public long ChiefPay(int days)
        {
            return Math.Min(police_chief_most_cents, police_chief_least_cents + (long)police_chief_growth_cents * Math.Max(0, days));
        }
    }

    /// <summary>
    /// The tax on what somebody earns on a day: the "income_tax" block of life.config.json. What the town changes later (F10, a council) is in the database,
    /// like the sales tax.
    /// </summary>
    [Serializable]
    public sealed class IncomeTaxRules
    {
        public const float Most = 60f;

        /// <summary>Only what somebody earns on a day above free_cents_per_day is taxed.</summary>
        [InTownRules] public float percent = 5f;
        [InTownRules] public int free_cents_per_day = 60000;

        public void Limit()
        {
            percent = Mathf.Clamp(percent, 0f, Most);
            free_cents_per_day = Mathf.Clamp(free_cents_per_day, 0, 100000000);
        }

        /// <summary>The tax on an amount for somebody who earned <paramref name="before"/> already on that day.</summary>
        public static long On(long cents, long before, long free, double percent)
        {
            long taxed = Math.Max(0, before + cents - free) - Math.Max(0, before - free);
            return cents <= 0 || percent <= 0d ? 0 : (long)Math.Floor(taxed * percent / 100d + 0.5d);
        }
    }

    /// <summary>
    /// Prices that live in other files (vehicles.config.json and the settings of characters), so all money can be set in one place: the "services" block of
    /// life.config.json. -1 = the number of that other file.
    /// </summary>
    [Serializable]
    public sealed class ServiceRules
    {
        public int fuel_cents_per_litre = -1;
        public int charge_cents_per_kwh = -1;
        public int repair_cents_per_point = -1;
        public int repair_min_cents = -1;
        public int repair_kit_cents = -1;
        public int engine_repair_cents = -1;
        public int mechanic_cents = -1;
        public int fee_name_change_cents = -1;
        public int fee_look_change_cents = -1;
        public int fee_lost_id_cents = -1;
        public int fee_gender_change_cents = -1;
        public int fee_lost_key_cents = -1;
        public int fee_key_copy_cents = -1;
    }

    /// <summary>Migration 038.</summary>
    public static class PayTables
    {
        /// <summary>How long officers work, and which of them is the chief of police since when.</summary>
        public static readonly LifeTable Officers = new LifeTable("police_papers", 1, false, 0, "account_id", "days", "last_day", "chief_since", "chief_days");

        /// <summary>What somebody earned on a day, and the income tax on it.</summary>
        public static readonly LifeTable IncomeDays = new LifeTable("income_days", 2, false, 0, "account_id", "day", "cents", "tax_cents");

        /// <summary>How much of the money in a company is what people put in themselves: that can be taken out again without income tax.</summary>
        public static readonly LifeTable CompanyOwn = new LifeTable("company_own", 1, false, 0, "company_id", "cents");
    }
}
