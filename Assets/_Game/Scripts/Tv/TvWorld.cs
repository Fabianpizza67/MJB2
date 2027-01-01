using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Life;
using CityGame.Phones;

namespace CityGame.Tv
{
    /// <summary>A channel of a player.</summary>
    public sealed class TvChannel
    {
        public long id;
        public long owner;
        public string name;

        /// <summary>The logo: one of the pictures of the owner, 0 for none.</summary>
        public long picture;
        public DateTime at;

        /// <summary>What is on when there is no live show.</summary>
        public TvKind playKind;
        public long playId;
        public bool playAgain;
        public DateTime? playSince;

        /// <summary>An admin stopped it: nothing is on until an admin opens it again.</summary>
        public bool cut;
        public TvHub hub;

        /// <summary>Null when nobody prepares or makes a show on it.</summary>
        public TvShow show;
    }

    /// <summary>
    /// Server: television of players. Channels (this file), live shows (TvWorld.Shows.cs), what a microphone hears and who is warned (TvWorld.Signs.cs), recordings,
    /// web videos, the pages and the admin. Part of <see cref="LifeWorld"/> and stored with it; the recordings and videos themselves are files.
    /// </summary>
    public sealed partial class TvWorld
    {
        public const int LongestName = 30;

        private readonly LifeWorld life;
        internal LifeWorld Life => life;
        private readonly Dictionary<long, TvChannel> channels = new Dictionary<long, TvChannel>();
        private readonly List<TvChannel> order = new List<TvChannel>();
        private long nextChannel = 1;

        /// <summary>A channel was made, renamed or went away: televisions that show it have to know.</summary>
        public event Action<long> ChannelChanged;

        /// <summary>Somebody reported something, or sent a video in: an admin has to look. The text says what, without names.</summary>
        public event Action<string> AdminNeeded;

