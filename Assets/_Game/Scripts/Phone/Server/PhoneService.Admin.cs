using System;
using System.Collections.Generic;
using System.Globalization;

namespace CityGame.Phones
{
    /// <summary>Admin and moderator tools: phone info, reset, lock, unlock and the reports. They also work for players who are offline.</summary>
    public sealed partial class PhoneService
    {
        private const int ReportsShown = 30;

        /// <summary>The phone of an account name, also offline.</summary>
        public PhoneRecord FindOwner(string username)
        {
            foreach (PhoneRecord record in phones.Values)
            {
                if (string.Equals(record.owner, username, StringComparison.OrdinalIgnoreCase))
                {
                    return record;
                }
            }
            return null;
        }

        public string Info(PhoneRecord record)
        {
            PhoneEntry entry = Online(record.accountId);
            DateTime now = UtcNow();
            int open = 0;
            for (int i = 0; i < reports.Count; i++)
            {
                open += reports[i].reportedId == record.accountId ? 1 : 0;
            }
            bool off = record.textingOffUntil.HasValue && record.textingOffUntil.Value > now;
            string text = "Phone of " + record.owner + ": " + record.number + (entry != null ? ", online" : ", offline") + (record.locked ? ", LOCKED" : string.Empty)
                + "\n  PIN " + (record.HasPin ? "set" : "not set") + ", silent " + (record.silent ? "on" : "off") + ", texting "
                + (off ? "switched off until " + record.textingOffUntil.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC" : "works")
                + ", open reports about this player " + open + ", blocks " + BlocksOf(record.accountId).Count + " number(s)";
            if (entry != null)
            {
                text += "\n  contacts " + entry.data.contacts.Count + ", chats " + entry.data.conversations.Count + ", notes " + entry.data.notes.Count
                    + ", calls " + entry.data.calls.Count + (entry.call != null ? ", in a call now" : string.Empty);
            }
            return text;
        }

        /// <summary>Removes the PIN, the lock, silent mode, a texting pause and the app choices. Chats, contacts and notes stay.</summary>
        public void Reset(PhoneRecord record)
        {
            record.locked = false;
            record.silent = false;
            record.textingOffUntil = null;
            StorePin(record, null);
            Store(new AppsReset { accountId = record.accountId });
            PhoneEntry entry = Online(record.accountId);
            if (entry != null)
            {
                entry.data.apps.Clear();
                entry.unlocked = true;
                entry.wrongPins = 0;
                entry.pinWaitUntil = default;
                DeliverAll(entry);
                Open(entry);
            }
        }

        public void SetLocked(PhoneRecord record, bool locked)
        {
            record.locked = locked;
            SaveRecord(record);
            PhoneEntry entry = Online(record.accountId);
            if (entry == null)
            {
                return;
            }
            if (locked && entry.call != null)
            {
                Leave(entry.call, entry, null);
            }
            if (!locked)
            {
                DeliverAll(entry);
            }
            Open(entry);
        }

        /// <summary>A copy of the open reports, oldest first.</summary>
        public List<PhoneReport> OpenReports()
        {
            return new List<PhoneReport>(reports);
        }

        /// <summary>The username (or "someone") and phone number of an account.</summary>
        public string NameFor(long accountId)
        {
            return Who(accountId);
        }

        /// <summary>The open reports, newest first.</summary>
        public string ListReports()
        {
            if (reports.Count == 0)
            {
                return "There are no open reports.";
            }
            List<string> lines = new List<string> { reports.Count + " open report(s), newest first. Use: report <id>, clearreport <id|all>" };
            for (int i = reports.Count - 1; i >= 0 && lines.Count <= ReportsShown; i--)
            {
                lines.Add("  " + Line(reports[i]));
            }
            return string.Join("\n", lines);
        }

        public string ShowReport(long id)
        {
            PhoneReport report = reports.Find(r => r.id == id);
            return report == null ? "There is no open report " + id + "." : Line(report) + "\n" + report.context.TrimEnd('\n');
        }

        private string Line(PhoneReport r)
        {
            return r.id + "  " + r.atUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC  " + Who(r.reporterId) + " reported " + Who(r.reportedId)
                + (r.used ? "  (led to a texting pause)" : string.Empty);
        }

        /// <summary>Marks one report (or all, id 0) as dealt with. Returns how many.</summary>
        public int ClearReports(long id)
        {
            int cleared = 0;
            for (int i = reports.Count - 1; i >= 0; i--)
            {
                if (id == 0 || reports[i].id == id)
                {
                    reports[i].cleared = true;
                    Store(new ReportSaved { report = reports[i].Copy() });
                    reports.RemoveAt(i);
                    cleared++;
                }
            }
            return cleared;
        }
    }
}
