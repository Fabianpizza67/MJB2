using System;
using CityGame.Voice;
using System.Collections.Generic;
using System.Data;
using CityGame.Economy;
using CityGame.Net;
using MySqlConnector;

namespace CityGame.Server
{
    public sealed partial class MySqlStore
    {
        public AccountRecord FindAccount(string username)
        {
            return Run(connection =>
            {
                using (MySqlCommand command = Command(connection, null,
                    "SELECT id, username, email, password_hash, password_salt, iterations, rules_version, is_admin, is_inviter, ban_reason, banned_until, "
                    + "(ban_reason IS NOT NULL AND (banned_until IS NULL OR banned_until > UTC_TIMESTAMP())) AS banned "
                    + "FROM accounts WHERE username_lower = @0", username.ToLowerInvariant()))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }
                    bool banned = Convert.ToInt32(reader["banned"]) != 0;
                    return new AccountRecord
                    {
                        id = Convert.ToInt64(reader["id"]),
                        username = reader.GetString("username"),
                        email = reader.GetString("email"),
                        passwordHash = reader["password_hash"] as byte[],
                        passwordSalt = reader["password_salt"] as byte[],
                        iterations = reader.GetInt32("iterations"),
                        rulesVersion = reader.GetInt32("rules_version"),
                        isAdmin = reader.GetBoolean("is_admin"),
                        isInviter = reader.GetBoolean("is_inviter"),
                        banned = banned,
                        bannedUntil = banned ? ReadTime(reader, "banned_until") : null,
                        banReason = reader["ban_reason"] as string
                    };
                }
            });
        }

        public bool CreateAccount(NewAccount account, out long accountId)
        {
            accountId = Run(connection =>
            {
                using (MySqlTransaction transaction = connection.BeginTransaction())
                {
                    long id = InsertAccount(connection, transaction, account, null);
                    if (id != 0)
                    {
                        transaction.Commit();
                    }
                    return id;
                }
            });
            return accountId != 0;
        }

        /// <summary>The account with its character and wallet. 0 when the name is taken; then the transaction must not be committed.</summary>
        private static long InsertAccount(MySqlConnection connection, MySqlTransaction transaction, NewAccount account, long? invitedBy)
        {
            long id;
            try
            {
                using (MySqlCommand insert = Command(connection, transaction,
                    "INSERT INTO accounts (username, username_lower, email, password_hash, password_salt, iterations, created_at, rules_version, rules_accepted_at, "
                    + "invited_by_account_id) VALUES (@0, @1, @2, @3, @4, @5, UTC_TIMESTAMP(), @6, UTC_TIMESTAMP(), @7)",
                    account.username, account.username.ToLowerInvariant(), account.email, account.passwordHash, account.passwordSalt,
                    account.iterations, account.rulesVersion, invitedBy))
                {
                    insert.ExecuteNonQuery();
                    id = insert.LastInsertedId;
                }
            }
            catch (MySqlException e) when (e.Number == DuplicateKey)
            {
                return 0L;
            }
            Execute(connection, transaction, "INSERT INTO characters (account_id, display_name) VALUES (@0, @1)", id, account.username);
            // The money to start with comes with the finished character (starting_grants), not with the account.
            Execute(connection, transaction, "INSERT INTO wallets (account_id, cash_cents, bank_cents) VALUES (@0, @1, @2)",
                id, WalletAccounts.RegistrationCashCents, WalletAccounts.RegistrationBankCents);
            return id;
        }

        public void AcceptRules(long accountId, int rulesVersion)
        {
            Run(connection => Execute(connection, null, "UPDATE accounts SET rules_version = @1, rules_accepted_at = UTC_TIMESTAMP() WHERE id = @0", accountId, rulesVersion));
        }

        public void TouchLogin(long accountId)
        {
            Run(connection => Execute(connection, null, "UPDATE accounts SET last_login_at = UTC_TIMESTAMP() WHERE id = @0", accountId));
        }

        public StoredPlayer LoadPlayer(long accountId)
        {
            return Run(connection =>
            {
                StoredPlayer player;
                using (MySqlCommand command = Command(connection, null,
                    "SELECT c.display_name, c.health, c.pos_x, c.pos_y, c.pos_z, c.rotation, c.last_saved_at, w.cash_cents, w.bank_cents, "
                    + CharacterColumns + ", (g.account_id IS NOT NULL) AS start_given "
                    + "FROM characters c JOIN wallets w ON w.account_id = c.account_id "
                    + "LEFT JOIN starting_grants g ON g.account_id = c.account_id WHERE c.account_id = @0", accountId))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        throw new DataException("Account " + accountId + " has no character or wallet.");
                    }
                    player = new StoredPlayer
                    {
                        displayName = reader.GetString("display_name"),
                        cashCents = reader.GetInt64("cash_cents"),
                        bankCents = reader.GetInt64("bank_cents"),
                        health = reader.GetFloat("health"),
                        lastSavedAt = ReadTime(reader, "last_saved_at"),
                        position = new SavedPosition
                        {
                            exists = ReadTime(reader, "last_saved_at").HasValue,
                            x = reader.GetFloat("pos_x"), y = reader.GetFloat("pos_y"), z = reader.GetFloat("pos_z"), yaw = reader.GetFloat("rotation")
                        },
                        character = ReadCharacter(reader)
                    };
                    player.character.startingMoneyGiven = Convert.ToInt32(reader["start_given"]) != 0;
                }
                player.character.card = ReadNewestCard(connection, accountId);
                using (MySqlCommand mutes = Command(connection, null,
                    "SELECT muted_account_id, muted_name FROM voice_mutes WHERE account_id = @0 ORDER BY created_at", accountId))
                using (MySqlDataReader reader = mutes.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        player.voiceMutes.Add(new VoiceMuteRow { mutedAccountId = reader.GetInt64(0), name = reader.GetString(1) });
                    }
                }
                using (MySqlCommand until = Command(connection, null, "SELECT voice_muted_until FROM accounts WHERE id = @0", accountId))
                {
                    object value = until.ExecuteScalar();
                    player.voiceMutedUntil = value == null || value is DBNull ? (DateTime?)null : DateTime.SpecifyKind(Convert.ToDateTime(value), DateTimeKind.Utc);
                }
                return player;
            });
        }

        public List<SavedShop> LoadShops()
        {
            return Run(connection =>
            {
                Dictionary<string, SavedShop> shops = new Dictionary<string, SavedShop>();
                using (MySqlCommand command = Command(connection, null,
                    "SELECT s.shop_id, s.owner_account_id, s.funds_cents, s.box_item, s.box_count, s.box_unit_cost_cents, a.username "
                    + "FROM shops s LEFT JOIN accounts a ON a.id = s.owner_account_id"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        object owner = reader["owner_account_id"];
                        SavedShop shop = new SavedShop
                        {
                            shopId = reader.GetString("shop_id"),
                            ownerAccountId = owner is DBNull ? 0 : Convert.ToInt64(owner),
                            ownerName = reader["username"] as string ?? string.Empty,
                            fundsCents = reader.GetInt64("funds_cents"),
                            boxItem = reader.GetString("box_item"),
                            boxCount = reader.GetInt32("box_count"),
                            boxUnitCost = reader.GetInt32("box_unit_cost_cents")
                        };
                        shops.Add(shop.shopId, shop);
                    }
                }
                using (MySqlCommand command = Command(connection, null,
                    "SELECT shop_id, slot, item, stock, price_cents, unit_cost_cents FROM shop_slots ORDER BY shop_id, slot"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        SavedShop shop = shops[reader.GetString("shop_id")];
                        int slot = reader.GetInt32("slot");
                        if (shop.slots.Length <= slot)
                        {
                            Array.Resize(ref shop.slots, slot + 1);
                        }
                        shop.slots[slot] = new SavedSlot
                        {
                            item = reader.GetString("item"), stock = reader.GetInt32("stock"), price = reader.GetInt32("price_cents"), unitCost = reader.GetInt32("unit_cost_cents")
                        };
                    }
                }
                return new List<SavedShop>(shops.Values);
            });
        }

        public SavedWorld LoadWorld()
        {
            return Run(connection =>
            {
                using (MySqlCommand command = Command(connection, null,
                    "SELECT time_of_day, clock_offset_hours, day_count, raining, wetness, last_saved_at, storm, clock_frozen FROM world_state WHERE id = 1"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return default;
                    }
                    return new SavedWorld
                    {
                        exists = true, timeOfDay = reader.GetFloat("time_of_day"), clockOffsetHours = reader.GetFloat("clock_offset_hours"),
                        dayCount = reader.GetInt32("day_count"), raining = reader.GetBoolean("raining"), wetness = reader.GetFloat("wetness"),
                        savedAtUtc = reader.GetDateTime("last_saved_at"), storm = reader.GetBoolean("storm"), clockFrozen = reader.GetBoolean("clock_frozen")
                    };
                }
            });
        }

        public SavedTown LoadTown()
        {
            return Run(connection =>
            {
                using (MySqlCommand command = Command(connection, null, "SELECT people_percent, traffic_percent, police_percent, paused FROM town_settings WHERE id = 1"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return default;
                    }
                    return new SavedTown
                    {
                        people = reader.IsDBNull(0) ? (int?)null : reader.GetInt32(0), traffic = reader.IsDBNull(1) ? (int?)null : reader.GetInt32(1),
                        police = reader.IsDBNull(2) ? (int?)null : reader.GetInt32(2), paused = reader.IsDBNull(3) ? (bool?)null : reader.GetBoolean(3)
                    };
                }
            });
        }
    }
}
