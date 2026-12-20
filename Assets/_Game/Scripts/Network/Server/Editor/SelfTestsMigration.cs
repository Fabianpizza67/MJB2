using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Core.EditorTools;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Migration 002 on a populated version-1 database: a scratch copy on the local test server (name ends with
    /// "_migration_test") gets only 001, is filled like a live database (accounts with money, positions, a shop, logs),
    /// then the real migrations run, twice. Existing data must be untouched, every existing account must go through the
    /// creator and never get the starting money. The scratch database is dropped afterwards.
    /// </summary>
    public static class SelfTestsMigration
    {
        private const string Mode = "[migration] ";

        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, password_hash, password_salt, iterations, created_at, rules_version, is_admin) VALUES "
            + "(1, 'Oldtimer', 'oldtimer', 'a@example.com', UNHEX('00'), UNHEX('01'), 600000, '2026-11-01 10:00:00', 1, 1), "
            + "(2, 'Tester', 'tester', 'b@example.com', UNHEX('02'), UNHEX('03'), 600000, '2026-11-02 10:00:00', 1, 0), "
            + "(3, 'Leeg', 'leeg', 'c@example.com', UNHEX('04'), UNHEX('05'), 600000, '2026-11-03 10:00:00', 1, 0);\n"
            + "INSERT INTO characters (account_id, display_name, pos_x, pos_y, pos_z, rotation, last_saved_at) VALUES "
            + "(1, 'Oldtimer', 14.5, 0.2, 18.25, 90, '2026-12-01 12:00:00'), (2, 'Tester', -40.5, 0.2, 66, 180, '2026-12-01 12:00:00'), (3, 'Leeg', 0, 0, 0, 0, NULL);\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 123456, 7890123), (2, 50000, 31415), (3, 0, 0);\n"
            + "INSERT INTO shops (shop_id, owner_account_id, funds_cents, box_item, box_count, box_unit_cost_cents, last_changed) VALUES "
            + "('supermarket', 1, 99999, 'milk', 4, 60, '2026-12-01 12:00:00');\n"
            + "INSERT INTO shop_slots (shop_id, slot, item, stock, price_cents, unit_cost_cents, last_changed) VALUES ('supermarket', 0, 'milk', 7, 175, 60, '2026-12-01 12:00:00');\n"
            + "INSERT INTO money_log (at, from_account, from_kind, to_account, to_kind, amount_cents, reason) VALUES "
            + "('2026-12-01 12:00:00', 'account:1', 'bank', 'external', 'bank', 720, 'box order');\n"
            + "INSERT INTO admin_log (at, admin_name, action) VALUES ('2026-12-01 12:00:00', 'console', 'setadmin Oldtimer true');\n";

        private static readonly string[] Snapshots =
        {
            "SELECT id, username, username_lower, email, HEX(password_hash), HEX(password_salt), iterations, created_at, rules_version, is_admin, banned_until FROM accounts ORDER BY id",
            "SELECT account_id, cash_cents, bank_cents FROM wallets ORDER BY account_id",
            "SELECT id, account_id, display_name, pos_x, pos_y, pos_z, rotation, last_saved_at FROM characters ORDER BY id",
            "SELECT shop_id, owner_account_id, funds_cents, box_item, box_count, box_unit_cost_cents FROM shops ORDER BY shop_id",
            "SELECT shop_id, slot, item, stock, price_cents, unit_cost_cents FROM shop_slots ORDER BY shop_id, slot",
            "SELECT id, from_account, amount_cents, reason FROM money_log ORDER BY id",
            "SELECT id, admin_name, action FROM admin_log ORDER BY id"
        };

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            string baseName = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length);
            config.db_name = baseName + "_migration" + DatabaseTools.TestSuffix;
            try
            {
                DatabaseTools.Recreate(config, config.db_name);
            }
            catch (Exception e)
            {
                Debug.Log("Migration test skipped: the test user cannot make a scratch database (" + e.Message + ").");
                return;
            }
            string onlyFirst = Path.Combine(Path.GetTempPath(), "citygame-migration-001");
            try
            {
                Directory.CreateDirectory(onlyFirst);
                foreach (string old in Directory.GetFiles(onlyFirst))
                {
                    File.Delete(old);
                }
                File.Copy(Path.Combine(ServerHost.MigrationsFolder, "001_initial.sql"), Path.Combine(onlyFirst, "001_initial.sql"));
                new MySqlStore(config, onlyFirst).Prepare();
                DatabaseTools.Execute(config, config.db_name, Populate);
                List<string> before = Snapshot(config);

                MySqlStore store = new MySqlStore(config, ServerHost.MigrationsFolder);
                store.Prepare();
                SelfTests.Check(DatabaseTools.Rows(config, config.db_name, "SELECT number FROM schema_migrations ORDER BY number").Count >= 2, Mode + "002 is applied");
                // The statements must survive running again (a half applied migration is run again).
                DatabaseTools.Execute(config, config.db_name, "DELETE FROM schema_migrations WHERE number = 2");
                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                SelfTests.Check(true, Mode + "running 002 a second time is fine");

                List<string> after = Snapshot(config);
                bool same = before.Count == after.Count;
                for (int i = 0; same && i < before.Count; i++)
                {
                    same = before[i] == after[i];
                }
                SelfTests.Check(same, Mode + "accounts, wallets, positions, shops and logs are untouched");
                List<string> characters = DatabaseTools.Rows(config, config.db_name, "SELECT finished, must_rename, citizen_number FROM characters ORDER BY account_id");
                SelfTests.Check(characters.Count == 3 && characters.TrueForAll(row => row == "False|False|NULL" || row == "0|0|NULL"),
                    Mode + "every existing character is unfinished (goes through the creator) and has no citizen number yet (" + string.Join(", ", characters) + ")");
                List<string> grants = DatabaseTools.Rows(config, config.db_name, "SELECT account_id, amount_cents FROM starting_grants ORDER BY account_id");
                SelfTests.Check(grants.Count == 3 && grants.TrueForAll(row => row.EndsWith("|0", StringComparison.Ordinal)),
                    Mode + "every existing account is marked as already paid (no starting money)");
                StoredPlayer oldtimer = store.LoadPlayer(1);
                SelfTests.Check(!oldtimer.character.finished && oldtimer.character.startingMoneyGiven && oldtimer.cashCents == 123456 && oldtimer.bankCents == 7890123
                    && oldtimer.position.exists && Mathf.Abs(oldtimer.position.x - 14.5f) < 0.01f && oldtimer.character.card == null,
                    Mode + "an existing account loads with its money and position and no character yet");
                SelfTests.Check(store.LoadCitizenNumbers().Count == 0 && store.LoadCharacterInfo("Tester").history.Count == 0, Mode + "no citizen numbers or history yet");
            }
            catch (Exception e)
            {
                SelfTests.Check(false, Mode + "threw " + e.GetType().Name + ": " + e.Message);
            }
            finally
            {
                DatabaseTools.Drop(config, config.db_name);
                if (Directory.Exists(onlyFirst))
                {
                    Directory.Delete(onlyFirst, true);
                }
            }
        }

        /// <summary>Every row of a table. Of the accounts only the columns of before migration 009, which adds two.</summary>
        internal static string AllOf(string table)
        {
            return "SELECT " + (table == "accounts" ? "id, username, username_lower, email, password_hash, password_salt, iterations, created_at, last_login_at, rules_version, "
                + "rules_accepted_at, is_admin, banned_until, ban_reason" : "*") + " FROM " + table;
        }

        private static List<string> Snapshot(ServerConfig config)
        {
            List<string> all = new List<string>();
            for (int i = 0; i < Snapshots.Length; i++)
            {
                all.AddRange(DatabaseTools.Rows(config, config.db_name, Snapshots[i]));
                all.Add("--");
            }
            return all;
        }
    }
}
