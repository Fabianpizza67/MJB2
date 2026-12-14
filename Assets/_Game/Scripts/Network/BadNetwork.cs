#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Utilities;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Development only: pretends that the connection of this computer is slow and loses packets, with the
    /// simulator of Unity Transport (left out of release builds by Unity too).
    /// </summary>
    public static class BadNetwork
    {
        private static readonly int[] Pings = { 0, 50, 100, 150 };
        private const int LossOfPresets = 2;

        /// <summary>Extra ping in milliseconds (half of it in each direction).</summary>
        public static int PingMs { get; private set; }

        /// <summary>Percentage of packets lost, in each direction.</summary>
        public static int LossPercent { get; private set; }

        /// <summary>Call while connected. False when there is no connection to change.</summary>
        public static bool Apply(int pingMs, int lossPercent)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || !(manager.NetworkConfig.NetworkTransport is UnityTransport transport))
            {
                return false;
            }
            PingMs = Mathf.Max(0, pingMs);
            LossPercent = Mathf.Clamp(lossPercent, 0, 100);
            NetworkDriver driver = transport.GetNetworkDriver();
            NetworkSettings settings = driver.CurrentSettings;
            SimulatorUtility.Parameters parameters = settings.GetSimulatorStageParameters();
            parameters.Mode = ApplyMode.AllPackets;
            parameters.PacketDelayMs = PingMs / 2;
            parameters.PacketDropPercentage = LossPercent;
            driver.ModifySimulatorStageParameters(parameters);
            return true;
        }

        /// <summary>Next preset: 0 ms, then 50, 100 and 150 ms with 2% loss.</summary>
        public static bool Next()
        {
            int next = 0;
            for (int i = 0; i < Pings.Length; i++)
            {
                if (Pings[i] == PingMs)
                {
                    next = (i + 1) % Pings.Length;
                }
            }
            return Apply(Pings[next], next == 0 ? 0 : LossOfPresets);
        }

        /// <summary>A new connection starts clean.</summary>
        public static void Forget()
        {
            PingMs = 0;
            LossPercent = 0;
        }
    }
}
#endif
