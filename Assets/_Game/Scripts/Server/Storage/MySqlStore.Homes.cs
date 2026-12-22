using CityGame.Homes;
using MySqlConnector;

namespace CityGame.Server
{
    /// <summary>Apartments and their keys.</summary>
    public sealed partial class MySqlStore
    {
        public SavedHomes LoadHomes()
        {
            return Run(connection =>
            {
                SavedHomes all = new SavedHomes();
                using (MySqlCommand command = Command(connection, null,
                    "SELECT h.id, h.door_number, h.owner_account_id, h.key_serial, h.locked, h.assigned_at, a.username FROM apartments h "
                    + "LEFT JOIN accounts a ON a.id = h.owner_account_id ORDER BY h.door_number"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        all.apartments.Add(new SavedApartment
                        {
                            id = reader.GetInt64("id"), number = reader.GetInt32("door_number"),
                            ownerAccountId = reader.IsDBNull(reader.GetOrdinal("owner_account_id")) ? 0 : reader.GetInt64("owner_account_id"),
                            ownerName = reader["username"] as string ?? string.Empty, serial = reader.GetInt32("key_serial"), locked = reader.GetBoolean("locked"),
                            assignedAt = reader.GetDateTime("assigned_at")
                        });
                    }
                }
                using (MySqlCommand command = Command(connection, null, "SELECT id, apartment_id, holder_account_id, key_serial, made_at FROM apartment_keys ORDER BY id"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        all.keys.Add(new SavedHomeKey
                        {
                            id = reader.GetInt64("id"), apartmentId = reader.GetInt64("apartment_id"), holderAccountId = reader.GetInt64("holder_account_id"),
                            serial = reader.GetInt32("key_serial"), madeAt = reader.GetDateTime("made_at")
                        });
                    }
                }
                return all;
            });
        }

        private static void ApplyHome(MySqlConnection connection, MySqlTransaction transaction, HomeJob job)
        {
            HomeChange c = job.change;
            if (c.apartment != null)
            {
                // Update by id or insert. Not "ON DUPLICATE KEY UPDATE": that also fires on the unique door and owner and would change another
                // apartment. A second apartment for one owner makes the statement fail, so the whole change is refused.
                SavedApartment h = c.apartment;
                object owner = h.ownerAccountId > 0 ? (object)h.ownerAccountId : null;
                bool exists;
                using (MySqlCommand check = Command(connection, transaction, "SELECT COUNT(*) FROM apartments WHERE id = @0", h.id))
                {
                    exists = System.Convert.ToInt64(check.ExecuteScalar()) > 0;
                }
                Execute(connection, transaction, exists
                    ? "UPDATE apartments SET door_number = @1, owner_account_id = @2, key_serial = @3, locked = @4, assigned_at = @5 WHERE id = @0"
                    : "INSERT INTO apartments (id, door_number, owner_account_id, key_serial, locked, assigned_at) VALUES (@0, @1, @2, @3, @4, @5)",
                    h.id, h.number, owner, h.serial, h.locked, h.assignedAt);
            }
            if (c.clearKeysOf != 0)
            {
                Execute(connection, transaction, "DELETE FROM apartment_keys WHERE apartment_id = @0", c.clearKeysOf);
            }
            if (c.removeKeyId != 0)
            {
                Execute(connection, transaction, "DELETE FROM apartment_keys WHERE id = @0", c.removeKeyId);
            }
            if (c.key != null)
            {
                Execute(connection, transaction,
                    "INSERT INTO apartment_keys (id, apartment_id, holder_account_id, key_serial, made_at) VALUES (@0, @1, @2, @3, @4) "
                    + "ON DUPLICATE KEY UPDATE holder_account_id = @2",
                    c.key.id, c.key.apartmentId, c.key.holderAccountId, c.key.serial, c.key.madeAt);
            }
            if (job.money != null)
            {
                ApplyJob(connection, transaction, job.money);
            }
        }
    }
}
