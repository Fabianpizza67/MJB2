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
    /// Migration 047 on a scratch copy of a version-46 database with people, money, homes, furniture and a picture in it: tables are added, and one column to the furniture. Every
    /// value of before is compared before and after, also when the file runs again with channels in it, and the server of before still starts on it. After that the
    /// new things go in and come out again through the real store.
    /// </summary>
    public static class SelfTestsMigration047
    {
        private const string Mode = "[migration 047] ";

        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, created_at) VALUES (1, 'Owner', 'owner', 'a@example.com', '2026-11-01 10:00:00'), "
            + "(2, 'Other', 'other', 'b@example.com', '2026-11-02 10:00:00');\n"
            + "INSERT INTO characters (account_id, display_name, last_saved_at) VALUES (1, 'Owner', '2026-12-01 12:00:00'), (2, 'Other', '2026-12-01 12:00:00');\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 5000, 1234567), (2, 777, 888);\n"
            + "INSERT INTO shops (shop_id, owner_account_id, funds_cents, box_item, box_count, box_unit_cost_cents, last_changed) VALUES "
            + "('company-7', NULL, 4242, '', 0, 0, '2026-12-01 12:00:00'), ('government', NULL, 31, '', 0, 0, '2026-12-01 12:00:00');\n"
            + "INSERT INTO companies (id, owner_id, name, founded_at) VALUES (7, 1, 'Oude Winkel', '2026-12-01 12:00:00');\n"
            + "INSERT INTO home_pieces (id, number, owner_id, item, x, z, turn, state, private_id, due_at, y, colour, cloth, picture_id, link_id, is_on) VALUES (1, 100, 1, 'f_tv', 1.5, -2.25, 90, 2, 0, NULL, 1.5, 1193046, 3, 0, 3, 1), "
            + "(2, 0, 1, 'f_closet_s4', 0, 0, 0, 0, 1, NULL, 0, 0, 0, 0, 0, 1), (3, 100, 2, 'f_camera', 0.05, 3.3, 15, 1, 0, '2026-12-31 12:00:00', 2.25, 0, 0, 0, 0, 0);\n"
            + "INSERT INTO pictures (id, account_id, kind, name, width, height, bytes, hash, state, made_at) VALUES (5, 1, 0, 'Logo', 4, 4, 3, 'x', 0, '2026-12-01 12:00:00');\n"
            + "INSERT INTO home_things (piece_id, place, item, amount, mark) VALUES (2, 0, 'apple', 12, 0), (2, 4, 'wear_hoodie_c12', 1, 640);\n"
            + "INSERT INTO clothes (id, account_id, item, mark, worn, outfits) VALUES (1, 1, 'wear_hoodie_c12', 640, 1, 3);\n";

        private const string Money = "SELECT (SELECT SUM(cash_cents + bank_cents) FROM wallets) + (SELECT SUM(funds_cents) FROM shops)";

        // write_marker is left out: the queue of the server counts there what it stored, and this test uses that queue.

        /// <summary>The furniture with the columns of before, and the new one of furniture that was there already.</summary>
        private const string Furniture = "SELECT CONCAT_WS('|', id, number, owner_id, item, x, z, turn, state, private_id, COALESCE(due_at, '-'), y, colour, cloth, picture_id, link_id, is_on) FROM home_pieces WHERE id < 100 ORDER BY id";
        private const string Untouched = "SELECT COUNT(*) FROM home_pieces WHERE id < 100 AND channel_id = 0";

        private static readonly string[] New = { "tv_channels", "tv_recordings", "tv_videos", "tv_reports", "tv_people", "home_pieces" };

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            config.db_name = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length) + "_migration047" + DatabaseTools.TestSuffix;
            string old = Path.Combine(Path.GetTempPath(), "citygame-migration-046");
            try
            {
                if (Directory.Exists(old))
                {
                    Directory.Delete(old, true);
                }
                Directory.CreateDirectory(old);
                foreach (string file in Directory.GetFiles(ServerHost.MigrationsFolder, "0??_*.sql"))
                {
                    if (string.CompareOrdinal(Path.GetFileName(file), "047") < 0)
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
                    Mode + "the furniture stands where it stood, with its colours, cameras and switches");

                Through(config);
                string made = Sums(config, new List<string>(New));
                DatabaseTools.Execute(config, config.db_name, "DELETE FROM schema_migrations WHERE number = 47;\n");
                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                string again = Difference(before, Sums(config, tables)) + Difference(made, Sums(config, new List<string>(New)));
                SelfTests.Check(again.Length == 0, Mode + "running it again changes nothing, also not the new things" + again);

                MySqlStore before47 = new MySqlStore(config, old);
                before47.Prepare();
                StoredPlayer owner = before47.LoadPlayer(1);
                SelfTests.Check(owner.bankCents == 1234567 && owner.cashCents == 5000, Mode + "the server of before still starts on it, with the same money");
                // The old server writes furniture without the new column: that has to go on working, and the channel stays.
                DatabaseTools.Execute(config, config.db_name, "INSERT INTO home_pieces (id, number, owner_id, item, x, z, turn, state, private_id, due_at, y, colour, cloth, picture_id, link_id, is_on) VALUES "
                    + "(101, 100, 1, 'f_tv', 2, 2, 0, 2, 0, NULL, 1.5, 0, 0, 0, 0, 1) ON DUPLICATE KEY UPDATE x = VALUES(x), z = VALUES(z);\n");
                SelfTests.Check(One(config, "SELECT CONCAT_WS('|', x, channel_id) FROM home_pieces WHERE id = 101") == "2|900", Mode + "the server of before can move a television without losing its channel");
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

        /// <summary>A television on a channel, and one of everything else, written by the queue of the server and read by another store.</summary>
        private static void Through(ServerConfig config)
        {
            DateTime at = new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            string link = "https://example.com/" + new string('v', 560) + ".mp4";
            using (WriteQueue queue = new WriteQueue(new MySqlStore(config, ServerHost.MigrationsFolder)))
            {
                LifeChange change = new LifeChange();
                change.Write(HousingTables.Pieces, 101L, 100, 1L, "f_tv", 1.0, 1.0, 45, 2, 0L, null, 1.5, 0, 0, 0L, 0L, true, 900L);
                change.Write(TvTables.Channels, 900L, 1L, "Omroep é", 5L, at, 1, 4L, true, at, false);
                change.Write(TvTables.Recordings, 4L, 1L, 900L, "Nieuws", 61, 123456L, new string('b', 64), at);
                change.Write(TvTables.Videos, 6L, 1L, "Film", link, 0, string.Empty, 0, 0L, string.Empty, string.Empty, at, null);
                change.Write(TvTables.Reports, 8L, at, 2L, 1, 4L, 1L, "rude", "Nieuws", true);
                change.Write(TvTables.People, 2L, at, "2027-01-01", 3);
                queue.Add(new LifeJob { change = change });
                queue.Publish();
                SelfTests.Check(queue.WaitUntilStored(20000), Mode + "the database takes the new things");
            }
            LifeData data = new MySqlStore(config, ServerHost.MigrationsFolder).LoadLife();
            bool screen = false;
            bool video = false;
            foreach (LifeRow r in data.Rows(HousingTables.Pieces))
            {
                screen |= r.Long(0) == 101 && r.Long(16) == 900;
            }
            foreach (LifeRow r in data.Rows(TvTables.Videos))
            {
                video |= r.Text(3) == link;
            }
            SelfTests.Check(screen && video, Mode + "the channel of a television and a long link come back after a restart");
            SelfTests.Check(Count(data, TvTables.Channels) == 1 && Count(data, TvTables.Recordings) == 1 && Count(data, TvTables.Videos) == 1 && Count(data, TvTables.Reports) == 1 && Count(data, TvTables.People) == 1,
                Mode + "channel, recording, video, report and ban come back");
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
