using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Core.EditorTools;
using CityGame.Net;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Migration 045 on a scratch copy of a version-44 database with people, money, a company and goods in it: it only adds tables. Everything that was there is
    /// compared row by row before and after, also when the file runs again with clothes in the new tables, and the server of before still starts on it.
    /// </summary>
    public static class SelfTestsMigration045
    {
        private const string Mode = "[migration 045] ";

        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, created_at) VALUES (1, 'Owner', 'owner', 'a@example.com', '2026-11-01 10:00:00'), "
            + "(2, 'Other', 'other', 'b@example.com', '2026-11-02 10:00:00');\n"
            + "INSERT INTO characters (account_id, display_name, last_saved_at) VALUES (1, 'Owner', '2026-12-01 12:00:00'), (2, 'Other', '2026-12-01 12:00:00');\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 5000, 1234567), (2, 777, 888);\n"
            + "INSERT INTO shops (shop_id, owner_account_id, funds_cents, box_item, box_count, box_unit_cost_cents, last_changed) VALUES "
            + "('company-7', NULL, 4242, '', 0, 0, '2026-12-01 12:00:00'), ('government', NULL, 31, '', 0, 0, '2026-12-01 12:00:00');\n"
            + "INSERT INTO companies (id, owner_id, name, founded_at) VALUES (7, 1, 'Oude Winkel', '2026-12-01 12:00:00');\n"
            + "INSERT INTO company_fittings (id, company_id, kind, x, z, turn, placed) VALUES (70, 7, 0, 1.5, -4.25, 90, 1);\n"
            + "INSERT INTO company_stock (fitting_id, place, item, amount, price_cents) VALUES (70, 0, 'apple', 12, 40), (70, 3, 'flour', 7, 45);\n";

        private const string Clothes =
            "INSERT INTO clothes (id, account_id, item, mark, worn, outfits) VALUES (1, 1, 'wear_hoodie_c12', 640, 1, 3), (2, 1, 'wear_jeans_c2', 0, 0, 0);\n"
            + "INSERT INTO clothes_people (account_id, since) VALUES (1, '2026-12-31 12:00:00');\n"
            + "INSERT INTO clothes_outfits (account_id, number, name) VALUES (1, 0, 'Every day');\n";

        private const string Money = "SELECT (SELECT SUM(cash_cents + bank_cents) FROM wallets) + (SELECT SUM(funds_cents) FROM shops)";

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            config.db_name = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length) + "_migration045" + DatabaseTools.TestSuffix;
            string old = Path.Combine(Path.GetTempPath(), "citygame-migration-044");
            try
            {
                if (Directory.Exists(old))
                {
                    Directory.Delete(old, true);
                }
                Directory.CreateDirectory(old);
                foreach (string file in Directory.GetFiles(ServerHost.MigrationsFolder, "0??_*.sql"))
                {
                    if (string.CompareOrdinal(Path.GetFileName(file), "045") < 0)
                    {
                        File.Copy(file, Path.Combine(old, Path.GetFileName(file)));
                    }
                }
                DatabaseTools.Recreate(config, config.db_name);
                new MySqlStore(config, old).Prepare();
                DatabaseTools.Execute(config, config.db_name, Populate);
                List<string> tables = DatabaseTools.Rows(config, config.db_name,
                    "SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name <> 'schema_migrations' ORDER BY table_name");
                string money = One(config, Money);
                string before = Sums(config, tables);

                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                SelfTests.Check(One(config, Money) == money && money == "1245505", Mode + "no money appeared or disappeared: " + money + " and " + One(config, Money) + " cents");
                SelfTests.Check(tables.Count > 50 && Sums(config, tables) == before, Mode + "all " + tables.Count + " tables of before have exactly the same rows");
                DatabaseTools.Execute(config, config.db_name, Clothes);
                string clothes = Sums(config, new List<string> { "clothes", "clothes_people", "clothes_outfits" });

                DatabaseTools.Execute(config, config.db_name, "DELETE FROM schema_migrations WHERE number = 45;\n");
                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                SelfTests.Check(Sums(config, tables) == before && Sums(config, new List<string> { "clothes", "clothes_people", "clothes_outfits" }) == clothes, Mode + "running it again changes nothing, also not the clothes");
                MySqlStore before45 = new MySqlStore(config, old);
                before45.Prepare();
                StoredPlayer owner = before45.LoadPlayer(1);
                SelfTests.Check(owner.bankCents == 1234567 && owner.cashCents == 5000, Mode + "the server of before still starts on it, with the same money");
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

        private static string One(ServerConfig config, string query)
        {
            List<string> rows = DatabaseTools.Rows(config, config.db_name, query);
            return rows.Count == 1 ? rows[0] : rows.Count + " rows";
        }

        /// <summary>The checksum of every table: another one as soon as one value in one row is different.</summary>
        private static string Sums(ServerConfig config, List<string> tables)
        {
            return string.Join("\n", DatabaseTools.Rows(config, config.db_name, "CHECKSUM TABLE " + string.Join(", ", tables) + " EXTENDED"));
        }
    }
}
