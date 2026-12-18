using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Phones;
using MySqlConnector;

namespace CityGame.Server
{
    /// <summary>Phones: the directory of all numbers, one player's phone at login, every phone change and the bank history.</summary>
    public sealed partial class MySqlStore
    {
        public PhoneDirectory LoadPhoneDirectory()
        {
            return Run(connection =>
            {
                PhoneDirectory all = new PhoneDirectory();
                using (MySqlCommand command = Command(connection, null,
                    "SELECT p.account_id, p.number, p.locked, p.silent, p.pin_hash, p.pin_salt, p.pin_iterations, p.texting_off_until, a.username "
                    + "FROM phones p JOIN accounts a ON a.id = p.account_id"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        all.phones.Add(new PhoneRecord
                        {
                            accountId = reader.GetInt64("account_id"), number = reader.GetString("number"), locked = reader.GetBoolean("locked"),
                            silent = reader.GetBoolean("silent"), pinHash = reader["pin_hash"] as byte[], pinSalt = reader["pin_salt"] as byte[],
                            pinIterations = reader.GetInt32("pin_iterations"), textingOffUntil = ReadTime(reader, "texting_off_until"),
                            owner = reader.GetString("username")
                        });
                    }
                }
                using (MySqlCommand command = Command(connection, null, "SELECT account_id, number FROM phone_blocks"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        all.blocks.Add(new KeyValuePair<long, string>(reader.GetInt64("account_id"), reader.GetString("number")));
                    }
                }
                using (MySqlCommand command = Command(connection, null,
                    "SELECT id, reporter_account_id, reported_account_id, conversation_id, reported_at, context, used FROM phone_reports WHERE cleared = 0 ORDER BY id"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        all.reports.Add(new PhoneReport
                        {
                            id = reader.GetInt64("id"), reporterId = reader.GetInt64("reporter_account_id"), reportedId = reader.GetInt64("reported_account_id"),
                            conversationId = reader.GetInt64("conversation_id"), atUtc = reader.GetDateTime("reported_at"), context = reader.GetString("context"),
                            used = reader.GetBoolean("used")
                        });
                    }
                }
                using (MySqlCommand command = Command(connection, null,
                    "SELECT GREATEST((SELECT COALESCE(MAX(id), 0) FROM phone_contacts), (SELECT COALESCE(MAX(id), 0) FROM phone_conversations), "
                    + "(SELECT COALESCE(MAX(id), 0) FROM phone_messages), (SELECT COALESCE(MAX(id), 0) FROM phone_calls), "
                    + "(SELECT COALESCE(MAX(id), 0) FROM phone_notes), (SELECT COALESCE(MAX(id), 0) FROM phone_reports))"))
                {
                    all.lastId = Convert.ToInt64(command.ExecuteScalar());
                }
                return all;
            });
        }

