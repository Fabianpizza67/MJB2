using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Core.EditorTools;
using CityGame.Phones;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Migration 005 on a filled version-4 database (like the live one now): a scratch copy on the local test server gets 001 to 004
    /// and data in every kind of table, then 005 runs twice. Every old row must be exactly the same, every character is healthy, and
    /// an existing account gets a phone at its first login. The scratch database is dropped afterwards.
    /// </summary>
    public static class SelfTestsMigration005
    {
        private const string Mode = "[migration 005] ";

        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, password_hash, password_salt, iterations, created_at, rules_version, is_admin) VALUES "
            + "(1, 'Oldtimer', 'oldtimer', 'a@example.com', UNHEX('00'), UNHEX('01'), 600000, '2026-11-01 10:00:00', 1, 1), "
            + "(2, 'Tester', 'tester', 'b@example.com', UNHEX('02'), UNHEX('03'), 600000, '2026-11-02 10:00:00', 1, 0);\n"
            + "INSERT INTO characters (account_id, display_name, pos_x, pos_y, pos_z, rotation, last_saved_at, first_name, last_name, citizen_number, finished) VALUES "
            + "(1, 'Oldtimer', 14.5, 0.2, 18.25, 90, '2026-12-01 12:00:00', 'Jan', 'Jansen', '123456782', 1), (2, 'Tester', -40.5, 0.2, 66, 180, '2026-12-01 12:00:00', NULL, NULL, NULL, 0);\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 123456, 7890123), (2, 50000, 31415);\n"
            + "INSERT INTO vehicles (id, owner_account_id, model, plate, pos_x, pos_y, pos_z, yaw, fuel_litres, created_at, last_saved_at) VALUES "
            + "(1, 1, 'zeppa_uno', 'AB-123-C', 1, 0, 2, 90, 12.5, '2026-12-01 12:00:00', '2026-12-01 12:00:00');\n"
            + "INSERT INTO vehicle_keys (id, vehicle_id, holder_account_id) VALUES (1, 1, 1);\n"
            + "INSERT INTO account_items (account_id, item, count) VALUES (1, 'repair_kit', 3);\n"
            + "INSERT INTO money_log (at, from_account, from_kind, to_account, to_kind, amount_cents, reason) VALUES "
            + "('2026-12-01 12:00:00', 'account:1', 'bank', 'external', 'bank', 720, 'box order');\n";

        private static readonly string[] Tables = { "accounts", "wallets", "vehicles", "vehicle_keys", "account_items", "money_log", "starting_grants", "shops", "world_state" };

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            config.db_name = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length) + "_migration005" + DatabaseTools.TestSuffix;
            string old = Path.Combine(Path.GetTempPath(), "citygame-migration-004");
            try
            {
                DatabaseTools.Recreate(config, config.db_name);
                if (Directory.Exists(old))
                {
                    Directory.Delete(old, true);
                }
                Directory.CreateDirectory(old);
                foreach (string file in Directory.GetFiles(ServerHost.MigrationsFolder, "00?_*.sql"))
                {
                    if (string.CompareOrdinal(Path.GetFileName(file), "005") < 0)
                    {
                        File.Copy(file, Path.Combine(old, Path.GetFileName(file)));
                    }
                }
                new MySqlStore(config, old).Prepare();
                DatabaseTools.Execute(config, config.db_name, Populate);
                // The columns of now: later migrations may add some, but these must keep every value.
                List<string> queries = new List<string> { Query(config, "characters") };
                for (int i = 0; i < Tables.Length; i++)
                {
                    queries.Add(Query(config, Tables[i]));
                }
                List<string> before = Snapshot(config, queries);

                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                DatabaseTools.Execute(config, config.db_name, "DELETE FROM schema_migrations WHERE number = 5");
                MySqlStore store = new MySqlStore(config, ServerHost.MigrationsFolder);
                store.Prepare();
                SelfTests.Check(true, Mode + "running it a second time is fine");
                SelfTests.Check(string.Join("\n", before) == string.Join("\n", Snapshot(config, queries)), Mode + "every row that was there is exactly the same");
                SelfTests.Check(DatabaseTools.Rows(config, config.db_name, "SELECT COUNT(*) FROM characters WHERE health = 100")[0] == "2", Mode + "every existing character is healthy");
                SelfTests.Check(store.LoadPlayer(1).health == 100f && store.LoadPlayer(1).bankCents == 7890123, Mode + "an existing player loads");
                SelfTests.Check(store.LoadPhoneDirectory().phones.Count == 0 && store.LoadPhone(1).bank.Count == 0, Mode + "no phones yet");
                using (PhonesRig(store, config, out PhoneEntry entry))
                {
                    SelfTests.Check(entry != null && PhoneNumbers.Parse(entry.record.number) != null, Mode + "an existing player gets a number at the next login");
                }
                SelfTests.Check(store.LoadPhoneDirectory().phones.Count == 1, Mode + "and it is stored");
            }
            catch (Exception e)
            {
                SelfTests.Check(false, Mode + "threw " + e.GetType().Name + ": " + e.Message);
            }
            finally
            {
                DatabaseTools.Drop(config, config.db_name);
                if (Directory.Exists(old))
                {
                    Directory.Delete(old, true);
                }
            }
        }

        private static IDisposable PhonesRig(MySqlStore store, ServerConfig config, out PhoneEntry entry)
        {
            CityGame.Phones.EditorTools.PhoneRig rig = new CityGame.Phones.EditorTools.PhoneRig(store, () => new MySqlStore(config, ServerHost.MigrationsFolder));
            entry = rig.Login(1, "Oldtimer");
            rig.Store();
            return rig;
        }

        private static string Query(ServerConfig config, string table)
        {
            return "SELECT " + string.Join(", ", DatabaseTools.Rows(config, config.db_name,
                "SELECT column_name FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = '" + table + "' ORDER BY ordinal_position")) + " FROM " + table;
        }

        private static List<string> Snapshot(ServerConfig config, List<string> queries)
        {
            List<string> all = new List<string>();
            for (int i = 0; i < queries.Count; i++)
            {
                all.Add("-- " + queries[i]);
                all.AddRange(DatabaseTools.Rows(config, config.db_name, queries[i]));
            }
            return all;
        }
    }
}
