using System;

namespace CityGame.Economy
{
    /// <summary>Server: small payments to the town, a shop or a desk that belongs to nobody.</summary>
    public static class Fees
    {
        /// <summary>
        /// Pays from the bank when that has enough, otherwise in cash. The move is not stored on its own: it is handed over to be stored together
        /// with what it pays for. False when the player has not enough in either.
        /// </summary>
        public static bool TryPay(string account, long cents, string reason, Action<MoneyMove> bundle)
        {
            IWalletService wallet = Wallets.Service;
            MoneyKind kind = wallet.GetBank(account) >= cents ? MoneyKind.Bank : MoneyKind.Cash;
            return wallet.TryTransferBundled(account, kind, WalletAccounts.External, MoneyKind.Bank, cents, reason, bundle);
        }

        public static string NotEnough(long cents)
        {
            return "You do not have " + Money.Format(cents) + " in your bank account or as cash.";
        }
    }
}
