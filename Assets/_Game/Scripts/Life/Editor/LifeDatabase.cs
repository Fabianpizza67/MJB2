using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Network.Server;
using CityGame.Network.Server.EditorTools;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>
    /// Puts everything a test stored into a real MariaDB with the statements of the server, reads it back like the next server does, and compares every
    /// row and every balance. Finds what the memory store cannot: a missing or too short column, a wrong type, a foreign key, a balance below zero.
    /// Uses a scratch database of its own on this computer, and does nothing when there is no test database.
    /// </summary>
    public static class LifeDatabase
    {
        private const int People = 9;
        private const long Funds = 1000000000;

        private static ServerConfig config;
        private static bool looked;

        private static bool Ready()
        {
            if (looked)
            {
                return config != null;
            }
            looked = true;
            ServerConfig test = SelfTestsStore.FindTestDatabase(out string why);
            if (test == null)
            {
                Debug.Log("Daily life on a real MariaDB: skipped: " + why);
                return false;
            }
            ServerConfig own = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(test));
            own.db_name = test.db_name.Substring(0, test.db_name.Length - DatabaseTools.TestSuffix.Length) + "_stories" + DatabaseTools.TestSuffix;
            DatabaseTools.Recreate(own, own.db_name);
            new MySqlStore(own, ServerHost.MigrationsFolder).Prepare();
            string make = string.Empty;
            for (int i = 1; i <= People; i++)
            {
                make += "INSERT INTO accounts (id, username, username_lower, email, password_hash, password_salt, iterations, created_at) VALUES (" + i + ", 'Story" + i + "', 'story" + i
                    + "', 'a@example.com', UNHEX('00'), UNHEX('01'), 1, UTC_TIMESTAMP());\nINSERT INTO wallets (account_id) VALUES (" + i + ");\n";
            }
            DatabaseTools.Execute(own, own.db_name, make);
            config = own;
            return true;
        }

        /// <summary>One story, played on one server or on several after each other. Returns what the next server would load, or null without a database.</summary>
        public static LifeData Same(string story, params LifeRig[] servers)
        {
            if (!Ready())
            {
                return null;
            }
            Empty();
            MySqlStore store = new MySqlStore(config, ServerHost.MigrationsFolder);
            StoreReplay expected = new StoreReplay(servers);
            string problem = null;
            try
            {
                Write(store, servers);
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                problem = "a change is refused: " + (e.InnerException != null ? e.InnerException.Message : e.Message);
            }
            LifeData back = new MySqlStore(config, ServerHost.MigrationsFolder).LoadLife();
            int rows = 0;
            for (int t = 0; t < LifeTables.All.Length && problem == null; t++)
            {
                problem = Compare(LifeTables.All[t], expected, back, ref rows);
            }
            problem = problem ?? Balances(expected, servers[0]);
            SelfTests.Check(problem == null, "MariaDB: " + story + ": " + (problem ?? rows + " rows and all balances are the same after a restart"));
            return back;
        }

        private static void Empty()
        {
            string sql = "SET FOREIGN_KEY_CHECKS = 0;\n";
            for (int i = 0; i < LifeTables.All.Length; i++)
            {
                sql += "DELETE FROM " + LifeTables.All[i].name + ";\n";
            }
            sql += "DELETE FROM shops;\nUPDATE wallets SET cash_cents = " + Funds + ", bank_cents = " + Funds + ";\nSET FOREIGN_KEY_CHECKS = 1;\n";
            DatabaseTools.Execute(config, config.db_name, sql);
        }

        private static void Write(MySqlStore store, LifeRig[] servers)
        {
            HashSet<string> open = new HashSet<string>();
            foreach (LifeRig rig in servers)
            {
                List<WriteJob> jobs = new List<WriteJob>();
                for (int i = 0; i < rig.stored.Count; i++)
                {
                    LifeJob job = new LifeJob { change = rig.stored[i] };
                    foreach (MoneyMove m in rig.stored[i].money)
                    {
                        foreach (string account in new[] { m.from, m.to })
                        {
                            if (account != WalletAccounts.External && WalletAccounts.TryGetShopId(account, out string shop) && open.Add(shop))
                            {
                                jobs.Add(new ShopCreateJob { shopId = shop });
                            }
                        }
                        job.money.Add(new MoneyJob { from = Real(m.from, rig), fromKind = m.fromKind, to = Real(m.to, rig), toKind = m.toKind, amountCents = m.amountCents, reason = m.reason, at = job.at });
                    }
                    jobs.Add(job);
                }
                store.Apply(Guid.NewGuid().ToString("N"), jobs);
            }
        }

        /// <summary>The tests play without log-in, so their wallets have another name than the accounts in the database.</summary>
        private static string Real(string account, LifeRig rig)
        {
            foreach (KeyValuePair<ulong, long> pair in rig.owners)
            {
                if (account == Wallets.PlayerAccount(pair.Key))
                {
                    return WalletAccounts.ForAccount(pair.Value);
                }
            }
            return account;
        }

        private static string Balances(StoreReplay expected, LifeRig rig)
        {
            Dictionary<string, long> want = new Dictionary<string, long>();
            foreach (KeyValuePair<string, long> pair in expected.money)
            {
                want[Real(pair.Key, rig)] = pair.Value;
            }
            foreach (string row in DatabaseTools.Rows(config, config.db_name, "SELECT account_id, cash_cents + bank_cents - " + 2 * Funds + " FROM wallets UNION ALL SELECT shop_id, funds_cents FROM shops"))
            {
                string[] parts = row.Split('|');
                string account = long.TryParse(parts[0], out long id) ? WalletAccounts.ForAccount(id) : WalletAccounts.ForShop(parts[0]);
                want.TryGetValue(account, out long cents);
                if (Convert.ToDecimal(parts[1], CultureInfo.InvariantCulture) != cents)
                {
                    return "the balance of " + account + " is " + parts[1] + " and not " + cents;
                }
                want.Remove(account);
            }
            want.Remove(WalletAccounts.External);
            foreach (KeyValuePair<string, long> pair in want)
            {
                if (pair.Value != 0)
                {
                    return "the account " + pair.Key + " is missing";
                }
            }
            return null;
        }

        private static string Compare(LifeTable table, StoreReplay expected, LifeData back, ref int rows)
        {
            Dictionary<string, LifeRow> there = new Dictionary<string, LifeRow>();
            foreach (LifeRow row in back.Rows(table))
            {
                there.Add(Key(table, row), row);
            }
            int wanted = expected.Count(table);
            if (there.Count != (table.newest > 0 ? Math.Min(table.newest, wanted) : wanted))
            {
                return table.name + " has " + there.Count + " rows and not " + wanted;
            }
            foreach (LifeRow row in expected.Rows(table))
            {
                string key = Key(table, row);
                if (!there.TryGetValue(key, out LifeRow found))
                {
                    if (table.newest > 0 && wanted > table.newest)
                    {
                        continue;
                    }
                    return table.name + " misses " + key;
                }
                for (int i = 0; i < table.columns.Length; i++)
                {
                    if (!Equal(row.Raw(i), found.Raw(i)))
                    {
                        return table.name + " " + key + " " + table.columns[i] + " is \"" + found.Raw(i) + "\" and not \"" + row.Raw(i) + "\"";
                    }
                }
                rows++;
            }
            return null;
        }

        private static string Key(LifeTable table, LifeRow row)
        {
            string key = string.Empty;
            for (int i = 0; i < table.keys; i++)
            {
                key += row.Text(i) + "|";
            }
            return key;
        }

        private static bool Equal(object a, object b)
        {
            a = a is DBNull ? null : a;
            b = b is DBNull ? null : b;
            if (a == null || b == null)
            {
                return a == b;
            }
            if (a is DateTime at && b is DateTime bt)
            {
                // The database keeps whole seconds.
                return Math.Abs((at - bt).TotalSeconds) <= 1d;
            }
            if (a is string || b is string)
            {
                return string.Equals(a as string, b as string, StringComparison.Ordinal);
            }
            double x = Convert.ToDouble(a, CultureInfo.InvariantCulture);
            double y = Convert.ToDouble(b, CultureInfo.InvariantCulture);
            return Math.Abs(x - y) <= 1e-4d * Math.Max(1d, Math.Abs(x));
        }
    }
}
