using System;
using System.Collections.Generic;
using MySqlConnector;

namespace CityGame.Server
{
    /// <summary>Invite codes, and who invited whom.</summary>
    public sealed partial class MySqlStore
    {
        /// <summary>Codes that still work. The table needs the name i.</summary>
        private const string ActiveInvite = "i.cancelled = 0 AND i.uses < i.max_uses AND (i.expires_at IS NULL OR i.expires_at > UTC_TIMESTAMP())";

        public RegisterResult RegisterAccount(NewAccount account, string code, out long accountId, out string invitedBy)
        {
            long newId = 0;
            string maker = string.Empty;
            RegisterResult result = Run(connection =>
            {
                using (MySqlTransaction transaction = connection.BeginTransaction())
                {
                    // Takes the use first. This locks the row, so a second person waits here and then sees the new count.
                    if (Execute(connection, transaction, "UPDATE invites i SET i.uses = i.uses + 1 WHERE i.code = @0 AND " + ActiveInvite, code) != 1)
                    {
                        return RegisterResult.BadInvite;
                    }
                    long inviteId;
                    long? makerId;
                    using (MySqlCommand command = Command(connection, transaction,
                        "SELECT i.id, i.created_by_account_id, a.username FROM invites i LEFT JOIN accounts a ON a.id = i.created_by_account_id WHERE i.code = @0", code))
                    using (MySqlDataReader reader = command.ExecuteReader())
                    {
                        reader.Read();
                        inviteId = Convert.ToInt64(reader["id"]);
                        makerId = reader["created_by_account_id"] is DBNull ? (long?)null : Convert.ToInt64(reader["created_by_account_id"]);
                        maker = reader["username"] as string ?? string.Empty;
                    }
                    newId = InsertAccount(connection, transaction, account, makerId);
                    if (newId == 0)
                    {
                        // Leaving without a commit gives the use back.
                        return RegisterResult.NameTaken;
                    }
                    Execute(connection, transaction, "INSERT INTO invite_uses (account_id, invite_id, used_at) VALUES (@0, @1, UTC_TIMESTAMP())", newId, inviteId);
                    transaction.Commit();
                    return RegisterResult.Ok;
                }
            });
            accountId = newId;
            invitedBy = maker;
            return result;
        }

        public bool IsInviteUsable(string code)
        {
            return Run(connection =>
            {
                using (MySqlCommand command = Command(connection, null, "SELECT COUNT(*) FROM invites i WHERE i.code = @0 AND " + ActiveInvite, code))
                {
                    return Convert.ToInt64(command.ExecuteScalar()) > 0;
                }
            });
        }

        public bool CreateInvite(InviteRecord invite, int maxActive)
        {
            return Run(connection =>
            {
                using (MySqlTransaction transaction = connection.BeginTransaction())
                {
                    if (maxActive >= 0)
                    {
                        // The lock on the maker's own row: requests sent at the same time are counted one after the other.
                        using (MySqlCommand maker = Command(connection, transaction, "SELECT id FROM accounts WHERE id = @0 FOR UPDATE", invite.createdById))
                        {
                            maker.ExecuteScalar();
                        }
                        using (MySqlCommand count = Command(connection, transaction,
                            "SELECT COUNT(*) FROM invites i WHERE i.created_by_account_id = @0 AND " + ActiveInvite + " LOCK IN SHARE MODE", invite.createdById))
                        {
                            if (Convert.ToInt64(count.ExecuteScalar()) >= maxActive)
                            {
                                return false;
                            }
                        }
                    }
                    Execute(connection, transaction,
                        "INSERT INTO invites (code, created_by_account_id, created_at, expires_at, max_uses, note) VALUES (@0, @1, @2, @3, @4, @5)",
                        invite.code, invite.createdById == 0 ? (long?)null : invite.createdById, invite.createdAt, invite.expiresAt, invite.maxUses, Cut(invite.note, 100));
                    transaction.Commit();
                    return true;
                }
            });
        }

        public List<InviteRecord> LoadInvites(long? onlyBy, bool onlyActive, int count)
        {
            string sql = "SELECT i.id, i.code, i.created_by_account_id, i.created_at, i.expires_at, i.max_uses, i.uses, i.cancelled, i.note, a.username "
                + "FROM invites i LEFT JOIN accounts a ON a.id = i.created_by_account_id WHERE (@0 IS NULL OR i.created_by_account_id = @0)"
                + (onlyActive ? " AND " + ActiveInvite : string.Empty) + " ORDER BY i.id DESC LIMIT @1";
            return Run(connection =>
            {
                List<InviteRecord> invites = new List<InviteRecord>();
                using (MySqlCommand command = Command(connection, null, sql, onlyBy, count))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        object maker = reader["created_by_account_id"];
                        invites.Add(new InviteRecord
                        {
                            id = Convert.ToInt64(reader["id"]), code = reader.GetString("code"), createdById = maker is DBNull ? 0 : Convert.ToInt64(maker),
                            createdByName = reader["username"] as string ?? string.Empty, createdAt = reader.GetDateTime("created_at"),
                            expiresAt = ReadTime(reader, "expires_at"), maxUses = reader.GetInt32("max_uses"), uses = reader.GetInt32("uses"),
                            cancelled = reader.GetBoolean("cancelled"), note = reader.GetString("note")
                        });
                    }
                }
                return invites;
            });
        }

        public bool CancelInvite(string code, long? onlyBy)
        {
            return Run(connection => Execute(connection, null,
                "UPDATE invites SET cancelled = 1 WHERE code = @0 AND cancelled = 0 AND (@1 IS NULL OR created_by_account_id = @1)", code, onlyBy)) > 0;
        }

        public void SetInviter(long accountId, bool isInviter)
        {
            Run(connection => Execute(connection, null, "UPDATE accounts SET is_inviter = @1 WHERE id = @0", accountId, isInviter));
        }

        public List<string> LoadInviters()
        {
            return Run(connection => Names(connection, "SELECT username FROM accounts WHERE is_inviter = 1 ORDER BY username"));
        }

        public InviteHistory LoadInviteHistory(long accountId)
        {
            return Run(connection =>
            {
                InviteHistory history = new InviteHistory();
                using (MySqlCommand command = Command(connection, null,
                    "SELECT a.username FROM invite_uses u JOIN invites i ON i.id = u.invite_id LEFT JOIN accounts a ON a.id = i.created_by_account_id "
                    + "WHERE u.account_id = @0", accountId))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    history.usedCode = reader.Read();
                    history.invitedBy = history.usedCode ? reader["username"] as string ?? string.Empty : string.Empty;
                }
                history.invited = Names(connection, "SELECT username FROM accounts WHERE invited_by_account_id = @0 ORDER BY id LIMIT 200", accountId);
                return history;
            });
        }

        private static List<string> Names(MySqlConnection connection, string sql, params object[] values)
        {
            List<string> names = new List<string>();
            using (MySqlCommand command = Command(connection, null, sql, values))
            using (MySqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    names.Add(reader.GetString(0));
                }
            }
            return names;
        }
    }
}
