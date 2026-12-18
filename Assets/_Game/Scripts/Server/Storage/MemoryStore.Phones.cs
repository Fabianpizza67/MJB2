using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Phones;

namespace CityGame.Server
{
    /// <summary>Phones and the bank history in memory (-nodb and the self-tests), with the same rules as the database.</summary>
    public sealed partial class MemoryStore
    {
        private sealed class PhoneData
        {
            public PhoneRecord record;
            public readonly Dictionary<long, PhoneContact> contacts = new Dictionary<long, PhoneContact>();
            public readonly Dictionary<string, bool> apps = new Dictionary<string, bool>();
            public readonly Dictionary<long, PhoneNote> notes = new Dictionary<long, PhoneNote>();
            public readonly HashSet<string> blocks = new HashSet<string>();
            public readonly List<BankTransaction> bank = new List<BankTransaction>();
        }

        private readonly Dictionary<long, PhoneData> phones = new Dictionary<long, PhoneData>();
        private readonly Dictionary<long, PhoneConversation> conversations = new Dictionary<long, PhoneConversation>();
        private readonly SortedDictionary<long, PhoneCall> calls = new SortedDictionary<long, PhoneCall>();
        private readonly SortedDictionary<long, PhoneReport> reports = new SortedDictionary<long, PhoneReport>();
        private long lastPhoneId;

        private PhoneData PhoneOf(long accountId)
        {
            if (!phones.TryGetValue(accountId, out PhoneData data))
            {
                if (!byId.ContainsKey(accountId))
                {
                    throw new InvalidOperationException("A phone for an account that does not exist.");
                }
                data = new PhoneData();
                phones.Add(accountId, data);
            }
            return data;
        }

        public PhoneDirectory LoadPhoneDirectory()
        {
            Ping();
            lock (gate)
            {
                PhoneDirectory all = new PhoneDirectory { lastId = lastPhoneId };
                foreach (KeyValuePair<long, PhoneData> pair in phones)
                {
                    if (pair.Value.record != null)
                    {
                        PhoneRecord record = pair.Value.record.Copy();
                        record.owner = byId[pair.Key].record.username;
                        all.phones.Add(record);
                    }
                    foreach (string number in pair.Value.blocks)
                    {
                        all.blocks.Add(new KeyValuePair<long, string>(pair.Key, number));
                    }
                }
                foreach (PhoneReport report in reports.Values)
                {
                    if (!report.cleared)
                    {
                        all.reports.Add(report.Copy());
                    }
                }
                return all;
            }
        }

        public StoredPhone LoadPhone(long accountId)
        {
            Ping();
            lock (gate)
            {
                PhoneData data = PhoneOf(accountId);
                StoredPhone phone = new StoredPhone();
                foreach (PhoneContact c in data.contacts.Values)
                {
                    phone.contacts.Add(new PhoneContact { id = c.id, accountId = accountId, number = c.number, name = c.name });
                }
                phone.contacts.Sort((a, b) => a.id.CompareTo(b.id));
                foreach (KeyValuePair<string, bool> app in data.apps)
                {
                    phone.apps.Add(app.Key, app.Value);
                }
                foreach (PhoneNote n in data.notes.Values)
                {
                    phone.notes.Add(new PhoneNote { id = n.id, accountId = accountId, text = n.text, changedAtUtc = n.changedAtUtc });
                }
                phone.notes.Sort((a, b) => a.id.CompareTo(b.id));
                foreach (PhoneCall call in calls.Values)
                {
                    if (call.callerId == accountId || (call.calleeId == accountId && call.outcome != CallOutcome.Unreachable))
                    {
                        phone.calls.Add(call);
                    }
                }
                phone.calls.Reverse();
                Trim(phone.calls, StoredPhone.KeepCalls);
                phone.bank.AddRange(data.bank);
                phone.bank.Reverse();
                Trim(phone.bank, StoredPhone.KeepTransactions);
                foreach (PhoneConversation conversation in conversations.Values)
                {
                    if (conversation.Member(accountId) != null)
                    {
                        phone.conversations.Add(conversation.Copy());
                    }
                }
                phone.conversations.Sort((a, b) => a.id.CompareTo(b.id));
                return phone;
            }
        }

