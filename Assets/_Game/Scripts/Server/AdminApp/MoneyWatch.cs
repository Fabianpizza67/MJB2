using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Economy;

namespace CityGame.Server
{
    /// <summary>
    /// Looks at every money move for amounts that are too big to be normal play: one large move, or a player who gets a lot within an hour.
    /// Money from an admin does not count. Only on the game thread, because that is where money moves.
    /// </summary>
    public sealed class MoneyWatch
    {
        private const double WindowMinutes = 60d;
        private const string AdminReason = "Admin";

        private sealed class Income
        {
            public DateTime since;
            public long cents;
            public bool warned;
        }

        private readonly Dictionary<string, Income> incomes = new Dictionary<string, Income>();
        private readonly long largeMoveCents;
        private readonly long largeHourCents;
        private readonly Func<DateTime> clock;
        private readonly Action<string, string> warn;

        /// <summary><paramref name="warn"/> gets the wallet it is about and the text after the name.</summary>
        public MoneyWatch(int largeMoveEuros, int largeHourEuros, Func<DateTime> clock, Action<string, string> warn)
        {
            largeMoveCents = largeMoveEuros * 100L;
            largeHourCents = largeHourEuros * 100L;
            this.clock = clock;
            this.warn = warn;
        }

        public void Look(MoneyMove move)
        {
            if (move.from == move.to || move.reason == AdminReason)
            {
                return;
            }
            if (move.amountCents >= largeMoveCents)
            {
                bool payer = WalletAccounts.TryGetAccountId(move.from, out _);
                warn(payer ? move.from : move.to, (payer ? "paid " : "got ") + Euros(move.amountCents) + " at once (" + move.reason + ")");
            }
            if (!WalletAccounts.TryGetAccountId(move.to, out _))
            {
                return;
            }
            DateTime now = clock();
            if (!incomes.TryGetValue(move.to, out Income income))
            {
                income = new Income { since = now };
                incomes.Add(move.to, income);
            }
            if ((now - income.since).TotalMinutes >= WindowMinutes)
            {
                income.since = now;
                income.cents = 0;
                income.warned = false;
            }
            income.cents += move.amountCents;
            if (!income.warned && income.cents >= largeHourCents)
            {
                income.warned = true;
                warn(move.to, "got " + Euros(income.cents) + " within an hour");
            }
        }

        private static string Euros(long cents)
        {
            return (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture) + " EUR";
        }
    }
}
