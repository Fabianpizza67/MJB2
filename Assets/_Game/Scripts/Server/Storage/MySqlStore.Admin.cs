using System;
using System.Collections.Generic;
using MySqlConnector;

namespace CityGame.Server
{
    public sealed partial class MySqlStore
    {
        public void BanAccount(long accountId, DateTime? until, string reason, string createdBy)
        {
            Run(connection =>
            {
                using (MySqlTransaction transaction = connection.BeginTransaction())
                {
                    Execute(connection, transaction, "UPDATE bans SET lifted_at = UTC_TIMESTAMP() WHERE account_id = @0 AND lifted_at IS NULL", accountId);
                    Execute(connection, transaction, "UPDATE accounts SET banned_until = @1, ban_reason = @2 WHERE id = @0", accountId, until, Cut(reason, 200));
                    Execute(connection, transaction, "INSERT INTO bans (account_id, reason, created_by, created_at, expires_at) VALUES (@0, @1, @2, UTC_TIMESTAMP(), @3)",
                        accountId, Cut(reason, 200), Cut(createdBy, 32), until);
                    transaction.Commit();
                    return 0;
                }
            });
        }

        public bool LiftAccountBan(long accountId)
        {
            return Run(connection =>
            {
                using (MySqlTransaction transaction = connection.BeginTransaction())
                {
                    int lifted = Execute(connection, transaction,
                        "UPDATE accounts SET banned_until = NULL, ban_reason = NULL WHERE id = @0 AND ban_reason IS NOT NULL", accountId);
                    Execute(connection, transaction, "UPDATE bans SET lifted_at = UTC_TIMESTAMP() WHERE account_id = @0 AND lifted_at IS NULL", accountId);
                    transaction.Commit();
                    return lifted > 0;
                }
            });
        }

        public void BanIp(string ip, DateTime? until, string reason, string createdBy)
        {
            Run(connection =>
            {
                using (MySqlTransaction transaction = connection.BeginTransaction())
                {
                    Execute(connection, transaction, "UPDATE bans SET lifted_at = UTC_TIMESTAMP() WHERE ip = @0 AND lifted_at IS NULL", ip);
                    Execute(connection, transaction, "INSERT INTO bans (ip, reason, created_by, created_at, expires_at) VALUES (@0, @1, @2, UTC_TIMESTAMP(), @3)",
                        ip, Cut(reason, 200), Cut(createdBy, 32), until);
                    transaction.Commit();
                    return 0;
                }
            });
        }

        public bool LiftIpBan(string ip)
        {
            return Run(connection => Execute(connection, null,
                "UPDATE bans SET lifted_at = UTC_TIMESTAMP() WHERE ip = @0 AND lifted_at IS NULL AND (expires_at IS NULL OR expires_at > UTC_TIMESTAMP())", ip)) > 0;
        }

        public List<IpBan> LoadIpBans()
        {
            return Run(connection =>
            {
                List<IpBan> bans = new List<IpBan>();
                using (MySqlCommand command = Command(connection, null,
                    "SELECT ip, reason, expires_at FROM bans WHERE ip IS NOT NULL AND lifted_at IS NULL AND (expires_at IS NULL OR expires_at > UTC_TIMESTAMP())"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        bans.Add(new IpBan { ip = reader.GetString("ip"), reason = reader.GetString("reason"), until = ReadTime(reader, "expires_at") });
                    }
                }
                return bans;
            });
        }

        public void SetAdmin(long accountId, bool isAdmin)
        {
            Run(connection => Execute(connection, null, "UPDATE accounts SET is_admin = @1 WHERE id = @0", accountId, isAdmin));
        }

        public List<string> RecentLog(LogKind kind, int count)
        {
            string sql = kind == LogKind.Login ? "SELECT at, account_name, ip, result FROM login_log ORDER BY id DESC LIMIT @0"
                : kind == LogKind.Money ? "SELECT at, from_account, from_kind, to_account, to_kind, amount_cents, reason FROM money_log ORDER BY id DESC LIMIT @0"
                : "SELECT at, admin_name, action FROM admin_log ORDER BY id DESC LIMIT @0";
            return Run(connection =>
            {
                List<string> lines = new List<string>();
                using (MySqlCommand command = Command(connection, null, sql, count))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        lines.Add(Format(kind, reader));
                    }
                }
                return lines;
            });
        }

        private static string Format(LogKind kind, MySqlDataReader reader)
        {
            DateTime at = reader.GetDateTime(0);
            switch (kind)
            {
                case LogKind.Login:
                    return LogLines.Login(at, reader.GetString(1), reader.GetString(2), reader.GetString(3));
                case LogKind.Money:
                    return LogLines.Money(at, reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetInt64(5), reader.GetString(6));
                default:
                    return LogLines.Admin(at, reader.GetString(1), reader.GetString(2));
            }
        }

        public int PurgeLogs(int loginDays, int moneyDays, int adminDays)
        {
            return Run(connection => Execute(connection, null, "DELETE FROM login_log WHERE at < UTC_TIMESTAMP() - INTERVAL @0 DAY", loginDays)
                + Execute(connection, null, "DELETE FROM money_log WHERE at < UTC_TIMESTAMP() - INTERVAL @0 DAY", moneyDays)
                + Execute(connection, null, "DELETE FROM admin_log WHERE at < UTC_TIMESTAMP() - INTERVAL @0 DAY", adminDays)
                // Addresses of bans that are over are not kept longer than the login log.
                + Execute(connection, null, "DELETE FROM bans WHERE ip IS NOT NULL AND COALESCE(lifted_at, expires_at) < UTC_TIMESTAMP() - INTERVAL @0 DAY", loginDays));
        }
    }
}
