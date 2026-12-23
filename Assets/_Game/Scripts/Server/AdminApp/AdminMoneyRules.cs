using System;
using CityGame.Economy;

namespace CityGame.Server
{
    /// <summary>How wallets are sorted and named in the money overview of the admin API.</summary>
    public static class AdminMoneyRules
    {
        /// <summary>The start of the shop name of a player company (Company.AccountPrefix, which this part of the code cannot see; a self-test compares them).</summary>
        public const string CompanyPrefix = "company-";

        public static void AddShop(EconomyOverview overview, string shopId, long cents)
        {
            if (WalletAccounts.ForShop(shopId) == WalletAccounts.Government)
            {
                overview.townCents += cents;
            }
            else if (shopId.StartsWith(CompanyPrefix, StringComparison.Ordinal))
            {
                overview.companyCents += cents;
            }
            else
            {
                overview.shopCents += cents;
            }
        }

        /// <summary>A readable name for a wallet that is not of a player.</summary>
        public static string NameOf(string wallet)
        {
            if (wallet == WalletAccounts.External)
            {
                return "outside";
            }
            if (wallet == WalletAccounts.Government)
            {
                return "town";
            }
            return WalletAccounts.TryGetShopId(wallet, out string shop) ? shop.Replace('-', ' ') : wallet;
        }
    }
}
