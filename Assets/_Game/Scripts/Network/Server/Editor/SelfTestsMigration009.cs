using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Core.EditorTools;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Migration 009 on a filled version-8 database: a scratch copy on the local test server gets 001 to 008 and data, then 009 runs twice. Every old
    /// row must be exactly the same, the old accounts have no inviter, and the statements a protocol 12 server uses for accounts still work. The
    /// scratch database is dropped afterwards.
    /// </summary>
    public static class SelfTestsMigration009
    {
        private const string Mode = "[migration 009] ";

        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, password_hash, password_salt, iterations, created_at, rules_version, is_admin, ban_reason) VALUES "
            + "(1, 'Oldtimer', 'oldtimer', 'a@example.com', UNHEX('00'), UNHEX('01'), 600000, '2026-11-01 10:00:00', 1, 1, NULL), "
            + "(2, 'Tester', 'tester', 'b@example.com', UNHEX('02'), UNHEX('03'), 600000, '2026-11-02 10:00:00', 1, 0, 'rude');\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 123456, 7890123), (2, 5, 6);\n"
            + "INSERT INTO characters (account_id, display_name, pos_x, pos_y, pos_z, rotation, last_saved_at, first_name, last_name, citizen_number, height, finished) VALUES "
            + "(1, 'Oldtimer', 14.5, 0.2, 18.25, 90, '2026-12-01 12:00:00', 'Jan', 'Jansen', '123456782', 14, 1), (2, 'Tester', 0, 0, 0, 0, NULL, NULL, NULL, NULL, 10, 0);\n"
            + "INSERT INTO account_items (account_id, item, count) VALUES (1, 'repair_kit', 3);\n"
            + "INSERT INTO admin_log (at, admin_name, action) VALUES ('2026-12-01 12:00:00', 'console', 'setadmin Oldtimer true');\n";

        /// <summary>How protocol 12 makes an account: it does not know the new columns.</summary>
        private const string OldRegister =
            "INSERT INTO accounts (username, username_lower, email, password_hash, password_salt, iterations, created_at, rules_version, rules_accepted_at) "
            + "VALUES ('Rollback', 'rollback', 'r@example.com', UNHEX('04'), UNHEX('05'), 600000, UTC_TIMESTAMP(), 1, UTC_TIMESTAMP());\n"
            + "INSERT INTO characters (account_id, display_name) VALUES (LAST_INSERT_ID(), 'Rollback');\n";

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            config.db_name = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length) + "_migration009" + DatabaseTools.TestSuffix;
            string old = Path.Combine(Path.GetTempPath(), "citygame-migration-008");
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
                    if (string.CompareOrdinal(Path.GetFileName(file), "009") < 0)
                    {
                        File.Copy(file, Path.Combine(old, Path.GetFileName(file)));
                    }
                }
                new MySqlStore(config, old).Prepare();
                DatabaseTools.Execute(config, config.db_name, Populate);
                List<string> queries = new List<string>();
                foreach (string table in DatabaseTools.Rows(config, config.db_name, "SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE() ORDER BY table_name"))
                {
                    if (table != "schema_migrations")
                    {
                        queries.Add("SELECT " + string.Join(", ", DatabaseTools.Rows(config, config.db_name, "SELECT column_name FROM information_schema.columns WHERE table_schema = DATABASE() "
                            + "AND table_name = '" + table + "' ORDER BY ordinal_position")) + " FROM " + table + " ORDER BY 1");
                    }
                }
                List<string> before = Snapshot(config, queries);

                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                DatabaseTools.Execute(config, config.db_name, "DELETE FROM schema_migrations WHERE number = 9");
                MySqlStore store = new MySqlStore(config, ServerHost.MigrationsFolder);
                store.Prepare();
                SelfTests.Check(true, Mode + "running it a second time is fine");
                SelfTests.Check(queries.Count > 10 && string.Join("\n", before) == string.Join("\n", Snapshot(config, queries)), Mode + "every row of every old table is exactly the same");
                AccountRecord account = store.FindAccount("Oldtimer");
                SelfTests.Check(account.isAdmin && !account.isInviter && store.FindAccount("Tester").banned && !store.LoadInviteHistory(1).usedCode
                    && DatabaseTools.Rows(config, config.db_name, "SELECT COUNT(*) FROM accounts WHERE invited_by_account_id IS NULL AND is_inviter = 0")[0] == "2",
                    Mode + "old accounts keep their rights and bans, nobody invited them and nobody is an inviter");

                new MySqlStore(config, old).Prepare();
                DatabaseTools.Execute(config, config.db_name, OldRegister);
                SelfTests.Check(store.FindAccount("Rollback") != null && DatabaseTools.Rows(config, config.db_name, "SELECT id, username, password_hash, is_admin, ban_reason FROM accounts").Count == 3,
                    Mode + "a server with the migrations and account statements of protocol 12 starts and registers on it");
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

        /// <summary>Needs no database: the file may only add.</summary>
        public static void CheckFile()
        {
            List<Migration> all = Migrations.Read(ServerHost.MigrationsFolder);
            Migration last = all.Find(m => m.number == 9);
            SelfTests.Check(last != null && last.statements.Count == 3, Mode + "the file has its three statements");
            bool adds = true;
            for (int i = 0; last != null && i < last.statements.Count; i++)
            {
                string sql = last.statements[i].ToUpperInvariant().Replace("ON DELETE ", string.Empty);
                adds &= sql.StartsWith("CREATE TABLE IF NOT EXISTS ", StringComparison.Ordinal) || sql.StartsWith("ALTER TABLE ACCOUNTS", StringComparison.Ordinal);
                adds &= !sql.Contains("DROP ") && !sql.Contains("DELETE ") && !sql.Contains("UPDATE ") && !sql.Contains("MODIFY ") && !sql.Contains("CHANGE ") && !sql.Contains("RENAME ");
            }
            SelfTests.Check(adds, Mode + "the file only adds tables and columns");
        }

        private static List<string> Snapshot(ServerConfig config, List<string> queries)
        {
            List<string> all = new List<string>();
            for (int i = 0; i < queries.Count; i++)
            {
                all.Add("-- " + i);
                all.AddRange(DatabaseTools.Rows(config, config.db_name, queries[i]));
            }
            return all;
        }
    }
}