        public TvWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(TvTables.Channels))
            {
                Add(new TvChannel
                {
                    id = r.Long(0), owner = r.Long(1), name = r.Text(2), picture = r.Long(3), at = r.Time(4) ?? life.Now(), playKind = (TvKind)r.Int(5), playId = r.Long(6), playAgain = r.Bool(7),
                    playSince = r.Time(8), cut = r.Bool(9)
                });
            }
            LoadPeople(data);
            LoadRecordings(data);
            LoadVideos(data);
            AddMenus();
        }

        public TvRules Rules => life.config.tv;

        /// <summary>In the order in which they were made.</summary>
        public IReadOnlyList<TvChannel> Channels => order;

        public TvChannel Find(long id)
        {
            return channels.TryGetValue(id, out TvChannel c) ? c : null;
        }

        private void Add(TvChannel c)
        {
            c.hub = new TvHub(c.id) { Send = (client, channel, part, data) => Send(client, channel, part, data), Skips = Skips, Fresh = () => c.playKind == TvKind.Video ? HeadNow(c) : null };
            channels[c.id] = c;
            order.Add(c);
            nextChannel = Math.Max(nextChannel, c.id + 1);
            TellHead(c);
        }

        /// <summary>Sends a part to one player. LifeNet sets it.</summary>
        public Action<ulong, long, TvPart, byte[]> Send = (client, channel, part, data) => { };

        public List<TvChannel> Of(long owner)
        {
            return order.FindAll(c => c.owner == owner);
        }

        private static void Write(LifeChange change, TvChannel c)
        {
            change.Write(TvTables.Channels, c.id, c.owner, c.name, c.picture, c.at, (int)c.playKind, c.playId, c.playAgain, c.playSince, c.cut);
        }

        private void Save(TvChannel c)
        {
            LifeChange change = new LifeChange();
            Write(change, c);
            life.Store(change);
        }

        // ---------------------------------------------------------------- making and throwing away

        private string NameFor(string text, out string no, long but = 0)
        {
            string name = PhoneText.Clean(text ?? string.Empty, LongestName, false).Trim();
            no = name.Length < 2 ? "Type a name of at least 2 letters." : order.Exists(c => c.id != but && string.Equals(c.name, name, StringComparison.OrdinalIgnoreCase)) ? "There is a channel with that name already." : null;
            return name;
        }

        public string WhyNoChannel(long owner)
        {
            int mine = Of(owner).Count;
            return BanText(owner) ?? (Rules.channels_per_player == 0 ? "Channels are switched off on this server." : mine >= Rules.channels_per_player ? "You have " + mine + " channels. That is the most."
                : order.Count >= Rules.channels_total ? "There are too many channels in this town." : null);
        }

        /// <summary>A new channel, or null with the reason.</summary>
        public TvChannel Make(long owner, string text, out string no)
        {
            no = WhyNoChannel(owner);
            string name = no == null ? NameFor(text, out no) : null;
            if (no != null)
            {
                return null;
            }
            TvChannel c = new TvChannel { id = nextChannel++, owner = owner, name = name, at = life.Now() };
            Add(c);
            Save(c);
            return c;
        }

        public string Rename(TvChannel c, string text)
        {
            string name = NameFor(text, out string no, c.id);
            if (no != null)
            {
                return no;
            }
            c.name = name;
            Changed(c);
            return "It is called " + name + " now.";
        }

        public void SetLogo(TvChannel c, long picture)
        {
            c.picture = picture;
            Changed(c);
        }

        /// <summary>The name or logo is new: stored, and every screen that shows it hears it.</summary>
        private void Changed(TvChannel c)
        {
            Save(c);
            if (c.show == null || !c.show.live)
            {
                TellHead(c);
            }
            ChannelChanged?.Invoke(c.id);
        }

        public void Delete(TvChannel c)
        {
            if (c.show != null)
            {
                End(c, "The channel is gone.");
            }
            StopPlaying(c, false);
            channels.Remove(c.id);
            order.Remove(c);
            LifeChange change = new LifeChange();
            change.Delete(TvTables.Channels, c.id);
            life.Store(change);
            c.hub.Head(HeadOf(new TvHead { kind = TvKind.Nothing, name = string.Empty }));
            life.Housing?.ForgetChannel(c.id);
            ChannelChanged?.Invoke(c.id);
        }

        // ---------------------------------------------------------------- what is on

        private static byte[] HeadOf(TvHead head)
        {
            TvWriter w = new TvWriter();
            head.Write(w);
            return w.Copy();
        }

        /// <summary>Logos that an admin took away are not shown.</summary>
        private long LogoOf(TvChannel c)
        {
            return c.picture != 0 && life.Pictures != null && (life.Pictures.Find(c.picture)?.Visible ?? false) ? c.picture : 0;
        }

        /// <summary>Tells the screens what is on now: a live show first, else what the owner lets it play, else only the logo.</summary>
        private void TellHead(TvChannel c)
        {
            c.hub.Head(HeadNow(c));
        }

        private byte[] HeadNow(TvChannel c)
        {
            TvHead head = new TvHead { kind = TvKind.Nothing, name = c.name, picture = LogoOf(c) };
            if (c.show != null && c.show.live)
            {
                head.kind = TvKind.Live;
            }
            else if (!c.cut)
            {
                FillPlaying(c, ref head);
            }
            return HeadOf(head);
        }

        /// <summary>A few words about what is on now.</summary>
        public string NowOn(TvChannel c)
        {
            return c.cut ? "stopped by an admin" : c.show != null && c.show.live ? "LIVE" + (c.show.title.Length > 0 ? ": " + c.show.title : string.Empty) : PlayingText(c) ?? "nothing is on";
        }

        public bool IsOn(TvChannel c)
        {
            return !c.cut && (c.show != null && c.show.live || c.playKind != TvKind.Nothing);
        }

        // ---------------------------------------------------------------- the clock

        internal void Leave(LifePlayer player)
        {
            for (int i = 0; i < order.Count; i++)
            {
                order[i].hub.Leave(player.client);
            }
            watching.Remove(player.client);
            ForgetSigns(player.client);
        }

        private static string Minutes(double seconds)
        {
            return seconds < 90d ? Math.Max(0, (int)Math.Round(seconds)) + " seconds" : ((int)Math.Round(seconds / 60d)).ToString(CultureInfo.InvariantCulture) + " minutes";
        }

        private static string Mb(long bytes)
        {
            return (bytes / 1048576d).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }
    }
}
