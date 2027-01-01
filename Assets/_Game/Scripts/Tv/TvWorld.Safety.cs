using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Life;
using CityGame.Phones;

namespace CityGame.Tv
{
    public enum TvAbout : byte
    {
        Channel = 0,
        Recording = 1,
        Video = 2
    }

    public sealed class TvReport
    {
        public long id;
        public DateTime at;
        public long reporter;
        public TvAbout kind;
        public long about;
        public long owner;
        public string reason;

        /// <summary>What was on at that moment.</summary>
        public string seen;
    }

    /// <summary>Reports, who may not broadcast, and what an admin can do: stop a channel at once, delete a recording, and forbid somebody to broadcast.</summary>
    public sealed partial class TvWorld
    {
        public const int LongestReason = 120;
        private const int MostReports = 500;

        private sealed class Person
        {
            public long id;
            public DateTime? bannedUntil;
            public string day = string.Empty;
            public int reports;
        }

        private readonly Dictionary<long, Person> people = new Dictionary<long, Person>();
        private readonly List<TvReport> reports = new List<TvReport>();
        private long nextReport = 1;

        private void LoadPeople(LifeData data)
        {
            foreach (LifeRow r in data.Rows(TvTables.People))
            {
                people[r.Long(0)] = new Person { id = r.Long(0), bannedUntil = r.Time(1), day = r.Text(2), reports = r.Int(3) };
            }
            foreach (LifeRow r in data.Rows(TvTables.Reports))
            {
                nextReport = Math.Max(nextReport, r.Long(0) + 1);
                if (r.Bool(8))
                {
                    reports.Add(new TvReport { id = r.Long(0), at = r.Time(1) ?? life.Now(), reporter = r.Long(2), kind = (TvAbout)r.Int(3), about = r.Long(4), owner = r.Long(5), reason = r.Text(6), seen = r.Text(7) });
                }
            }
            reports.Sort((a, b) => a.id.CompareTo(b.id));
        }

        private Person PersonOf(long id)
        {
            if (!people.TryGetValue(id, out Person p))
            {
                people.Add(id, p = new Person { id = id });
            }
            return p;
        }

        private static void Write(LifeChange change, Person p)
        {
            change.Write(TvTables.People, p.id, p.bannedUntil, p.day, p.reports);
        }

        private static void Write(LifeChange change, TvReport r, bool open)
        {
            change.Write(TvTables.Reports, r.id, r.at, r.reporter, (int)r.kind, r.about, r.owner, r.reason, r.seen, open);
        }

        /// <summary>Why somebody may not broadcast, record or send videos in now, or null.</summary>
        public string BanText(long owner)
        {
            DateTime? until = people.TryGetValue(owner, out Person p) ? p.bannedUntil : null;
            return until.HasValue && until.Value > life.Now() ? "An admin decided that you cannot broadcast until " + DutchTime.FromUtc(until.Value).ToString("d-M-yyyy H:mm", CultureInfo.InvariantCulture) + "." : null;
        }

        // ---------------------------------------------------------------- reports

        /// <summary>The open ones, the oldest first.</summary>
        public IReadOnlyList<TvReport> Reports => reports;

        private bool Describe(TvAbout kind, long id, out long owner, out string seen)
        {
            TvChannel c = kind == TvAbout.Channel ? Find(id) : null;
            TvRecording r = kind == TvAbout.Recording ? Recording(id) : null;
            TvVideo v = kind == TvAbout.Video ? Video(id) : null;
            owner = c?.owner ?? r?.owner ?? v?.owner ?? 0;
            seen = c != null ? c.name + ", " + NowOn(c) : r != null ? r.name : v != null ? v.name : string.Empty;
            return c != null || r != null || v != null;
        }

        public string Report(long who, TvAbout kind, long id, string reason)
        {
            if (!Describe(kind, id, out long owner, out string seen))
            {
                return "That is not there any more.";
            }
            if (owner == who)
            {
                return "This is your own.";
            }
            if (reports.Exists(r => r.reporter == who && r.kind == kind && r.about == id))
            {
                return "You reported this already. An admin will look at it.";
            }
            Person p = PersonOf(who);
            string day = DutchTime.Day(life.Now());
            p.reports = p.day == day ? p.reports : 0;
            p.day = day;
            if (p.reports >= Rules.reports_per_day || reports.Count >= MostReports)
            {
                return "You reported a lot today. You can go on tomorrow.";
            }
            p.reports++;
            TvReport report = new TvReport { id = nextReport++, at = life.Now(), reporter = who, kind = kind, about = id, owner = owner, reason = PhoneText.Clean(reason ?? string.Empty, LongestReason, false).Trim(), seen = seen };
            reports.Add(report);
            LifeChange change = new LifeChange();
            Write(change, p);
            Write(change, report, true);
            life.Store(change);
            LifeWorld.Log("Television: " + WhatIs(kind) + " " + id + " was reported by " + life.Person(who).username + ".");
            AdminNeeded?.Invoke("A television " + WhatIs(kind) + " was reported.");
            return "Thank you. An admin will look at it.";
        }

