using System.Text;
using CityGame.Player;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Keeps the car service in step with the network on every kind of start: in host mode it starts a service without saving; on the
    /// online server ServerHost has started one with the database already. Once the server listens every stored car is spawned. Riders
    /// who disconnect are taken out of their seat at once, cars are saved every minute, and every client gets the server's
    /// vehicles.config.json (prediction must use the same numbers), again after reloadconfig.
    /// </summary>
    public sealed class VehicleRunner : MonoBehaviour
    {
        public const string ConfigMessage = "CityVehicleConfig";
        private const float SaveInterval = 60f;

        private static VehicleRunner instance;

        private NetworkManager hooked;
        private bool serverRunning;
        private bool ownsService;
        private float nextSave;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null)
            {
                return;
            }
            GameObject go = new GameObject("VehicleRunner");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<VehicleRunner>();
        }

        private void Update()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != hooked)
            {
                Unhook();
                if (manager != null)
                {
                    Hook(manager);
                }
            }
            if (manager == null)
            {
                return;
            }
            if (manager.IsListening && !VehicleTestArea.Built)
            {
                VehicleTestArea.Ensure();
            }
            bool listening = manager.IsServer && manager.IsListening;
            if (listening && !serverRunning)
            {
                StartServerSide(manager);
            }
            else if (!listening && serverRunning)
            {
                StopServerSide();
            }
            if (serverRunning && VehicleService.Exists)
            {
                VehicleService.Current.Tick();
            }
            if (serverRunning && VehicleService.Exists && Time.unscaledTime >= nextSave)
            {
                nextSave = Time.unscaledTime + SaveInterval;
                VehicleService.Current.SaveAll(false);
            }
        }

        private void Hook(NetworkManager manager)
        {
            hooked = manager;
            manager.OnClientStarted += OnClientStarted;
            manager.OnClientConnectedCallback += OnClientConnected;
            VehicleConfigStore.Changed += OnConfigChanged;
            PlayerController.ServerLeaving += OnPlayerLeaving;
        }

        private void Unhook()
        {
            if (hooked != null)
            {
                hooked.OnClientStarted -= OnClientStarted;
                hooked.OnClientConnectedCallback -= OnClientConnected;
                if (hooked.CustomMessagingManager != null)
                {
                    hooked.CustomMessagingManager.UnregisterNamedMessageHandler(ConfigMessage);
                }
            }
            VehicleConfigStore.Changed -= OnConfigChanged;
            PlayerController.ServerLeaving -= OnPlayerLeaving;
            hooked = null;
        }

        private void OnDestroy()
        {
            Unhook();
        }

        private void StartServerSide(NetworkManager manager)
        {
            serverRunning = true;
            nextSave = Time.unscaledTime + SaveInterval;
            if (!VehicleService.Exists)
            {
                // Host mode: cars live as long as the session, nothing is saved.
                VehicleService.Begin(null, null);
                ownsService = true;
            }
            VehicleService.Current.SpawnAll();
            if (VehicleWorldNet.Instance == null)
            {
                GameObject prefab = Resources.Load<GameObject>(VehicleWorldNet.PrefabResource);
                if (prefab != null)
                {
                    Instantiate(prefab).GetComponent<NetworkObject>().Spawn(true);
                }
                else
                {
                    Debug.LogError("[Vehicles] Resources/" + VehicleWorldNet.PrefabResource + ".prefab is missing (run City/Vehicles/Build Vehicle Assets).");
                }
            }
        }

        private void StopServerSide()
        {
            serverRunning = false;
            if (ownsService)
            {
                VehicleService.End();
                ownsService = false;
            }
        }

        private void OnPlayerLeaving(ulong clientId, Vector3 position, float yaw)
        {
            if (VehicleService.Exists)
            {
                VehicleService.Current.PlayerLeft(clientId);
            }
        }

        // ---------------------------------------------------------------- config to clients

        private void OnClientStarted()
        {
            if (hooked != null && !hooked.IsServer && hooked.CustomMessagingManager != null)
            {
                hooked.CustomMessagingManager.RegisterNamedMessageHandler(ConfigMessage, OnConfigReceived);
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            if (hooked != null && hooked.IsServer && clientId != NetworkManager.ServerClientId)
            {
                SendConfig(clientId);
            }
        }

        private void OnConfigChanged()
        {
            if (hooked == null || !hooked.IsServer || !hooked.IsListening)
            {
                return;
            }
            foreach (ulong clientId in hooked.ConnectedClientsIds)
            {
                if (clientId != NetworkManager.ServerClientId)
                {
                    SendConfig(clientId);
                }
            }
        }

        private void SendConfig(ulong clientId)
        {
            string json = VehicleConfigStore.Json;
            int size = Encoding.UTF8.GetByteCount(json) + 16;
            using (FastBufferWriter writer = new FastBufferWriter(size, Allocator.Temp))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                writer.WriteValueSafe(bytes.Length);
                writer.WriteBytesSafe(bytes);
                hooked.CustomMessagingManager.SendNamedMessage(ConfigMessage, clientId, writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        private void OnConfigReceived(ulong senderId, FastBufferReader reader)
        {
            if (senderId != NetworkManager.ServerClientId)
            {
                return;
            }
            reader.ReadValueSafe(out int length);
            if (length <= 0 || length > 1 << 20 || !reader.TryBeginRead(length))
            {
                Debug.LogWarning("[Vehicles] The server sent a broken vehicle config.");
                return;
            }
            byte[] bytes = new byte[length];
            reader.ReadBytes(ref bytes, length);
            string json = Encoding.UTF8.GetString(bytes);
            if (json == VehicleConfigStore.Json)
            {
                return;
            }
            if (!VehicleConfigStore.Apply(json, out string error))
            {
                Debug.LogWarning("[Vehicles] The server's vehicle config could not be used: " + error);
            }
        }
    }
}
