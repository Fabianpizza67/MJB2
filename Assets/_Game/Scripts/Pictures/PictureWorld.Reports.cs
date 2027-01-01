using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Life;

namespace CityGame.Pictures
{
    /// <summary>
    /// Reports: anybody who sees a picture can report it. It is hidden for everybody until an admin has looked. Somebody who often reports pictures that turn out to
    /// be fine cannot report for some days.
    /// </summary>
    public sealed partial class PictureWorld
    {
        public static readonly string[] Commands = { "pictures", "picture", "keeppicture", "removepicture", "reportban", "deletepictures" };

        public const string Help =
              "  pictures                             reported pictures that wait for you\n"
            + "  picture <number>                     about one picture; picture <player> shows all of somebody\n"
            + "  keeppicture <number>                 it is fine: everybody sees it again\n"
            + "  removepicture <number>               takes it away for good; it cannot be added again\n"
            + "  deletepictures <player>              takes all pictures and designs of somebody away\n"
            + "  reportban <player> <days>            no reporting for so many days; 0 ends it\n";

        private sealed class Reporter
        {
            public long id;
            public string day = string.Empty;
            public int reports;
            public int wrong;
            public DateTime? wrongSince;
            public DateTime? bannedUntil;
        }

        private readonly Dictionary<long, Reporter> reporters = new Dictionary<long, Reporter>();

        private void LoadReporters(LifeData data)
        {
            foreach (LifeRow r in data.Rows(PictureTables.Reporters))
            {
                reporters[r.Long(0)] = new Reporter { id = r.Long(0), day = r.Text(1), reports = r.Int(2), wrong = r.Int(3), wrongSince = r.Time(4), bannedUntil = r.Time(5) };
            }
        }

        private Reporter ReporterOf(long id)
        {
            if (!reporters.TryGetValue(id, out Reporter r))
            {
                reporters.Add(id, r = new Reporter { id = id });
            }
            return r;
        }

        private static void Write(LifeChange change, Reporter r)
        {
            change.Write(PictureTables.Reporters, r.id, r.day, r.reports, r.wrong, r.wrongSince, r.bannedUntil);
        }

        /// <summary>Null when somebody may report this picture now, else why not.</summary>
        public string WhyNotReport(long who, Picture p)
        {
            if (p == null || p.state == PictureState.Removed)
            {
                return "That picture is not there any more.";
            }
            if (p.owner == who)
            {
                return "This is your own picture. You can throw it away on your phone.";
            }
            if (p.state == PictureState.Kept)
            {
                return "An admin has looked at this picture already. It may stay.";
            }
            if (p.state == PictureState.Reported)
            {
                return "It is reported already. An admin will look at it.";
            }
            Reporter r = ReporterOf(who);
            if (r.bannedUntil.HasValue && r.bannedUntil.Value > life.Now())
            {
                return "You reported too many pictures that were fine. You can report again in " + Math.Max(1, (int)Math.Ceiling((r.bannedUntil.Value - life.Now()).TotalDays)) + " days.";
            }
            if (r.day == DutchTime.Day(life.Now()) && r.reports >= Rules.reports_per_day)
            {
                return "You reported a lot of pictures today. You can go on tomorrow.";
            }
            return null;
        }

        /// <summary>Hides a picture until an admin has looked at it.</summary>
        public string Report(long who, long id)
        {
            Picture p = Find(id);
            string no = WhyNotReport(who, p);
            if (no != null)
            {
                return no;
            }
            string day = DutchTime.Day(life.Now());
            Reporter r = ReporterOf(who);
            r.reports = r.day == day ? r.reports + 1 : 1;
            r.day = day;
            p.state = PictureState.Reported;
            p.reporter = who;
            p.reportedAt = life.Now();
            LifeChange change = new LifeChange();
            Write(change, r);
            Write(change, p);
            life.Store(change);
            LifeWorld.Log("Picture " + p.id + " of " + life.NameOf(p.owner) + " was reported by " + life.NameOf(who) + ".");
            Changed?.Invoke(id, false);
            Reported?.Invoke();
            return "Thank you. Nobody sees this picture any more until an admin has looked at it.";
        }

        /// <summary>The reported pictures that wait, the oldest first.</summary>
        public List<Picture> Waiting()
        {
            List<Picture> list = new List<Picture>();
            foreach (Picture p in pictures.Values)
            {
                if (p.state == PictureState.Reported)
                {
                    list.Add(p);
                }
            }
            list.Sort((a, b) => a.reportedAt.GetValueOrDefault().CompareTo(b.reportedAt.GetValueOrDefault()));
            return list;
        }

        /// <summary>An admin: it may stay, so the report was wrong. Null when it was done.</summary>
        public string KeepIt(string by, long id)
        {
            Picture p = Find(id);
            if (p == null || p.state != PictureState.Reported)
            {
                return "There is no reported picture with that number.";
            }
            Reporter r = ReporterOf(p.reporter);
            DateTime now = life.Now();
            if (!r.wrongSince.HasValue || (now - r.wrongSince.Value).TotalDays > Rules.wrong_report_days)
            {
                r.wrong = 0;
                r.wrongSince = now;
            }
            r.wrong++;
            if (r.wrong >= Rules.wrong_reports && Rules.report_ban_days > 0f)
            {
                r.wrong = 0;
                r.wrongSince = null;
                r.bannedUntil = now.AddDays(Rules.report_ban_days);
                life.TellOwner(r.id, "An admin looked at the pictures you reported, and they were fine. You cannot report pictures for " + Rules.report_ban_days.ToString("0.#", CultureInfo.InvariantCulture) + " days.");
            }
            p.state = PictureState.Kept;
            LifeChange change = new LifeChange();
            Write(change, r);
            Write(change, p);
            life.Store(change);
            life.LogAdmin(by, "keeppicture " + id + " (" + life.Person(p.owner).username + ")");
            Changed?.Invoke(id, true);
            return null;
        }

