using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CityGame.Life;
using CityGame.Phones;
using CityGame.Tv.Videos;

namespace CityGame.Tv
{
    public enum TvVideoState
    {
        /// <summary>A link that nobody has opened.</summary>
        Sent = 0,
        Fetching = 1,

        /// <summary>The server has its own copy, and only admins can see it.</summary>
        Waiting = 2,
        Approved = 3,

        /// <summary>The copy is gone.</summary>
        Rejected = 4,
        Failed = 5
    }

    /// <summary>A web video that a player sent in.</summary>
    public sealed class TvVideo
    {
        public long id;
        public long owner;
        public string name;
        public string link;
        public TvVideoState state;
        public string ending = string.Empty;
        public int seconds;
        public long bytes;
        public string hash = string.Empty;

        /// <summary>Why it was rejected, or why fetching did not work.</summary>
        public string note = string.Empty;
        public DateTime at;
        public DateTime? decided;

        public bool HasCopy => state == TvVideoState.Waiting || state == TvVideoState.Approved;
    }

    /// <summary>
    /// Web videos. A player gives a link, which is only text. When an admin says so, the server fetches the file once, looks into it and keeps its own copy. The admin watches
    /// that copy and approves or rejects it. Only an approved copy is ever played, the same bytes, and a rejected one is deleted at once.
    /// </summary>
    public sealed partial class TvWorld
    {
        private const int SentPerDay = 10;
        private const int KeepRejectedDays = 30;

        private readonly Dictionary<long, TvVideo> videos = new Dictionary<long, TvVideo>();
        private readonly Dictionary<long, int> sentToday = new Dictionary<long, int>();
        private string sentDay = string.Empty;
        private long nextVideo = 1;
        private TvVideo fetching;
        private Task<VideoFetched> fetch;

        /// <summary>Opens a link and keeps the file. Only the online server sets it: without it no video can be fetched.</summary>
        public Func<VideoOrder, Task<VideoFetched>> Fetcher;

        public bool HasVideos => Media != null && Fetcher != null && Rules.videos_per_player > 0;

        private void LoadVideos(LifeData data)
        {
            foreach (LifeRow r in data.Rows(TvTables.Videos))
            {
                TvVideo v = new TvVideo
                {
                    id = r.Long(0), owner = r.Long(1), name = r.Text(2), link = r.Text(3), state = (TvVideoState)r.Int(4), ending = r.Text(5), seconds = r.Int(6), bytes = r.Long(7), hash = r.Text(8), note = r.Text(9),
                    at = r.Time(10) ?? life.Now(), decided = r.Time(11)
                };
                v.state = v.state == TvVideoState.Fetching ? TvVideoState.Sent : v.state;
                videos[v.id] = v;
                nextVideo = Math.Max(nextVideo, v.id + 1);
            }
        }

        private void Save(TvVideo v)
        {
            LifeChange change = new LifeChange();
            change.Write(TvTables.Videos, v.id, v.owner, v.name, v.link, (int)v.state, v.ending, v.seconds, v.bytes, v.hash, v.note, v.at, v.decided);
            life.Store(change);
        }

        /// <summary>Where the copy of a video is. Null: there is none.</summary>
        public string FileOf(TvVideo v)
        {
            return Media == null || v == null || !v.HasCopy ? null : v.state == TvVideoState.Approved ? Media.VideoFile(v.id, v.ending) : Media.WaitingFile(v.id, v.ending);
        }

        /// <summary>The files that belong to something. A copy that is gone has to be fetched and looked at again.</summary>
        private void KnownVideos(TvMedia media, HashSet<string> known)
        {
            foreach (TvVideo v in videos.Values)
            {
                string file = FileOf(v);
                if (file == null)
                {
                    continue;
                }
                if (File.Exists(file))
                {
                    known.Add(Path.GetFullPath(file));
                    continue;
                }
                v.state = TvVideoState.Failed;
                v.note = "The copy on the server is gone. It has to be fetched and looked at again.";
                Save(v);
            }
            nextVideo = Math.Max(nextVideo, media.Highest(false) + 1);
        }

