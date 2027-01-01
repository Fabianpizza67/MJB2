#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Life;
using CityGame.Server;
using CityGame.Tv;

namespace CityGame.Network.Server
{
    /// <summary>What the admin app shows and does about television of players. The doing goes through the same commands as the console and F10.</summary>
    public sealed partial class ServerAdmin
    {
        private const int TvRowsShown = 60;

        private static string AppTime(DateTime at)
        {
            return at.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        }

        private static string AppLength(int seconds, long bytes)
        {
            return seconds / 60 + ":" + (seconds % 60).ToString("00") + " minutes, " + (bytes / 1048576d).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        public AdminAppTv AppTv()
        {
            LifeWorld life = LifeWorld.Current;
            return life == null ? new AdminAppTv { ok = true } : TvForApp(life);
        }

        internal static AdminAppTv TvForApp(LifeWorld life)
        {
            AdminAppTv answer = new AdminAppTv { ok = true };
            TvWorld tv = life.Tv;
            for (int i = 0; i < tv.Reports.Count && i < TvRowsShown; i++)
            {
                TvReport r = tv.Reports[i];
                answer.reports.Add(new AdminAppTvRow
                {
                    id = r.id, owner = life.Person(r.owner).username, reporter = life.Person(r.reporter).username, name = r.seen, text = r.reason, at = AppTime(r.at), about = r.about,
                    kind = r.kind == TvAbout.Channel ? "channel" : r.kind == TvAbout.Recording ? "recording" : "video"
                });
            }
            List<TvVideo> videos = tv.VideosToShow(0);
            for (int i = 0; i < videos.Count && i < TvRowsShown; i++)
            {
                TvVideo v = videos[i];
                answer.videos.Add(new AdminAppTvRow
                {
                    id = v.id, owner = life.Person(v.owner).username, name = v.name, text = v.HasCopy ? AppLength(v.seconds, v.bytes) : v.note, at = AppTime(v.at), kind = v.state.ToString().ToLowerInvariant(),
                    link = v.link, bytes = v.HasCopy ? v.bytes : 0, hash = v.HasCopy ? v.hash : string.Empty, ending = v.HasCopy ? v.ending : string.Empty
                });
            }
            List<TvChannel> channels = new List<TvChannel>(tv.Channels);
            channels.Sort((a, b) => tv.IsOn(a) != tv.IsOn(b) ? tv.IsOn(b).CompareTo(tv.IsOn(a)) : a.id.CompareTo(b.id));
            answer.all_channels = channels.Count;
            for (int i = 0; i < channels.Count && i < TvRowsShown; i++)
            {
                TvChannel c = channels[i];
                answer.channels.Add(new AdminAppTvRow
                {
                    id = c.id, owner = life.Person(c.owner).username, name = c.name, text = tv.NowOn(c) + (c.show != null && c.show.Recording ? ", being recorded" : string.Empty), at = AppTime(c.at),
                    live = c.show != null && c.show.OnAir, cut = c.cut, watching = c.hub.Viewers.Count
                });
            }
            List<TvRecording> recordings = tv.RecordingsOf(0);
            recordings.Sort((a, b) => b.id.CompareTo(a.id));
            answer.all_recordings = recordings.Count;
            for (int i = 0; i < recordings.Count && i < TvRowsShown; i++)
            {
                TvRecording r = recordings[i];
                answer.recordings.Add(new AdminAppTvRow { id = r.id, owner = life.Person(r.owner).username, name = r.name, text = AppLength(r.seconds, r.bytes), at = AppTime(r.at), bytes = r.bytes });
            }
            return answer;
        }

        public string AppTvAct(string command, List<string> args)
        {
            LifeWorld life = LifeWorld.Current;
            return life == null ? "The world is not running." : life.Tv.Admin(AdminDevices.LogName, command, args) ?? "The server does not know this request.";
        }

        public string AppVideoFile(long id)
        {
            LifeWorld life = LifeWorld.Current;
            return life?.Tv.FileOf(life.Tv.Video(id));
        }
    }
}
#endif
