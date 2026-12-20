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
    /// Migration 006 on a filled version-5 database (like the live one now): a scratch copy on the local test server gets 001 to 005 and
    /// data, then 006 runs twice. Every old row must be exactly the same, existing cars are complete with auto-unlock off, and missing
    /// parts and the switch come back from a fresh store. The scratch database is dropped afterwards.
    /// </summary>
    public static class SelfTestsMigration006
    {
        private const string Mode = "[migration 006] ";

        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, password_hash, password_salt, iterations, created_at, rules_version, is_admin) VALUES "
            + "(1, 'Oldtimer', 'oldtimer', 'a@example.com', UNHEX('00'), UNHEX('01'), 600000, '2026-11-01 10:00:00', 1, 1);\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 123456, 7890123);\n"
            + "INSERT INTO vehicles (id, owner_account_id, model, plate, pos_x, pos_y, pos_z, yaw, fuel_litres, created_at, last_saved_at) VALUES "
            + "(1, 1, 'zeppa_uno', 'GN-123-K', 1, 0, 2, 90, 12.5, '2026-12-01 12:00:00', '2026-12-01 12:00:00'), "
            + "(2, 1, 'corvane_eq', 'GN-124-K', 5, 0, 2, 180, 0, '2026-12-02 12:00:00', '2026-12-03 12:00:00');\n"
            + "INSERT INTO vehicle_keys (id, vehicle_id, holder_account_id) VALUES (1, 1, 1), (2, 2, 1);\n"
            + "INSERT INTO account_items (account_id, item, count) VALUES (1, 'repair_kit', 3);\n";

        private static readonly string[] Tables = { "accounts", "wallets", "vehicle_keys", "account_items", "money_log", "shops", "world_state", "characters" };

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            config.db_name = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length) + "_migration006" + DatabaseTools.TestSuffix;
            string old = Path.Combine(Path.GetTempPath(), "citygame-migration-005");
            try
            {
                string sql = File.ReadAllText(Path.Combine(ServerHost.MigrationsFolder, "006_car_parts.sql")).ToUpperInvariant();
                SelfTests.Check(!sql.Contains("DROP ") && !sql.Contains("DELETE ") && !sql.Contains("UPDATE ") && !sql.Contains("MODIFY ") && sql.Contains("ADD COLUMN IF NOT EXISTS"),
                    Mode + "the file only adds columns");
                DatabaseTools.Recreate(config, config.db_name);
                if (Directory.Exists(old))
                {
                    Directory.Delete(old, true);
                }
                Directory.CreateDirectory(old);
                foreach (string file in Directory.GetFiles(ServerHost.MigrationsFolder, "00?_*.sql"))
                {
                    if (string.CompareOrdinal(Path.GetFileName(file), "006") < 0)
                    {
                        File.Copy(file, Path.Combine(old, Path.GetFileName(file)));
                    }
                }
                new MySqlStore(config, old).Prepare();
                DatabaseTools.Execute(config, config.db_name, Populate);
                string vehicles = "SELECT " + string.Join(", ", DatabaseTools.Rows(config, config.db_name,
                    "SELECT column_name FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'vehicles' ORDER BY ordinal_position")) + " FROM vehicles ORDER BY id";
                List<string> before = Snapshot(config, vehicles);

                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                DatabaseTools.Execute(config, config.db_name, "DELETE FROM schema_migrations WHERE number = 6");
                MySqlStore store = new MySqlStore(config, ServerHost.MigrationsFolder);
                store.Prepare();
                SelfTests.Check(true, Mode + "running it a second time is fine");
                SelfTests.Check(before.Count > 8 && string.Join("\n", before) == string.Join("\n", Snapshot(config, vehicles)), Mode + "every row that was there is exactly the same");
                List<SavedVehicle> cars = store.LoadVehicles().vehicles;
                SelfTests.Check(cars.Count == 2 && cars.TrueForAll(c => c.missingParts == 0 && !c.autoUnlock), Mode + "existing cars are complete and auto-unlock is off");

                SavedVehicle changed = cars.Find(c => c.id == 2);
                changed.missingParts = (ushort)(1 << VehicleLooseParts.Hood | 1 << VehicleLooseParts.MirrorRight);
                changed.autoUnlock = true;
                using (WriteQueue queue = new WriteQueue(store))
                {
                    new VehicleSaver(queue).SaveVehicle(changed.Copy(), null);
                    queue.Publish();
                    SelfTests.Check(queue.WaitUntilStored(10000), Mode + "a changed car is stored");
                }
                List<SavedVehicle> again = new MySqlStore(config, ServerHost.MigrationsFolder).LoadVehicles().vehicles;
                SavedVehicle back = again.Find(c => c.id == 2);
                SelfTests.Check(back != null && back.missingParts == changed.missingParts && back.autoUnlock && again.Find(c => c.id == 1).missingParts == 0,
                    Mode + "missing parts and auto-unlock come back after a restart, only on that car");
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

        private static List<string> Snapshot(ServerConfig config, string vehicles)
        {
            List<string> all = DatabaseTools.Rows(config, config.db_name, vehicles);
            for (int i = 0; i < Tables.Length; i++)
            {
                all.Add("-- " + Tables[i]);
                all.AddRange(DatabaseTools.Rows(config, config.db_name, SelfTestsMigration.AllOf(Tables[i])));
            }
            return all;
        }
    }
}
