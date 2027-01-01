using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Tv
{
    /// <summary>A player with a television that shows a channel near them.</summary>
    public struct TvViewer
    {
        public ulong client;

        /// <summary>The screen is in view. Without it only the sound goes there.</summary>
        public bool sees;
    }

    /// <summary>
    /// Server: a row of parts for the screens of one channel. A channel has one for what it plays, and a show that is being made has its own, which only reaches the
    /// screens while it is live. It keeps what somebody needs who switches on in the middle, and a recorder can listen along.
    /// </summary>
    public sealed class TvHub
    {
        public readonly long channel;
        private readonly List<TvViewer> viewers;
        private readonly Dictionary<ushort, byte[]> actors = new Dictionary<ushort, byte[]>();
        private readonly Dictionary<ushort, long> who = new Dictionary<ushort, long>();
        private byte[] head;
        private byte[] scene;
        private byte[] text;

        /// <summary>Sends a part to one player.</summary>
        public Action<ulong, long, TvPart, byte[]> Send = (client, channel, part, data) => { };

        /// <summary>This player does not want to hear that account, or hears it already because they are near.</summary>
        public Func<ulong, long, bool> Skips = (client, account) => false;

        /// <summary>Hears every part that a recording keeps, also <see cref="TvPart.Who"/>.</summary>
        public Action<TvPart, byte[]> Record;

        /// <summary>The screens get these parts. A show that is only recorded has it off.</summary>
        public bool on = true;

        /// <summary>The head as it is at this moment, for somebody who comes later: a video says how far it is. Null: the one of before.</summary>
        public Func<byte[]> Fresh = () => null;

        /// <summary>A live show that the screens see now instead of this one.</summary>
        public TvHub Over;

        public TvHub(long channel, TvHub shares = null)
        {
            this.channel = channel;
            viewers = shares != null ? shares.viewers : new List<TvViewer>();
        }

        public IReadOnlyList<TvViewer> Viewers => viewers;

        /// <summary>Somebody is looking, and not only listening.</summary>
        public bool Seen
        {
            get
            {
                for (int i = 0; i < viewers.Count; i++)
                {
                    if (viewers[i].sees)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        // ---------------------------------------------------------------- who watches

        /// <summary>Somebody came, went away, or looks at the screen now. New ones hear everything that is needed first.</summary>
        public void Watch(ulong client, bool sees)
        {
            int at = viewers.FindIndex(v => v.client == client);
            if (at >= 0 && viewers[at].sees == sees)
            {
                return;
            }
            bool knows = at >= 0 && viewers[at].sees;
            if (at >= 0)
            {
                viewers[at] = new TvViewer { client = client, sees = sees };
            }
            else
            {
                viewers.Add(new TvViewer { client = client, sees = sees });
                if (head != null)
                {
                    Send(client, channel, TvPart.Head, Fresh() ?? head);
                }
            }
            if (sees && !knows)
            {
                (Over ?? this).Tell(client);
            }
        }

        public void Leave(ulong client)
        {
            viewers.RemoveAll(v => v.client == client);
        }

        private void Tell(ulong client)
        {
            if (scene == null)
            {
                return;
            }
            Send(client, channel, TvPart.Scene, scene);
            foreach (byte[] actor in actors.Values)
            {
                Send(client, channel, TvPart.Actor, actor);
            }
            if (text != null)
            {
                Send(client, channel, TvPart.Text, text);
            }
        }

        private void ToAll(TvPart part, byte[] data, bool onlySeers)
        {
            for (int i = 0; on && i < viewers.Count; i++)
            {
                if (viewers[i].sees || !onlySeers)
                {
                    Send(viewers[i].client, channel, part, data);
                }
            }
        }

        // ---------------------------------------------------------------- the parts

        /// <summary>Something else begins on this channel, or nothing.</summary>
        public void Head(byte[] data)
        {
            head = data;
            scene = null;
            text = null;
            actors.Clear();
            who.Clear();
            ToAll(TvPart.Head, data, false);
        }

        /// <summary>A part with the bytes as they go over the line. Steps and voices are not kept.</summary>
        public void Part(TvPart part, byte[] data)
        {
            switch (part)
            {
                case TvPart.Scene:
                    scene = data;
                    actors.Clear();
                    break;
                case TvPart.Actor:
                    actors[IdOf(data)] = data;
                    break;
                case TvPart.Gone:
                    actors.Remove(IdOf(data));
                    break;
                case TvPart.Text:
                    text = data;
                    break;
                case TvPart.Who:
                    TvReader r = new TvReader(data, 0, data.Length);
                    who[(ushort)r.U16()] = r.I64();
                    Record?.Invoke(part, data);
                    return;
                case TvPart.Voice:
                    Voice(data);
                    Record?.Invoke(part, data);
                    return;
            }
            ToAll(part, data, true);
            Record?.Invoke(part, data);
        }

        private void Voice(byte[] data)
        {
            who.TryGetValue(IdOf(data), out long account);
            for (int i = 0; on && i < viewers.Count; i++)
            {
                if (!Skips(viewers[i].client, account))
                {
                    Send(viewers[i].client, channel, TvPart.Voice, data);
                }
            }
        }

        /// <summary>A recording that begins in the middle of a show: everything that is there already.</summary>
        public void Begin(Action<TvPart, byte[]> record)
        {
            if (scene != null)
            {
                record(TvPart.Scene, scene);
            }
            foreach (KeyValuePair<ushort, byte[]> pair in actors)
            {
                record(TvPart.Actor, pair.Value);
            }
            TvWriter w = new TvWriter();
            foreach (KeyValuePair<ushort, long> pair in who)
            {
                w.Begin();
                w.U16(pair.Key);
                w.I64(pair.Value);
                record(TvPart.Who, w.Copy());
            }
            if (text != null)
            {
                record(TvPart.Text, text);
            }
            Record = record;
        }

        /// <summary>Everything that there is now, for all screens: after a jump in a recording.</summary>
        public void TellAll()
        {
            for (int i = 0; on && i < viewers.Count; i++)
            {
                if (viewers[i].sees)
                {
                    Tell(viewers[i].client);
                }
            }
        }

        private static ushort IdOf(byte[] data)
        {
            return data.Length < 2 ? (ushort)0 : (ushort)(data[0] | data[1] << 8);
        }
    }
}
