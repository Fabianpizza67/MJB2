using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Characters;
using CityGame.Core.EditorTools;
using CityGame.Server;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Migration 007 on a filled version-6 database (like the live one now): a scratch copy on the local test server gets 001 to 006 and
    /// data, then 007 runs twice. Every old row must be exactly the same, existing cars keep the standard interior and existing characters are 100 % wide,
    /// and a new interior and width come back from a fresh store. The scratch database is dropped afterwards.
    /// </summary>
    public static class SelfTestsMigration007
    {
        private const string Mode = "[migration 007] ";

        private const string Populate =
            "INSERT INTO accounts (id, username, username_lower, email, password_hash, password_salt, iterations, created_at, rules_version, is_admin) VALUES "
            + "(1, 'Oldtimer', 'oldtimer', 'a@example.com', UNHEX('00'), UNHEX('01'), 600000, '2026-11-01 10:00:00', 1, 1);\n"
            + "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (1, 123456, 7890123);\n"
            + "INSERT INTO vehicles (id, owner_account_id, model, plate, pos_x, pos_y, pos_z, yaw, fuel_litres, created_at, last_saved_at) VALUES "
            + "(1, 1, 'zeppa_uno', 'GN-123-K', 1, 0, 2, 90, 12.5, '2026-12-01 12:00:00', '2026-12-01 12:00:00'), "
            + "(2, 1, 'corvane_eq', 'GN-124-K', 5, 0, 2, 180, 0, '2026-12-02 12:00:00', '2026-12-03 12:00:00');\n"
            + "INSERT INTO vehicle_keys (id, vehicle_id, holder_account_id) VALUES (1, 1, 1), (2, 2, 1);\n"
            + "INSERT INTO characters (account_id, display_name, pos_x, pos_y, pos_z, rotation, last_saved_at, first_name, last_name, citizen_number, height, finished) VALUES "
            + "(1, 'Oldtimer', 14.5, 0.2, 18.25, 90, '2026-12-01 12:00:00', 'Jan', 'Jansen', '123456782', 14, 1);\n"
            + "INSERT INTO account_items (account_id, item, count) VALUES (1, 'repair_kit', 3);\n";

        private static readonly string[] Tables = { "accounts", "wallets", "vehicle_keys", "account_items", "money_log", "shops", "world_state", "id_cards" };

        public static void Run(ServerConfig testConfig)
        {
            ServerConfig config = JsonUtility.FromJson<ServerConfig>(JsonUtility.ToJson(testConfig));
            config.db_name = testConfig.db_name.Substring(0, testConfig.db_name.Length - DatabaseTools.TestSuffix.Length) + "_migration007" + DatabaseTools.TestSuffix;
            string old = Path.Combine(Path.GetTempPath(), "citygame-migration-006");
            try
            {
                string sql = File.ReadAllText(Path.Combine(ServerHost.MigrationsFolder, "007_interiors.sql")).ToUpperInvariant();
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
                    if (string.CompareOrdinal(Path.GetFileName(file), "007") < 0)
                    {
                        File.Copy(file, Path.Combine(old, Path.GetFileName(file)));
                    }
                }
                new MySqlStore(config, old).Prepare();
                DatabaseTools.Execute(config, config.db_name, Populate);
                string vehicles = Everything(config, "vehicles", "id");
                string characters = Everything(config, "characters", "account_id");
                List<string> before = Snapshot(config, vehicles, characters);

                new MySqlStore(config, ServerHost.MigrationsFolder).Prepare();
                DatabaseTools.Execute(config, config.db_name, "DELETE FROM schema_migrations WHERE number = 7");
                MySqlStore store = new MySqlStore(config, ServerHost.MigrationsFolder);
                store.Prepare();
                SelfTests.Check(true, Mode + "running it a second time is fine");
                SelfTests.Check(before.Count > 8 && string.Join("\n", before) == string.Join("\n", Snapshot(config, vehicles, characters)), Mode + "every row that was there is exactly the same");
                List<SavedVehicle> cars = store.LoadVehicles().vehicles;
                SelfTests.Check(cars.Count == 2 && cars.TrueForAll(c => c.interior == string.Empty), Mode + "existing cars keep the standard interior");
                CharacterRecord person = store.LoadPlayer(1).character;
                SelfTests.Check(person.looks.width == 100 && person.looks.height == 14 && person.firstName == "Jan", Mode + "existing characters are 100 % wide and otherwise the same");

                SavedVehicle changed = cars.Find(c => c.id == 2);
                changed.interior = "1,4,2,1,6,7,1";
                CharacterRecord wide = person.Copy();
                wide.looks.width = 87;
                using (WriteQueue queue = new WriteQueue(store))
                {
                    new VehicleSaver(queue).SaveVehicle(changed.Copy(), null);
                    queue.Add(new CharacterJob { accountId = 1, state = wide });
                    queue.Publish();
                    SelfTests.Check(queue.WaitUntilStored(10000), Mode + "a changed car and character are stored");
                }
                MySqlStore fresh = new MySqlStore(config, ServerHost.MigrationsFolder);
                List<SavedVehicle> again = fresh.LoadVehicles().vehicles;
                SelfTests.Check(again.Find(c => c.id == 2).interior == changed.interior && again.Find(c => c.id == 1).interior == string.Empty,
                    Mode + "the interior comes back after a restart, only on that car");
                SelfTests.Check(fresh.LoadPlayer(1).character.looks.width == 87, Mode + "the width comes back after a restart");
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

        private static string Everything(ServerConfig config, string table, string key)
        {
            return "SELECT " + string.Join(", ", DatabaseTools.Rows(config, config.db_name,
                "SELECT column_name FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = '" + table + "' ORDER BY ordinal_position")) + " FROM " + table + " ORDER BY " + key;
        }

        private static List<string> Snapshot(ServerConfig config, string vehicles, string characters)
        {
            List<string> all = DatabaseTools.Rows(config, config.db_name, vehicles);
            all.AddRange(DatabaseTools.Rows(config, config.db_name, characters));
            for (int i = 0; i < Tables.Length; i++)
            {
                all.Add("-- " + Tables[i]);
                all.AddRange(DatabaseTools.Rows(config, config.db_name, SelfTestsMigration.AllOf(Tables[i])));
            }
            return all;
        }
    }
}