        public TvVideo Video(long id)
        {
            return videos.TryGetValue(id, out TvVideo v) ? v : null;
        }

        /// <summary>Of one player, or of everybody (0). The newest first.</summary>
        public List<TvVideo> VideosOf(long owner)
        {
            List<TvVideo> list = new List<TvVideo>();
            foreach (TvVideo v in videos.Values)
            {
                if (owner == 0 || v.owner == owner)
                {
                    list.Add(v);
                }
            }
            list.Sort((a, b) => b.id.CompareTo(a.id));
            return list;
        }

        /// <summary>Links that no admin has looked at, and copies that wait for an answer.</summary>
        public int VideosWaiting
        {
            get
            {
                int n = 0;
                foreach (TvVideo v in videos.Values)
                {
                    n += v.state == TvVideoState.Sent || v.state == TvVideoState.Waiting || v.state == TvVideoState.Fetching ? 1 : 0;
                }
                return n;
            }
        }

        private long VideoBytes()
        {
            long all = 0;
            foreach (TvVideo v in videos.Values)
            {
                all += v.HasCopy ? v.bytes : 0;
            }
            return all;
        }

        // ---------------------------------------------------------------- a player sends one in

        /// <summary>Why this player cannot send a video in now, or null.</summary>
        public string WhyNoVideo(long owner)
        {
            if (!HasVideos)
            {
                return "Web videos are switched off on this server.";
            }
            string day = DutchTime.Day(life.Now());
            if (day != sentDay)
            {
                sentDay = day;
                sentToday.Clear();
            }
            List<TvVideo> mine = VideosOf(owner);
            int kept = mine.FindAll(v => v.state != TvVideoState.Rejected && v.state != TvVideoState.Failed).Count;
            int waiting = mine.FindAll(v => v.state == TvVideoState.Sent || v.state == TvVideoState.Waiting || v.state == TvVideoState.Fetching).Count;
            sentToday.TryGetValue(owner, out int sent);
            return BanText(owner) ?? (kept >= Rules.videos_per_player ? "You have " + kept + " web videos. Throw one away first." : waiting >= Rules.videos_waiting ? "An admin has to look at your other videos first."
                : sent >= SentPerDay ? "You sent a lot of videos today. You can go on tomorrow." : null);
        }

        /// <summary>A link that is only kept. Nothing is opened. Null with the reason when it cannot be.</summary>
        public TvVideo SendVideo(long owner, string text, out string no)
        {
            no = WhyNoVideo(owner);
            Uri address = null;
            no = no ?? VideoLink.WhyNot(text, out address);
            if (no != null)
            {
                return null;
            }
            string link = address.AbsoluteUri;
            if (link.Length > VideoLink.Longest)
            {
                no = "That link is too long.";
                return null;
            }
            if (VideosOf(owner).Exists(v => v.link == link && v.state != TvVideoState.Rejected && v.state != TvVideoState.Failed))
            {
                no = "You sent that one in already.";
                return null;
            }
            string name = PhoneText.Clean(Uri.UnescapeDataString(Path.GetFileNameWithoutExtension(address.AbsolutePath)).Replace('_', ' ').Replace('-', ' '), LongestWords, false).Trim();
            TvVideo video = new TvVideo { id = nextVideo++, owner = owner, name = name.Length > 0 ? name : "Video", link = link, at = life.Now() };
            videos[video.id] = video;
            sentToday[owner] = sentToday.TryGetValue(owner, out int sent) ? sent + 1 : 1;
            Save(video);
            LifeWorld.Log("Television: " + life.Person(owner).username + " sent web video " + video.id + " in.");
            AdminNeeded?.Invoke("A web video was sent in.");
            return video;
        }

