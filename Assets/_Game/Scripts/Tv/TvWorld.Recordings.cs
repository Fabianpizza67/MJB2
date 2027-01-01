using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CityGame.Life;
using CityGame.Phones;

namespace CityGame.Tv
{
    /// <summary>A show that was kept. The file is <see cref="TvMedia.RecordingFile"/>.</summary>
    public sealed class TvRecording
    {
        public long id;
        public long owner;
        public long channel;
        public string name;
        public int seconds;
        public long bytes;
        public string hash;
        public DateTime at;
    }

    /// <summary>Recording shows, keeping them within the limits, and playing them again on a channel. Only channels that somebody looks at cost anything.</summary>
    public sealed partial class TvWorld
    {
        private const double ShortestSeconds = 2d;
        private const double KeepLoadedSeconds = 15d;

        private sealed class Player
        {
            public Task<TvReplay> load;
            public TvReplay replay;

            /// <summary>Milliseconds that were sent already.</summary>
            public uint last;
            public double lastSeen;
        }

        private sealed class Finishing
        {
            public TvRecording recording;
            public Task<TvRecorder.Result> work;
        }

        private readonly Dictionary<long, TvRecording> recordings = new Dictionary<long, TvRecording>();
        private readonly Dictionary<long, Player> players = new Dictionary<long, Player>();
        private readonly Dictionary<long, DateTime> paused = new Dictionary<long, DateTime>();
        private readonly List<Finishing> finishing = new List<Finishing>();
        private long nextRecording = 1;

        /// <summary>Where the files are. Null: this server keeps no recordings and videos.</summary>
        public TvMedia Media { get; private set; }

        public void UseMedia(TvMedia media, double orphanDays)
        {
            Media = media;
            HashSet<string> known = new HashSet<string>();
            foreach (TvRecording r in recordings.Values)
            {
                known.Add(Path.GetFullPath(media.RecordingFile(r.id)));
            }
            KnownVideos(media, known);
            media.Tidy(known, orphanDays);
            nextRecording = Math.Max(nextRecording, media.Highest(true) + 1);
        }

        private void LoadRecordings(LifeData data)
        {
            foreach (LifeRow r in data.Rows(TvTables.Recordings))
            {
                TvRecording one = new TvRecording
                {
                    id = r.Long(0), owner = r.Long(1), channel = r.Long(2), name = r.Text(3), seconds = r.Int(4), bytes = r.Long(5), hash = r.Text(6), at = r.Time(7) ?? life.Now()
                };
                recordings[one.id] = one;
                nextRecording = Math.Max(nextRecording, one.id + 1);
            }
        }

        private static void Write(LifeChange change, TvRecording r)
        {
            change.Write(TvTables.Recordings, r.id, r.owner, r.channel, r.name, r.seconds, r.bytes, r.hash, r.at);
        }

        public TvRecording Recording(long id)
        {
            return recordings.TryGetValue(id, out TvRecording r) ? r : null;
        }

        /// <summary>The newest first.</summary>
        public List<TvRecording> RecordingsOf(long owner)
        {
            List<TvRecording> list = new List<TvRecording>();
            foreach (TvRecording r in recordings.Values)
            {
                if (owner == 0 || r.owner == owner)
                {
                    list.Add(r);
                }
            }
            list.Sort((a, b) => b.id.CompareTo(a.id));
            return list;
        }

        /// <summary>Bytes of the recordings of one player, or of everybody (0), with the ones that are being made.</summary>
        public long RecordingBytes(long owner)
        {
            long sum = 0;
            foreach (TvRecording r in recordings.Values)
            {
                sum += owner == 0 || r.owner == owner ? r.bytes : 0;
            }
            for (int i = 0; i < order.Count; i++)
            {
                TvShow show = order[i].show;
                sum += show != null && show.Recording && (owner == 0 || show.owner == owner) ? show.recorder.Bytes : 0;
            }
            return sum;
        }

        private int RecordingCount(long owner)
        {
            int n = 0;
            foreach (TvRecording r in recordings.Values)
            {
                n += r.owner == owner ? 1 : 0;
            }
            for (int i = 0; i < finishing.Count; i++)
            {
                n += finishing[i].recording.owner == owner ? 1 : 0;
            }
            for (int i = 0; i < order.Count; i++)
            {
                n += order[i].show != null && order[i].show.Recording && order[i].owner == owner ? 1 : 0;
            }
            return n;
        }

        // ---------------------------------------------------------------- recording

        /// <summary>Null when a show may be recorded (or go on being recorded) now.</summary>
        internal string WhyNoRecording(long owner)
        {
            TvRules r = Rules;
            return Media == null || r.recordings_per_player == 0 ? "This server keeps no recordings." : WhyFull(owner);
        }

