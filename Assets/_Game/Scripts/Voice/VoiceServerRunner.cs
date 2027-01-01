using CityGame.Network;
using CityGame.Phones;
using CityGame.Player;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>
    /// Server side of the voice messages. Audio packets are only passed on (see <see cref="VoiceRouter"/>): nothing is decoded or stored.
    /// Runs on the online server and in host mode; on a client it does nothing.
    /// </summary>
    public sealed class VoiceServerRunner : MonoBehaviour
    {
        private const float RefreshSeconds = 0.1f;

        private static VoiceServerRunner instance;

        private readonly byte[] inBuffer = new byte[VoiceFormat.MaxServerMessage + 32];
        private readonly byte[] payload = new byte[VoiceFormat.MaxPacket];
        private readonly byte[] outBuffer = new byte[VoiceFormat.MaxServerMessage + 32];
        private VoiceTarget[] targets = new VoiceTarget[64];
        private FastBufferWriter writer;
        private NetworkManager hooked;
        private bool registered;
        private float nextRefresh;
        private float lastRefresh = -1f;

        /// <summary>Messages this server sent and their bytes, for the measurements.</summary>
        public static long SentPackets { get; private set; }
        public static long SentBytes { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null)
            {
                return;
            }
            GameObject go = new GameObject("VoiceServerRunner");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<VoiceServerRunner>();
        }

        private void Awake()
        {
            writer = new FastBufferWriter(VoiceFormat.MaxServerMessage + 32, Allocator.Persistent);
        }

        private void OnDestroy()
        {
            Unregister();
            if (writer.IsInitialized)
            {
                writer.Dispose();
            }
        }

        private void Update()
        {
            NetworkManager manager = NetworkManager.Singleton;
            bool serving = manager != null && manager.IsServer && manager.IsListening;
            if (serving && (!registered || manager != hooked))
            {
                Unregister();
                Register(manager);
            }
            else if (!serving && registered)
            {
                Unregister();
            }
            if (!registered || !VoiceService.Exists)
            {
                return;
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + RefreshSeconds;
                lastRefresh = Time.unscaledTime;
                VoiceService.Current.RefreshPositions();
                VoiceService.Current.CheckSilence(Time.unscaledTime);
            }
        }

        private void Register(NetworkManager manager)
        {
            hooked = manager;
            registered = true;
            manager.CustomMessagingManager.RegisterNamedMessageHandler(VoiceCommands.Up, OnUp);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(VoiceCommands.Ask, OnAsk);
            manager.OnClientDisconnectCallback += OnDisconnected;
            VoiceService.Current.RefreshPositions();
        }

        private void Unregister()
        {
            if (hooked != null && hooked.CustomMessagingManager != null)
            {
                hooked.CustomMessagingManager.UnregisterNamedMessageHandler(VoiceCommands.Up);
                hooked.CustomMessagingManager.UnregisterNamedMessageHandler(VoiceCommands.Ask);
                hooked.OnClientDisconnectCallback -= OnDisconnected;
            }
            hooked = null;
            registered = false;
        }

        private void OnDisconnected(ulong clientId)
        {
            if (VoiceService.Exists && VoiceService.Current.Persist == null)
            {
                // Host mode: nobody else removes the peer.
                VoiceService.Current.Forget(clientId);
            }
        }

        // ---------------------------------------------------------------- audio

        private void OnUp(ulong sender, FastBufferReader reader)
        {
            int count = reader.Length - reader.Position;
            if (count <= 0 || count > VoiceFormat.MaxClientMessage)
            {
                return;
            }
            byte[] message = inBuffer;
            reader.ReadBytesSafe(ref message, count);
            Relay(sender, message, count);
        }

        /// <summary>One message from a client. Also used directly by the host's own microphone and by the tests.</summary>
        public void Relay(ulong sender, byte[] message, int count)
        {
            VoiceService service = VoiceService.Current;
            VoicePeer talker = service.PeerOf(sender);
            if (talker == null || !VoiceUp.TryRead(message, count, payload, out VoiceUp up))
            {
                return;
            }
            if (Time.unscaledTime - lastRefresh > 0.25f)
            {
                service.RefreshPositions();
                lastRefresh = Time.unscaledTime;
            }
            if (targets.Length < service.Router.Peers.Count)
            {
                targets = new VoiceTarget[service.Router.Peers.Count * 2];
            }
            if ((up.flags & VoiceUp.EndFlag) != 0 && up.length == 0)
            {
                service.Ended(talker);
            }
            int n = service.Router.Route(talker, up.flags, up.length, Time.unscaledTime, targets);
            if ((up.flags & VoiceUp.NearFlag) != 0 && up.length > 0 && !talker.serverMuted && CityGame.Life.LifeWorld.Exists)
            {
                // A microphone of a television show hears only who speaks out loud, and only after they have had the sign.
                CityGame.Life.LifeWorld.Current.Tv.Hear(sender, talker.accountId, up.sequence, payload, up.length);
            }
            if (n > 0)
            {
                service.Heard(talker, (up.flags & VoiceUp.NearFlag) == 0, Time.unscaledTime);
            }
            for (int i = 0; i < n; i++)
            {
                VoiceTarget target = targets[i];
                byte flags = (byte)(up.flags & VoiceUp.EndFlag) != 0 ? (byte)1 : (byte)0;
                int size = VoiceDown.Write(outBuffer, target.kind, flags, (uint)sender, up.sequence, target.holder, payload, up.length);
                Send(target.listener.clientId, outBuffer, size);
            }
        }

        private void Send(ulong listener, byte[] message, int size)
        {
            SentPackets++;
            SentBytes += size;
            if (hooked == null)
            {
                return;
            }
            if (listener == NetworkManager.ServerClientId)
            {
                VoiceLocal.Deliver?.Invoke(message, size);
                return;
            }
            writer.Seek(0);
            writer.Truncate(0);
            writer.WriteBytesSafe(message, size);
            hooked.CustomMessagingManager.SendNamedMessage(VoiceCommands.Down, listener, writer, NetworkDelivery.Unreliable);
        }

        // ---------------------------------------------------------------- mute, block, report

        private void OnAsk(ulong sender, FastBufferReader reader)
        {
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || reader.Length - reader.Position < 9)
            {
                return;
            }
            reader.ReadValueSafe(out byte op);
            reader.ReadValueSafe(out long id);
            Ask(sender, (VoiceAsk)op, id);
        }

        /// <summary>A request of a player. Everything is checked here; the client only asks.</summary>
        public void Ask(ulong sender, VoiceAsk op, long id)
        {
            VoiceService service = VoiceService.Current;
            VoicePeer me = service.PeerOf(sender);
            if (me == null)
            {
                return;
            }
            string text = string.Empty;
            switch (op)
            {
                case VoiceAsk.List:
                case VoiceAsk.State:
                    break;
                case VoiceAsk.Mute:
                case VoiceAsk.Block:
                case VoiceAsk.Report:
                    VoicePeer other = Target(me, id, out text);
                    if (other != null)
                    {
                        text = op == VoiceAsk.Mute ? service.Mute(sender, other.accountId, NameOf(other), true) : op == VoiceAsk.Block ? Block(me, other) : Report(me, other);
                    }
                    break;
                case VoiceAsk.Unmute:
                    VoicePeer looked = Target(me, id, out text);
                    if (looked != null)
                    {
                        text = service.Mute(sender, looked.accountId, NameOf(looked), false);
                    }
                    break;
                case VoiceAsk.UnmuteAccount:
                    string name = "that player";
                    foreach (VoiceMuteRow row in service.MutesOf(sender))
                    {
                        if (row.mutedAccountId == id)
                        {
                            name = row.name;
                        }
                    }
                    text = service.Mute(sender, id, name, false);
                    break;
            }
            Tell(sender, text);
        }

        private static string NameOf(VoicePeer peer)
        {
            string name = VoiceService.Current.CharacterName(peer.clientId);
            return string.IsNullOrEmpty(name) ? peer.name : name;
        }

        /// <summary>The player a menu action is about: must exist, be another player and stand close.</summary>
        private static VoicePeer Target(VoicePeer me, long clientId, out string problem)
        {
            problem = "That player is not here any more.";
            VoicePeer other = VoiceService.Current.Router.Find((ulong)clientId);
            if (other == null || other == me)
            {
                return null;
            }
            VoiceService.Current.RefreshPositions();
            if ((other.head - me.head).sqrMagnitude > VoiceCommands.MenuReach * VoiceCommands.MenuReach)
            {
                problem = "That player is too far away.";
                return null;
            }
            problem = string.Empty;
            return other;
        }

        private static string Block(VoicePeer me, VoicePeer other)
        {
            string voice = VoiceService.Current.Mute(me.clientId, other.accountId, NameOf(other), true);
            if (PhoneService.Exists)
            {
                PhoneService.Current.BlockPlayer(me.clientId, other.accountId);
            }
            return voice.Length == 0 ? string.Empty : NameOf(other) + " is blocked: voice, calls and texts.";
        }

        private static string Report(VoicePeer me, VoicePeer other)
        {
            VoiceService service = VoiceService.Current;
            string where = other.head.x.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + ", "
                + other.head.z.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
            string context = "Voice report (no audio was saved).\nWhere the reported player was (x, z): " + where + "\nWhen: "
                + service.UtcNow().ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + " UTC\nLast voice marks of the reported player:\n"
                + service.MarksOf(other.clientId);
            if (PhoneService.Exists)
            {
                PhoneService.Current.ReportVoice(me.accountId, other.accountId, context);
            }
            return "Thank you. A moderator will look at this report.";
        }

        /// <summary>Tells a player what happened and what they have muted.</summary>
        public void Tell(ulong clientId, string text)
        {
            if (hooked == null)
            {
                return;
            }
            VoiceService service = VoiceService.Current;
            System.Collections.Generic.IReadOnlyList<VoiceMuteRow> rows = service.MutesOf(clientId);
            VoiceMuteView[] mutes = new VoiceMuteView[rows.Count];
            for (int i = 0; i < mutes.Length; i++)
            {
                VoicePeer online = service.PeerOfAccount(rows[i].mutedAccountId);
                mutes[i] = new VoiceMuteView { account = rows[i].mutedAccountId, name = rows[i].name, client = online != null ? (long)online.clientId : -1L };
            }
            VoicePeer peer = service.Router.Find(clientId);
            string json = JsonUtility.ToJson(new VoiceInfoView
            {
                text = text, mutes = mutes, serverMuted = peer != null && peer.serverMuted, groupMax = VoiceService.GroupCallMax,
                voiceOn = VoiceService.Settings.enabled, range = VoiceService.Settings.rangeMetres
            });
            using (FastBufferWriter info = new FastBufferWriter(json.Length * 3 + 16, Allocator.Temp))
            {
                info.WriteValueSafe(json);
                if (clientId == NetworkManager.ServerClientId)
                {
                    VoiceLocal.Told?.Invoke(json);
                    return;
                }
                hooked.CustomMessagingManager.SendNamedMessage(VoiceCommands.Tell, clientId, info, NetworkDelivery.ReliableSequenced);
            }
        }

        /// <summary>Tells everybody who has the player muted nothing; used when a moderator changes a mute so the player sees their state.</summary>
        public static void Refresh(ulong clientId)
        {
            if (instance != null)
            {
                instance.Tell(clientId, string.Empty);
            }
        }

        public static VoiceServerRunner Instance => instance;
    }

    /// <summary>The connection between the server's messages and the host's own client, which has no network in between.</summary>
    public static class VoiceLocal
    {
        public static System.Action<byte[], int> Deliver;
        public static System.Action<string> Told;
    }
}