        private static string WhatIs(TvAbout kind)
        {
            return kind == TvAbout.Channel ? "channel" : kind == TvAbout.Recording ? "recording" : "video";
        }

        /// <summary>Everything about one thing is dealt with, or one report. How many there were.</summary>
        private int CloseReports(Predicate<TvReport> which)
        {
            LifeChange change = new LifeChange();
            int n = 0;
            for (int i = reports.Count - 1; i >= 0; i--)
            {
                if (which(reports[i]))
                {
                    Write(change, reports[i], false);
                    reports.RemoveAt(i);
                    n++;
                }
            }
            if (n > 0)
            {
                life.Store(change);
            }
            return n;
        }

        // ---------------------------------------------------------------- what an admin does

        /// <summary>Stops a channel at once, or opens it again. Null when there is no such channel.</summary>
        public string Cut(string by, long id, bool cut)
        {
            TvChannel c = Find(id);
            if (c == null)
            {
                return null;
            }
            if (cut)
            {
                c.cut = true;
                End(c, "an admin stopped your channel.");
                StopPlaying(c, false);
                CloseReports(r => r.kind == TvAbout.Channel && r.about == id);
            }
            else
            {
                c.cut = false;
            }
            Save(c);
            TellHead(c);
            ChannelChanged?.Invoke(c.id);
            life.LogAdmin(by, (cut ? "cutchannel " : "openchannel ") + id + " (" + life.Person(c.owner).username + ")");
            life.TellOwner(c.owner, cut ? "An admin stopped your channel " + c.name + "." : "Your channel " + c.name + " is open again.");
            return cut ? "Channel " + id + " is off the air." : "Channel " + id + " can broadcast again.";
        }

        /// <summary>Somebody cannot broadcast, record or send videos in for some days. 0 ends it.</summary>
        public string Ban(string by, LifePerson who, double days)
        {
            Person p = PersonOf(who.id);
            p.bannedUntil = days > 0d ? life.Now().AddDays(days) : (DateTime?)null;
            LifeChange change = new LifeChange();
            Write(change, p);
            life.Store(change);
            if (days > 0d)
            {
                foreach (TvChannel c in Of(who.id))
                {
                    End(c, null);
                    StopPlaying(c);
                }
                // Also as the one with the camera for somebody else.
                for (int i = 0; i < order.Count; i++)
                {
                    TvShow show = order[i].show;
                    if (show != null && show.crew.Remove(who.id) && show.camera.holder == who.id)
                    {
                        End(order[i], "the one with the camera may not broadcast.");
                    }
                }
                CheckSigns();
            }
            string text = days.ToString("0.#", CultureInfo.InvariantCulture);
            life.LogAdmin(by, "tvban " + who.username + " " + text);
            life.TellOwner(who.id, days > 0d ? BanText(who.id) : "You can broadcast again.");
            return days > 0d ? who.username + " cannot broadcast for " + text + (days == 1d ? " day" : " days") + ". What was on is off the air." : who.username + " can broadcast again.";
        }

        public string RemoveRecording(string by, long id)
        {
            TvRecording r = Recording(id);
            if (r == null)
            {
                return null;
            }
            DeleteRecording(r);
            CloseReports(x => x.kind == TvAbout.Recording && x.about == id);
            life.LogAdmin(by, "deleterecording " + id + " (" + life.Person(r.owner).username + ")");
            life.TellOwner(r.owner, "An admin deleted your recording " + r.name + ".");
            return "Recording " + id + " is deleted.";
        }

        public string CloseReport(string by, long id)
        {
            if (CloseReports(r => r.id == id) == 0)
            {
                return null;
            }
            life.LogAdmin(by, "closetvreport " + id);
            return "Report " + id + " is dealt with.";
        }
    }
}
