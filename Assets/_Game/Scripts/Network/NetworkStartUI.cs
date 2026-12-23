using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Network
{
    /// <summary>
    /// Developer menu, editor only: pick Host, Client or Server before connecting, without accounts or saving.
    /// Players of a real build use the login screen instead.
    /// After connecting the menu hides; the ToggleStatus action (F1) shows a small status panel.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public class NetworkStartUI : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        private const float ReferenceHeight = 1080f;
        private const float StatusRefreshInterval = 0.5f;
        private const string ListenOnAllInterfaces = "0.0.0.0";

        [SerializeField] private InputActionAsset controls;
        [SerializeField] private string defaultAddress = "127.0.0.1";

        private NetworkManager networkManager;
        private UnityTransport transport;
        private InputAction toggleStatusAction;

        private string addressField;
        private bool showStatus;
        private string statusText = string.Empty;
        private string lastMessage = string.Empty;
        private float nextStatusRefresh;

        private void Awake()
        {
            networkManager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            addressField = defaultAddress;

            if (controls != null)
            {
                toggleStatusAction = controls.FindAction("System/ToggleStatus", true);
            }
        }

        private void OnEnable()
        {
            if (toggleStatusAction != null)
            {
                toggleStatusAction.Enable();
            }
            networkManager.OnClientDisconnectCallback += HandleClientDisconnect;
        }

        private void OnDisable()
        {
            if (toggleStatusAction != null)
            {
                toggleStatusAction.Disable();
            }
            if (networkManager != null)
            {
                networkManager.OnClientDisconnectCallback -= HandleClientDisconnect;
            }
        }

        private void Update()
        {
            if (toggleStatusAction != null && toggleStatusAction.WasPressedThisFrame())
            {
                showStatus = !showStatus;
                nextStatusRefresh = 0f;
            }

            if (showStatus && IsRunning && Time.unscaledTime >= nextStatusRefresh)
            {
                nextStatusRefresh = Time.unscaledTime + StatusRefreshInterval;
                statusText = BuildStatusText();
            }
        }

        private bool IsRunning => networkManager.IsServer || networkManager.IsClient;

        /// <summary>Unity's automatic layout costs memory every frame, also while nothing is drawn: only on while this is open.</summary>
        private void LateUpdate()
        {
            useGUILayout = IsRunning ? showStatus : Application.isEditor;
        }

        private void OnGUI()
        {
            if (!useGUILayout)
            {
                return;
            }
            CityGame.Core.UiTheme.Begin();
            float scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            if (!IsRunning)
            {
#if UNITY_EDITOR
                DrawStartMenu();
#endif
            }
            else if (showStatus)
            {
                DrawStatus();
            }
        }

        private void DrawStartMenu()
        {
            GUILayout.BeginArea(new Rect(20f, 20f, 290f, 310f), GUI.skin.box);
            GUILayout.Label("Server address");
            addressField = GUILayout.TextField(CityGame.Core.TextPaste.Field("start_address", addressField, 64), 64);
            GUILayout.Label("Port " + transport.ConnectionData.Port);
            GUILayout.Space(6f);
            // Off: host-mode players get a ready-made test character at once (quick tests); on: the full creator.
            CityGame.Characters.CharacterService.HostCreator = GUILayout.Toggle(CityGame.Characters.CharacterService.HostCreator, " Character creator in host mode");

            if (GUILayout.Button("Host"))
            {
                ApplyAddress();
                Report(networkManager.StartHost(), "Host");
            }
            if (GUILayout.Button("Client"))
            {
                ApplyAddress();
                Report(networkManager.StartClient(), "Client");
            }
            if (GUILayout.Button("Server"))
            {
                ApplyAddress();
                Report(networkManager.StartServer(), "Server");
            }

            if (lastMessage.Length > 0)
            {
                GUILayout.Label(lastMessage);
            }
            GUILayout.EndArea();
        }

        private void DrawStatus()
        {
            GUILayout.BeginArea(new Rect(20f, 20f, 290f, 130f), GUI.skin.box);
            GUILayout.Label(statusText);
            if (GUILayout.Button("Disconnect"))
            {
                networkManager.Shutdown();
                lastMessage = "Disconnected.";
                ReleaseCursor();
            }
            GUILayout.EndArea();
        }

        private void ApplyAddress()
        {
            string address = string.IsNullOrWhiteSpace(addressField) ? defaultAddress : addressField.Trim();
            transport.SetConnectionData(address, transport.ConnectionData.Port, ListenOnAllInterfaces);
            lastMessage = string.Empty;
        }

        private void Report(bool started, string mode)
        {
            if (!started)
            {
                lastMessage = mode + " failed to start. See console.";
            }
        }

        private string BuildStatusText()
        {
            string mode = networkManager.IsHost ? "Host" : networkManager.IsServer ? "Server" : "Client";
            bool connected = networkManager.IsServer || networkManager.IsConnectedClient;
            return mode + (connected ? " - connected" : " - connecting...") + "\nPlayers: " + CountPlayers();
        }

        private int CountPlayers()
        {
            if (networkManager.IsServer)
            {
                // A dedicated server is not a client, so this is exactly the number of players.
                return networkManager.ConnectedClientsIds.Count;
            }

            int count = 0;
            foreach (NetworkObject networkObject in networkManager.SpawnManager.SpawnedObjectsList)
            {
                if (networkObject.IsPlayerObject)
                {
                    count++;
                }
            }
            return count;
        }

        private void HandleClientDisconnect(ulong clientId)
        {
            // On a client this fires for ourselves when the connection fails or the server goes away.
            if (!networkManager.IsServer && clientId == networkManager.LocalClientId)
            {
                string reason = networkManager.DisconnectReason;
                lastMessage = string.IsNullOrEmpty(reason) ? "Disconnected from server." : reason;
                ReleaseCursor();
            }
        }

        private static void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
