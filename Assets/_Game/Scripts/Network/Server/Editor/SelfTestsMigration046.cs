using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Core.EditorTools;
using CityGame.Life;
using CityGame.Net;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Migration 046 on a scratch copy of a version-45 database with people, money, homes and furniture in it: tables are added, and columns to the furniture. Every
    /// value of before is compared before and after, also when the file runs again with pictures in it, and the server of before still starts on it. After that the
    /// new things go in and come out again through the real store.
    /// </summary>
    public static class SelfTestsMigration046
    {
        private const string Mode = "[migration 046] ";

        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, created_at) VALUES (1, 'Owner', 'owner', 'a@example.com', '2026-11-01 10:00:00'), "
            + "(2, 'Other', 'other', 'b@example.com', '2026-11-02 10:00:00');\n"
            + "INSERT INTO characters (account_id, display_name, last_saved_at) VALUES (1, 'Owner', '2026-12-01 12:00:00'), (2, 'Other', '2026-12-01 12:00:00');\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 5000, 1234567), (2, 777, 888);\n"
            + "INSERT INTO shops (shop_id, owner_account_id, funds_cents, box_item, box_count, box_unit_cost_cents, last_changed) VALUES "
            + "('company-7', NULL, 4242, '', 0, 0, '2026-12-01 12:00:00'), ('government', NULL, 31, '', 0, 0, '2026-12-01 12:00:00');\n"
            + "INSERT INTO companies (id, owner_id, name, founded_at) VALUES (7, 1, 'Oude Winkel', '2026-12-01 12:00:00');\n"
            + "INSERT INTO home_pieces (id, number, owner_id, item, x, z, turn, state, private_id, due_at) VALUES (1, 100, 1, 'f_bed', 1.5, -2.25, 90, 2, 0, NULL), "
            + "(2, 0, 1, 'f_closet_s4', 0, 0, 0, 0, 1, NULL), (3, 100, 2, 'f_table', 0.05, 3.3, 15, 1, 0, '2026-12-31 12:00:00');\n"
            + "INSERT INTO home_things (piece_id, place, item, amount, mark) VALUES (2, 0, 'apple', 12, 0), (2, 4, 'wear_hoodie_c12', 1, 640);\n"
            + "INSERT INTO clothes (id, account_id, item, mark, worn, outfits) VALUES (1, 1, 'wear_hoodie_c12', 640, 1, 3);\n";

        private const string Money = "SELECT (SELECT SUM(cash_cents + bank_cents) FROM wallets) + (SELECT SUM(funds_cents) FROM shops)";

        // write_marker is left out: the queue of the server counts there what it stored, and this test uses that queue.

        /// <summary>The furniture with only the columns of before, and the new ones of furniture that was there already.</summary>
        private const string Furniture = "SELECT CONCAT_WS('|', id, number, owner_id, item, x, z, turn, state, private_id, COALESCE(due_at, '-')) FROM home_pieces WHERE id < 100 ORDER BY id";
        private const string Untouched = "SELECT COUNT(*) FROM home_pieces WHERE id < 100 AND y = 0 AND colour = 0 AND cloth = 0 AND picture_id = 0 AND link_id = 0 AND is_on = 1";

        private static readonly string[] New = { "pictures", "picture_data", "picture_reporters", "clothing_designs", "design_rights", "home_pieces" };

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            config.db_name = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length) + "_migration046" + DatabaseTools.TestSuffix;
            string old = Path.Combine(Path.GetTempPath(), "citygame-migration-045");
            try
            {
                if (Directory.Exists(old))
                {
                    Directory.Delete(old, true);
                }
                Directory.CreateDirectory(old);
                foreach (string file in Directory.GetFiles(ServerHost.MigrationsFolder, "0??_*.sql"))
                {
                    if (string.CompareOrdinal(Path.GetFileName(file), "046") < 0)
                    {
                        File.Copy(file, Path.Combine(old, Path.GetFileName(file)));
                    }
                }
                DatabaseTools.Recreate(config, config.db_name);
                new MySqlStore(config, old).Prepare();
                DatabaseTools.Execute(config, config.db_name, Populate);
                List<string> tables = DatabaseTools.Rows(config, config.db_name,
                    "SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name NOT IN ('schema_migrations', 'home_pieces', 'write_marker') ORDER BY table_name");
                string money = One(config, Money);
                string before = Sums(config, tables);
                string furniture = string.Join("\n", DatabaseTools.Rows(config, config.db_name, Furniture));

                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                SelfTests.Check(One(config, Money) == money && money == "1245505", Mode + "no money appeared or disappeared: " + money + " and " + One(config, Money) + " cents");
                SelfTests.Check(tables.Count > 50 && Sums(config, tables) == before, Mode + "all " + tables.Count + " other tables of before have exactly the same rows");
                SelfTests.Check(string.Join("\n", DatabaseTools.Rows(config, config.db_name, Furniture)) == furniture && One(config, Untouched) == "3",
                    Mode + "the furniture stands where it stood, in its own colours and switched on");

                Through(config);
                string made = Sums(config, new List<string>(New));
                DatabaseTools.Execute(config, config.db_name, "DELETE FROM schema_migrations WHERE number = 46;\n");
                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                string again = Difference(before, Sums(config, tables)) + Difference(made, Sums(config, new List<string>(New)));
                SelfTests.Check(again.Length == 0, Mode + "running it again changes nothing, also not the new things" + again);

                MySqlStore before46 = new MySqlStore(config, old);
                before46.Prepare();
                StoredPlayer owner = before46.LoadPlayer(1);
                SelfTests.Check(owner.bankCents == 1234567 && owner.cashCents == 5000, Mode + "the server of before still starts on it, with the same money");
                // The old server writes furniture without the new columns: that has to go on working, and the colour stays.
                DatabaseTools.Execute(config, config.db_name, "INSERT INTO home_pieces (id, number, owner_id, item, x, z, turn, state, private_id, due_at) VALUES "
                    + "(101, 100, 1, 'f_camera', 2, 2, 0, 2, 0, NULL) ON DUPLICATE KEY UPDATE x = VALUES(x), z = VALUES(z);\n");
                SelfTests.Check(One(config, "SELECT CONCAT_WS('|', x, y, colour, is_on) FROM home_pieces WHERE id = 101") == "2|2.25|1193046|0", Mode + "the server of before can move new furniture without losing its height and colour");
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

        /// <summary>New furniture, a picture of 300 kB, a design and a right, written by the queue of the server and read by another store.</summary>
        private static void Through(ServerConfig config)
        {
            byte[] bytes = new byte[300 * 1024];
            new System.Random(7).NextBytes(bytes);
            DateTime at = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            using (WriteQueue queue = new WriteQueue(new MySqlStore(config, ServerHost.MigrationsFolder)))
            {
                LifeChange change = new LifeChange();
                change.Write(HousingTables.Pieces, 101L, 100, 1L, "f_camera", 1.0, 1.0, 45, 2, 0L, null, 2.25, 0x123456, 0, 0L, 0L, false, 0L);
                change.Write(HousingTables.Pieces, 102L, 100, 1L, "f_tv", 1.0, 2.0, 0, 2, 0L, null, 1.5, 0, 3, 900L, 101L, true, 0L);
                change.Write(PictureTables.Pictures, 900L, 1L, 0, "Zeilboot é", 256, 128, bytes.Length, new string('a', 64), 0, at, 0L, null);
                change.Write(PictureTables.Reporters, 2L, "2027-01-01", 3, 1, at, null);
                change.Write(DesignTables.Designs, 900L, 1L, "wear_hoodie", "Boot", 5000L, 2, false, at);
                change.Write(DesignTables.Rights, 900L, 2L, 5000L, at);
                queue.Add(new LifeJob { change = change });
                queue.Add(new PictureDataJob { id = 900L, data = bytes });
                queue.Publish();
                SelfTests.Check(queue.WaitUntilStored(20000), Mode + "the database takes the new things");
            }
            MySqlStore fresh = new MySqlStore(config, ServerHost.MigrationsFolder);
            LifeData data = fresh.LoadLife();
            bool camera = false;
            bool screen = false;
            int all = 0;
            foreach (LifeRow r in data.Rows(HousingTables.Pieces))
            {
                all++;
                camera |= r.Long(0) == 101 && Mathf.Abs(r.Float(10) - 2.25f) < 0.001f && r.Int(11) == 0x123456 && !r.Bool(15);
                screen |= r.Long(0) == 102 && r.Int(12) == 3 && r.Long(13) == 900 && r.Long(14) == 101 && r.Bool(15);
            }
            SelfTests.Check(all == 5 && camera && screen, Mode + "height, colour, material, picture, camera and switch come back after a restart (" + all + " pieces)");
            byte[] back = fresh.LoadPictureData(900);
            SelfTests.Check(back != null && Convert.ToBase64String(back) == Convert.ToBase64String(bytes), Mode + "a picture of 300 kB comes back byte for byte");
            SelfTests.Check(Count(data, PictureTables.Pictures) == 1 && Count(data, PictureTables.Reporters) == 1 && Count(data, DesignTables.Designs) == 1 && Count(data, DesignTables.Rights) == 1,
                Mode + "picture, reporter, design and right come back");
        }

        private static int Count(LifeData data, LifeTable table)
        {
            int count = 0;
            foreach (LifeRow r in data.Rows(table))
            {
                count++;
            }
            return count;
        }

        /// <summary>The tables with another checksum, for the text of a failed check.</summary>
        private static string Difference(string before, string after)
        {
            string[] a = before.Split('\n');
            string[] b = after.Split('\n');
            string text = string.Empty;
            for (int i = 0; i < a.Length && i < b.Length; i++)
            {
                text += a[i] == b[i] ? string.Empty : " | " + a[i] + " became " + b[i];
            }
            return a.Length == b.Length ? text : text + " | " + a.Length + " and " + b.Length + " tables";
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
