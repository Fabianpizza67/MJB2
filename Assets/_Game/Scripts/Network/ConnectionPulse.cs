using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// "I am still here", twice a second from every client, also when the player stands still. The server uses it to see fast that a computer is gone;
    /// the network library on its own only notices that much later.
    /// </summary>
    public sealed class ConnectionPulse : MonoBehaviour
    {
        public const float Interval = 0.5f;
        private const string MessageName = "CityPulse";

        private float next;

        // Its own object: a client without a screen switches everything off that is only for looking at, and must still be heard.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            GameObject pulse = new GameObject("ConnectionPulse", typeof(ConnectionPulse));
            pulse.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(pulse);
        }

        private void Update()
        {
            NetworkManager network = NetworkManager.Singleton;
            if (Time.unscaledTime < next || network == null || network.IsServer || !network.IsConnectedClient || network.CustomMessagingManager == null)
            {
                return;
            }
            next = Time.unscaledTime + Interval;
            using (FastBufferWriter writer = new FastBufferWriter(1, Allocator.Temp))
            {
                writer.WriteByteSafe(1);
                network.CustomMessagingManager.SendNamedMessage(MessageName, NetworkManager.ServerClientId, writer, NetworkDelivery.Unreliable);
            }
        }

        /// <summary>On the server, after it started.</summary>
        public static void Listen(NetworkManager network, Action<ulong> heard)
        {
            network.CustomMessagingManager.RegisterNamedMessageHandler(MessageName, (sender, reader) => heard(sender));
        }
    }
}
