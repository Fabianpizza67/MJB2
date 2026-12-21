using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>One "spoke" mark: somebody started or stopped talking. Only this is ever written down, never any audio.</summary>
    public struct SpokeMark
    {
        public DateTime atUtc;
        public bool start;
        public bool call;
    }

    /// <summary>A change that the online server stores: a saved player mute, or a moderator's voice mute.</summary>
    public sealed class VoiceChange
    {
        public long accountId;
        public long mutedAccountId;
        public string name;
        public bool delete;

        /// <summary>True for a moderator's mute: <see cref="until"/> is when it ends (null = lifted).</summary>
        public bool serverMute;
        public DateTime? until;
    }

    /// <summary>
    /// Server only: who may hear whom. It relays packets (see <see cref="VoiceRouter"/>) and never decodes or stores audio. It also keeps the
    /// saved mutes of every online player, the moderators' voice mutes and the last few "spoke" marks for reports. The messages themselves are in
    /// <see cref="VoiceServerRunner"/>.
    /// </summary>
    public sealed class VoiceService
    {
        public const int MarksKept = 12;
        public const int MaxMutes = 200;
        private const float SpokeStopSeconds = 0.6f;

        private static VoiceService current;
        private static VoiceSettingsOnServer settings = new VoiceSettingsOnServer();

        private readonly VoiceRouter router = new VoiceRouter(settings);
        private readonly Dictionary<ulong, SpokeMark[]> marks = new Dictionary<ulong, SpokeMark[]>();
        private readonly Dictionary<ulong, int> markCount = new Dictionary<ulong, int>();
        private readonly Dictionary<ulong, DateTime?> serverMutedUntil = new Dictionary<ulong, DateTime?>();
        private readonly Dictionary<ulong, List<VoiceMuteRow>> savedMutes = new Dictionary<ulong, List<VoiceMuteRow>>();

        /// <summary>Set by the online server: stores a change. Host mode and the self-tests leave it empty (nothing is saved).</summary>
        public Action<VoiceChange> Persist;

        public Func<DateTime> UtcNow = () => DateTime.UtcNow;

        /// <summary>Where a player's head is. Replaced by the self-tests.</summary>
        public Func<ulong, Vector3?> Locate = DefaultLocate;

        /// <summary>The character name of a player, for the list of muted people.</summary>
        public Func<ulong, string> CharacterName = id => null;

        public static event Action<string> Logged;

        public static VoiceService Current => current ?? (current = new VoiceService());

        public static bool Exists => current != null;

        public static VoiceSettingsOnServer Settings => settings;

        public static int GroupCallMax => settings.groupCallMax;

        /// <summary>For the self-tests: a fresh service.</summary>
        public static VoiceService Reset()
        {
            settings = new VoiceSettingsOnServer();
            current = new VoiceService();
            return current;
        }

        public static void Apply(VoiceSettingsOnServer s)
        {
            settings = s;
            if (current != null)
            {
                current.router.Settings = s;
            }
        }

        public VoiceRouter Router => router;

        // ---------------------------------------------------------------- players

        /// <summary>A player came in. <paramref name="saved"/> is what is stored for the account (null = nothing, host mode).</summary>
        public VoicePeer Admit(ulong clientId, long accountId, string name, IReadOnlyList<VoiceMuteRow> saved, DateTime? mutedUntil)
        {
            VoicePeer peer = router.Add(clientId, accountId, name);
            List<VoiceMuteRow> rows = new List<VoiceMuteRow>();
            if (saved != null)
            {
                for (int i = 0; i < saved.Count; i++)
                {
                    rows.Add(saved[i]);
                    peer.muted.Add(saved[i].mutedAccountId);
                }
                serverMutedUntil[clientId] = mutedUntil;
                peer.serverMuted = mutedUntil.HasValue && mutedUntil.Value > UtcNow();
            }
            savedMutes[clientId] = rows;
            marks[clientId] = new SpokeMark[MarksKept];
            markCount[clientId] = 0;
            return peer;
        }

        public void Forget(ulong clientId)
        {
            router.Remove(clientId);
            marks.Remove(clientId);
            markCount.Remove(clientId);
            savedMutes.Remove(clientId);
            serverMutedUntil.Remove(clientId);
        }

        /// <summary>The peer of a connection; in host mode a player nobody admitted gets a peer on first use.</summary>
        public VoicePeer PeerOf(ulong clientId)
        {
            VoicePeer peer = router.Find(clientId);
            if (peer == null && Persist == null)
            {
                peer = Admit(clientId, -(long)clientId - 1L, "player " + clientId, null, null);
            }
            return peer;
        }

        public VoicePeer PeerOfAccount(long accountId)
        {
            for (int i = 0; i < router.Peers.Count; i++)
            {
                if (router.Peers[i].accountId == accountId)
                {
                    return router.Peers[i];
                }
            }
            return null;
        }

        private static Vector3? DefaultLocate(ulong clientId)
        {
            Unity.Netcode.NetworkObject player = CityGame.Player.PlayerRegistry.Get(clientId);
            return player != null ? player.transform.position + Vector3.up * 1.6f : (Vector3?)null;
        }

        /// <summary>Puts every player's head where the player is. A few times per second is enough.</summary>
        public void RefreshPositions()
        {
            DateTime now = UtcNow();
            for (int i = 0; i < router.Peers.Count; i++)
            {
                VoicePeer peer = router.Peers[i];
                Vector3? head = Locate(peer.clientId);
                if (head.HasValue)
                {
                    peer.head = head.Value;
                }
                if (peer.serverMuted && serverMutedUntil.TryGetValue(peer.clientId, out DateTime? until) && until.HasValue && until.Value <= now)
                {
                    peer.serverMuted = false;
                    serverMutedUntil[peer.clientId] = null;
                }
            }
        }

        // ---------------------------------------------------------------- spoke marks

        /// <summary>A packet of a talker arrived (and was allowed): the start of a talk is written down once.</summary>
        public void Heard(VoicePeer peer, bool call, float now)
        {
            if (!peer.speaking)
            {
                peer.speaking = true;
                Mark(peer, true, call);
            }
            peer.lastSpoke = now;
        }

        /// <summary>The end flag of a packet, or silence for a while: the end of a talk.</summary>
        public void Ended(VoicePeer peer)
        {
            if (peer.speaking)
            {
                peer.speaking = false;
                Mark(peer, false, false);
            }
        }

        public void CheckSilence(float now)
        {
            for (int i = 0; i < router.Peers.Count; i++)
            {
                VoicePeer peer = router.Peers[i];
                if (peer.speaking && now - peer.lastSpoke > SpokeStopSeconds)
                {
                    Ended(peer);
                }
            }
        }

        private void Mark(VoicePeer peer, bool start, bool call)
        {
            if (!marks.TryGetValue(peer.clientId, out SpokeMark[] ring))
            {
                return;
            }
            int n = markCount[peer.clientId]++;
            ring[n % MarksKept] = new SpokeMark { atUtc = UtcNow(), start = start, call = call };
            Log(peer.name + (start ? " started talking" : " stopped talking") + (call && start ? " (in a call)" : string.Empty) + ".");
        }

        /// <summary>The last marks of a player, newest last, as lines for a report or for a moderator.</summary>
        public string MarksOf(ulong clientId)
        {
            if (!marks.TryGetValue(clientId, out SpokeMark[] ring))
            {
                return "No voice marks (not online).";
            }
            int total = markCount[clientId];
            int count = Math.Min(total, MarksKept);
            StringBuilder text = new StringBuilder();
            for (int i = total - count; i < total; i++)
            {
                SpokeMark m = ring[i % MarksKept];
                text.Append(m.atUtc.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)).Append(m.start ? "  started talking" : "  stopped talking")
                    .Append(m.call && m.start ? " (call)" : string.Empty).Append('\n');
            }
            return count == 0 ? "No voice marks yet." : text.ToString();
        }

        // ---------------------------------------------------------------- mutes

        /// <summary>The player muted another player (saved on the account). Returns the text to show.</summary>
        public string Mute(ulong listener, long mutedAccountId, string name, bool on)
        {
            VoicePeer peer = router.Find(listener);
            if (peer == null || mutedAccountId == peer.accountId)
            {
                return "That did not work.";
            }
            List<VoiceMuteRow> rows = savedMutes[listener];
            if (on)
            {
                if (peer.muted.Contains(mutedAccountId))
                {
                    return name + " is already muted.";
                }
                if (rows.Count >= MaxMutes)
                {
                    return "Your mute list is full.";
                }
                peer.muted.Add(mutedAccountId);
                rows.Add(new VoiceMuteRow { mutedAccountId = mutedAccountId, name = name });
            }
            else
            {
                if (!peer.muted.Remove(mutedAccountId))
                {
                    return name + " was not muted.";
                }
                rows.RemoveAll(r => r.mutedAccountId == mutedAccountId);
            }
            if (peer.accountId >= 0)
            {
                Persist?.Invoke(new VoiceChange { accountId = peer.accountId, mutedAccountId = mutedAccountId, name = name, delete = !on });
            }
            return on ? "You muted " + name + "." : "You unmuted " + name + ".";
        }

        public IReadOnlyList<VoiceMuteRow> MutesOf(ulong clientId)
        {
            return savedMutes.TryGetValue(clientId, out List<VoiceMuteRow> rows) ? rows : (IReadOnlyList<VoiceMuteRow>)new List<VoiceMuteRow>();
        }

        /// <summary>A moderator mutes (minutes &gt; 0) or unmutes (0) an account. Works for players who are not online as well.</summary>
        public void ServerMute(long accountId, int minutes)
        {
            DateTime? until = minutes > 0 ? UtcNow().AddMinutes(minutes) : (DateTime?)null;
            VoicePeer peer = PeerOfAccount(accountId);
            if (peer != null)
            {
                peer.serverMuted = until.HasValue;
                serverMutedUntil[peer.clientId] = until;
            }
            if (accountId >= 0)
            {
                Persist?.Invoke(new VoiceChange { accountId = accountId, serverMute = true, until = until });
            }
        }

        /// <summary>A permanent voice mute: a very long time.</summary>
        public const int Forever = 60 * 24 * 365 * 10;

        // ---------------------------------------------------------------- calls

        /// <summary>The phone service says who is in which call, whether the speaker is on and whether the mic is off.</summary>
        public void SetCall(ulong clientId, int callId, bool speaker, bool micOff)
        {
            VoicePeer peer = PeerOf(clientId);
            if (peer == null)
            {
                return;
            }
            peer.callId = callId;
            peer.speaker = callId != 0 && speaker;
            peer.callMicOff = micOff;
        }

        private static void Log(string line)
        {
            if (Logged != null)
            {
                Logged("[Voice] " + line);
            }
        }
    }
}
