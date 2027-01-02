using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Core.EditorTools;
using CityGame.Housing.EditorTools;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Migration 048 and the first start after it, on a scratch copy of a version-47 database with something in every old storage: of the town hall, the harbour, storage
    /// crates of a shop, two fields, packed furniture with things in it, and shop fittings that stood nowhere. Every item, every piece and every cent is counted before the
    /// migration, after it, after the start of the real game world, and after a second start.
    /// </summary>
    public static class SelfTestsMigration048
    {
        private const string Mode = "[migration 048] ";

        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, created_at) VALUES (1, 'Owner', 'owner', 'a@example.com', '2026-11-01 10:00:00'), "
            + "(2, 'Other', 'other', 'b@example.com', '2026-11-02 10:00:00'), (3, 'Third', 'third', 'c@example.com', '2026-11-03 10:00:00');\n"
            + "INSERT INTO characters (account_id, display_name, last_saved_at) VALUES (1, 'Owner', '2026-12-01 12:00:00'), (2, 'Other', '2026-12-01 12:00:00'), (3, 'Third', '2026-12-01 12:00:00');\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 5000, 1234567), (2, 777, 888), (3, 1, 2);\n"
            + "INSERT INTO shops (shop_id, owner_account_id, funds_cents, box_item, box_count, box_unit_cost_cents, last_changed) VALUES "
            + "('company-7', NULL, 424200, '', 0, 0, '2026-12-01 12:00:00'), ('company-8', NULL, 900000, '', 0, 0, '2026-12-01 12:00:00'), ('government', NULL, 31, '', 0, 0, '2026-12-01 12:00:00');\n"
            + "INSERT INTO companies (id, owner_id, name, founded_at) VALUES (7, 1, 'Oude Winkel', '2026-12-01 12:00:00'), (8, 2, 'Boer Oost', '2026-12-01 12:00:00');\n"
            + "INSERT INTO company_premises (building, company_id, since, rent_day, is_open, open_from, open_until) VALUES (290, 7, '2026-12-01 12:00:00', '2026-12-22', 0, 8, 20);\n"
            // 0 a shelf that stands, 1 a register, 2 a storage crate that stands, 2 one that does not, 0 two shelves that stand nowhere, 3 a sign.
            + "INSERT INTO company_fittings (id, company_id, kind, x, z, turn, placed) VALUES (1, 7, 0, 0, -5, 0, 1), (2, 7, 1, 3.25, -5.5, 270, 1), (3, 7, 2, -3, -6, 0, 1), (4, 7, 2, 0, 0, 0, 0), "
            + "(5, 7, 0, 0, 0, 0, 0), (6, 7, 0, 0, 0, 0, 0), (7, 7, 3, 0, 0, 0, 1);\n"
            + "INSERT INTO company_stock (fitting_id, place, item, amount, price_cents) VALUES (1, 0, 'apple', 11, 100), (3, 0, 'flour', 60, 0), (3, 2, 'flour', 5, 0), (3, 3, 'milk', 17, 0);\n"
            + "INSERT INTO company_boxes (company_id, place, item, amount) VALUES (7, 0, 'apple', 95), (7, 1, 'wood', 7), (8, 0, 'wheat', 250);\n"
            + "INSERT INTO farm_fields (field, company_id, rent_day, cells, counted_at) VALUES (2, 8, '2026-12-22', REPEAT('0', 50), '2026-12-22 11:00:00'), (3, 8, '2026-12-22', REPEAT('0', 50), '2026-12-22 11:00:00');\n"
            + "INSERT INTO farm_store (field, item, amount, mark) VALUES (2, 'wheat', 130, 0), (3, 'milk', 44, 0);\n"
            + "INSERT INTO home_pieces (id, number, owner_id, item, x, z, turn, state, private_id, due_at, y, colour, cloth, picture_id, link_id, is_on) VALUES "
            + "(1, 0, 1, 'f_wardrobe', 0, 0, 0, 0, 0, NULL, 0, 0, 0, 0, 0, 1), (2, 0, 1, 'f_chair', 0, 0, 0, 0, 0, NULL, 0, 0, 0, 0, 0, 1), (3, 0, 2, 'f_chair.2', 0, 0, 0, 0, 0, NULL, 0, 1193046, 3, 0, 0, 1), "
            + "(4, 0, 3, 'f_bed', 0, 0, 0, 0, 0, NULL, 0, 0, 0, 0, 0, 1);\n"
            + "INSERT INTO home_things (piece_id, place, item, amount, mark) VALUES (1, 0, 'apple', 12, 0), (1, 4, 'wear_hoodie_c12', 1, 640);\n"
            + "INSERT INTO crates (id, company_id, item, amount, mark, place, holder, x, y, z, yaw, freight_id, made_at) VALUES (1, 7, 'wood', 10, 0, 0, 0, 60, 0.1, 60, 0, 0, '2026-12-22 10:00:00');\n";

        private const string Money = "SELECT (SELECT SUM(cash_cents + bank_cents) FROM wallets) + (SELECT SUM(funds_cents) FROM shops)";

        /// <summary>Everything that lies somewhere, by kind, wherever it lies. Furniture and shop fittings are counted one by one, in a room or in a crate.</summary>
        private const string Goods = "SELECT CONCAT_WS(' ', item, SUM(amount)) FROM (SELECT item, amount FROM home_things UNION ALL SELECT item, amount FROM company_boxes UNION ALL SELECT item, amount FROM company_stock "
            + "UNION ALL SELECT item, amount FROM farm_store UNION ALL SELECT item, amount FROM crates WHERE item NOT LIKE 'f\\_%' AND item NOT LIKE 'fit\\_%' UNION ALL SELECT item, 1 FROM home_pieces "
            + "UNION ALL SELECT item, amount FROM crates WHERE item LIKE 'f\\_%' AND piece_id = 0) AS everything GROUP BY item ORDER BY item";
        private const string GoodsBefore = "SELECT CONCAT_WS(' ', item, SUM(amount)) FROM (SELECT item, amount FROM home_things UNION ALL SELECT item, amount FROM company_boxes UNION ALL SELECT item, amount FROM company_stock "
            + "UNION ALL SELECT item, amount FROM farm_store UNION ALL SELECT item, amount FROM crates UNION ALL SELECT item, 1 FROM home_pieces) AS everything GROUP BY item ORDER BY item";
        private const string Fittings = "SELECT (SELECT COUNT(*) FROM company_fittings) + (SELECT COALESCE(SUM(amount), 0) FROM crates WHERE item LIKE 'fit\\_%')";
        private const string Left = "SELECT (SELECT COUNT(*) FROM company_boxes) + (SELECT COUNT(*) FROM farm_store) + (SELECT COUNT(*) FROM company_fittings WHERE placed = 0) + "
            + "(SELECT COUNT(*) FROM company_stock s JOIN company_fittings f ON f.id = s.fitting_id WHERE f.kind = 2)";

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            config.db_name = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length) + "_migration048" + DatabaseTools.TestSuffix;
            string old = Path.Combine(Path.GetTempPath(), "citygame-migration-047");
            try
            {
                if (Directory.Exists(old))
                {
                    Directory.Delete(old, true);
                }
                Directory.CreateDirectory(old);
                foreach (string file in Directory.GetFiles(ServerHost.MigrationsFolder, "0??_*.sql"))
                {
                    if (string.CompareOrdinal(Path.GetFileName(file), "048") < 0)
                    {
                        File.Copy(file, Path.Combine(old, Path.GetFileName(file)));
                    }
                }
                DatabaseTools.Recreate(config, config.db_name);
                new MySqlStore(config, old).Prepare();
                DatabaseTools.Execute(config, config.db_name, Populate);
                string money = One(config, Money);
                string goods = All(config, GoodsBefore);
                List<string> tables = DatabaseTools.Rows(config, config.db_name,
                    "SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name NOT IN ('schema_migrations', 'crates', 'write_marker') ORDER BY table_name");
                string before = Sums(config, tables);

                // The file itself.
                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                DatabaseTools.Execute(config, config.db_name, "DELETE FROM schema_migrations WHERE number = 48;\n");
                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                SelfTests.Check(Sums(config, tables) == before && One(config, "SELECT CONCAT_WS('|', item, amount, x, COALESCE(out_at, '-'), piece_id) FROM crates") == "wood|10|60|-|0",
                    Mode + "the file changes nothing that was there, also not when it runs twice");
                MySqlStore before48 = new MySqlStore(config, old);
                before48.Prepare();
                SelfTests.Check(before48.LoadPlayer(1).bankCents == 1234567, Mode + "the server of before still starts on it");

                // The first start of the new server.
                int crates = Start(config);
                string after = All(config, Goods);
                SelfTests.Check(One(config, Money) == money && money == "2565466", Mode + "no money appeared or disappeared: " + money + " and " + One(config, Money) + " cents");
                SelfTests.Check(after == goods, Mode + "every stored item is still there, once:\n" + goods + "\nand\n" + after);
                SelfTests.Check(One(config, Fittings) == "7" && One(config, "SELECT SUM(amount) FROM crates WHERE item = 'fit_shelf'") == "2", Mode + "and every shelf, register and sign: " + One(config, Fittings));
                SelfTests.Check(One(config, Left) == "0" && crates > 8, Mode + "the old places are empty, and there are " + crates + " crates");
                SelfTests.Check(One(config, "SELECT GROUP_CONCAT(DISTINCT company_id ORDER BY company_id) FROM crates WHERE item IN ('flour', 'wheat', 'fit_shelf')") == "7,8"
                    && One(config, "SELECT SUM(amount) FROM crates WHERE company_id = 8") == "424" && One(config, "SELECT COUNT(*) FROM crates WHERE item LIKE 'f\\_%' AND company_id = 0 AND freight_id IN (-1, -2, -3)") == "4",
                    Mode + "everything belongs to who it belonged to");
                SelfTests.Check(One(config, "SELECT CONCAT_WS('|', p.item, p.colour, p.cloth) FROM crates c JOIN home_pieces p ON p.id = c.piece_id WHERE p.id = 3") == "f_chair.2|1193046|3", Mode + "a painted chair keeps its colour in the crate");

                // And every next one.
                int again = Start(config);
                SelfTests.Check(again == crates && All(config, Goods) == goods && One(config, Money) == money && One(config, Fittings) == "7", Mode + "a second start makes nothing twice: " + again + " crates");
            }
            catch (Exception e)
            {
                SelfTests.Check(false, Mode + "threw " + e.GetType().Name + ": " + e.Message + e.StackTrace);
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

        /// <summary>The game world starts on what is in the database, runs a few seconds, and everything that it stores goes in the database. Gives the number of crates.</summary>
        private static int Start(ServerConfig config)
        {
            MySqlStore store = new MySqlStore(config, ServerHost.MigrationsFolder);
            SelfTestsHousing.Rig r = SelfTestsHousing.Make(0, store.LoadLife());
            r.rig.Pass(4f);
            List<WriteJob> jobs = new List<WriteJob>();
            for (int i = 0; i < r.rig.stored.Count; i++)
            {
                SelfTests.Check(r.rig.stored[i].money.Count == 0, Mode + "the start moves no money");
                jobs.Add(new LifeJob { change = r.rig.stored[i] });
            }
            store.Apply(Guid.NewGuid().ToString("N"), jobs);
            return int.Parse(One(config, "SELECT COUNT(*) FROM crates"));
        }

        private static string All(ServerConfig config, string query)
        {
            return string.Join(", ", DatabaseTools.Rows(config, config.db_name, query));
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