        /// <summary>An admin takes it away, reported or not. Its hash stays, so the same picture cannot come back.</summary>
        public string Remove(string by, long id)
        {
            Picture p = Find(id);
            if (p == null || p.state == PictureState.Removed)
            {
                return "There is no picture with that number.";
            }
            if (p.reporter != 0 && p.state == PictureState.Reported)
            {
                Reporter r = ReporterOf(p.reporter);
                r.wrong = Math.Max(0, r.wrong - 1);
                LifeChange thanks = new LifeChange();
                Write(thanks, r);
                life.Store(thanks);
                life.TellOwner(p.reporter, "An admin took away a picture that you reported. Thank you.");
            }
            p.state = PictureState.Removed;
            LifeChange change = new LifeChange();
            Write(change, p);
            life.Store(change);
            Forget(p);
            p.bytes = 0;
            life.TellOwner(p.owner, "An admin took away your " + (p.kind == PictureKind.Design ? "design " : "picture ") + p.name + ".");
            life.LogAdmin(by, "removepicture " + id + " (" + life.Person(p.owner).username + ")");
            Changed?.Invoke(id, false);
            return null;
        }

        // ---------------------------------------------------------------- the console and the F10 panel

        private string Row(Picture p)
        {
            string state = p.state == PictureState.Reported ? "hidden, reported by " + life.Person(p.reporter).username + " " + Short(p.reportedAt) : p.state == PictureState.Kept ? "an admin kept it"
                : p.state == PictureState.Removed ? "taken away" : "shown";
            return p.id + "\t" + life.Person(p.owner).username + "\t" + (p.kind == PictureKind.Design ? "design" : "picture") + "\t" + Short(p.at) + "\t" + state + ": " + p.name + " (" + p.width + " x " + p.height + ", " + p.bytes / 1024 + " KB)";
        }

        private static string Short(DateTime? at)
        {
            return at.HasValue ? DutchTime.FromUtc(at.Value).ToString("dd-MM HH:mm", CultureInfo.InvariantCulture) : string.Empty;
        }

        public string Admin(string by, string name, List<string> args)
        {
            if (Array.IndexOf(Commands, name) < 0)
            {
                return null;
            }
            if (name == "pictures")
            {
                List<Picture> waiting = Waiting();
                List<string> lines = new List<string> { waiting.Count + " reported pictures wait for you. " + pictures.Count + " pictures and designs in all, " + totalBytes / 1048576 + " of " + Rules.most_total_mb + " MB." };
                for (int i = 0; i < waiting.Count && i < 100; i++)
                {
                    lines.Add(Row(waiting[i]));
                }
                return string.Join("\n", lines);
            }
            if (args.Count < 1 || name == "reportban" && args.Count != 2)
            {
                return "Use:\n" + Help;
            }
            bool number = long.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out long id);
            if (name == "keeppicture")
            {
                return KeepIt(by, id) ?? "Picture " + id + " is there again for everybody.";
            }
            if (name == "removepicture")
            {
                return Remove(by, id) ?? "Picture " + id + " is gone for good.";
            }
            if (name == "picture" && number && Find(id) != null)
            {
                return Row(Find(id));
            }
            LifePerson who = life.FindPerson(args[0]);
            if (who == null)
            {
                return "There is no picture or player " + args[0] + ".";
            }
            if (name == "reportban")
            {
                if (!double.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double days) || !(days >= 0d) || days > 10000d)
                {
                    return "Give a number of days, 0 to end it.";
                }
                Reporter r = ReporterOf(who.id);
                r.bannedUntil = days > 0d ? life.Now().AddDays(days) : (DateTime?)null;
                r.wrong = 0;
                r.wrongSince = null;
                LifeChange change = new LifeChange();
                Write(change, r);
                life.Store(change);
                life.LogAdmin(by, "reportban " + who.username + " " + days.ToString("0.#", CultureInfo.InvariantCulture));
                return days > 0d ? who.username + " cannot report pictures for " + days.ToString("0.#", CultureInfo.InvariantCulture) + " days." : who.username + " can report pictures again.";
            }
            List<Picture> all = Of(who.id, PictureKind.Picture);
            all.AddRange(Of(who.id, PictureKind.Design));
            if (name == "deletepictures")
            {
                for (int i = 0; i < all.Count; i++)
                {
                    Remove(by, all[i].id);
                }
                return all.Count + " pictures of " + who.username + " are gone for good.";
            }
            List<string> rows = new List<string> { all.Count + " pictures and designs of " + who.username + "." };
            for (int i = 0; i < all.Count && i < 200; i++)
            {
                rows.Add(Row(all[i]));
            }
            return string.Join("\n", rows);
        }
    }
}
