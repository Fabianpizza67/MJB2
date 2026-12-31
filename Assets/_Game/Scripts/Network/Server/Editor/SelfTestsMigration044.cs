using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CityGame.Core.EditorTools;
using CityGame.Net;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Migration 044 on scratch copies of a version-43 database: the first supermarket goes back and its owner is paid. All money, the goods and the stolen notes
    /// are added up before and after: together it must be the same to the cent, also when the file runs again or was stopped halfway, and also without an owner.
    /// </summary>
    public static class SelfTestsMigration044
    {
        private const string Mode = "[migration 044] ";

        /// <summary>1 owns the shop: 12345.67 in it, goods of 7 x 60 + 40 x 1999 + 4 x 60 cents, 150.00 of stolen notes. 2 is somebody else, and 7 is a company.</summary>
        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, created_at) VALUES (1, 'Owner', 'owner', 'a@example.com', '2026-11-01 10:00:00'), "
            + "(2, 'Other', 'other', 'b@example.com', '2026-11-02 10:00:00');\n"
            + "INSERT INTO characters (account_id, display_name, last_saved_at) VALUES (1, 'Owner', '2026-12-01 12:00:00'), (2, 'Other', '2026-12-01 12:00:00');\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 5000, 100000), (2, 777, 888);\n"
            + "INSERT INTO shops (shop_id, owner_account_id, funds_cents, box_item, box_count, box_unit_cost_cents, last_changed) VALUES "
            + "('supermarket', 1, 1234567, 'milk', 4, 60, '2026-12-01 12:00:00'), ('company-7', NULL, 4242, '', 0, 0, '2026-12-01 12:00:00'), ('government', NULL, 31, '', 0, 0, '2026-12-01 12:00:00');\n"
            + "INSERT INTO shop_slots (shop_id, slot, item, stock, price_cents, unit_cost_cents, last_changed) VALUES ('supermarket', 0, 'milk', 7, 175, 60, '2026-12-01 12:00:00'), "
            + "('supermarket', 5, 'cheese', 40, 2500, 1999, '2026-12-01 12:00:00'), ('supermarket', 6, '', 0, 0, 0, '2026-12-01 12:00:00');\n"
            + "INSERT INTO crime_people (account_id, dirty_cents, safe_until, tied_until, tied_by, kills, wash_day, wash_cents, guns_day, guns) VALUES (1, 1000, NULL, NULL, 0, 3, '', 0, '', 0);\n"
            + "INSERT INTO crime_drawers (company_id, account_id, cents) VALUES (0, 1, 5000), (0, 2, 10000), (7, 2, 99);\n";

        private const long Goods = 7 * 60 + 40 * 1999 + 4 * 60;
        private const long Stolen = 15000;

        private const string Everything = "SELECT (SELECT SUM(cash_cents + bank_cents) FROM wallets) + (SELECT SUM(funds_cents + box_count * box_unit_cost_cents) FROM shops) "
            + "+ (SELECT COALESCE(SUM(stock * unit_cost_cents), 0) FROM shop_slots) + (SELECT COALESCE(SUM(cents), 0) FROM crime_drawers)";
        private const string StolenNotes = "SELECT (SELECT COALESCE(SUM(dirty_cents), 0) FROM crime_people) + (SELECT COALESCE(SUM(cents), 0) FROM crime_drawers)";
        private const string Shop = "SELECT COUNT(*) FROM shops s WHERE s.shop_id = 'supermarket' AND owner_account_id IS NULL AND funds_cents = 0 AND box_count = 0 AND box_item = '' "
            + "AND NOT EXISTS (SELECT 1 FROM shop_slots p WHERE p.shop_id = 'supermarket' AND (p.stock <> 0 OR p.item <> ''))";

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            config.db_name = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length) + "_migration044" + DatabaseTools.TestSuffix;
            string old = Path.Combine(Path.GetTempPath(), "citygame-migration-043");
            try
            {
                if (Directory.Exists(old))
                {
                    Directory.Delete(old, true);
                }
                Directory.CreateDirectory(old);
                foreach (string file in Directory.GetFiles(ServerHost.MigrationsFolder, "0??_*.sql"))
                {
                    if (string.CompareOrdinal(Path.GetFileName(file), "044") < 0)
                    {
                        File.Copy(file, Path.Combine(old, Path.GetFileName(file)));
                    }
                }
                WithOwner(config, old);
                NewToCrime(config, old);
                Halfway(config, old);
                WithoutOwner(config, old);
                DatabaseTools.Recreate(config, config.db_name);
                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                SelfTests.Check(One(config, "SELECT COUNT(*) FROM shop_releases") == 0 && One(config, "SELECT COUNT(*) FROM money_log") == 0, Mode + "an empty database has nothing to give back");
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

        private static void Fill(ServerConfig config, string old, string more)
        {
            DatabaseTools.Recreate(config, config.db_name);
            new MySqlStore(config, old).Prepare();
            DatabaseTools.Execute(config, config.db_name, Populate + more);
        }

        private static long One(ServerConfig config, string query)
        {
            List<string> rows = DatabaseTools.Rows(config, config.db_name, query);
            return rows.Count == 1 ? Convert.ToInt64(Convert.ToDecimal(rows[0], CultureInfo.InvariantCulture)) : long.MinValue;
        }

        private static MySqlStore Migrate(ServerConfig config, bool again)
        {
            if (again)
            {
                DatabaseTools.Execute(config, config.db_name, "DELETE FROM schema_migrations WHERE number = 44;\n");
            }
            MySqlStore store = new MySqlStore(config, ServerHost.MigrationsFolder);
            store.Prepare();
            return store;
        }

        private static void WithOwner(ServerConfig config, string old)
        {
            Fill(config, old, string.Empty);
            long all = One(config, Everything);
            long stolen = One(config, StolenNotes);
            const string others = "SELECT CONCAT(account_id, ' ', cash_cents, ' ', bank_cents) FROM wallets WHERE account_id = 2 UNION ALL SELECT CONCAT(shop_id, ' ', funds_cents) FROM shops WHERE shop_id <> 'supermarket' "
                + "UNION ALL SELECT CONCAT(company_id, ' ', cents) FROM crime_drawers WHERE company_id <> 0";
            string before = string.Join(",", DatabaseTools.Rows(config, config.db_name, others));
            MySqlStore store = Migrate(config, false);
            for (int turn = 0; turn < 2; turn++)
            {
                string when = turn == 0 ? string.Empty : " after running it again";
                StoredPlayer owner = store.LoadPlayer(1);
                SelfTests.Check(owner.bankCents == 100000 + 1234567 + Goods, Mode + "the owner has the money of the shop and the value of the goods on the bank" + when);
                SelfTests.Check(owner.cashCents == 5000 + Stolen && One(config, "SELECT dirty_cents FROM crime_people WHERE account_id = 1") == 1000 + Stolen, Mode + "the stolen notes are cash of the owner, and still stolen" + when);
                SelfTests.Check(One(config, Everything) == all && One(config, StolenNotes) == stolen, Mode + "no money appeared or disappeared: " + all + " and " + One(config, Everything) + " cents" + when);
                SelfTests.Check(One(config, Shop) == 1 && One(config, "SELECT COUNT(*) FROM crime_drawers WHERE company_id = 0") == 0, Mode + "the shop is empty and belongs to nobody" + when);
                SelfTests.Check(string.Join(",", DatabaseTools.Rows(config, config.db_name, others)) == before, Mode + "other people and other shops are untouched" + when);
                SelfTests.Check(One(config, "SELECT COUNT(*) FROM money_log") == 3 && One(config, "SELECT SUM(amount_cents) FROM money_log") == 1234567 + Goods + Stolen, Mode + "the money log has each payment once" + when);
                store = turn == 0 ? Migrate(config, true) : store;
            }
            SavedShop shop = store.LoadShops().Find(s => s.shopId == "supermarket");
            SelfTests.Check(shop != null && shop.ownerAccountId == 0 && shop.fundsCents == 0, Mode + "the server loads the shop without an owner");
            MySqlStore before44 = new MySqlStore(config, old);
            before44.Prepare();
            SelfTests.Check(before44.LoadPlayer(1).bankCents == 100000 + 1234567 + Goods, Mode + "the server of before still starts on it");
        }

        private static void NewToCrime(ServerConfig config, string old)
        {
            Fill(config, old, "DELETE FROM crime_people;\nDELETE FROM wallets WHERE account_id = 1;\n");
            long all = One(config, Everything);
            Migrate(config, false);
            SelfTests.Check(One(config, Everything) == all && One(config, "SELECT dirty_cents FROM crime_people WHERE account_id = 1") == Stolen
                && One(config, "SELECT cash_cents FROM wallets WHERE account_id = 1") == Stolen, Mode + "an owner without a wallet or a row about stolen money is paid too");
        }

        /// <summary>The server stopped after it wrote down what to pay, and the shop earned something before the next try.</summary>
        private static void Halfway(ServerConfig config, string old)
        {
            Fill(config, old, string.Empty);
            foreach (string statement in Migrations.Read(ServerHost.MigrationsFolder).Find(m => m.number == 44).statements)
            {
                if (statement.StartsWith("UPDATE shop_releases", StringComparison.Ordinal))
                {
                    break;
                }
                DatabaseTools.Execute(config, config.db_name, statement + ";\n");
            }
            DatabaseTools.Execute(config, config.db_name, "UPDATE shops SET funds_cents = funds_cents + 100 WHERE shop_id = 'supermarket';\n");
            long all = One(config, Everything);
            Migrate(config, false);
            SelfTests.Check(One(config, Everything) == all && One(config, "SELECT bank_cents FROM wallets WHERE account_id = 1") == 100000 + 1234567 + 100 + Goods && One(config, Shop) == 1,
                Mode + "stopped halfway, the next start pays all of it, once");
        }

        private static void WithoutOwner(ServerConfig config, string old)
        {
            Fill(config, old, "UPDATE shops SET owner_account_id = NULL WHERE shop_id = 'supermarket';\nDELETE FROM shops WHERE shop_id = 'government';\n");
            long all = One(config, Everything);
            Migrate(config, false);
            Migrate(config, true);
            SelfTests.Check(One(config, Everything) == all && One(config, "SELECT funds_cents FROM shops WHERE shop_id = 'government'") == 1234567 + Goods && One(config, Shop) == 1
                && One(config, "SELECT SUM(cents) FROM crime_drawers WHERE company_id = 0") == Stolen, Mode + "without an owner the town gets it, and the drawer stays as it is");
        }
    }
}
