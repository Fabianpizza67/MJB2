using CityGame.Network;
using Unity.Netcode;

namespace CityGame.Economy
{
    /// <summary>
    /// Server access point to the wallet service plus the account naming rules.
    /// The service is created when the server needs it first and dropped when the server stops,
    /// so the test wallet resets on every restart. The online server sets its DbWalletService before starting.
    /// </summary>
    public static class Wallets
    {
        public const long StartCashCents = WalletAccounts.StartCashCents;
        public const long StartBankCents = WalletAccounts.StartBankCents;

        /// <summary>The outside world: unlimited source and sink of money.</summary>
        public const string External = WalletAccounts.External;

        private static IWalletService service;
        private static NetworkManager hookedManager;

        /// <summary>Server only. Creates the test service on first use.</summary>
        public static IWalletService Service
        {
            get
            {
                if (service == null)
                {
                    service = new TestWalletService();
                    HookServerStop();
                }
                return service;
            }
        }

        /// <summary>The service if one exists, without creating one (null after the server stopped).</summary>
        public static IWalletService Current => service;

        /// <summary>Replaces the service (a database-backed one later, or a fresh one in tests).</summary>
        public static void SetService(IWalletService replacement)
        {
            service = replacement;
            HookServerStop();
        }

        /// <summary>Server: the registered account of a player, or the connection's test account in host mode.</summary>
        public static string PlayerAccount(ulong clientId)
        {
            return PlayerAccounts.TryGet(clientId, out PlayerAccounts.Entry entry)
                ? WalletAccounts.ForAccount(entry.accountId) : WalletAccounts.ForHostSession(clientId);
        }

        public static string ShopAccount(string shopId)
        {
            return WalletAccounts.ForShop(shopId);
        }

        /// <summary>Opens a player's account with the starting money if it does not exist yet.</summary>
        public static void OpenPlayer(ulong clientId)
        {
            Service.Open(PlayerAccount(clientId), StartCashCents, StartBankCents);
        }

        private static void HookServerStop()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || manager == hookedManager)
            {
                return;
            }
            hookedManager = manager;
            manager.OnServerStopped += OnServerStopped;
        }

        private static void OnServerStopped(bool wasHost)
        {
            if (hookedManager != null)
            {
                hookedManager.OnServerStopped -= OnServerStopped;
            }
            hookedManager = null;
            service = null;
        }
    }
}