        private static void Trim<T>(List<T> list, int count)
        {
            if (list.Count > count)
            {
                list.RemoveRange(count, list.Count - count);
            }
        }

        private void WriteBankHistory(MoneyJob money)
        {
            if (money.fromKind == MoneyKind.Bank && WalletAccounts.TryGetAccountId(money.from, out long from))
            {
                PhoneOf(from).bank.Add(new BankTransaction { atUtc = money.at, description = money.reason ?? string.Empty, amountCents = -money.amountCents });
            }
            if (money.toKind == MoneyKind.Bank && WalletAccounts.TryGetAccountId(money.to, out long to))
            {
                PhoneOf(to).bank.Add(new BankTransaction { atUtc = money.at, description = money.reason ?? string.Empty, amountCents = money.amountCents });
            }
        }

        private void UndoBankHistory(MoneyJob money)
        {
            if (money.toKind == MoneyKind.Bank && WalletAccounts.TryGetAccountId(money.to, out long to))
            {
                RemoveLast(PhoneOf(to).bank);
            }
            if (money.fromKind == MoneyKind.Bank && WalletAccounts.TryGetAccountId(money.from, out long from))
            {
                RemoveLast(PhoneOf(from).bank);
            }
        }

        private static void RemoveLast(List<BankTransaction> rows)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        private void ApplyPhone(PhoneChange change)
        {
            switch (change)
            {
                case PhoneSaved saved:
                    foreach (KeyValuePair<long, PhoneData> other in phones)
                    {
                        if (other.Key != saved.phone.accountId && other.Value.record != null && other.Value.record.number == saved.phone.number)
                        {
                            throw new InvalidOperationException("The phone number is already used.");
                        }
                    }
                    PhoneOf(saved.phone.accountId).record = saved.phone.Copy();
                    break;
                case ContactSaved contact:
                    Put(PhoneOf(contact.contact.accountId).contacts, contact.contact.id, contact.contact, contact.delete);
                    break;
                case NoteSaved note:
                    Put(PhoneOf(note.note.accountId).notes, note.note.id, note.note, note.delete);
                    break;
                case ConversationSaved chat:
                    lastPhoneId = Math.Max(lastPhoneId, chat.conversation.id);
                    if (!conversations.ContainsKey(chat.conversation.id))
                    {
                        conversations.Add(chat.conversation.id, chat.conversation.Copy());
                    }
                    break;
                case MemberSaved member:
                    List<PhoneMember> members = conversations[member.conversationId].members;
                    members.RemoveAll(m => m.accountId == member.member.accountId);
                    if (!member.delete)
                    {
                        members.Add(member.member.Copy());
                    }
                    break;
                case MessageSaved message:
                    lastPhoneId = Math.Max(lastPhoneId, message.message.id);
                    List<PhoneMessage> messages = conversations[message.message.conversationId].messages;
                    int index = messages.FindIndex(m => m.id == message.message.id);
                    if (index >= 0)
                    {
                        messages[index].deleted = message.message.deleted;
                    }
                    else
                    {
                        messages.Add(message.message.Copy());
                    }
                    break;
                case BlockSaved block when block.delete:
                    PhoneOf(block.accountId).blocks.Remove(block.number);
                    break;
                case BlockSaved block:
                    PhoneOf(block.accountId).blocks.Add(block.number);
                    break;
                case CallSaved call:
                    lastPhoneId = Math.Max(lastPhoneId, call.call.id);
                    calls[call.call.id] = call.call;
                    break;
                case AppSaved app:
                    PhoneOf(app.accountId).apps[app.app] = app.installed;
                    break;
                case AppsReset reset:
                    PhoneOf(reset.accountId).apps.Clear();
                    break;
                case ReportSaved report:
                    lastPhoneId = Math.Max(lastPhoneId, report.report.id);
                    reports[report.report.id] = report.report.Copy();
                    break;
                default:
                    throw new InvalidOperationException("Unknown phone change " + change.GetType().Name + ".");
            }
        }

        private void Put<T>(Dictionary<long, T> rows, long id, T row, bool delete)
        {
            lastPhoneId = Math.Max(lastPhoneId, id);
            if (delete)
            {
                rows.Remove(id);
            }
            else
            {
                rows[id] = row;
            }
        }
    }
}
