using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// Server: tells every player who of the town is near them. Coming and going is sent for certain; places are sent often, may get lost, and the farther
    /// away the less often. Somebody who does nothing is hardly sent at all.
    /// </summary>
    public sealed class TownSender
    {
        private const float BeatSeconds = 0.1f;
        private const float PeopleIn = 92f;
        private const float PeopleOut = 104f;
        private const float CarsIn = 318f;
        private const float CarsOut = 334f;
        /// <summary>A helicopter is seen from far; the server makes it appear farther away than this.</summary>
        private const float FlyingIn = 620f;
        private const int StillBeats = 20;

        private sealed class Viewer
        {
            public ulong client;
            public bool here;
            /// <summary>The id this player knows in every slot (0 = nobody), and the beat of the last place sent.</summary>
            public readonly ushort[] knows = new ushort[TownWorld.Slots];
            public readonly int[] sentAt = new int[TownWorld.Slots];
        }

        private readonly TownWorld town;
        private readonly Dictionary<ulong, Viewer> viewers = new Dictionary<ulong, Viewer>();
        private readonly List<ulong> left = new List<ulong>();
        private readonly TownMove[] before = new TownMove[TownWorld.Slots];
        private readonly int[] changedAt = new int[TownWorld.Slots];
        private readonly List<TownAgent> came = new List<TownAgent>(64);
        private readonly List<ushort> went = new List<ushort>(64);
        private float nextBeat;
        private int beat = StillBeats + 1;
        private int bytes;
        private float bytesFrom;

        public float KilobytesPerSecond { get; private set; }

        public TownSender(TownWorld town)
        {
            this.town = town;
            town.Sender = this;
        }

        public void Frame()
        {
            if (Time.unscaledTime < nextBeat)
            {
                return;
            }
            nextBeat = Mathf.Max(nextBeat + BeatSeconds, Time.unscaledTime);
            beat++;
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || manager.CustomMessagingManager == null)
            {
                return;
            }
            for (int i = 0; i < town.Agents.Count; i++)
            {
                TownAgent a = town.Agents[i];
                TownMove b = before[a.slot];
                if (a.now.speed > 0.01f || b.pose != a.now.pose || b.extra != a.now.extra || (b.at - a.now.at).sqrMagnitude > 0.0004f || Mathf.Abs(b.yaw - a.now.yaw) > 0.5f)
                {
                    changedAt[a.slot] = beat;
                    before[a.slot] = a.now;
                }
            }
            foreach (Viewer v in viewers.Values)
            {
                v.here = false;
            }
            for (int i = 0; i < town.Watchers.Count; i++)
            {
                TownWatcher w = town.Watchers[i];
                if (!viewers.TryGetValue(w.client, out Viewer v))
                {
                    viewers[w.client] = v = new Viewer { client = w.client };
                }
                v.here = true;
                Serve(manager.CustomMessagingManager, v, w);
            }
            left.Clear();
            foreach (KeyValuePair<ulong, Viewer> pair in viewers)
            {
                if (!pair.Value.here)
                {
                    left.Add(pair.Key);
                }
            }
            for (int i = 0; i < left.Count; i++)
            {
                viewers.Remove(left[i]);
            }
            if (Time.unscaledTime - bytesFrom > 2f)
            {
                KilobytesPerSecond = bytes / 1024f / Mathf.Max(0.01f, Time.unscaledTime - bytesFrom);
                bytes = 0;
                bytesFrom = Time.unscaledTime;
            }
        }

        private void Serve(CustomMessagingManager messages, Viewer v, in TownWatcher w)
        {
            came.Clear();
            went.Clear();
            for (int slot = 0; slot < TownWorld.Slots; slot++)
            {
                TownAgent a = town.InSlot(slot);
                ushort knew = v.knows[slot];
                if (a == null && knew == 0)
                {
                    continue;
                }
                bool near = false;
                if (a != null)
                {
                    float x = a.now.at.x - w.at.x;
                    float z = a.now.at.z - w.at.z;
                    float reach = a.look.kind == TownKind.Helicopter ? FlyingIn : a.look.IsPerson || a.look.kind == TownKind.Dog ? knew == a.look.id ? PeopleOut : PeopleIn : knew == a.look.id ? CarsOut : CarsIn;
                    near = x * x + z * z < reach * reach;
                }
                if (knew != 0 && (!near || a.look.id != knew))
                {
                    went.Add(knew);
                    v.knows[slot] = 0;
                }
                if (near && v.knows[slot] == 0 && came.Count < TownWire.MostCame)
                {
                    v.knows[slot] = a.look.id;
                    v.sentAt[slot] = beat;
                    came.Add(a);
                }
            }
            if (went.Count > 0)
            {
                using (FastBufferWriter writer = new FastBufferWriter(2 + went.Count * 2, Allocator.Temp))
                {
                    writer.WriteValueSafe((ushort)went.Count);
                    for (int i = 0; i < went.Count; i++)
                    {
                        writer.WriteValueSafe(went[i]);
                    }
                    Send(messages, TownWire.WentMessage, v.client, writer, NetworkDelivery.ReliableSequenced);
                }
            }
            if (came.Count > 0)
            {
                FastBufferWriter writer = new FastBufferWriter(2 + came.Count * (TownWire.LookBytes + TownWire.MostMoveBytes), Allocator.Temp);
                writer.WriteValueSafe((ushort)came.Count);
                for (int i = 0; i < came.Count; i++)
                {
                    TownWire.Write(ref writer, came[i].look);
                    TownWire.Write(ref writer, came[i].now);
                }
                Send(messages, TownWire.CameMessage, v.client, writer, NetworkDelivery.ReliableSequenced);
                writer.Dispose();
            }
            Moves(messages, v, w);
        }

        /// <summary>How many beats may pass between two places of somebody at this distance.</summary>
        public static int BeatsAt(bool person, float metres)
        {
            return person ? metres < 30f ? 2 : metres < 60f ? 3 : 6 : metres < 60f ? 1 : metres < 130f ? 2 : 4;
        }

        private void Moves(CustomMessagingManager messages, Viewer v, in TownWatcher w)
        {
            FastBufferWriter writer = default;
            int n = 0;
            for (int slot = 0; slot < TownWorld.Slots; slot++)
            {
                if (v.knows[slot] == 0 || v.sentAt[slot] == beat)
                {
                    continue;
                }
                TownAgent a = town.InSlot(slot);
                int since = beat - v.sentAt[slot];
                if (changedAt[slot] < v.sentAt[slot] && since < StillBeats || since < BeatsAt(a.look.IsPerson, Vector3.Distance(a.now.at, w.at)))
                {
                    continue;
                }
                if (n == 0)
                {
                    writer = new FastBufferWriter(5 + TownWire.MostMoves * (2 + TownWire.MostMoveBytes), Allocator.Temp);
                    writer.WriteValueSafe(beat);
                }
                writer.WriteValueSafe(a.look.id);
                TownWire.Write(ref writer, a.now);
                v.sentAt[slot] = beat;
                if (++n == TownWire.MostMoves)
                {
                    Send(messages, TownWire.MovesMessage, v.client, writer, NetworkDelivery.Unreliable);
                    writer.Dispose();
                    n = 0;
                }
            }
            if (n > 0)
            {
                Send(messages, TownWire.MovesMessage, v.client, writer, NetworkDelivery.Unreliable);
                writer.Dispose();
            }
        }

        private void Send(CustomMessagingManager messages, string name, ulong client, FastBufferWriter writer, NetworkDelivery delivery)
        {
            bytes += writer.Length + 12;
            messages.SendNamedMessage(name, client, writer, delivery);
        }
    }
}
