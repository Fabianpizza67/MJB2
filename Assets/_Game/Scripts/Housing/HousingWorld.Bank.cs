using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Housing
{
    /// <summary>
    /// Rent, home loans and the score. A new day asks for its rent and loan payments; what is not there stays owed and goes from the account as soon as
    /// there is money. After some midnights with a debt the home is lost, but never what stands in it.
    /// </summary>
    public sealed partial class HousingWorld
    {
        private const int WorstScore = 300;
        private const int BestScore = 850;
        private const int IncomeDays = 7;
        private readonly Dictionary<long, HomeLoan> loans = new Dictionary<long, HomeLoan>();
        private long nextLoan = 1;

        private void LoadLoans(LifeData data)
        {
            foreach (LifeRow r in data.Rows(HousingTables.Loans))
            {
                HomeLoan l = new HomeLoan
                {
                    id = r.Long(0), account = r.Long(1), number = r.Int(2), borrowed = r.Long(3), left = r.Long(4), day = r.Long(5), paidDay = r.Text(6), owed = r.Long(7), late = r.Int(8),
                    since = r.Time(9) ?? DateTime.UtcNow
                };
                loans[l.id] = l;
                nextLoan = Math.Max(nextLoan, l.id + 1);
            }
        }

        private static void Write(LifeChange change, HomeLoan l)
        {
            change.Write(HousingTables.Loans, l.id, l.account, l.number, l.borrowed, l.left, l.day, l.paidDay, l.owed, l.late, l.since);
        }

        // ---------------------------------------------------------------- what somebody earns, and may borrow

        /// <summary>Every move of money on the server: pay and what companies pay out counts as income.</summary>
        public void OnMoney(MoneyMove move)
        {
            if (move.amountCents <= 0 || !IsIncome(move.reason) || !WalletAccounts.TryGetAccountId(move.to, out long account))
            {
                return;
            }
            HomePerson p = PersonOf(account);
            string today = Today;
            p.income.TryGetValue(today, out long before);
            p.income[today] = before + move.amountCents;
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

        // ---------------------------------------------------------------- a new day

        private void RentDay(Home h, string today)
        {
            Let l = h.let;
            int days = CompanyWorld.DaysBetween(l.paidDay, today);
            if (days <= 0)
            {
                return;
            }
            LifeChange change = new LifeChange();
            HomePerson p = PersonOf(l.tenant);
            l.paidDay = today;
            if (l.endDay.Length > 0 && string.CompareOrdinal(today, l.endDay) > 0)
            {
                EndLet(h, "Your landlord ended the rent of " + h.Address + ".", change);
                return;
            }
            h.dirt = Math.Min(100.0, h.dirt + Rules.dirt_per_day * Math.Min(days, 3));
            Write(change, h);
            if (!p.paused)
            {
                l.late += l.owed > 0 ? 1 : 0;
                if (l.late >= Rules.unpaid_days)
                {
                    Score(p, -Rules.score_seized, change);
                    EndLet(h, "You lost " + h.Address + ": the rent was not paid for " + l.late + " days. What stood in it is in the storage of the town.", change);
                    return;
                }
                l.owed += l.rent * days - MatesPay(h, days, change);
                if (!TakeRent(h, change))
                {
                    Score(p, -Rules.score_late, change);
                    Say(change, l.tenant, h.number, "late", l.owed, "You owe " + Money.Format(l.owed) + " rent for " + h.Address + ". It goes from your account as soon as there is money. After "
                        + Rules.unpaid_days + " days you lose the home.");
                }
                else
                {
                    Score(p, Rules.score_day, change);
                }
            }
            WriteLet(change, h);
            life.Store(change);
            life.Notify(l.tenant, LifeView.Phone);
        }

        /// <summary>Everybody who lives there pays the same part. What a roommate cannot pay is for the tenant.</summary>
        private long MatesPay(Home h, int days, LifeChange change)
        {
            long share = ShareOf(h) * days;
            long sum = 0;
            for (int i = 0; i < h.mates.Count; i++)
            {
                if (!PersonOf(h.mates[i]).paused && share > 0 && Move(AccountOf(h.mates[i]), AccountOf(h.owner), share, "Part of the rent " + h.Address, change))
                {
                    sum += share;
                }
            }
            if (h.owner == 0)
            {
                life.Companies.BookTown(change, "home rent", sum, 0, h.Address);
            }
            return sum;
        }

        public long ShareOf(Home h)
        {
            return h.let != null && h.mates.Count > 0 ? h.let.rent / (h.mates.Count + 1) : 0;
        }

        /// <summary>As much of the rent as there is. True when nothing is owed any more.</summary>
        private bool TakeRent(Home h, LifeChange change)
        {
            Let l = h.let;
            long part = Math.Min(l.owed, BankOf(l.tenant));
            if (part > 0 && Move(AccountOf(l.tenant), AccountOf(h.owner), part, "Rent " + h.Address, change))
            {
                l.owed -= part;
                if (h.owner == 0)
                {
                    life.Companies.BookTown(change, "home rent", part, 0, h.Address);
                }
            }
            l.late = l.owed > 0 ? l.late : 0;
            return l.owed <= 0;
        }

        private void LoansDay(string today)
        {
            List<HomeLoan> all = new List<HomeLoan>(loans.Values);
            for (int i = 0; i < all.Count; i++)
            {
                HomeLoan l = all[i];
                int days = CompanyWorld.DaysBetween(l.paidDay, today);
                if (days <= 0)
                {
                    continue;
                }
                LifeChange change = new LifeChange();
                HomePerson p = PersonOf(l.account);
                l.paidDay = today;
                if (!p.paused)
                {
                    l.late += l.owed > 0 ? 1 : 0;
                    if (l.late >= Rules.unpaid_days)
                    {
                        Seize(l, change);
                        continue;
                    }
                    l.owed = Math.Min(l.left, l.owed + l.day * days);
                    bool paid = TakeLoan(l, change);
                    Score(p, paid ? Rules.score_day : -Rules.score_late, change);
                    if (!paid)
                    {
                        Say(change, l.account, l.number, "late", l.owed, "You owe the bank " + Money.Format(l.owed) + " for " + HomeAt(l.number).Address + ". It goes from your account as soon as there is money. After "
                            + Rules.unpaid_days + " days the town takes the home.");
                    }
                }
                if (loans.ContainsKey(l.id))
                {
                    Write(change, l);
                }
                life.Store(change);
                life.Notify(l.account, LifeView.Phone);
            }
            // Homes of owners who live there get dirty too.
            foreach (Home h in homes.Values)
            {
                if (h.let == null && h.owner != 0 && dirtDay.TryGetValue(h.number, out string day) && day != today && h.dirt < 100.0)
                {
                    h.dirt = Math.Min(100.0, h.dirt + Rules.dirt_per_day);
                    LifeChange change = new LifeChange();
                    Write(change, h);
                    life.Store(change);
                }
                dirtDay[h.number] = today;
            }
        }

        private readonly Dictionary<int, string> dirtDay = new Dictionary<int, string>();

        private bool TakeLoan(HomeLoan l, LifeChange change)
        {
            long part = Math.Min(l.owed, BankOf(l.account));
            if (part > 0 && Move(AccountOf(l.account), WalletAccounts.External, part, "Home loan " + HomeAt(l.number).Address, change))
            {
                l.owed -= part;
                l.left -= part;
            }
            l.late = l.owed > 0 ? l.late : 0;
            if (l.left <= 0)
            {
                EndLoan(l, change);
                Say(change, l.account, l.number, "loan", 0, "Your loan for " + HomeAt(l.number).Address + " is paid back. The home is all yours.");
                return true;
            }
            return l.owed <= 0;
        }

        /// <summary>Every few seconds: whoever owes something and has money now, pays.</summary>
        private void CollectDebts()
        {
            List<Home> late = null;
            foreach (Home h in homes.Values)
            {
                if (h.let != null && h.let.owed > 0 && !PersonOf(h.let.tenant).paused && BankOf(h.let.tenant) > 0)
                {
                    (late = late ?? new List<Home>()).Add(h);
                }
            }
            for (int i = 0; late != null && i < late.Count; i++)
            {
                LifeChange change = new LifeChange();
                if (TakeRent(late[i], change))
                {
                    Say(change, late[i].let.tenant, late[i].number, "paid", 0, "The rent you owed for " + late[i].Address + " is paid.");
                }
                WriteLet(change, late[i]);
                life.Store(change);
            }
            List<HomeLoan> lateLoans = null;
            foreach (HomeLoan l in loans.Values)
            {
                if (l.owed > 0 && !PersonOf(l.account).paused && BankOf(l.account) > 0)
                {
                    (lateLoans = lateLoans ?? new List<HomeLoan>()).Add(l);
                }
            }
            for (int i = 0; lateLoans != null && i < lateLoans.Count; i++)
            {
                HomeLoan l = lateLoans[i];
                LifeChange change = new LifeChange();
                if (TakeLoan(l, change) && loans.ContainsKey(l.id))
                {
                    Say(change, l.account, l.number, "paid", 0, "What you owed the bank is paid.");
                }
                if (loans.ContainsKey(l.id))
                {
                    Write(change, l);
                }
                life.Store(change);
            }
        }

        // ---------------------------------------------------------------- losing or leaving a home

        /// <summary>What is kept of the deposit because of how the home looks.</summary>
        public long DamageOf(Home h)
        {
            double over = h.dirt - Rules.good_shape_dirt;
            return h.let == null || over <= 0.0 ? 0 : (long)(h.let.deposit * Rules.dirt_deposit_percent / 100.0 * over / (100.0 - Rules.good_shape_dirt));
        }

        /// <summary>Pays the deposit back, this much of it to the tenant and the rest to the landlord.</summary>
        private void PayDeposit(Home h, long back, LifeChange change)
        {
            back = Math.Max(0, Math.Min(h.let.deposit, back));
            Move(CompanyWorld.Escrow, AccountOf(h.let.tenant), back, "Deposit back " + h.Address, change);
            Move(CompanyWorld.Escrow, AccountOf(h.owner), h.let.deposit - back, "Deposit kept " + h.Address, change);
        }

        /// <summary>The tenant goes: deposit, furniture, keys and roommates, all in one change that this stores.</summary>
        private void EndLet(Home h, string why, LifeChange change)
        {
            Let l = h.let;
            long back = l.deposit - DamageOf(h) - l.owed;
            PayDeposit(h, back, change);
            Clear(h, change);
            h.let = null;
            h.since = life.Now();
            h.dirt = 0;
            if (h.owner == 0)
            {
                h.floor = h.wall = h.paper = 0;
                h.lockLevel = 1;
                h.alarm = false;
            }
            change.Delete(HousingTables.Lets, h.number);
            Write(change, h);
            Say(change, l.tenant, h.number, "left", Math.Max(0, back), why + " You got " + Money.Format(Math.Max(0, back)) + " of the deposit back.");
            Say(change, h.owner, h.number, "left", 0, life.NameOf(l.tenant) + " does not rent " + h.Address + " any more.");
            CheckStarter(l.tenant, change);
            life.Store(change);
            PutStrangersOut(h);
            NewLock(h);
            Changed(h);
            BackToStarter(l.tenant);
        }

        /// <summary>Not paid for too long: the town takes the home for a part of its worth. What is left after the loan goes to who had it.</summary>
        private void Seize(HomeLoan l, LifeChange change)
        {
            Home h = HomeAt(l.number);
            Score(PersonOf(l.account), -Rules.score_seized, change);
            ToTown(h, change, "The town took " + h.Address + ": the loan was not paid for " + l.late + " days.");
        }

        /// <summary>What the town pays for a home.</summary>
        public long TownPays(Home h)
        {
            return (long)(TypeOf(h).price_cents * (double)Rules.buy_back_percent / 100.0);
        }

        /// <summary>A home goes back to the town. Its loan is paid from what the town pays; what is missing is forgiven. A tenant stays. Stores the change.</summary>
        private void ToTown(Home h, LifeChange change, string why)
        {
            long owner = h.owner;
            HomeLoan l = LoanOn(h.number);
            long worth = TownPays(h);
            if (l != null)
            {
                worth -= Math.Min(worth, l.left);
                EndLoan(l, change);
            }
            Move(WalletAccounts.External, AccountOf(owner), worth, "Home " + h.Address, change);
            if (h.let == null)
            {
                Clear(h, change);
                h.floor = h.wall = h.paper = 0;
                h.lockLevel = 1;
                h.alarm = false;
                h.dirt = 0;
            }
            h.owner = 0;
            h.saleCents = 0;
            h.rentCents = 0;
            h.agent = 0;
            h.since = life.Now();
            Write(change, h);
            Say(change, owner, h.number, "lost", worth, why + " You got " + Money.Format(worth) + "." + (h.let == null ? " What stood in it is in the storage of the town." : string.Empty));
            CheckStarter(owner, change);
            life.Store(change);
            if (h.let == null)
            {
                PutStrangersOut(h);
                NewLock(h);
            }
            Changed(h);
            CancelOthers(h.number);
            BackToStarter(owner);
        }

        /// <summary>An owner sells to the town, at once. The loan has to be paid with it.</summary>
        private string SellToTown(LifePlayer player, Home h)
        {
            if (h.owner != player.owner)
            {
                return "That is not your home.";
            }
            HomeLoan l = LoanOn(h.number);
            if (l != null && l.left > TownPays(h))
            {
                return "The loan is higher than what the town pays. Pay back " + Money.Format(l.left - TownPays(h)) + " first.";
            }
            ToTown(h, new LifeChange(), "You sold " + h.Address + " to the town.");
            return "Sold to the town.";
        }

        /// <summary>Pays back more of a loan than asked.</summary>
        private string PayLoan(LifePlayer player, HomeLoan l, long cents)
        {
            cents = Math.Min(cents, l?.left ?? 0);
            if (l == null || l.account != player.owner || cents <= 0)
            {
                return "There is nothing to pay.";
            }
            LifeChange change = new LifeChange();
            if (!Move(AccountOf(player.owner), WalletAccounts.External, cents, "Home loan " + HomeAt(l.number).Address, change))
            {
                return Fees.NotEnough(cents);
            }
            l.left -= cents;
            l.owed = Math.Max(0, l.owed - cents);
            l.late = l.owed > 0 ? l.late : 0;
            if (l.left <= 0)
            {
                EndLoan(l, change);
            }
            else
            {
                Write(change, l);
            }
            life.Store(change);
            return l.left <= 0 ? "The loan is paid back. The home is all yours." : "Paid. " + Money.Format(l.left) + " is left.";
        }
    }
}
