using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CityGame.Phones
{
    /// <summary>Blocking numbers and reporting chats. Enough different reporters switch a player's texting off for a while.</summary>
    public sealed partial class PhoneService
    {
        private const int MaxBlocks = 500;

        private HashSet<string> BlocksOf(long key)
        {
            if (!blocks.TryGetValue(key, out HashSet<string> numbers))
            {
                numbers = new HashSet<string>(StringComparer.Ordinal);
                blocks.Add(key, numbers);
            }
            return numbers;
        }

        /// <summary>True when the owner blocked the number.</summary>
        public bool IsBlocked(long owner, string number)
        {
            return blocks.TryGetValue(owner, out HashSet<string> numbers) && numbers.Contains(number);
        }

        private PhoneResultView Block(PhoneEntry entry, PhoneRequest request, bool block)
        {
            string number = PhoneNumbers.Parse(request.number);
            if (number == null || number == entry.record.number)
            {
                return No("That number cannot be blocked.");
            }
            HashSet<string> mine = BlocksOf(entry.key);
            if (block && mine.Count >= MaxBlocks)
            {
                return No("Your block list is full.");
            }
            if (block ? mine.Add(number) : mine.Remove(number))
            {
                Store(new BlockSaved { accountId = entry.key, number = number, delete = !block });
                if (block && entry.call != null && InCall(entry.call, number))
                {
                    Leave(entry.call, entry, null);
                }
                SendBlocks(entry);
                SendChats(entry);
            }
            return Yes(block ? number + " is blocked." : number + " is no longer blocked.");
        }

        private static bool InCall(CallSession call, string number)
        {
            for (int i = 0; i < call.members.Count; i++)
            {
                if (call.members[i].entry.record.number == number)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The player menu: blocks the number of another player (voice is muted by the voice service). Returns text, or empty.</summary>
        public string BlockPlayer(ulong clientId, long targetAccount)
        {
            PhoneEntry entry = Find(clientId);
            PhoneRecord record = RecordOf(targetAccount);
            if (entry == null || record == null || record.number == entry.record.number)
            {
                return string.Empty;
            }
            HashSet<string> mine = BlocksOf(entry.key);
            if (mine.Count >= MaxBlocks)
            {
                return "Your block list is full.";
            }
            if (mine.Add(record.number))
            {
                Store(new BlockSaved { accountId = entry.key, number = record.number, delete = false });
                if (entry.call != null && InCall(entry.call, record.number))
                {
                    Leave(entry.call, entry, null);
                }
                SendBlocks(entry);
                SendChats(entry);
            }
            return "blocked";
        }

        /// <summary>A report from the voice menu: the moderators see it with the other reports. It never switches texting off by itself.</summary>
        public void ReportVoice(long reporterAccount, long reportedAccount, string context)
        {
            DateTime now = UtcNow();
            for (int i = 0; i < reports.Count; i++)
            {
                if (reports[i].reporterId == reporterAccount && reports[i].reportedId == reportedAccount && reports[i].conversationId == 0 && (now - reports[i].atUtc).TotalMinutes < 10d)
                {
                    return;
                }
            }
            PhoneReport report = new PhoneReport { id = NextId(), reporterId = reporterAccount, reportedId = reportedAccount, conversationId = 0, atUtc = now, context = context };
            reports.Add(report);
            Store(new ReportSaved { report = report.Copy() });
            Log("Voice report " + report.id + ": " + Who(reporterAccount) + " reported " + Who(reportedAccount) + ".");
            ReportMade?.Invoke();
        }

        /// <summary>Reports the other person of a chat, or in a group the sender of the chosen message.</summary>
        private PhoneResultView Report(PhoneEntry entry, PhoneRequest request)
        {
            PhoneConversation chat = ChatOf(entry, request.id);
            if (chat == null)
            {
                return No("This chat is gone.");
            }
            PhoneMember me = chat.Member(entry.key);
            long reported = chat.isGroup ? 0 : OtherOf(chat, entry.key);
            for (int i = 0; chat.isGroup && i < chat.messages.Count; i++)
            {
                if (chat.messages[i].id == request.id2 && chat.messages[i].id > me.joinedAfter)
                {
                    reported = chat.messages[i].senderId;
                }
            }
            if (reported == 0 || reported == entry.key)
            {
                return No("Choose a message of the person you want to report.");
            }
            DateTime now = UtcNow();
            DateTime since = now.AddHours(-Config.report_window_hours);
            for (int i = 0; i < reports.Count; i++)
            {
                if (reports[i].reporterId == entry.key && reports[i].reportedId == reported && reports[i].atUtc > since)
                {
                    return Yes("You already reported this person. A moderator will look at it.");
                }
            }
            PhoneReport report = new PhoneReport
            {
                id = NextId(), reporterId = entry.key, reportedId = reported, conversationId = chat.id, atUtc = now, context = Context(chat, me.joinedAfter)
            };
            reports.Add(report);
            Store(new ReportSaved { report = report.Copy() });
            Log("Report " + report.id + ": " + Who(entry.key) + " reported " + Who(reported) + ".");
            ReportMade?.Invoke();
            CheckReports(reported, now, since);
            return Yes("Thank you. A moderator will look at this chat.");
        }

        private string Context(PhoneConversation chat, long after)
        {
            StringBuilder text = new StringBuilder();
            for (int i = Math.Max(0, chat.messages.Count - Config.report_context_messages); i < chat.messages.Count; i++)
            {
                PhoneMessage m = chat.messages[i];
                if (m.id <= after)
                {
                    continue;
                }
                text.Append(m.atUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append("  ").Append(Who(m.senderId)).Append(": ")
                    .Append(m.deleted ? "[deleted] " : string.Empty).Append(m.text.Replace('\n', ' ')).Append('\n');
            }
            return text.ToString();
        }

        /// <summary>Enough different reporters in the time window: no texting for a while. Those reports do not count again.</summary>
        private void CheckReports(long reported, DateTime now, DateTime since)
        {
            HashSet<long> reporters = new HashSet<long>();
            for (int i = 0; i < reports.Count; i++)
            {
                if (Counts(reports[i], reported, since))
                {
                    reporters.Add(reports[i].reporterId);
                }
            }
            PhoneRecord record = RecordOf(reported);
            if (reporters.Count < Config.report_threshold || record == null)
            {
                return;
            }
            for (int i = 0; i < reports.Count; i++)
            {
                if (Counts(reports[i], reported, since))
                {
                    reports[i].used = true;
                    Store(new ReportSaved { report = reports[i].Copy() });
                }
            }
            record.textingOffUntil = now.AddMinutes(Config.texting_off_minutes);
            SaveRecord(record);
            Log("Texting of " + Who(reported) + " is switched off for " + Config.texting_off_minutes.ToString("0", CultureInfo.InvariantCulture)
                + " min after reports by " + reporters.Count + " players.");
            PhoneEntry entry = Online(reported);
            if (entry != null)
            {
                Tell(entry, PhoneOp.SendText, false, "Several players reported your chats. Texting is switched off for "
                    + Config.texting_off_minutes.ToString("0", CultureInfo.InvariantCulture) + " min.");
            }
        }

        private static bool Counts(PhoneReport report, long reported, DateTime since)
        {
            return report.reportedId == reported && !report.used && !report.cleared && report.atUtc > since;
        }

        /// <summary>Account name and number, only for logs and moderators.</summary>
        private string Who(long key)
        {
            PhoneRecord record = RecordOf(key);
            return record == null ? "someone" : (record.owner.Length > 0 ? record.owner : "player") + " (" + record.number + ")";
        }
    }
}
