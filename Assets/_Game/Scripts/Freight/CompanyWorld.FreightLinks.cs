using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>What orders and deliveries need from the companies: their books, their storage and the check of who may do what.</summary>
    public sealed partial class CompanyWorld
    {
        internal void BookFreight(LifeChange change, long company, string kind, long amount, long account, string detail)
        {
            Company c = Find(company);
            if (c != null)
            {
                Book(change, c, kind, amount, 0, account, detail);
            }
        }

        /// <summary>Money that a company spent on goods counts with its wholesale of the day.</summary>
        internal void BookBuying(LifeChange change, long company, long cents)
        {
            if (Find(company) != null)
            {
                CompanyDay day = DayOf(company, Today);
                day.wholesale += cents;
                WriteDay(change, day);
            }
        }

        /// <summary>Money came in: pay that is still owed goes first.</summary>
        internal void SettleOwed(LifeChange change, long company)
        {
            Company c = Find(company);
            if (c != null && !c.frozen && c.owed.Count > 0)
            {
                PayOwed(c, change);
            }
        }

        internal void ShowGoods(long company)
        {
            Company c = Find(company);
            if (c != null)
            {
                Floored(c);
                Refresh(c);
            }
        }
    }
}
