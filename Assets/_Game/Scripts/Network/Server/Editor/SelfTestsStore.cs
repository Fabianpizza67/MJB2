using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Net;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Saving and loading, always on the -nodb store and also on a real MariaDB when server.config.json in the project
    /// folder (git-ignored) points to a database on this computer whose name ends with "_test".
    /// </summary>
    public static class SelfTestsStore
    {
        public const string TestSuffix = "_test";

        public static void Run()
        {
            MemoryStore memory = new MemoryStore(() => DateTime.UtcNow);
            RunOn(memory, () => memory, "[-nodb] ");
            Outage();
            SelfTestsMigration009.CheckFile();

            ServerConfig config = FindTestDatabase(out string why);
            if (config == null)
            {
                Debug.Log("Server self-tests: storage checks ran with -nodb only. MariaDB skipped: " + why);
                return;
            }
            string migrations = ServerHost.MigrationsFolder;
            MySqlStore store = new MySqlStore(config, migrations);
            store.Prepare();
            new MySqlStore(config, migrations).Prepare();
            SelfTests.Check(true, "[MariaDB] migrations: applying them twice is fine");
            // A second store object has nothing in memory, so whatever it returns really came from the database.
            RunOn(store, () => new MySqlStore(config, migrations), "[MariaDB] ");
            using (SelfTestsAuth.Rig rig = new SelfTestsAuth.Rig(store))
            {
                SelfTestsAccounts.Run(rig, "[MariaDB] ");
            }
            using (SelfTestsAuth.Rig rig = new SelfTestsAuth.Rig(store))
            {
                SelfTestsInvites.RunOn(rig, "[MariaDB] ");
            }
            CityGame.Characters.EditorTools.SelfTestsCharacterService.RunOn(store, () => new MySqlStore(config, migrations), "[MariaDB] ");
            SelfTestsAdminMoney.RunOn(store, () => new MySqlStore(config, migrations), "[MariaDB] ");
            Vehicles003(config);
            CityGame.World.EditorTools.SelfTestsWorldControls.StoreRoundTrip(store, () => new MySqlStore(config, migrations), "[MariaDB] ");
            CityGame.Vehicles.EditorTools.SelfTestsVehicleStore.RunOn(store, () => new MySqlStore(config, migrations), "[MariaDB] ");
            CityGame.Phones.EditorTools.SelfTestsPhone.RunOn(store, () => new MySqlStore(config, migrations), "[MariaDB] ");
            CityGame.Health.EditorTools.SelfTestsHealth.RunOn(store, () => new MySqlStore(config, migrations), "[MariaDB] ");
            SelfTestsMigration.Run(config);
            SelfTestsMigration005.Run(config);
            SelfTestsMigration006.Run(config);
            SelfTestsMigration007.Run(config);
            SelfTestsMigration008.Run(config);
            SelfTestsMigration009.Run(config);
            CityGame.Homes.EditorTools.SelfTestsHomes.RunOn(store, () => new MySqlStore(config, migrations), "[MariaDB] ");
            CityGame.Homes.EditorTools.SelfTestsMigration011.Run(config);
            SelfTestsMigration044.Run(config);
            SelfTestsMigration045.Run(config);
            SelfTestsMigration046.Run(config);
            SelfTestsMigration047.Run(config);
            SelfTestsMigration048.Run(config);
            SelfTestsMigration049.Run(config);
            Debug.Log("Server self-tests: storage and account checks ran with -nodb and on a real MariaDB.");
        }

        /// <summary>Migration 003 is applied and made the car tables.</summary>
        private static void Vehicles003(ServerConfig config)
        {
            List<string> applied = DatabaseTools.Rows(config, config.db_name, "SELECT number FROM schema_migrations WHERE number = 3");
            List<string> tables = DatabaseTools.Rows(config, config.db_name,
                "SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name IN ('vehicles', 'vehicle_keys', 'account_items') ORDER BY table_name");
            SelfTests.Check(applied.Count == 1 && tables.Count == 3, "[MariaDB] migration 003 is applied and made the car, key and item tables (" + string.Join(", ", tables) + ")");
        }

        /// <summary>The settings of a reachable local test database, or null and the reason.</summary>
        public static ServerConfig FindTestDatabase(out string why)
        {
            string path = Path.Combine(ServerHost.BaseFolder, ServerConfig.FileName);
            if (!File.Exists(path))
            {
                why = "no " + ServerConfig.FileName + " in the project folder.";
                return null;
            }
            ServerConfig config = ServerConfig.Load(path, Environment.GetEnvironmentVariable);
            if ((config.db_host != "127.0.0.1" && config.db_host != "localhost") || !config.db_name.EndsWith(TestSuffix, StringComparison.Ordinal))
            {
                why = "the tests only touch a database on this computer with a name that ends with " + TestSuffix + ".";
                return null;
            }
            try
            {
                new MySqlStore(config, ServerHost.MigrationsFolder).Ping();
            }
            catch (StoreUnavailableException e)
            {
                why = "it does not answer (" + e.Message + ")";
                return null;
            }
            why = string.Empty;
            return config;
        }

        private static long NewAccount(IGameStore store, string name)
        {
            store.CreateAccount(new NewAccount
            {
                username = name, email = "a@example.com", passwordHash = new byte[32], passwordSalt = new byte[16], iterations = 600000, rulesVersion = 1
            }, out long id);
            return id;
        }

        private static void RunOn(IGameStore store, Func<IGameStore> reopen, string mode)
        {
            string unique = Guid.NewGuid().ToString("N").Substring(0, 8);
            using (WriteQueue queue = new WriteQueue(store))
            {
                long a = NewAccount(store, "A_" + unique);
                long b = NewAccount(store, "B_" + unique);
                Money(store, queue, reopen, a, b, unique, mode);
                Position(store, queue, reopen, a, mode);
                Shop(queue, reopen, a, "A_" + unique, unique, mode);
                World(queue, reopen, mode);
                Logs(store, queue, unique, mode);
            }
        }

        private static void Store(WriteQueue queue)
        {
            queue.Publish();
            if (!queue.WaitUntilStored(10000))
            {
                throw new TimeoutException("the store did not take the changes");
            }
        }

        private static void Money(IGameStore store, WriteQueue queue, Func<IGameStore> reopen, long a, long b, string unique, string mode)
        {
            StoredPlayer empty = store.LoadPlayer(a);
            SelfTests.Check(empty.cashCents == 0 && empty.bankCents == 0, mode + "wallet: a new account starts empty (the starting money comes with the character)");
            // Give both accounts 500,00 cash and 500,00 bank from outside, as older accounts had.
            foreach (long id in new[] { a, b })
            {
                queue.Add(new MoneyJob { from = WalletAccounts.External, fromKind = MoneyKind.Cash, to = WalletAccounts.ForAccount(id), toKind = MoneyKind.Cash, amountCents = 50000, reason = "test funds" });
                queue.Add(new MoneyJob { from = WalletAccounts.External, fromKind = MoneyKind.Bank, to = WalletAccounts.ForAccount(id), toKind = MoneyKind.Bank, amountCents = 50000, reason = "test funds" });
            }
            Store(queue);
            StoredPlayer fresh = store.LoadPlayer(a);
            SelfTests.Check(fresh.cashCents == 50000 && fresh.bankCents == 50000, mode + "wallet: money from outside arrives in cash and bank");
            DbWalletService wallet = new DbWalletService(queue);
            string from = WalletAccounts.ForAccount(a);
            string to = WalletAccounts.ForAccount(b);
            wallet.Load(from, fresh.cashCents, fresh.bankCents);
            wallet.Load(to, 50000, 50000);

            int paid = 0;
            Parallel.For(0, 64, i =>
            {
                // 64 attempts at the same time to spend 10,00 of the 500,00: exactly 50 can succeed.
                if (wallet.TryTransfer(from, MoneyKind.Bank, to, MoneyKind.Bank, 1000, "race " + unique))
                {
                    Interlocked.Increment(ref paid);
                }
            });
            SelfTests.Check(paid == 50 && wallet.GetBank(from) == 0 && wallet.GetBank(to) == 100000, mode + "wallet: 64 payments at once never overspend (" + paid + " paid)");
            SelfTests.Check(!wallet.TryTransfer(from, MoneyKind.Cash, to, MoneyKind.Cash, 50001, "too much") && !wallet.TryTransfer(from, MoneyKind.Cash, to, MoneyKind.Cash, 0, "zero")
                && !wallet.TryTransfer(from, MoneyKind.Cash, to, MoneyKind.Cash, -5, "negative") && wallet.GetCash(from) == 50000, mode + "wallet: impossible amounts are refused");
            Store(queue);
            IGameStore second = reopen();
            SelfTests.Check(second.LoadPlayer(a).bankCents == 0 && second.LoadPlayer(b).bankCents == 100000 && second.LoadPlayer(a).cashCents == 50000,
                mode + "wallet: the stored balances are the same");
            int rows = second.RecentLog(LogKind.Money, 200).FindAll(line => line.Contains("race " + unique)).Count;
            SelfTests.Check(rows == 50, mode + "money log: one line for each of the 50 payments (" + rows + ")");
        }

        private static void Position(IGameStore store, WriteQueue queue, Func<IGameStore> reopen, long a, string mode)
        {
            SelfTests.Check(!store.LoadPlayer(a).position.exists, mode + "position: a new account has none (default spawn)");
            queue.Add(new PositionJob { accountId = a, position = new SavedPosition { exists = true, x = 12.5f, y = 0.18f, z = -7.25f, yaw = 90f } });
            Store(queue);
            SavedPosition saved = reopen().LoadPlayer(a).position;
            SelfTests.Check(saved.exists && Mathf.Abs(saved.x - 12.5f) < 0.01f && Mathf.Abs(saved.z + 7.25f) < 0.01f && Mathf.Abs(saved.yaw - 90f) < 0.1f,
                mode + "position: comes back as it was saved");
        }

        private static void Shop(WriteQueue queue, Func<IGameStore> reopen, long owner, string ownerName, string unique, string mode)
        {
            string shopId = "test_" + unique;
            queue.Add(new ShopCreateJob { shopId = shopId });
            queue.Add(new ShopOwnerJob { shopId = shopId, ownerAccountId = owner, ownerName = ownerName });
            queue.Add(new ShopBoxJob { shopId = shopId, item = "milk", count = 2, unitCost = 60 });
            queue.Add(new ShopSlotJob { shopId = shopId, slot = 3, state = new SavedSlot { item = "milk", stock = 7, price = 150, unitCost = 60 } });
            queue.Add(new MoneyJob
            {
                from = WalletAccounts.ForAccount(owner), fromKind = MoneyKind.Cash, to = WalletAccounts.ForShop(shopId), toKind = MoneyKind.Bank, amountCents = 450, reason = "sale"
            });
            Store(queue);
            SavedShop shop = reopen().LoadShops().Find(s => s.shopId == shopId);
            SelfTests.Check(shop != null && shop.ownerAccountId == owner && shop.ownerName == ownerName, mode + "shop: the owner is kept");
            SelfTests.Check(shop != null && shop.fundsCents == 450 && shop.boxItem == "milk" && shop.boxCount == 2, mode + "shop: funds and the carried box are kept");
            SelfTests.Check(shop != null && shop.slots.Length > 3 && shop.slots[3].item == "milk" && shop.slots[3].stock == 7 && shop.slots[3].price == 150,
                mode + "shop: stock and price are kept");
        }

        private static void World(WriteQueue queue, Func<IGameStore> reopen, string mode)
        {
            DateTime at = new DateTime(2030, 5, 6, 7, 8, 9, DateTimeKind.Utc);
            queue.Add(new WorldJob { world = new SavedWorld { exists = true, timeOfDay = 13.5f, clockOffsetHours = 2f, dayCount = 9, raining = true, wetness = 0.75f, savedAtUtc = at } });
            Store(queue);
            SavedWorld world = reopen().LoadWorld();
            SelfTests.Check(world.exists && Mathf.Abs(world.timeOfDay - 13.5f) < 0.01f && Mathf.Abs(world.clockOffsetHours - 2f) < 0.01f && world.dayCount == 9 && world.raining
                && Mathf.Abs(world.wetness - 0.75f) < 0.01f && Math.Abs((world.savedAtUtc - at).TotalSeconds) < 2, mode + "world: time, day and weather come back");
        }

        private static void Logs(IGameStore store, WriteQueue queue, string unique, string mode)
        {
            queue.Add(new LoginLogJob { name = "old_" + unique, ip = "192.0.2.1", result = "login", at = DateTime.UtcNow.AddDays(-31) });
            queue.Add(new LoginLogJob { name = "new_" + unique, ip = "192.0.2.1", result = "login" });
            queue.Add(new AdminLogJob { admin = "console", action = "kick " + unique });
            Store(queue);
            store.PurgeLogs(30, 90, 365);
            List<string> logins = store.RecentLog(LogKind.Login, 200);
            SelfTests.Check(logins.Exists(line => line.Contains("new_" + unique)) && !logins.Exists(line => line.Contains("old_" + unique)), mode + "login log: lines older than 30 days are deleted");
            SelfTests.Check(store.RecentLog(LogKind.Admin, 200).Exists(line => line.Contains("kick " + unique)), mode + "admin log: actions are kept");
        }

        /// <summary>The database goes away for a moment: nothing may be lost or stored twice.</summary>
        private static void Outage()
        {
            MemoryStore store = new MemoryStore(() => DateTime.UtcNow);
            using (WriteQueue queue = new WriteQueue(store))
            {
                long a = NewAccount(store, "A_out");
                long b = NewAccount(store, "B_out");
                store.MarkAsOlderAccount(a, 50000, 50000);
                store.MarkAsOlderAccount(b, 50000, 50000);
                DbWalletService wallet = new DbWalletService(queue);
                wallet.Load(WalletAccounts.ForAccount(a), 50000, 50000);
                wallet.Load(WalletAccounts.ForAccount(b), 50000, 50000);
                store.Available = false;
                for (int i = 0; i < 10; i++)
                {
                    wallet.TryTransfer(WalletAccounts.ForAccount(a), MoneyKind.Cash, WalletAccounts.ForAccount(b), MoneyKind.Cash, 100, "outage");
                    queue.Publish();
                }
                SelfTests.Check(!queue.WaitUntilStored(1500) && !queue.Healthy, "outage: changes wait while the database is away");
                store.Available = true;
                SelfTests.Check(queue.WaitUntilStored(15000) && store.LoadPlayer(a).cashCents == 49000 && store.LoadPlayer(b).cashCents == 51000,
                    "outage: afterwards every payment is stored exactly once");
            }
        }
    }
}
