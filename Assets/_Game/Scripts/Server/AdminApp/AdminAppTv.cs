using System;
using System.Collections.Generic;

namespace CityGame.Server
{
    /// <summary>One channel, recording, web video or report about television.</summary>
    [Serializable]
    public sealed class AdminAppTvRow
    {
        public long id;
        public string owner = string.Empty;
        public string name = string.Empty;

        /// <summary>A few words about it: what is on, how long it is, why it was reported.</summary>
        public string text = string.Empty;
        public string at = string.Empty;

        /// <summary>A channel: live now.</summary>
        public bool live;

        /// <summary>A channel: an admin stopped it.</summary>
        public bool cut;
        public int watching;

        /// <summary>A web video: sent, fetching, waiting, approved, rejected or failed. A report: channel, recording or video.</summary>
        public string kind = string.Empty;

        /// <summary>A report: the number of what it is about.</summary>
        public long about;
        public string reporter = string.Empty;
        public string link = string.Empty;

        /// <summary>A web video: the copy of the server, or 0.</summary>
        public long bytes;
        public string hash = string.Empty;
        public string ending = string.Empty;
    }

    [Serializable]
    public sealed class AdminAppTv : AdminAppAnswer
    {
        public List<AdminAppTvRow> reports = new List<AdminAppTvRow>();
        public List<AdminAppTvRow> videos = new List<AdminAppTvRow>();
        public List<AdminAppTvRow> channels = new List<AdminAppTvRow>();
        public List<AdminAppTvRow> recordings = new List<AdminAppTvRow>();
        public int all_channels;
        public int all_recordings;
    }

    /// <summary>The television part of the admin API: what there is, what can be done about it, and the copy of a web video to look at, in pieces.</summary>
    public sealed partial class AdminAppApi
    {
        /// <summary>The largest piece of a video in one answer.</summary>
        public const int VideoPiece = 512 * 1024;

        /// <summary>What the app asks, and the command of the game that does it.</summary>
        private static readonly string[,] TvActions =
        {
            { "tv/cut", "cutchannel" }, { "tv/open", "openchannel" }, { "tv/recordings/delete", "deleterecording" }, { "tv/reports/close", "closetvreport" },
            { "tv/videos/fetch", "fetchvideo" }, { "tv/videos/approve", "approvevideo" }, { "tv/videos/reject", "rejectvideo" }, { "tv/ban", "tvban" }
        };

        private static string TvCommand(string path)
        {
            for (int i = 0; i < TvActions.GetLength(0); i++)
            {
                if (TvActions[i, 0] == path)
                {
                    return TvActions[i, 1];
                }
            }
            return null;
        }

        private HttpReply TvAct(string command, AdminAppRequest body)
        {
            List<string> args = new List<string>();
            if (command == "tvban")
            {
                args.Add(ServerLog.Clean(body.name).Trim());
                args.Add((body.days ?? string.Empty).Trim());
            }
            else
            {
                args.Add(body.id.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (command == "rejectvideo" && !string.IsNullOrWhiteSpace(body.reason))
                {
                    args.Add(ServerLog.Clean(body.reason).Trim());
                }
            }
            return Done(calls.Ask(() => game.AppTvAct(command, args)));
        }

        /// <summary>A piece of the copy of the server. The game says which file; reading it does not stop the game.</summary>
        private HttpReply VideoPart(AdminAppRequest body)
        {
            string file = calls.Ask(() => game.AppVideoFile(body.id));
            try
            {
                using (System.IO.FileStream stream = file == null ? null : new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
                {
                    if (stream == null || body.from < 0 || body.from >= stream.Length)
                    {
                        return Refuse(404, "gone", "The server has no copy of this video. Fetch it first.");
                    }
                    byte[] data = new byte[(int)Math.Min(VideoPiece, stream.Length - body.from)];
                    stream.Position = body.from;
                    int got = 0;
                    while (got < data.Length)
                    {
                        int n = stream.Read(data, got, data.Length - got);
                        if (n <= 0)
                        {
                            return Refuse(404, "gone", "The copy of this video changed. Look at the list again.");
                        }
                        got += n;
                    }
                    return new HttpReply(data);
                }
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                return Refuse(404, "gone", "The copy of this video cannot be read.");
            }
        }
    }
}
