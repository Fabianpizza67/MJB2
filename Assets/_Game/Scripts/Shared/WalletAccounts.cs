using System.Globalization;

namespace CityGame.Economy
{
    /// <summary>
    /// Names of wallet accounts: "account:12" is a registered player (database id), "player:3" a player of a
    /// development host session (connection id, nothing is saved) and "shop:supermarket" a shop's funds.
    /// </summary>
    public static class WalletAccounts
    {
        /// <summary>What a development host session starts with (nothing is saved there).</summary>
        public const long StartCashCents = 50000;
        public const long StartBankCents = 50000;

        /// <summary>A newly registered account starts empty; the starting money comes with the finished character.</summary>
        public const long RegistrationCashCents = 0;
        public const long RegistrationBankCents = 0;

        /// <summary>No balance can ever grow past this, so adding can never overflow.</summary>
        public const long MaxBalanceCents = 1000000000000L;

        /// <summary>The outside world: unlimited source and sink of money.</summary>
        public const string External = "external";

        /// <summary>The account of the town: sales tax, rent and fees of the town hall.</summary>
        public const string Government = ShopPrefix + "government";

        private const string AccountPrefix = "account:";
        private const string SessionPrefix = "player:";
        private const string ShopPrefix = "shop:";

        public static string ForAccount(long accountId)
        {
            return AccountPrefix + accountId.ToString(CultureInfo.InvariantCulture);
        }

        public static string ForHostSession(ulong clientId)
        {
            return SessionPrefix + clientId.ToString(CultureInfo.InvariantCulture);
        }

        public static string ForShop(string shopId)
        {
            return ShopPrefix + shopId;
        }

        public static bool TryGetAccountId(string key, out long accountId)
        {
            accountId = 0;
            return key != null && key.StartsWith(AccountPrefix, System.StringComparison.Ordinal)
                && long.TryParse(key.Substring(AccountPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out accountId);
        }

        public static bool TryGetShopId(string key, out string shopId)
        {
            shopId = null;
            if (key == null || !key.StartsWith(ShopPrefix, System.StringComparison.Ordinal) || key.Length == ShopPrefix.Length)
            {
                return false;
            }
            shopId = key.Substring(ShopPrefix.Length);
            return true;
        }
    }
}
