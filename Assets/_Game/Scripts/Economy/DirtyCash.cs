using System;

namespace CityGame.Economy
{
    /// <summary>Whether cash is stolen, for everybody who looks at the notes before they take them. The crime part of the server fills it in.</summary>
    public static class DirtyCash
    {
        /// <summary>From this account, this much in cash: would stolen notes be in it?</summary>
        public static Func<string, long, bool> Holds { get; set; }

        /// <summary>
        /// A player pays a player at a till that does not look at the notes: from, account of the shop, amount, reason. The stolen notes stay in the drawer
        /// and are not in the account. How much that is, or below zero when there is not enough cash.
        /// </summary>
        public static Func<string, string, long, string, long> Cashier { get; set; }

        /// <summary>How much of the cash that was dropped just now is stolen.</summary>
        public static Func<long> Dropped { get; set; }

        /// <summary>This account picked up cash, and this much of it is stolen.</summary>
        public static Action<string, long> Found { get; set; }

        public static bool In(string account, long cents)
        {
            return Holds != null && Holds(account, cents);
        }

        /// <summary>See <see cref="Cashier"/>. Without the crime part all money is clean.</summary>
        public static long PayCashier(string from, string shop, long cents, string reason)
        {
            return Cashier != null ? Cashier(from, shop, cents, reason) : Wallets.Service.TryTransfer(from, MoneyKind.Cash, shop, MoneyKind.Bank, cents, reason) ? 0 : -1;
        }
    }
}