        private void DropVideo(TvVideo v)
        {
            StopEverywhere(TvKind.Video, v.id);
            string file = FileOf(v);
            if (file != null)
            {
                TvMedia.Remove(file);
            }
        }

        /// <summary>The owner throws it away.</summary>
        internal void DeleteVideo(TvVideo v)
        {
            DropVideo(v);
            videos.Remove(v.id);
            LifeChange change = new LifeChange();
            change.Delete(TvTables.Videos, v.id);
            life.Store(change);
        }

        internal void RenameVideo(TvVideo v, string text)
        {
            string name = PhoneText.Clean(text ?? string.Empty, LongestWords, false).Trim();
            if (name.Length > 0)
            {
                v.name = name;
                Save(v);
            }
        }

        // ---------------------------------------------------------------- an admin decides

        /// <summary>Starts getting the file. The answer comes later: the list of videos says how it went.</summary>
        public string FetchVideo(string by, long id)
        {
            TvVideo v = Video(id);
            string no = v == null ? "There is no video with that number." : !HasVideos ? "This server cannot fetch videos." : v.state == TvVideoState.Waiting ? "The server has its copy already. Watch it, and approve or reject it."
                : v.state == TvVideoState.Approved ? "This video is approved already." : fetching != null ? "Video " + fetching.id + " is being fetched. One at a time." : VideoBytes() / 1048576 + Rules.video_mb > Rules.videos_total_mb
                ? "There is no room for more videos: together they may be " + Rules.videos_total_mb + " MB." : Media.Free() >= 0 && Media.Free() < Rules.least_free_disk_mb + Rules.video_mb ? "The disk of the server is too full." : null;
            no = no ?? VideoLink.WhyNot(v.link, out _);
            if (no != null)
            {
                return no;
            }
            v.state = TvVideoState.Fetching;
            v.note = string.Empty;
            fetching = v;
            // Without an ending: what the file really is decides about that.
            string file = Media.WaitingFile(v.id, "x");
            fetch = Fetcher(new VideoOrder { link = v.link, file = file.Substring(0, file.Length - 2), mostBytes = Rules.video_mb * 1048576L, mostSeconds = Rules.video_minutes * 60d, seconds = Rules.video_seconds_to_fetch });
            Save(v);
            life.LogAdmin(by, "fetchvideo " + id + " (" + life.Person(v.owner).username + ")");
            return "The server is getting video " + id + ". Look at the list again in a moment.";
        }

        /// <summary>Every second: is the file there?</summary>
        private void SecondVideos()
        {
            if (fetching != null && fetch.IsCompleted)
            {
                EndFetch();
            }
            if (fetching == null && videos.Count > 0)
            {
                ForgetOld();
            }
        }

        private void EndFetch()
        {
            TvVideo v = fetching;
            VideoFetched got = fetch.IsFaulted || fetch.IsCanceled ? new VideoFetched { problem = "It did not work." } : fetch.Result;
            fetching = null;
            fetch = null;
            if (!videos.ContainsKey(v.id) || v.state != TvVideoState.Fetching)
            {
                // Thrown away or rejected while it came.
                if (got.problem == null)
                {
                    TvMedia.Remove(Media.WaitingFile(v.id, got.ending));
                }
                return;
            }
            v.state = got.problem == null ? TvVideoState.Waiting : TvVideoState.Failed;
            v.note = got.problem ?? string.Empty;
            v.ending = got.ending;
            v.seconds = got.seconds;
            v.bytes = got.bytes;
            v.hash = got.hash;
            Save(v);
            LifeWorld.Log("Television: web video " + v.id + (got.problem == null ? " is fetched: " + Mb(v.bytes) + ", " + Minutes(v.seconds) + "." : " could not be fetched: " + got.problem));
            if (got.problem != null)
            {
                life.TellOwner(v.owner, "Your web video " + v.name + " could not be used. " + got.problem);
            }
        }

