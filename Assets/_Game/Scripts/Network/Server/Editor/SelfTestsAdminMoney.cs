using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Characters;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Phones;
using CityGame.Server;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// givemoney and takemoney: the line that is typed, the test wallet, and the whole command on a store (-nodb and, through
    /// <see cref="RunOn"/>, the test database) with the money log, the bank history and the admin log.
    /// </summary>
    public static class SelfTestsAdminMoney
    {
        private const long Max = 1000000;

        public static void Run()
        {
            Lines();
            Settings();
            TestWallet();
            MemoryStore memory = new MemoryStore(() => DateTime.UtcNow);
            RunOn(memory, () => memory, "[-nodb] ");
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "admin money: " + what);
        }

        private static AdminMoney.Order Read(bool give, string line, out string problem)
        {
            return AdminMoney.Read(give, ServerCommand.Parse("x " + line).args, Max, out problem);
        }

        private static void Lines()
        {
            AdminMoney.Order order = Read(true, "Jan de Vries 12.50", out _);
            Check(order != null && order.name == "Jan de Vries" && order.cents == 1250 && order.kind == MoneyKind.Bank && order.give, "a name of three words, cents, and the bank by itself");
            order = Read(false, "Jan Smit 7,05 cash", out _);
            Check(order != null && order.name == "Jan Smit" && order.cents == 705 && order.kind == MoneyKind.Cash && !order.give, "a comma and cash work");
            Check(Read(true, "Jan Smit 1000000", out _) != null && Read(true, "Jan Smit 1000000.01", out string most) == null && most.Contains("1.000.000,00"), "the highest amount is the setting");
            string[] bad = { "Jan Smit 0", "Jan Smit -5", "Jan Smit 1.234", "Jan Smit 1e5", "Jan Smit +5", "Jan Smit NaN", "Jan Smit 99999999999999999999", "Jan Smit", "12.50", "cash", "12.50 cash", "" };
            for (int i = 0; i < bad.Length; i++)
            {
                Check(Read(true, bad[i], out string why) == null && !string.IsNullOrEmpty(why), "refused: '" + bad[i] + "'");
            }
        }

        private static void Settings()
        {
            Check(new ServerConfig().admin_money_max_euros == 1000000, "the standard maximum is 1,000,000 euros");
            ServerConfig config = ServerConfig.Load("no such file", name => name == "CITY_ADMIN_MONEY_MAX_EUROS" ? "250" : null);
            Check(config.admin_money_max_euros == 250, "the maximum can be set");
            bool refused = false;
            try
            {
                ServerConfig.Load("no such file", name => name == "CITY_ADMIN_MONEY_MAX_EUROS" ? "0" : null);
            }
            catch (FormatException)
            {
                refused = true;
            }
            Check(refused, "a maximum of 0 is refused");
            Check(File.ReadAllText("server/server.config.example.json").Contains("\"admin_money_max_euros\": 1000000"), "the example file has the setting");
        }

        private static void TestWallet()
        {
            TestWalletService wallet = new TestWalletService();
            wallet.Open("player:1", 1000, 2000);
            AdminMoney.Order order = new AdminMoney.Order { give = true, name = "x", cents = 1250 };
            Check(AdminMoney.Move(wallet, "player:1", "x", order, out long before, out long after) == null && before == 2000 && after == 3250 && wallet.GetCash("player:1") == 1000,
                "test wallet: give goes to the bank");
            order.give = false;
            order.cents = 3251;
            string problem = AdminMoney.Move(wallet, "player:1", "x", order, out before, out after);
            Check(problem != null && problem.Contains("below zero") && before == 3250 && after == 3250 && wallet.GetBank("player:1") == 3250, "test wallet: one cent too much is refused and said");
            order.cents = 3250;
            Check(AdminMoney.Move(wallet, "player:1", "x", order, out _, out after) == null && after == 0, "test wallet: exactly everything can be taken");
            order.kind = MoneyKind.Cash;
            order.cents = 400;
            Check(AdminMoney.Move(wallet, "player:1", "x", order, out before, out after) == null && before == 1000 && after == 600 && wallet.GetBank("player:1") == 0, "test wallet: cash");
        }

        public static void RunOn(IGameStore store, Func<IGameStore> reopen, string mode)
        {
            string unique = Guid.NewGuid().ToString("N").Substring(0, 8);
            string family = "Geld" + Letters(unique);
            using (WriteQueue queue = new WriteQueue(store))
            {
                long id = Make(store, queue, "M_" + unique, "Jan", family);
                Make(store, queue, "N_" + unique, "Piet", family);
                Make(store, queue, "O_" + unique, "Piet", family);
                Make(store, queue, "P_" + unique, null, null);
                Store(queue);
                string account = WalletAccounts.ForAccount(id);
                DbWalletService wallet = new DbWalletService(queue);
                List<CharacterEntry> online = new List<CharacterEntry>();

                string Do(string line)
                {
                    ServerCommand command = ServerCommand.Parse(line);
                    AdminMoney.Order order = AdminMoney.Read(command.name == "givemoney", command.args, Max, out string problem);
                    return order == null ? problem : AdminMoney.Run(order, reopen().FindCharacters(order.name), online, wallet,
                        text => queue.Add(new AdminLogJob { admin = "console", action = text }), out _);
                }

                string said = Do("givemoney jan " + family.ToUpperInvariant() + " 100.50");
                Store(queue);
                Check(said.Contains("100,50") && reopen().LoadPlayer(id).bankCents == 10050, mode + "give to somebody who is offline, by character name (" + said + ")");
                Do("takemoney M_" + unique + " 0.50");
                Store(queue);
                Check(reopen().LoadPlayer(id).bankCents == 10000, mode + "take, by username");
                said = Do("takemoney Jan " + family + " 100.01");
                Store(queue);
                Check(said.Contains("below zero") && said.Contains("100,00") && reopen().LoadPlayer(id).bankCents == 10000 && wallet.GetBank(account) == 10000,
                    mode + "taking more than there is changes nothing and says so (" + said + ")");
                Do("givemoney Jan " + family + " 20 cash");
                Do("takemoney Jan " + family + " 5 cash");
                Store(queue);
                StoredPlayer now = reopen().LoadPlayer(id);
                Check(now.cashCents == 1500 && now.bankCents == 10000, mode + "cash is given and taken without the bank");

                List<BankTransaction> rows = reopen().LoadPhone(id).bank;
                Check(rows.Count == 2 && rows[0].description == "Admin" && rows[0].amountCents == -50 && rows[1].description == "Admin" && rows[1].amountCents == 10050,
                    mode + "the bank history has a row 'Admin' for both bank changes and none for cash (" + rows.Count + ")");
                List<string> log = reopen().RecentLog(LogKind.Admin, 200).FindAll(line => line.Contains("M_" + unique));
                Check(log.Count == 4 && log.Exists(line => line.Contains("console") && line.Contains("givemoney Jan " + family) && line.Contains("100.50 bank, before 0.00, after 100.50"))
                    && log.Exists(line => line.Contains("5.00 cash, before 20.00, after 15.00")), mode + "the admin log has who, which character, how much, before and after (" + log.Count + ")");
                Check(reopen().RecentLog(LogKind.Money, 200).FindAll(line => line.Contains(account + " ") || line.Contains(account + ",") || line.EndsWith(account, StringComparison.Ordinal)
                    || line.Contains("Admin")).Count >= 4, mode + "the money log has them too");

                said = Do("givemoney Piet " + family + " 5");
                Check(said.Contains("2 characters") && said.Contains("N_" + unique) && said.Contains("O_" + unique), mode + "two people with one name: asks for the username");
                Check(Do("givemoney Nobody " + family + " 5").Contains("no character called") && Do("givemoney P_" + unique + " 5").Contains("no character yet"), mode + "unknown names and unfinished characters");
                Check(Do("givemoney Jan' OR '1'='1 5").Contains("no character called"), mode + "SQL in a name does nothing");

                // Online under a newer name than the store has.
                CharacterInfo stored = reopen().LoadCharacterInfo("M_" + unique);
                stored.character.firstName = "Nieuw";
                online.Add(new CharacterEntry { clientId = 1, accountId = id, username = stored.username, record = stored.character });
                Check(Do("givemoney Jan " + family + " 1").Contains("no character called") && Do("givemoney Nieuw " + family + " 1").Contains("101,00") && wallet.GetBank(account) == 10100,
                    mode + "online: the name of now counts");
                Store(queue);
            }
        }

        /// <summary>Digits are not allowed in names.</summary>
        private static string Letters(string hex)
        {
            char[] letters = hex.ToCharArray();
            for (int i = 0; i < letters.Length; i++)
            {
                letters[i] = letters[i] >= '0' && letters[i] <= '9' ? (char)('g' + letters[i] - '0') : letters[i];
            }
            return new string(letters);
        }

        private static long Make(IGameStore store, WriteQueue queue, string username, string first, string last)
        {
            store.CreateAccount(new NewAccount
            {
                username = username, email = "m@example.com", passwordHash = new byte[32], passwordSalt = new byte[16], iterations = 600000, rulesVersion = 1
            }, out long id);
            if (first != null)
            {
                HashSet<string> used = store.LoadCitizenNumbers();
                queue.Add(new CharacterJob
                {
                    accountId = id,
                    state = new CharacterRecord
                    {
                        firstName = first, lastName = last, finished = true, arrivalDone = true, looks = CharacterLooks.Default,
                        citizenNumber = CitizenNumbers.Generate(new Random(Guid.NewGuid().GetHashCode()), used.Contains)
                    }
                });
                Store(queue);
            }
            return id;
        }

        private static void Store(WriteQueue queue)
        {
            queue.Publish();
            if (!queue.WaitUntilStored(10000))
            {
                throw new TimeoutException("the store did not take the changes");
            }
        }
    }
}