        public StoredPhone LoadPhone(long accountId)
        {
            return Run(connection =>
            {
                StoredPhone phone = new StoredPhone();
                using (MySqlCommand command = Command(connection, null, "SELECT id, number, name FROM phone_contacts WHERE account_id = @0 ORDER BY id", accountId))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        phone.contacts.Add(new PhoneContact
                        {
                            id = reader.GetInt64("id"), accountId = accountId, number = reader.GetString("number"), name = reader.GetString("name")
                        });
                    }
                }
                using (MySqlCommand command = Command(connection, null, "SELECT app, installed FROM phone_apps WHERE account_id = @0", accountId))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        phone.apps[reader.GetString("app")] = reader.GetBoolean("installed");
                    }
                }
                using (MySqlCommand command = Command(connection, null, "SELECT id, body, changed_at FROM phone_notes WHERE account_id = @0 ORDER BY id", accountId))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        phone.notes.Add(new PhoneNote
                        {
                            id = reader.GetInt64("id"), accountId = accountId, text = reader.GetString("body"), changedAtUtc = reader.GetDateTime("changed_at")
                        });
                    }
                }
                ReadCalls(connection, accountId, phone);
                using (MySqlCommand command = Command(connection, null,
                    "SELECT at, description, amount_cents FROM bank_transactions WHERE account_id = @0 ORDER BY id DESC LIMIT " + StoredPhone.KeepTransactions, accountId))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        phone.bank.Add(new BankTransaction
                        {
                            atUtc = reader.GetDateTime("at"), description = reader.GetString("description"), amountCents = reader.GetInt64("amount_cents")
                        });
                    }
                }
                ReadConversations(connection, accountId, phone);
                return phone;
            });
        }

        private static void ReadCalls(MySqlConnection connection, long accountId, StoredPhone phone)
        {
            // Two indexed halves instead of one OR over both columns.
            using (MySqlCommand command = Command(connection, null,
                "(SELECT * FROM phone_calls WHERE caller_account_id = @0 ORDER BY id DESC LIMIT " + StoredPhone.KeepCalls + ") UNION "
                + "(SELECT * FROM phone_calls WHERE callee_account_id = @0 AND outcome <> " + (int)CallOutcome.Unreachable + " ORDER BY id DESC LIMIT "
                + StoredPhone.KeepCalls + ") ORDER BY id DESC LIMIT " + StoredPhone.KeepCalls, accountId))
            using (MySqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    phone.calls.Add(new PhoneCall
                    {
                        id = reader.GetInt64("id"), callerId = reader.GetInt64("caller_account_id"), calleeId = reader.GetInt64("callee_account_id"),
                        atUtc = reader.GetDateTime("started_at"), outcome = (CallOutcome)reader.GetByte("outcome"), seconds = reader.GetInt32("seconds")
                    });
                }
            }
        }

        private static void ReadConversations(MySqlConnection connection, long accountId, StoredPhone phone)
        {
            Dictionary<long, PhoneConversation> byId = new Dictionary<long, PhoneConversation>();
            using (MySqlCommand command = Command(connection, null,
                "SELECT c.id, c.is_group, c.title, c.created_at FROM phone_members m JOIN phone_conversations c ON c.id = m.conversation_id WHERE m.account_id = @0 ORDER BY c.id",
                accountId))
            using (MySqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    PhoneConversation conversation = new PhoneConversation
                    {
                        id = reader.GetInt64("id"), isGroup = reader.GetBoolean("is_group"), title = reader.GetString("title"), createdAtUtc = reader.GetDateTime("created_at")
                    };
                    byId.Add(conversation.id, conversation);
                    phone.conversations.Add(conversation);
                }
            }
            using (MySqlCommand command = Command(connection, null,
                "SELECT o.conversation_id, o.account_id, o.last_delivered, o.last_read, o.joined_after FROM phone_members m "
                + "JOIN phone_members o ON o.conversation_id = m.conversation_id WHERE m.account_id = @0 ORDER BY o.conversation_id, o.account_id", accountId))
            using (MySqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    byId[reader.GetInt64("conversation_id")].members.Add(new PhoneMember
                    {
                        accountId = reader.GetInt64("account_id"), lastDelivered = reader.GetInt64("last_delivered"), lastRead = reader.GetInt64("last_read"),
                        joinedAfter = reader.GetInt64("joined_after")
                    });
                }
            }
            for (int i = 0; i < phone.conversations.Count; i++)
            {
                PhoneConversation conversation = phone.conversations[i];
                using (MySqlCommand command = Command(connection, null,
                    "SELECT id, sender_account_id, sent_at, body, deleted FROM phone_messages WHERE conversation_id = @0 ORDER BY id DESC LIMIT "
                    + PhoneConversation.KeepMessages, conversation.id))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        conversation.messages.Add(new PhoneMessage
                        {
                            id = reader.GetInt64("id"), conversationId = conversation.id, senderId = reader.GetInt64("sender_account_id"),
                            atUtc = reader.GetDateTime("sent_at"), text = reader.GetString("body"), deleted = reader.GetBoolean("deleted")
                        });
                    }
                }
                conversation.messages.Reverse();
            }
        }

        /// <summary>The bank history rows of one money move (for each player whose bank balance changed).</summary>
        private static void WriteBankHistory(MySqlConnection connection, MySqlTransaction transaction, MoneyJob money)
        {
            if (money.fromKind == MoneyKind.Bank && WalletAccounts.TryGetAccountId(money.from, out long from))
            {
                WriteBankRow(connection, transaction, from, money, -money.amountCents);
            }
            if (money.toKind == MoneyKind.Bank && WalletAccounts.TryGetAccountId(money.to, out long to))
            {
                WriteBankRow(connection, transaction, to, money, money.amountCents);
            }
        }

        private static void WriteBankRow(MySqlConnection connection, MySqlTransaction transaction, long accountId, MoneyJob money, long cents)
        {
            Execute(connection, transaction, "INSERT INTO bank_transactions (account_id, at, description, amount_cents) VALUES (@0, @1, @2, @3)",
                accountId, money.at, Cut(money.reason, 100), cents);
        }

        private static void ApplyPhone(MySqlConnection connection, MySqlTransaction transaction, PhoneJob job)
        {
            switch (job.change)
            {
                case PhoneSaved saved:
                    SavePhone(connection, transaction, saved.phone, job.at);
                    break;
                case ContactSaved contact when contact.delete:
                    Execute(connection, transaction, "DELETE FROM phone_contacts WHERE id = @0 AND account_id = @1", contact.contact.id, contact.contact.accountId);
                    break;
                case ContactSaved contact:
                    Execute(connection, transaction, "INSERT INTO phone_contacts (id, account_id, number, name) VALUES (@0, @1, @2, @3) "
                        + "ON DUPLICATE KEY UPDATE number = @2, name = @3", contact.contact.id, contact.contact.accountId, contact.contact.number, Cut(contact.contact.name, 60));
                    break;
                case ConversationSaved chat:
                    Execute(connection, transaction, "INSERT IGNORE INTO phone_conversations (id, is_group, title, created_at) VALUES (@0, @1, @2, @3)",
                        chat.conversation.id, chat.conversation.isGroup, Cut(chat.conversation.title, 60), chat.conversation.createdAtUtc);
                    for (int i = 0; i < chat.conversation.members.Count; i++)
                    {
                        SaveMember(connection, transaction, chat.conversation.id, chat.conversation.members[i]);
                    }
                    break;
                case MemberSaved member when member.delete:
                    Execute(connection, transaction, "DELETE FROM phone_members WHERE conversation_id = @0 AND account_id = @1", member.conversationId, member.member.accountId);
                    break;
                case MemberSaved member:
                    SaveMember(connection, transaction, member.conversationId, member.member);
                    break;
                case MessageSaved message:
                    Execute(connection, transaction, "INSERT INTO phone_messages (id, conversation_id, sender_account_id, sent_at, body, deleted) VALUES (@0, @1, @2, @3, @4, @5) "
                        + "ON DUPLICATE KEY UPDATE deleted = @5", message.message.id, message.message.conversationId, message.message.senderId, message.message.atUtc,
                        Cut(message.message.text, 1000), message.message.deleted);
                    break;
                case BlockSaved block:
                    Execute(connection, transaction, block.delete ? "DELETE FROM phone_blocks WHERE account_id = @0 AND number = @1"
                        : "INSERT IGNORE INTO phone_blocks (account_id, number) VALUES (@0, @1)", block.accountId, block.number);
                    break;
                case CallSaved call:
                    Execute(connection, transaction, "INSERT INTO phone_calls (id, caller_account_id, callee_account_id, started_at, outcome, seconds) VALUES (@0, @1, @2, @3, @4, @5) "
                        + "ON DUPLICATE KEY UPDATE outcome = @4, seconds = @5", call.call.id, call.call.callerId, call.call.calleeId, call.call.atUtc, (int)call.call.outcome,
                        call.call.seconds);
                    break;
                case AppSaved app:
                    Execute(connection, transaction, "INSERT INTO phone_apps (account_id, app, installed) VALUES (@0, @1, @2) ON DUPLICATE KEY UPDATE installed = @2",
                        app.accountId, app.app, app.installed);
                    break;
                case AppsReset reset:
                    Execute(connection, transaction, "DELETE FROM phone_apps WHERE account_id = @0", reset.accountId);
                    break;
                case NoteSaved note when note.delete:
                    Execute(connection, transaction, "DELETE FROM phone_notes WHERE id = @0 AND account_id = @1", note.note.id, note.note.accountId);
                    break;
                case NoteSaved note:
                    Execute(connection, transaction, "INSERT INTO phone_notes (id, account_id, body, changed_at) VALUES (@0, @1, @2, @3) "
                        + "ON DUPLICATE KEY UPDATE body = @2, changed_at = @3", note.note.id, note.note.accountId, Cut(note.note.text, 4000), note.note.changedAtUtc);
                    break;
                case ReportSaved report:
                    Execute(connection, transaction, "INSERT INTO phone_reports (id, reporter_account_id, reported_account_id, conversation_id, reported_at, context, used, cleared) "
                        + "VALUES (@0, @1, @2, @3, @4, @5, @6, @7) ON DUPLICATE KEY UPDATE used = @6, cleared = @7", report.report.id, report.report.reporterId,
                        report.report.reportedId, report.report.conversationId, report.report.atUtc, report.report.context, report.report.used, report.report.cleared);
                    break;
                default:
                    throw new InvalidOperationException("Unknown phone change " + job.change.GetType().Name + ".");
            }
        }

        /// <summary>The number is only written for a new phone: it never changes.</summary>
        private static void SavePhone(MySqlConnection connection, MySqlTransaction transaction, PhoneRecord p, DateTime at)
        {
            int rows = Execute(connection, transaction,
                "UPDATE phones SET locked = @1, silent = @2, pin_hash = @3, pin_salt = @4, pin_iterations = @5, texting_off_until = @6 WHERE account_id = @0",
                p.accountId, p.locked, p.silent, p.pinHash, p.pinSalt, p.pinIterations, p.textingOffUntil);
            if (rows == 0)
            {
                Execute(connection, transaction, "INSERT INTO phones (account_id, number, locked, silent, pin_hash, pin_salt, pin_iterations, texting_off_until, created_at) "
                    + "VALUES (@0, @1, @2, @3, @4, @5, @6, @7, @8)", p.accountId, p.number, p.locked, p.silent, p.pinHash, p.pinSalt, p.pinIterations, p.textingOffUntil, at);
            }
        }

        private static void SaveMember(MySqlConnection connection, MySqlTransaction transaction, long conversationId, PhoneMember member)
        {
            Execute(connection, transaction, "INSERT INTO phone_members (conversation_id, account_id, last_delivered, last_read, joined_after) VALUES (@0, @1, @2, @3, @4) "
                + "ON DUPLICATE KEY UPDATE last_delivered = @2, last_read = @3, joined_after = @4", conversationId, member.accountId, member.lastDelivered, member.lastRead,
                member.joinedAfter);
        }
    }
}
