using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Life;

namespace CityGame.Tv
{
    /// <summary>The console and the F10 panel: lists with tabs between the columns, and the commands.</summary>
    public sealed partial class TvWorld
    {
        public static readonly string[] Commands = { "channels", "cutchannel", "openchannel", "deletechannel", "tvban", "recordings", "deleterecording", "tvreports", "closetvreport", "videos", "fetchvideo", "approvevideo", "rejectvideo" };

        public const string Help =
              "  channels [player]                    the television channels, and what is on now\n"
            + "  cutchannel <number>                  stops a channel at once; openchannel <number> lets it go on\n"
            + "  deletechannel <number>               throws a channel away\n"
            + "  tvban <player> <days>                no broadcasting, recording or videos for so many days; 0 ends it\n"
            + "  recordings [player]                  recordings, and how much room they take\n"
            + "  deleterecording <number>             deletes a recording\n"
            + "  tvreports                            reported channels, recordings and videos\n"
            + "  closetvreport <number>               a report is dealt with\n"
            + "  videos [player]                      web videos that players sent in; the ones that wait come first\n"
            + "  fetchvideo <number>                  the server gets a video, so you can watch its own copy\n"
            + "  approvevideo <number>                that copy may be played on the channels of its owner\n"
            + "  rejectvideo <number> [reason]        not allowed: the copy is deleted at once\n";

        private const int MostRows = 100;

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
            if (name == "tvreports")
            {
                return ReportRows();
            }
            bool list = name == "channels" || name == "recordings" || name == "videos";
            LifePerson who = args.Count > 0 && (list || name == "tvban") ? life.FindPerson(args[0]) : null;
            if (list && args.Count > 0 && who == null)
            {
                return "There is no player " + args[0] + ".";
            }
            switch (name)
            {
                case "channels": return ChannelRows(who?.id ?? 0);
                case "recordings": return RecordingRows(who?.id ?? 0);
                case "videos": return VideoRows(who?.id ?? 0);
            }
            if (name == "tvban")
            {
                if (args.Count != 2)
                {
                    return "Use:\n" + Help;
                }
                return who == null ? "There is no player " + args[0] + "." : !double.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double days) || !(days >= 0d) || days > 10000d
                    ? "Give a number of days, 0 to end it." : Ban(by, who, days);
            }
            if (args.Count < 1 || !long.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out long id))
            {
                return "Use:\n" + Help;
            }
            switch (name)
            {
                case "cutchannel": return Cut(by, id, true) ?? "There is no channel with that number.";
                case "openchannel": return Cut(by, id, false) ?? "There is no channel with that number.";
                case "deletechannel":
                    TvChannel c = Find(id);
                    if (c == null)
                    {
                        return "There is no channel with that number.";
                    }
                    Delete(c);
                    life.LogAdmin(by, "deletechannel " + id + " (" + life.Person(c.owner).username + ")");
                    life.TellOwner(c.owner, "An admin threw your channel " + c.name + " away.");
                    return "Channel " + id + " is gone.";
                case "deleterecording": return RemoveRecording(by, id) ?? "There is no recording with that number.";
                case "closetvreport": return CloseReport(by, id) ?? "There is no open report with that number.";
                default: return VideoCommand(by, name, id, args.Count > 1 ? string.Join(" ", args.GetRange(1, args.Count - 1)) : string.Empty);
            }
        }

        private static string Cell(string text)
        {
            return text.Replace('\t', ' ').Replace('\n', ' ');
        }

        private string ChannelRows(long owner)
        {
            List<TvChannel> all = owner != 0 ? Of(owner) : new List<TvChannel>(order);
            all.Sort((a, b) => IsOn(a) != IsOn(b) ? IsOn(b).CompareTo(IsOn(a)) : a.id.CompareTo(b.id));
            List<string> lines = new List<string> { all.Count + " channels, " + OnAirCount + " shows on air now." };
            for (int i = 0; i < all.Count && i < MostRows; i++)
            {
                TvChannel c = all[i];
                string recorded = c.show != null && c.show.Recording ? ", being recorded" : string.Empty;
                lines.Add(c.id + "\t" + life.Person(c.owner).username + "\t" + Cell(c.name) + "\t" + Cell(NowOn(c)) + recorded + "\t" + c.hub.Viewers.Count + " watching");
            }
            return string.Join("\n", lines);
        }

        private string RecordingRows(long owner)
        {
            List<TvRecording> all = RecordingsOf(owner);
            List<string> lines = new List<string> { all.Count + " recordings, " + Mb(RecordingBytes(owner)) + (owner == 0 ? " of " + Rules.recordings_total_mb + " MB." : " of " + Rules.recordings_mb_per_player + " MB.") };
            for (int i = 0; i < all.Count && i < MostRows; i++)
            {
                TvRecording r = all[i];
                lines.Add(r.id + "\t" + life.Person(r.owner).username + "\t" + Cell(r.name) + "\t" + Short(r.at) + "\t" + Minutes(r.seconds) + ", " + Mb(r.bytes));
            }
            return string.Join("\n", lines);
        }

        private string ReportRows()
        {
            List<string> lines = new List<string> { reports.Count + " reports about television wait for you." };
            for (int i = 0; i < reports.Count && i < MostRows; i++)
            {
                TvReport r = reports[i];
                lines.Add(r.id + "\t" + life.Person(r.owner).username + "\t" + WhatIs(r.kind) + " " + r.about + ": " + Cell(r.seen) + "\t" + Short(r.at) + " by " + life.Person(r.reporter).username + "\t" + Cell(r.reason));
            }
            return string.Join("\n", lines);
        }
    }
}
