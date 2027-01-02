using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Core.EditorTools;
using CityGame.Server;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Migration 049 on a scratch copy of a version-48 database with made-up people, money, cars and paid garage jobs: every car gets new tyres, every other value and
    /// every cent stays, it can run twice, the server of before still works on it, and wear and the payment for new tyres are stored together.
    /// </summary>
    public static class SelfTestsMigration049
    {
        private const string Mode = "[migration 049] ";

        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, created_at) VALUES (1, 'Owner', 'owner', 'a@example.com', '2026-11-01 10:00:00'), "
            + "(2, 'Other', 'other', 'b@example.com', '2026-11-02 10:00:00');\n"
            + "INSERT INTO characters (account_id, display_name, last_saved_at) VALUES (1, 'Owner', '2026-12-01 12:00:00'), (2, 'Other', '2026-12-01 12:00:00');\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 5000, 1234567), (2, 777, 888);\n"
            + "INSERT INTO shops (shop_id, owner_account_id, funds_cents, box_item, box_count, box_unit_cost_cents, last_changed) VALUES ('company-7', NULL, 424200, '', 0, 0, '2026-12-01 12:00:00'), "
            + "('government', NULL, 31, '', 0, 0, '2026-12-01 12:00:00');\n"
            + "INSERT INTO vehicles (id, owner_account_id, model, plate, pos_x, pos_y, pos_z, yaw, fuel_litres, created_at, last_saved_at) VALUES "
            + "(1, 1, 'zeppa_uno', 'AB-123-C', 10.5, 0.1, 20.25, 90, 31.5, '2026-12-01 12:00:00', '2026-12-20 12:00:00'), "
            + "(2, 1, 'velcore_fulmine', 'AB-124-C', 30.5, 0.1, 20.25, 180, 12, '2026-12-01 12:00:00', '2026-12-20 12:00:00'), "
            + "(3, 2, 'astrel_titan', 'AB-125-C', 50.5, 0.1, 20.25, 270, 200, '2026-12-01 12:00:00', '2026-12-20 12:00:00');\n";

        private const string Money = "SELECT (SELECT SUM(cash_cents + bank_cents) FROM wallets) + (SELECT SUM(funds_cents) FROM shops)";

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            config.db_name = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length) + "_migration049" + DatabaseTools.TestSuffix;
            string old = Path.Combine(Path.GetTempPath(), "citygame-migration-048");
            try
            {
                if (Directory.Exists(old))
                {
                    Directory.Delete(old, true);
                }
                Directory.CreateDirectory(old);
                foreach (string file in Directory.GetFiles(ServerHost.MigrationsFolder, "0??_*.sql"))
                {
                    if (string.CompareOrdinal(Path.GetFileName(file), "049") < 0)
                    {
                        File.Copy(file, Path.Combine(old, Path.GetFileName(file)));
                    }
                }
                DatabaseTools.Recreate(config, config.db_name);
                new MySqlStore(config, old).Prepare();
                DatabaseTools.Execute(config, config.db_name, Populate);
                string money = One(config, Money);
                List<string> tables = DatabaseTools.Rows(config, config.db_name,
                    "SELECT table_name FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name NOT IN ('schema_migrations', 'vehicles', 'write_marker') ORDER BY table_name");
                string columns = string.Join(", ", DatabaseTools.Rows(config, config.db_name, "SELECT column_name FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'vehicles' ORDER BY ordinal_position"));
                string cars = "SELECT CONCAT_WS('|', " + columns + ") FROM vehicles ORDER BY id";
                string before = All(config, cars);
                string sums = Sums(config, tables);

                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                DatabaseTools.Execute(config, config.db_name, "UPDATE vehicles SET tyre_rear = 40 WHERE id = 3;\nDELETE FROM schema_migrations WHERE number = 49;\n");
                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                SelfTests.Check(before.Contains("velcore_fulmine") && All(config, cars) == before && Sums(config, tables) == sums, Mode + "nothing that was there changes, also not when it runs twice");
                SelfTests.Check(All(config, "SELECT CONCAT_WS('/', tyre_front, tyre_rear) FROM vehicles ORDER BY id") == "100/100, 100/100, 100/40", Mode + "every car has new tyres, and a second run does not make worn ones new");
                SelfTests.Check(One(config, Money) == money && money == "1665463", Mode + "no money appeared or disappeared: " + money + " cents");

                // Wear, and new tyres that are paid: one stored change.
                MySqlStore store = new MySqlStore(config, ServerHost.MigrationsFolder);
                store.Prepare();
                SavedVehicle car = store.LoadVehicles().vehicles.Find(v => v.id == 2);
                car.tyreFront = 55.5f;
                car.tyreRear = 8.25f;
                store.Apply(Guid.NewGuid().ToString("N"), new List<WriteJob> { new VehicleJob { vehicle = car } });
                SavedVehicle back = new MySqlStore(config, ServerHost.MigrationsFolder).LoadVehicles().vehicles.Find(v => v.id == 2);
                SelfTests.Check(back.tyreFront == 55.5f && back.tyreRear == 8.25f && back.plate == "AB-124-C" && One(config, Money) == money, Mode + "worn tyres are kept per car");

                MySqlStore before49 = new MySqlStore(config, old);
                before49.Prepare();
                SelfTests.Check(before49.LoadPlayer(1).bankCents == 1234567, Mode + "the server of before still starts on it");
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