        private void ForgetOld()
        {
            foreach (TvVideo v in videos.Values)
            {
                if ((v.state == TvVideoState.Rejected || v.state == TvVideoState.Failed) && (life.Now() - (v.decided ?? v.at)).TotalDays > KeepRejectedDays)
                {
                    DeleteVideo(v);
                    return;
                }
            }
        }

        public string ApproveVideo(string by, long id)
        {
            TvVideo v = Video(id);
            if (v == null || v.state != TvVideoState.Waiting)
            {
                return v == null ? "There is no video with that number." : v.state == TvVideoState.Approved ? "This video is approved already." : "Fetch it first, and watch the copy.";
            }
            try
            {
                string to = Media.VideoFile(v.id, v.ending);
                File.Delete(to);
                File.Move(FileOf(v), to);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return "The server could not keep the file (" + e.GetType().Name + "). Try again.";
            }
            v.state = TvVideoState.Approved;
            v.decided = life.Now();
            Save(v);
            life.LogAdmin(by, "approvevideo " + id + " (" + life.Person(v.owner).username + ")");
            life.TellOwner(v.owner, "Your web video " + v.name + " is approved. Play it on your channel in the TV app.");
            return "Video " + id + " is approved. Exactly this copy can be played now.";
        }

        /// <summary>Also for one that was approved before. The copy is deleted at once.</summary>
        public string RejectVideo(string by, long id, string reason)
        {
            TvVideo v = Video(id);
            if (v == null || v.state == TvVideoState.Rejected)
            {
                return v == null ? "There is no video with that number." : "This video is rejected already.";
            }
            DropVideo(v);
            v.state = TvVideoState.Rejected;
            v.note = PhoneText.Clean(reason ?? string.Empty, LongestReason, false).Trim();
            v.decided = life.Now();
            v.bytes = 0;
            v.hash = string.Empty;
            Save(v);
            CloseReports(r => r.kind == TvAbout.Video && r.about == id);
            life.LogAdmin(by, "rejectvideo " + id + " (" + life.Person(v.owner).username + ")");
            life.TellOwner(v.owner, "Your web video " + v.name + " is not allowed." + (v.note.Length > 0 ? " " + v.note : string.Empty));
            return "Video " + id + " is rejected, and the copy is deleted.";
        }

        private void CloseVideos()
        {
            if (fetching != null)
            {
                // What is not finished is thrown away when the server starts again.
                fetching.state = TvVideoState.Sent;
                Save(fetching);
                fetching = null;
            }
        }

        // ---------------------------------------------------------------- who may have the copy

        /// <summary>Everybody near a television where this video is on, and admins for every copy. Nobody else.</summary>
        public bool MayHave(ulong client, TvVideo v, bool admin)
        {
            if (v == null || !v.HasCopy)
            {
                return false;
            }
            for (int i = 0; !admin && v.state == TvVideoState.Approved && i < order.Count; i++)
            {
                TvChannel c = order[i];
                if (c.playKind == TvKind.Video && c.playId == v.id && !c.cut)
                {
                    for (int k = 0; k < c.hub.Viewers.Count; k++)
                    {
                        if (c.hub.Viewers[k].client == client)
                        {
                            return true;
                        }
                    }
                }
            }
            return admin;
        }

        private void FillPlaying(TvChannel c, ref TvHead head)
        {
            head.kind = c.playKind;
            TvVideo v = c.playKind == TvKind.Video ? Video(c.playId) : null;
            if (v == null || v.state != TvVideoState.Approved)
            {
                head.kind = c.playKind == TvKind.Video ? TvKind.Nothing : c.playKind;
                return;
            }
            head.video = v.id;
            head.hash = v.hash;
            head.ending = v.ending;
            head.bytes = (int)v.bytes;
            head.seconds = v.seconds;
            head.since = Math.Max(0f, (float)PlayedFor(c));
            head.again = c.playAgain;
        }
    }
}
