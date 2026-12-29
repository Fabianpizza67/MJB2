using System;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>
    /// What people put in a company themselves, and what is profit. Taking the own money out again is moving money; only what comes on top is income. A company from
    /// before this was counted starts with everything in its account as own money.
    /// </summary>
    public sealed partial class CompanyWorld
    {
        private bool ownKnown;

        private void LoadOwn(LifeData data)
        {
            foreach (LifeRow r in data.Rows(PayTables.CompanyOwn))
            {
                Company c = Find(r.Long(0));
                if (c != null)
                {
                    c.own = r.Long(1);
                }
            }
        }

        /// <summary>Once after the start, when all accounts are open.</summary>
        private void KnowOwn()
        {
            if (ownKnown)
            {
                return;
            }
            ownKnown = true;
            LifeChange change = new LifeChange();
            foreach (Company c in companies.Values)
            {
                if (!c.own.HasValue)
                {
                    c.own = Funds(c);
                    change.Write(PayTables.CompanyOwn, c.id, c.own.Value);
                }
            }
            life.Store(change);
        }

        private void PutOwn(Company c, long cents, LifeChange change)
        {
            // Money that came in just now is in the account already.
            c.own = c.own.HasValue ? c.own.Value + cents : Funds(c);
            change.Write(PayTables.CompanyOwn, c.id, c.own.Value);
        }

        /// <summary>Money went from a company to somebody: first their own money, and the rest is what they earned.</summary>
        private void TakeProfit(Company c, long account, long cents, LifeChange change)
        {
            // Not known yet: everything that was in the account counts as own money.
            long own = c.own ?? Funds(c) + cents;
            long back = Math.Min(own, cents);
            c.own = own - back;
            change.Write(PayTables.CompanyOwn, c.id, c.own.Value);
            if (cents > back)
            {
                life.Housing.CountIncome(account, cents - back);
                life.Tax.Earned(account, cents - back, change);
            }
        }
    }
}
