using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using UnityEngine;

namespace CityGame.Network.Sockets
{
    /// <summary>
    /// Chooses the UDP socket of a server. On Windows, a packet to a computer whose game was killed comes back as an error on the socket of the server.
    /// Unity Transport 2.6 loses one receive buffer for each of those and never gets it back, so after some seconds a server on Windows hears nobody any
    /// more: everybody drops out and nobody can connect. There the server uses its own socket, with those errors switched off. Linux does not
    /// report them on such a socket and keeps the standard one, and so do clients.
    /// </summary>
    public sealed class ServerSockets : INetworkStreamDriverConstructor
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            UnityTransport.s_DriverConstructor = new ServerSockets();
#endif
        }

        public void CreateDriver(UnityTransport transport, out NetworkDriver driver, out NetworkPipeline unreliableFragmentedPipeline,
            out NetworkPipeline unreliableSequencedFragmentedPipeline, out NetworkPipeline reliableSequencedPipeline)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsServer && transport.Protocol == UnityTransport.ProtocolType.UnityTransport && !transport.UseWebSockets
                && !transport.UseEncryption && transport.ConnectionData.ListenEndPoint.Family == NetworkFamily.Ipv4)
            {
                driver = NetworkDriver.Create(new WindowsUdpInterface(), transport.GetDefaultNetworkSettings());
                transport.GetDefaultPipelineConfigurations(ref driver, out var fragmented, out var sequenced, out var reliable);
                unreliableFragmentedPipeline = driver.CreatePipeline(fragmented);
                unreliableSequencedFragmentedPipeline = driver.CreatePipeline(sequenced);
                reliableSequencedPipeline = driver.CreatePipeline(reliable);
                return;
            }
#endif
            transport.CreateDriver(transport, out driver, out unreliableFragmentedPipeline, out unreliableSequencedFragmentedPipeline, out reliableSequencedPipeline);
        }
    }
}
