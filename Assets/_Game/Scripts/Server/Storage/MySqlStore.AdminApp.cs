using System;
using System.Collections.Generic;
using MySqlConnector;

namespace CityGame.Server
{
    /// <summary>The paired device, council plans, and the overviews of the admin API.</summary>
    public sealed partial class MySqlStore
    {
        private const string DeviceColumns = "SELECT id, account_id, name, token_hash, push_token, paired_at, last_seen_at, revoked_at FROM admin_devices ";

        public AdminDevice LoadAdminDevice()
        {
            List<AdminDevice> found = ReadDevices(DeviceColumns + "WHERE revoked_at IS NULL ORDER BY id DESC LIMIT @0", 1);
            return found.Count > 0 ? found[0] : null;
        }

        public List<AdminDevice> LoadAdminDevices(int count)
        {
            return ReadDevices(DeviceColumns + "ORDER BY id DESC LIMIT @0", count);
        }

        private List<AdminDevice> ReadDevices(string sql, int count)
        {
            return Run(connection =>
            {
                List<AdminDevice> devices = new List<AdminDevice>();
                using (MySqlCommand command = Command(connection, null, sql, count))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        devices.Add(new AdminDevice
                        {
                            id = Convert.ToInt64(reader["id"]), accountId = Convert.ToInt64(reader["account_id"]), name = reader.GetString("name"),
                            tokenHash = (byte[])reader["token_hash"], pushToken = reader["push_token"] as string, pairedAt = reader.GetDateTime("paired_at"),
                            lastSeenAt = reader.GetDateTime("last_seen_at"), revokedAt = ReadTime(reader, "revoked_at")
                        });
                    }
                }
                return devices;
            });
        }

        public bool AddAdminDevice(AdminDevice device)
        {
            return Run(connection =>
            {
                using (MySqlTransaction transaction = connection.BeginTransaction())
                {
                    using (MySqlCommand count = Command(connection, transaction, "SELECT COUNT(*) FROM admin_devices WHERE revoked_at IS NULL FOR UPDATE"))
                    {
                        if (Convert.ToInt64(count.ExecuteScalar()) > 0)
                        {
                            return false;
                        }
                    }
                    using (MySqlCommand insert = Command(connection, transaction, "INSERT INTO admin_devices (account_id, name, token_hash, push_token, paired_at, last_seen_at) "
                        + "VALUES (@0, @1, @2, NULL, @3, @3)", device.accountId, Cut(device.name, 40), device.tokenHash, device.pairedAt))
                    {
                        insert.ExecuteNonQuery();
                        device.id = insert.LastInsertedId;
                    }
                    transaction.Commit();
                    return true;
                }
            });
        }

        public int RevokeAdminDevices()
        {
            return Run(connection => Execute(connection, null, "UPDATE admin_devices SET revoked_at = UTC_TIMESTAMP(), push_token = NULL WHERE revoked_at IS NULL"));
        }

        public void SetAdminDevicePush(long deviceId, string pushToken)
        {
            Run(connection => Execute(connection, null, "UPDATE admin_devices SET push_token = @1 WHERE id = @0 AND revoked_at IS NULL", deviceId, pushToken));
        }

        public void TouchAdminDevice(long deviceId)
        {
            Run(connection => Execute(connection, null, "UPDATE admin_devices SET last_seen_at = UTC_TIMESTAMP() WHERE id = @0", deviceId));
        }

        public long AddCouncilPlan(CouncilPlan plan)
        {
            return Run(connection =>
            {
                using (MySqlCommand insert = Command(connection, null, "INSERT INTO council_plans (title, description, plot, status, created_at) VALUES (@0, @1, @2, @3, UTC_TIMESTAMP())",
                    Cut(plan.title, 100), Cut(plan.description, 1000), Cut(plan.plot, 60), CouncilPlan.Waiting))
                {
                    insert.ExecuteNonQuery();
                    return insert.LastInsertedId;
                }
            });
        }

        public List<CouncilPlan> LoadCouncilPlans(int count)
        {
            return Run(connection =>
            {
                List<CouncilPlan> plans = new List<CouncilPlan>();
                using (MySqlCommand command = Command(connection, null, "SELECT id, title, description, plot, status, price_cents, created_at, decided_at, decided_by "
                    + "FROM council_plans ORDER BY (status = 'waiting') DESC, id DESC LIMIT @0", count))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        plans.Add(new CouncilPlan
                        {
                            id = Convert.ToInt64(reader["id"]), title = reader.GetString("title"), description = reader.GetString("description"), plot = reader.GetString("plot"),
                            status = reader.GetString("status"), priceCents = reader["price_cents"] is DBNull ? (long?)null : Convert.ToInt64(reader["price_cents"]),
                            createdAt = reader.GetDateTime("created_at"), decidedAt = ReadTime(reader, "decided_at"), decidedBy = reader["decided_by"] as string ?? string.Empty
                        });
                    }
                }
                return plans;
            });
        }

        public int CountWaitingPlans()
        {
            return Run(connection =>
            {
                using (MySqlCommand command = Command(connection, null, "SELECT COUNT(*) FROM council_plans WHERE status = 'waiting'"))
                {
                    return Convert.ToInt32(command.ExecuteScalar());
                }
            });
        }

        public bool DecideCouncilPlan(long id, bool approved, long? priceCents, string by)
        {
            return Run(connection => Execute(connection, null, "UPDATE council_plans SET status = @1, price_cents = @2, decided_at = UTC_TIMESTAMP(), decided_by = @3 "
                + "WHERE id = @0 AND status = 'waiting'", id, approved ? CouncilPlan.Approved : CouncilPlan.Rejected, approved ? priceCents : null, Cut(by, 32))) > 0;
        }

        public EconomyOverview LoadEconomy()
        {
            return Run(connection =>
            {
                EconomyOverview overview = new EconomyOverview();
                using (MySqlCommand command = Command(connection, null, "SELECT COALESCE(SUM(cash_cents), 0), COALESCE(SUM(bank_cents), 0) FROM wallets"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    reader.Read();
                    overview.cashCents = Convert.ToInt64(reader[0]);
                    overview.bankCents = Convert.ToInt64(reader[1]);
                }
                using (MySqlCommand command = Command(connection, null, "SELECT shop_id, funds_cents FROM shops"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        AdminMoneyRules.AddShop(overview, reader.GetString(0), reader.GetInt64(1));
                    }
                }
                overview.inCents = ReadGroups(connection, "from_account", overview.moneyIn);
                overview.outCents = ReadGroups(connection, "to_account", overview.moneyOut);
                using (MySqlCommand command = Command(connection, null, "SELECT m.at, m.from_account, m.to_account, m.amount_cents, m.reason, f.username AS from_name, t.username AS to_name "
                    + "FROM (SELECT id, at, from_account, to_account, amount_cents, reason FROM money_log WHERE at >= UTC_TIMESTAMP() - INTERVAL @0 DAY AND from_account <> to_account "
                    + "ORDER BY amount_cents DESC, id DESC LIMIT @1) m LEFT JOIN accounts f ON m.from_account = CONCAT('account:', f.id) "
                    + "LEFT JOIN accounts t ON m.to_account = CONCAT('account:', t.id) ORDER BY m.amount_cents DESC, m.id DESC", EconomyOverview.MoveDays, EconomyOverview.MovesShown))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        overview.biggest.Add(new MoneyMoveRow
                        {
                            at = reader.GetDateTime(0), from = reader["from_name"] as string ?? AdminMoneyRules.NameOf(reader.GetString(1)),
                            to = reader["to_name"] as string ?? AdminMoneyRules.NameOf(reader.GetString(2)), cents = reader.GetInt64(3), reason = reader.GetString(4)
                        });
                    }
                }
                return overview;
            });
        }

        /// <summary>Fills in the biggest groups of a day and returns the total. The column is one of our two own names, never outside text.</summary>
        private static long ReadGroups(MySqlConnection connection, string column, List<MoneyGroup> groups)
        {
            long total = 0;
            using (MySqlCommand command = Command(connection, null, "SELECT reason, SUM(amount_cents) AS cents, COUNT(*) AS moves FROM money_log WHERE " + column
                + " = 'external' AND at >= UTC_TIMESTAMP() - INTERVAL 1 DAY GROUP BY reason ORDER BY cents DESC"))
            using (MySqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    long cents = Convert.ToInt64(reader["cents"]);
                    total += cents;
                    if (groups.Count < EconomyOverview.GroupsShown)
                    {
                        groups.Add(new MoneyGroup { reason = reader.GetString("reason"), cents = cents, count = Convert.ToInt64(reader["moves"]) });
                    }
                }
            }
            return total;
        }

        public List<WarningRow> LoadWarnings(int count)
        {
            return Run(connection =>
            {
                List<WarningRow> rows = new List<WarningRow>();
                using (MySqlCommand command = Command(connection, null, "SELECT id, at, action FROM admin_log WHERE admin_name = @0 ORDER BY id DESC LIMIT @1", WarningRow.LogName, count))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        rows.Add(new WarningRow { id = Convert.ToInt64(reader["id"]), at = reader.GetDateTime("at"), text = reader.GetString("action") });
                    }
                }
                return rows;
            });
        }
    }
}
