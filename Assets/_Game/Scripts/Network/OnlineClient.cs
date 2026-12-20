using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using CityGame.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.Networking;

namespace CityGame.Network
{
    /// <summary>
    /// The client's way to the online server: register or log in over HTTPS, then open the game connection with the
    /// single-use token that came back. Passwords only ever go to the HTTPS address and are not kept.
    /// Nothing here puts the server's address in a message or log.
    /// </summary>
    public class OnlineClient : MonoBehaviour, Core.IVisualOnly
    {
        public enum Phase
        {
            /// <summary>At the login screen.</summary>
            Idle,
            /// <summary>Waiting for the login server.</summary>
            Asking,
            /// <summary>Opening the game connection.</summary>
            Connecting,
            /// <summary>In the world.</summary>
            Online
        }

        private const string CannotReach = "Cannot reach the server. Check your internet connection and try again.";
        private const int RequestTimeoutSeconds = 20;
        private const int ConnectAttempts = 10;

        private NetworkManager network;
        private bool leaving;

        public static OnlineClient Instance { get; private set; }

        public Phase State { get; private set; }

        /// <summary>The text to show at the login screen (why something failed, or that it worked).</summary>
        public string Message { get; private set; } = string.Empty;

        /// <summary>Code of the last answer, see AuthCodes.</summary>
        public string LastCode { get; private set; } = string.Empty;

        public static bool IsOnline => Instance != null && Instance.State == Phase.Online;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void ClearMessage()
        {
            Message = string.Empty;
            LastCode = string.Empty;
        }

        /// <summary>Creates an account. True when it was created.</summary>
        public async Task<bool> Register(string inviteCode, string username, string password, string email, bool acceptRules)
        {
            AuthResponse response = await Ask("/register", new AuthRequest
            {
                protocol = GameVersion.Protocol, username = username, password = password, email = email, invite_code = inviteCode, accept_rules = acceptRules ? GameVersion.Rules : 0
            });
            State = Phase.Idle;
            return response.ok;
        }

        /// <summary>Logs in and connects. True when the game connection is being opened.</summary>
        public async Task<bool> Login(string username, string password, bool acceptRules)
        {
            AuthResponse response = await Ask("/login", new AuthRequest
            {
                protocol = GameVersion.Protocol, username = username, password = password, accept_rules = acceptRules ? GameVersion.Rules : 0
            });
            if (!response.ok)
            {
                State = Phase.Idle;
                return false;
            }
            return await Connect(response.token);
        }

        private async Task<AuthResponse> Ask(string path, AuthRequest body)
        {
            State = Phase.Asking;
            Message = string.Empty;
            AuthResponse response = await Post(AuthUrl() + path, body);
            LastCode = response.code;
            Message = response.message ?? string.Empty;
            return response;
        }

        private static async Task<AuthResponse> Post(string url, AuthRequest body)
        {
            using (UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = RequestTimeoutSeconds;
                // A login must never be forwarded to another address.
                request.redirectLimit = 0;
                await request.SendWebRequest();
                AuthResponse response = null;
                if (request.result == UnityWebRequest.Result.Success || request.result == UnityWebRequest.Result.ProtocolError)
                {
                    try
                    {
                        response = JsonUtility.FromJson<AuthResponse>(request.downloadHandler.text);
                    }
                    catch (ArgumentException)
                    {
                        // An error page from a proxy instead of our server: treated as unreachable.
                    }
                }
                if (response == null || string.IsNullOrEmpty(response.code))
                {
                    response = new AuthResponse { ok = false, code = AuthCodes.Unavailable, message = CannotReach };
                }
                return response;
            }
        }

        private async Task<bool> Connect(string token)
        {
            State = Phase.Connecting;
            IPAddress address = await Resolve(GameHost());
            network = NetworkManager.Singleton;
            if (address == null || network == null || network.IsListening)
            {
                Fail(CannotReach);
                return false;
            }
            UnityTransport transport = network.GetComponent<UnityTransport>();
            transport.MaxConnectAttempts = ConnectAttempts;
            transport.SetConnectionData(address.ToString(), GamePort());
            network.NetworkConfig.ConnectionApproval = true;
            network.NetworkConfig.ConnectionData = ConnectPayload.Write(GameVersion.Protocol, token);
            network.OnClientConnectedCallback += OnConnected;
            network.OnClientStopped += OnStopped;
            leaving = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            BadNetwork.Forget();
#endif
            if (network.StartClient())
            {
                return true;
            }
            Unhook();
            Fail(CannotReach);
            return false;
        }

        /// <summary>Leaves the world; the server saves the player when the connection closes.</summary>
        public void Logout()
        {
            if (network != null && State != Phase.Idle)
            {
                leaving = true;
                network.Shutdown();
            }
        }

        private void OnConnected(ulong clientId)
        {
            if (clientId == network.LocalClientId)
            {
                State = Phase.Online;
                Message = string.Empty;
            }
        }

        private void OnStopped(bool wasHost)
        {
            bool wasOnline = State == Phase.Online;
            // Texts in square brackets come from the network library itself and mean nothing to a player.
            string reason = network.DisconnectReason;
            Unhook();
            if (leaving)
            {
                Fail("You are logged out.");
            }
            else if (!string.IsNullOrEmpty(reason) && reason[0] != '[')
            {
                Fail(reason);
            }
            else
            {
                Fail(wasOnline ? "The connection to the server was lost." : CannotReach);
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Unhook()
        {
            network.OnClientConnectedCallback -= OnConnected;
            network.OnClientStopped -= OnStopped;
            // Back to what the development host mode expects.
            network.NetworkConfig.ConnectionApproval = false;
            network.NetworkConfig.ConnectionData = new byte[0];
        }

        private void Fail(string message)
        {
            State = Phase.Idle;
            Message = message;
        }

        private static async Task<IPAddress> Resolve(string host)
        {
            if (IPAddress.TryParse(host, out IPAddress literal))
            {
                return literal;
            }
            try
            {
                IPAddress[] addresses = await Dns.GetHostAddressesAsync(host);
                return Array.Find(addresses, a => a.AddressFamily == AddressFamily.InterNetwork) ?? (addresses.Length > 0 ? addresses[0] : null);
            }
            catch (SocketException)
            {
                return null;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private static string AuthUrl()
        {
            EndpointOverride other = EndpointOverride.Find();
            return other != null ? other.auth_url : ServerEndpoint.AuthUrl;
        }

        private static string GameHost()
        {
            EndpointOverride other = EndpointOverride.Find();
            return other != null ? other.game_host : ServerEndpoint.GameHost;
        }

        private static ushort GamePort()
        {
            EndpointOverride other = EndpointOverride.Find();
            return other != null ? other.game_port : ServerEndpoint.GamePort;
        }
#else
        private static string AuthUrl()
        {
            return ServerEndpoint.AuthUrl;
        }

        private static string GameHost()
        {
            return ServerEndpoint.GameHost;
        }

        private static ushort GamePort()
        {
            return ServerEndpoint.GamePort;
        }
#endif
    }
}
