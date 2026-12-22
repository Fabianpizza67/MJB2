using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>Server side: the numbers of voice, read from server.config.json (and again by reloadconfig).</summary>
    public sealed class VoiceSettingsOnServer
    {
        public bool enabled = true;
        public float rangeMetres = 25f;
        public int maxTalkers = 8;
        public int bitrateCap = 64000;
        public int groupCallMax = 8;
        public float speakerMetres = 4f;
    }

    /// <summary>One player as the voice relay knows them. The service keeps the positions and the call state up to date.</summary>
    public sealed class VoicePeer
    {
        public const int MaxSources = 16;

        public ulong clientId;
        public long accountId;
        public string name = string.Empty;
        public Vector3 head;

        /// <summary>The accounts this player does not want to hear.</summary>
        public readonly HashSet<long> muted = new HashSet<long>();

        /// <summary>A moderator switched this player's voice off.</summary>
        public bool serverMuted;

        /// <summary>0 = not in a call.</summary>
        public int callId;

        /// <summary>The speaker of the phone is on: people near this player hear the other side.</summary>
        public bool speaker;

        /// <summary>Mic muted in a call: nothing goes to the call.</summary>
        public bool callMicOff;

        /// <summary>At work as a police officer: talks and listens on the radio.</summary>
        public bool radio;

        // The sources this peer hears right now (at most MaxSources, the nearest ones win).
        internal readonly ulong[] sourceTalker = new ulong[MaxSources];
        internal readonly VoiceKind[] sourceKind = new VoiceKind[MaxSources];
        internal readonly float[] sourceKey = new float[MaxSources];
        internal readonly float[] sourceTime = new float[MaxSources];
        internal int sourceCount;

        // Upload and download budgets (token buckets, in bytes).
        internal float upBudget;
        internal float downBudget;
        internal float upTime = float.NaN;
        internal float downTime = float.NaN;
        internal float lastTalk = -100f;
        internal float lastSpoke = -100f;
        internal bool speaking;
    }

    /// <summary>One thing to send: this listener gets the packet as this kind.</summary>
    public struct VoiceTarget
    {
        public VoicePeer listener;
        public VoiceKind kind;
        public uint holder;
    }

    /// <summary>
    /// Decides who hears a packet. It only looks at positions and rules, never at audio. Rules: in range and not muted (by the listener, or by a
    /// moderator), at most N sources per listener (the nearest win), calls go to everybody in the call, a phone on speaker lets people within a few
    /// metres hear the other side, and a budget per talker and per listener keeps a bad client from filling the line.
    /// </summary>
    public sealed class VoiceRouter
    {
        public const float ActiveSeconds = 0.3f;
        private const float OverheadBytes = 14f;

        private readonly Dictionary<ulong, VoicePeer> peers = new Dictionary<ulong, VoicePeer>();
        private readonly List<VoicePeer> list = new List<VoicePeer>();

        public VoiceRouter(VoiceSettingsOnServer settings)
        {
            Settings = settings;
        }

        public VoiceSettingsOnServer Settings { get; set; }
        public IReadOnlyList<VoicePeer> Peers => list;
        public int Dropped { get; private set; }

        public VoicePeer Find(ulong clientId)
        {
            return peers.TryGetValue(clientId, out VoicePeer peer) ? peer : null;
        }

        public VoicePeer Add(ulong clientId, long accountId, string name)
        {
            VoicePeer peer = new VoicePeer { clientId = clientId, accountId = accountId, name = name };
            Remove(clientId);
            peers[clientId] = peer;
            list.Add(peer);
            return peer;
        }

        public void Remove(ulong clientId)
        {
            if (peers.TryGetValue(clientId, out VoicePeer peer))
            {
                peers.Remove(clientId);
                list.Remove(peer);
            }
        }

        /// <summary>Everybody in this call.</summary>
        public int CountInCall(int callId)
        {
            int count = 0;
            for (int i = 0; i < list.Count; i++)
            {
                count += list[i].callId == callId ? 1 : 0;
            }
            return count;
        }

        /// <summary>
        /// Works out who gets a packet of <paramref name="talker"/>. <paramref name="targets"/> is filled (it must hold one place per player) and
        /// the number is returned. <paramref name="bytes"/> is the size of the packet for the budgets.
        /// </summary>
        public int Route(VoicePeer talker, byte flags, int bytes, float now, VoiceTarget[] targets)
        {
            VoiceSettingsOnServer s = Settings;
            if (!s.enabled || talker.serverMuted || !Afford(ref talker.upBudget, ref talker.upTime, bytes, now, 1f))
            {
                Dropped += s.enabled ? 1 : 0;
                return 0;
            }
            bool near = (flags & VoiceUp.NearFlag) != 0;
            bool call = (flags & VoiceUp.CallFlag) != 0 && talker.callId != 0 && !talker.callMicOff;
            bool radio = (flags & VoiceUp.RadioFlag) != 0 && talker.radio;
            if (near)
            {
                talker.lastTalk = now;
            }
            int count = 0;
            float rangeSq = s.rangeMetres * s.rangeMetres;
            for (int i = 0; i < list.Count; i++)
            {
                VoicePeer listener = list[i];
                if (listener == talker || listener.muted.Contains(talker.accountId))
                {
                    continue;
                }
                float distSq = (listener.head - talker.head).sqrMagnitude;
                VoiceKind kind;
                uint holder = 0;
                float key;
                if (near && distSq <= rangeSq)
                {
                    kind = VoiceKind.Near;
                    key = Mathf.Sqrt(distSq);
                }
                else if (call && listener.callId == talker.callId)
                {
                    kind = VoiceKind.Call;
                    key = -1f;
                }
                else if (radio && listener.radio)
                {
                    kind = VoiceKind.Radio;
                    key = -1f;
                }
                else if (call && FindSpeaker(talker, listener, s.speakerMetres, out VoicePeer phone, out float phoneDistance))
                {
                    kind = VoiceKind.Speaker;
                    holder = (uint)phone.clientId;
                    key = phoneDistance;
                }
                else
                {
                    continue;
                }
                if (!Take(listener, talker.clientId, kind, key, now, s.maxTalkers) || !Afford(ref listener.downBudget, ref listener.downTime, bytes, now, s.maxTalkers))
                {
                    continue;
                }
                targets[count++] = new VoiceTarget { listener = listener, kind = kind, holder = holder };
            }
            return count;
        }

        /// <summary>The nearest phone on speaker, in the talker's call, that the listener stands next to.</summary>
        private bool FindSpeaker(VoicePeer talker, VoicePeer listener, float metres, out VoicePeer phone, out float distance)
        {
            phone = null;
            distance = float.MaxValue;
            if (listener.callId == talker.callId && listener.callId != 0)
            {
                return false;
            }
            float limit = metres * metres;
            for (int i = 0; i < list.Count; i++)
            {
                VoicePeer holder = list[i];
                if (holder == talker || holder == listener || !holder.speaker || holder.callId != talker.callId)
                {
                    continue;
                }
                float d = (holder.head - listener.head).sqrMagnitude;
                if (d <= limit && d < distance)
                {
                    distance = d;
                    phone = holder;
                }
            }
            distance = phone != null ? Mathf.Sqrt(distance) : distance;
            return phone != null;
        }

        /// <summary>Is this source one of the listener's nearest N? Remembers it for 0.3 s.</summary>
        private static bool Take(VoicePeer listener, ulong talker, VoiceKind kind, float key, float now, int max)
        {
            int free = -1;
            int farthest = -1;
            for (int i = 0; i < listener.sourceCount; i++)
            {
                if (now - listener.sourceTime[i] > ActiveSeconds)
                {
                    listener.sourceCount--;
                    listener.sourceTalker[i] = listener.sourceTalker[listener.sourceCount];
                    listener.sourceKind[i] = listener.sourceKind[listener.sourceCount];
                    listener.sourceKey[i] = listener.sourceKey[listener.sourceCount];
                    listener.sourceTime[i] = listener.sourceTime[listener.sourceCount];
                    i--;
                    continue;
                }
                if (listener.sourceTalker[i] == talker && listener.sourceKind[i] == kind)
                {
                    listener.sourceKey[i] = key;
                    listener.sourceTime[i] = now;
                    return true;
                }
                if (farthest < 0 || listener.sourceKey[i] > listener.sourceKey[farthest])
                {
                    farthest = i;
                }
            }
            int limit = Mathf.Min(max, VoicePeer.MaxSources);
            if (listener.sourceCount < limit)
            {
                free = listener.sourceCount++;
            }
            else if (farthest >= 0 && key < listener.sourceKey[farthest])
            {
                free = farthest;
            }
            if (free < 0)
            {
                return false;
            }
            listener.sourceTalker[free] = talker;
            listener.sourceKind[free] = kind;
            listener.sourceKey[free] = key;
            listener.sourceTime[free] = now;
            return true;
        }

        private bool Afford(ref float budget, ref float time, int bytes, float now, float scale)
        {
            float perSecond = Settings.bitrateCap / 8f * scale;
            float burst = perSecond * 1f;
            if (float.IsNaN(time))
            {
                budget = burst;
            }
            else
            {
                budget = Mathf.Min(burst, budget + perSecond * Mathf.Clamp(now - time, 0f, 1f));
            }
            time = now;
            float cost = bytes + OverheadBytes;
            if (budget < cost)
            {
                return false;
            }
            budget -= cost;
            return true;
        }
    }
}
