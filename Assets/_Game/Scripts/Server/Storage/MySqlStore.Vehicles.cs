using System;
using CityGame.Vehicles;
using MySqlConnector;

namespace CityGame.Server
{
    /// <summary>Cars, car keys and simple items (repair kits).</summary>
    public sealed partial class MySqlStore
    {
        public SavedVehicles LoadVehicles()
        {
            return Run(connection =>
            {
                SavedVehicles all = new SavedVehicles();
                using (MySqlCommand command = Command(connection, null,
                    "SELECT id, owner_account_id, owner_citizen, model, plate, paint, pos_x, pos_y, pos_z, yaw, fuel_litres, charge_kwh, locked, damage, missing_parts, auto_unlock, interior, engine_broken, handbrake, tuning, tyre_front, tyre_rear, created_at "
                    + "FROM vehicles ORDER BY id"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        all.vehicles.Add(new SavedVehicle
                        {
                            id = reader.GetInt64("id"),
                            ownerAccountId = reader.IsDBNull(reader.GetOrdinal("owner_account_id")) ? 0 : reader.GetInt64("owner_account_id"),
                            ownerCitizen = reader["owner_citizen"] as string ?? string.Empty,
                            model = reader.GetString("model"),
                            plate = reader.GetString("plate"),
                            paint = reader.GetByte("paint"),
                            x = reader.GetFloat("pos_x"),
                            y = reader.GetFloat("pos_y"),
                            z = reader.GetFloat("pos_z"),
                            yaw = reader.GetFloat("yaw"),
                            fuel = reader.GetFloat("fuel_litres"),
                            charge = reader.GetFloat("charge_kwh"),
                            locked = reader.GetBoolean("locked"),
                            damage = VehicleParts.FromText(reader["damage"] as string),
                            missingParts = VehicleLooseParts.Clean(reader.GetInt64("missing_parts")),
                            autoUnlock = reader.GetBoolean("auto_unlock"),
                            interior = reader.GetString("interior"),
                            engineBroken = reader.GetBoolean("engine_broken"),
                            handbrake = reader.GetBoolean("handbrake"),
                            tuning = reader.GetString("tuning"),
                            tyreFront = Math.Max(0f, Math.Min(100f, reader.GetFloat("tyre_front"))),
                            tyreRear = Math.Max(0f, Math.Min(100f, reader.GetFloat("tyre_rear"))),
                            createdAt = reader.GetDateTime("created_at")
                        });
                    }
                }
                using (MySqlCommand command = Command(connection, null, "SELECT id, vehicle_id, holder_account_id FROM vehicle_keys"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        all.keys.Add(new SavedVehicleKey
                        {
                            id = reader.GetInt64("id"), vehicleId = reader.GetInt64("vehicle_id"), holderAccountId = reader.GetInt64("holder_account_id")
                        });
                    }
                }
                using (MySqlCommand command = Command(connection, null, "SELECT account_id, item, count FROM account_items WHERE count > 0"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        all.items.Add(new SavedItem { accountId = reader.GetInt64("account_id"), item = reader.GetString("item"), count = reader.GetInt32("count") });
                    }
                }
                return all;
            });
        }

        /// <summary>The vehicle kinds of <see cref="ApplyJob"/>; false when the job is not one of them.</summary>
        private static bool ApplyVehicleJob(MySqlConnection connection, MySqlTransaction transaction, WriteJob job)
        {
            switch (job)
            {
                case VehicleJob car:
                    SavedVehicle v = car.vehicle;
                    // Update by id, or insert a new row. Not "ON DUPLICATE KEY UPDATE": that also fires on the unique plate and would
                    // overwrite another car. A plate that is taken now makes the statement fail, so the whole change (and its payment) is refused.
                    bool exists;
                    using (MySqlCommand check = Command(connection, transaction, "SELECT COUNT(*) FROM vehicles WHERE id = @0", v.id))
                    {
                        exists = Convert.ToInt64(check.ExecuteScalar()) > 0;
                    }
                    Execute(connection, transaction, exists
                        ? "UPDATE vehicles SET owner_account_id = @1, owner_citizen = @2, model = @3, plate = @4, paint = @5, pos_x = @6, pos_y = @7, "
                            + "pos_z = @8, yaw = @9, fuel_litres = @10, charge_kwh = @11, locked = @12, damage = @13, last_saved_at = @15, missing_parts = @16, auto_unlock = @17, interior = @18, engine_broken = @19, handbrake = @20, tuning = @21, tyre_front = @22, tyre_rear = @23 WHERE id = @0"
                        : "INSERT INTO vehicles (id, owner_account_id, owner_citizen, model, plate, paint, pos_x, pos_y, pos_z, yaw, fuel_litres, charge_kwh, locked, "
                            + "damage, created_at, last_saved_at, missing_parts, auto_unlock, interior, engine_broken, handbrake, tuning, tyre_front, tyre_rear) VALUES (@0, @1, @2, @3, @4, @5, @6, @7, @8, @9, @10, @11, @12, @13, @14, @15, "
                            + "@16, @17, @18, @19, @20, @21, @22, @23)",
                        v.id, v.ownerAccountId > 0 ? (object)v.ownerAccountId : null, string.IsNullOrEmpty(v.ownerCitizen) ? null : v.ownerCitizen,
                        Cut(v.model, 40), v.plate, v.paint, v.x, v.y, v.z, v.yaw, v.fuel, v.charge, v.locked, VehicleParts.ToText(v.damage), v.createdAt, car.at,
                        (int)v.missingParts, v.autoUnlock, Cut(v.interior ?? string.Empty, 64), v.engineBroken, v.handbrake, Cut(v.tuning ?? string.Empty, 64), v.tyreFront, v.tyreRear);
                    if (car.money != null)
                    {
                        ApplyJob(connection, transaction, car.money);
                    }
                    return true;
                case VehicleDeleteJob delete:
                    Execute(connection, transaction, "DELETE FROM vehicles WHERE id = @0", delete.vehicleId);
                    return true;
                case VehicleKeyJob key:
                    if (key.delete)
                    {
                        Execute(connection, transaction, "DELETE FROM vehicle_keys WHERE id = @0", key.key.id);
                    }
                    else if (key.key.holderAccountId > 0)
                    {
                        Execute(connection, transaction,
                            "INSERT INTO vehicle_keys (id, vehicle_id, holder_account_id) VALUES (@0, @1, @2) ON DUPLICATE KEY UPDATE holder_account_id = @2",
                            key.key.id, key.key.vehicleId, key.key.holderAccountId);
                    }
                    return true;
                case ItemJob item:
                    if (item.item.count > 0)
                    {
                        Execute(connection, transaction,
                            "INSERT INTO account_items (account_id, item, count) VALUES (@0, @1, @2) ON DUPLICATE KEY UPDATE count = @2",
                            item.item.accountId, Cut(item.item.item, 40), item.item.count);
                    }
                    else
                    {
                        Execute(connection, transaction, "DELETE FROM account_items WHERE account_id = @0 AND item = @1", item.item.accountId, Cut(item.item.item, 40));
                    }
                    if (item.money != null)
                    {
                        ApplyJob(connection, transaction, item.money);
                    }
                    return true;
                default:
                    return false;
            }
        }
    }
}
