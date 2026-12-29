using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Housing
{
    /// <summary>What somebody earns, how much they may borrow for a home, and the score.</summary>
    public sealed partial class HousingWorld
    {
        // ---------------------------------------------------------------- what somebody earns, and may borrow

        /// <summary>Every move of money on the server: pay and what companies pay out counts as income.</summary>
        public void OnMoney(MoneyMove move)
        {
            if (move.amountCents <= 0 || !IsIncome(move.reason) || !WalletAccounts.TryGetAccountId(move.to, out long account))
            {
                return;
            }
            CountIncome(account, move.amountCents);
        }

        /// <summary>The bank looks at this when somebody wants a loan. Also the profit of a company counts.</summary>
        public void CountIncome(long account, long cents)
        {
            HomePerson p = PersonOf(account);
            string today = Today;
            p.income.TryGetValue(today, out long before);
            p.income[today] = before + cents;
            LifeChange change = new LifeChange();
            change.Write(HousingTables.Income, account, today, p.income[today]);
            while (p.income.Count > IncomeDays + 1)
            {
                string first = null;
                foreach (string day in p.income.Keys)
                {
                    first = day;
                    break;
                }
                p.income.Remove(first);
                change.Delete(HousingTables.Income, account, first);
            }
            life.Store(change);
        }

        /// <summary>Only money for work: the daily pay of the town and of companies, and freight. Money between two people never counts.</summary>
        private static bool IsIncome(string reason)
        {
            return reason == "Daily pay" || reason.StartsWith("Pay from ", StringComparison.Ordinal) || reason.StartsWith("Delivery: ", StringComparison.Ordinal);
        }

        /// <summary>What somebody earned on average on each of the last seven days.</summary>
        public long IncomeOf(long account)
        {
            long sum = 0;
            string today = Today;
            foreach (KeyValuePair<string, long> day in PersonOf(account).income)
            {
                sum += CompanyWorld.DaysBetween(day.Key, today) < IncomeDays ? day.Value : 0;
            }
            return sum / IncomeDays;
        }

        /// <summary>The most that somebody can still borrow: more with a better score and a higher income.</summary>
        public long LimitOf(long account)
        {
            int score = PersonOf(account).score;
            double part = (score - WorstScore) / (double)Math.Max(1, Rules.score_start - WorstScore);
            long most = (long)((Rules.loan_base_cents + IncomeOf(account) * Rules.loan_income_days) * Math.Max(0.0, part));
            foreach (HomeLoan l in loans.Values)
            {
                most -= l.account == account ? l.left : 0;
            }
            return Math.Max(0, most);
        }

        /// <summary>What the bank lends for this home at this price, 0 when that is nothing.</summary>
        public long LoanFor(long account, Home h, long price)
        {
            long worth = Math.Min(price, TypeOf(h).price_cents);
            long most = (long)(worth * (1.0 - Rules.loan_down_percent / 100.0));
            return Math.Max(0, Math.Min(most, LimitOf(account)) / 100 * 100);
        }

        private string LoanProblem(HomeDeal d)
        {
            return DebtOf(d.asker) > 0 ? "Pay what you owe first." : d.loan > LoanFor(d.asker, HomeAt(d.number), d.price) ? "The bank does not lend you " + Money.Format(d.loan) + " for this home now." : null;
        }

        private long WithInterest(long loan)
        {
            return loan + (long)Math.Round(loan * (double)Rules.loan_interest_percent / 100.0);
        }

        private long DayOf(long loan)
        {
            return (WithInterest(loan) + Rules.loan_days - 1) / Rules.loan_days;
        }

        private HomeLoan LoanOn(int number)
        {
            foreach (HomeLoan l in loans.Values)
            {
                if (l.number == number)
                {
                    return l;
                }
            }
            return null;
        }

        private void StartLoan(HomeDeal d, LifeChange change)
        {
            HomeLoan l = new HomeLoan
            {
                id = nextLoan++, account = d.asker, number = d.number, borrowed = d.loan, left = WithInterest(d.loan), day = DayOf(d.loan), paidDay = Today, since = life.Now()
            };
            loans.Add(l.id, l);
            Write(change, l);
            Say(change, l.account, l.number, "loan", d.loan, "You borrowed " + Money.Format(d.loan) + " from the bank of the town. " + Money.Format(l.day) + " goes from your account every night.");
        }

        private void EndLoan(HomeLoan l, LifeChange change)
        {
            loans.Remove(l.id);
            change.Delete(HousingTables.Loans, l.id);
        }

        /// <summary>Everything that somebody owes for rent and loans now.</summary>
        public long DebtOf(long account)
        {
            long sum = 0;
            foreach (Home h in homes.Values)
            {
                sum += h.let != null && h.let.tenant == account ? h.let.owed : 0;
            }
            foreach (HomeLoan l in loans.Values)
            {
                sum += l.account == account ? l.owed : 0;
            }
            return sum;
        }

        private void Score(HomePerson p, int by, LifeChange change)
        {
            int score = Math.Max(WorstScore, Math.Min(BestScore, p.score + by));
            if (score != p.score)
            {
                p.score = score;
                Write(change, p);
            }
        }
    }
}