        private string WhyFull(long owner)
        {
            TvRules r = Rules;
            long free = Media.Free();
            return RecordingBytes(owner) >= r.recordings_mb_per_player * 1048576L ? "Your recordings are " + r.recordings_mb_per_player + " MB together. Throw one away first."
                : RecordingBytes(0) >= r.recordings_total_mb * 1048576L || free >= 0 && free < r.least_free_disk_mb ? "There is no room for more recordings on the server now." : null;
        }

        internal string StartRecording(TvShow show)
        {
            string no = show.Recording ? "It is being recorded already." : WhyNoShow(show) ?? WhyNoRecording(show.owner)
                ?? (RecordingCount(show.owner) >= Rules.recordings_per_player ? "You have " + Rules.recordings_per_player + " recordings. Throw one away first." : null);
            if (no != null)
            {
                return no;
            }
            Start(show);
            long id = nextRecording++;
            show.recorder = new TvRecorder(id, Media.RecordingFile(id), life.Clock) { name = show.title };
            show.hub.Begin(show.recorder.Add);
            if (!show.live)
            {
                TellWords(show);
            }
            LifeWorld.Log("Television: channel " + show.channel.id + " of " + life.Person(show.owner).username + " is being recorded.");
            return null;
        }

        internal void StopRecording(TvShow show)
        {
            if (!show.Recording)
            {
                return;
            }
            TvRecorder recorder = show.recorder;
            show.recorder = null;
            show.hub.Record = null;
            string name = show.title.Length > 0 ? show.title : recorder.name.Length > 0 ? recorder.name : show.channel.name + " " + DutchTime.FromUtc(life.Now()).ToString("d-M H:mm", CultureInfo.InvariantCulture);
            finishing.Add(new Finishing
            {
                work = recorder.Finish(),
                recording = new TvRecording { id = recorder.id, owner = show.owner, channel = show.channel.id, name = name, seconds = (int)recorder.Seconds, at = life.Now() }
            });
        }

        private void SecondRecordings()
        {
            for (int i = 0; i < order.Count; i++)
            {
                TvShow show = order[i].show;
                if (show == null || !show.Recording)
                {
                    continue;
                }
                string why = show.recorder.Failed ? "the recording could not be written." : show.recorder.Seconds >= Rules.recording_minutes * 60d ? "a recording is at most " + Minutes(Rules.recording_minutes * 60d) + " long, so it stopped."
                    : show.recorder.Bytes >= Rules.recording_mb * 1048576L ? "the recording is as large as it may be, so it stopped." : WhyFull(show.owner) != null ? "there is no more room, so the recording stopped." : null;
                if (why != null)
                {
                    StopRecording(show);
                    life.TellOwner(show.owner, order[i].name + ": " + why);
                }
            }
            Finished();
        }

        /// <summary>Recordings whose file is ready are kept from now on.</summary>
        private void Finished()
        {
            for (int i = finishing.Count - 1; i >= 0; i--)
            {
                if (!finishing[i].work.IsCompleted)
                {
                    continue;
                }
                TvRecording r = finishing[i].recording;
                TvRecorder.Result made = finishing[i].work.Result;
                finishing.RemoveAt(i);
                if (made.problem != null || r.seconds < ShortestSeconds)
                {
                    TvMedia.Remove(Media.RecordingFile(r.id));
                    life.TellOwner(r.owner, made.problem != null ? "Your recording could not be kept." : "That recording was too short to keep.");
                    continue;
                }
                r.bytes = made.bytes;
                r.hash = made.hash;
                recordings[r.id] = r;
                LifeChange change = new LifeChange();
                Write(change, r);
                life.Store(change);
                life.TellOwner(r.owner, "Your recording \"" + r.name + "\" is ready: " + Minutes(r.seconds) + ", " + Mb(r.bytes) + ". Find it in the TV app.");
                life.Notify(r.owner, LifeView.Phone);
            }
        }

        /// <summary>The server stops: what is being recorded is kept until now.</summary>
        public void Close()
        {
            for (int i = 0; i < order.Count; i++)
            {
                if (order[i].show != null)
                {
                    StopRecording(order[i].show);
                }
            }
            for (int i = 0; i < finishing.Count; i++)
            {
                finishing[i].work.Wait(5000);
            }
            Finished();
            CloseVideos();
        }

        internal void RenameRecording(TvRecording r, string text)
        {
            string name = PhoneText.Clean(text ?? string.Empty, LongestWords, false).Trim();
            if (name.Length > 0)
            {
                r.name = name;
                LifeChange change = new LifeChange();
                Write(change, r);
                life.Store(change);
            }
        }

        internal void DeleteRecording(TvRecording r)
        {
            StopEverywhere(TvKind.Recording, r.id);
            recordings.Remove(r.id);
            LifeChange change = new LifeChange();
            change.Delete(TvTables.Recordings, r.id);
            life.Store(change);
            if (Media != null)
            {
                TvMedia.Remove(Media.RecordingFile(r.id));
            }
        }

        // ---------------------------------------------------------------- playing on a channel

        private string PlayingText(TvChannel c)
        {
            string name = c.playKind == TvKind.Recording ? Recording(c.playId)?.name : c.playKind == TvKind.Video ? Video(c.playId)?.name : null;
            return name == null ? null : (c.playKind == TvKind.Recording ? "recording: " : "video: ") + name;
        }

        private double LengthOf(TvChannel c)
        {
            return c.playKind == TvKind.Recording ? Recording(c.playId)?.seconds ?? 0 : c.playKind == TvKind.Video ? Video(c.playId)?.seconds ?? 0 : 0;
        }

        /// <summary>A channel plays this from its beginning, now, and again and again when asked.</summary>
        internal void Play(TvChannel c, TvKind kind, long id, bool again)
        {
            c.playKind = kind;
            c.playId = id;
            c.playAgain = again;
            c.playSince = life.Now();
            paused.Remove(c.id);
            players.Remove(c.id);
            if (c.show != null && c.show.live)
            {
                paused[c.id] = life.Now();
            }
            Save(c);
            if (c.show == null || !c.show.live)
            {
                TellHead(c);
            }
            ChannelChanged?.Invoke(c.id);
        }

        /// <summary>Nothing is played any more on this channel.</summary>
        internal void StopPlaying(TvChannel c, bool tell = true)
        {
            players.Remove(c.id);
            paused.Remove(c.id);
            if (c.playKind == TvKind.Nothing)
            {
                return;
            }
            c.playKind = TvKind.Nothing;
            c.playId = 0;
            c.playSince = null;
            if (tell)
            {
                Save(c);
                if (c.show == null || !c.show.live)
                {
                    TellHead(c);
                }
                ChannelChanged?.Invoke(c.id);
            }
        }

        private void StopEverywhere(TvKind kind, long id)
        {
            for (int i = 0; i < order.Count; i++)
            {
                if (order[i].playKind == kind && order[i].playId == id)
                {
                    StopPlaying(order[i]);
                }
            }
        }

        private void PausePlaying(TvChannel c)
        {
            players.Remove(c.id);
            if (c.playKind != TvKind.Nothing)
            {
                paused[c.id] = life.Now();
            }
        }

        /// <summary>After a live show what was on goes on where it was.</summary>
        private void ResumePlaying(TvChannel c)
        {
            if (paused.TryGetValue(c.id, out DateTime since) && c.playSince.HasValue)
            {
                c.playSince += life.Now() - since;
                Save(c);
            }
            paused.Remove(c.id);
        }

        /// <summary>Seconds since what is on began, or below 0 when it is over.</summary>
        private double PlayedFor(TvChannel c)
        {
            double length = LengthOf(c);
            double since = c.playSince.HasValue ? Math.Max(0d, (life.Now() - c.playSince.Value).TotalSeconds) : 0d;
            return length <= 0d || !c.playAgain && since >= length + 1d ? -1d : c.playAgain ? since % length : since;
        }

        private void StepReplays(double now)
        {
            for (int i = 0; i < order.Count; i++)
            {
                TvChannel c = order[i];
                if (c.playKind == TvKind.Nothing || c.cut || c.show != null && c.show.live)
                {
                    continue;
                }
                if (PlayedFor(c) < 0d)
                {
                    StopPlaying(c);
                    i = Math.Min(i, order.Count);
                    continue;
                }
                if (c.playKind == TvKind.Recording)
                {
                    StepReplay(c, now);
                }
            }
        }

        private void StepReplay(TvChannel c, double now)
        {
            players.TryGetValue(c.id, out Player p);
            if (c.hub.Viewers.Count == 0)
            {
                if (p != null && now - p.lastSeen > KeepLoadedSeconds)
                {
                    players.Remove(c.id);
                    TellHead(c);
                }
                return;
            }
            if (p == null)
            {
                string file = Media?.RecordingFile(c.playId);
                int most = Rules.recording_mb * 1048576 * 4;
                players.Add(c.id, p = new Player { load = file == null ? Task.FromResult<TvReplay>(null) : Task.Run(() => TvReplay.Load(file, most)) });
            }
            p.lastSeen = now;
            if (!p.load.IsCompleted)
            {
                return;
            }
            if (p.replay == null)
            {
                p.replay = p.load.Result;
                if (p.replay == null)
                {
                    LifeWorld.Log("Television: recording " + c.playId + " cannot be read.");
                    StopPlaying(c);
                    return;
                }
            }
            uint ms = (uint)(PlayedFor(c) * 1000d);
            if (!p.replay.Placed)
            {
                p.replay.Jump(c.hub, ms);
                p.last = ms;
                return;
            }
            if (ms < p.last)
            {
                // It begins again.
                TellHead(c);
                p.replay.Jump(c.hub, 0);
            }
            p.last = ms;
            heardLive = false;
            p.replay.Play(c.hub, ms);
            heardLive = true;
        }
    }
}
