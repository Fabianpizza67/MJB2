using System;
using System.Text;
using CityGame.Economy;
using CityGame.Network;
using CityGame.Vehicles;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Phones
{
    /// <summary>
    /// The phone's two network messages (a request to the server, a section back) and the server side's start, stop and clock. In host
    /// mode it makes the phones itself, without saving; on the online server ServerHost has started the service from the store already.
    /// Phones do not need an object in the world, so nothing is added to the player prefab.
    /// </summary>
    public sealed class PhoneRunner : MonoBehaviour
    {
        private const string AskMessage = "CityPhoneAsk";
        private const string TellMessage = "CityPhoneTell";
        private const int MaxTellBytes = 1 << 18;
        private const float TickSeconds = 0.25f;

        private static PhoneRunner instance;

        private NetworkManager hooked;
        private bool serverRunning;
        private bool ownsService;
        private PhoneService served;
        private float nextTick;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null)
            {
                return;
            }
            GameObject go = new GameObject("PhoneRunner");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PhoneRunner>();
            VehicleService.OwnedChanged += OnOwnedChanged;
        }

        private void Update()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != hooked)
            {
                Unhook();
                hooked = manager;
                if (manager != null)
                {
                    manager.OnClientStarted += OnClientStarted;
                    manager.OnClientStopped += OnClientStopped;
                    manager.OnClientConnectedCallback += OnConnected;
                    manager.OnClientDisconnectCallback += OnDisconnected;
                }
            }
            if (manager == null)
            {
                return;
            }
            bool listening = manager.IsServer && manager.IsListening;
            if (listening && !serverRunning)
            {
                serverRunning = true;
                ownsService = !PhoneService.Exists;
                if (ownsService)
                {
                    PhoneService.Begin(null, null);
                    string problem = Application.isEditor ? PlayerConfigStore.LoadRuntime(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."))) : null;
                    if (problem != null)
                    {
                        Debug.LogWarning("[Phones] " + PlayerConfigStore.FileName + ": " + problem);
                    }
                }
                manager.CustomMessagingManager.RegisterNamedMessageHandler(AskMessage, OnAsked);
                Serve();
                foreach (ulong clientId in manager.ConnectedClientsIds)
                {
                    OnConnected(clientId);
                }
            }
            else if (!listening && serverRunning)
            {
                serverRunning = false;
                served = null;
                if (ownsService)
                {
                    PhoneService.End();
                }
            }
            if (serverRunning && Time.unscaledTime >= nextTick && PhoneService.Exists)
            {
                nextTick = Time.unscaledTime + TickSeconds;
                Serve();
                PhoneService.Current.Tick();
            }
        }

        private static void OnOwnedChanged(long ownerId)
        {
            if (PhoneService.Exists)
            {
                PhoneService.Current.CarsChanged(ownerId);
            }
        }

        private void Serve()
        {
            if (served != PhoneService.Current)
            {
                served = PhoneService.Current;
                served.Send = Tell;
            }
        }

        private void Unhook()
        {
            if (hooked != null)
            {
                hooked.OnClientStarted -= OnClientStarted;
                hooked.OnClientStopped -= OnClientStopped;
                hooked.OnClientConnectedCallback -= OnConnected;
                hooked.OnClientDisconnectCallback -= OnDisconnected;
            }
            hooked = null;
            serverRunning = false;
        }

        private void OnDestroy()
        {
            Unhook();
            VehicleService.OwnedChanged -= OnOwnedChanged;
        }

        // ---------------------------------------------------------------- server

        private void OnConnected(ulong clientId)
        {
            if (hooked == null || !hooked.IsServer || !serverRunning)
            {
                return;
            }
            PhoneEntry entry = PhoneService.Current.Find(clientId);
            if (entry == null && ownsService)
            {
                entry = PhoneService.Current.Admit(clientId, VehicleService.OwnerIdOf(clientId), PlayerAccounts.DisplayName(clientId), Wallets.PlayerAccount(clientId), null);
            }
            if (entry != null)
            {
                PhoneService.Current.SendMe(entry);
            }
        }

        private void OnDisconnected(ulong clientId)
        {
            if (hooked != null && hooked.IsServer && ownsService && PhoneService.Exists)
            {
                PhoneService.Current.Forget(clientId);
            }
        }

        private void OnAsked(ulong clientId, FastBufferReader reader)
        {
            if (!PhoneService.Exists)
            {
                return;
            }
            PhoneOp op = default;
            string json = null;
            bool good = reader.TryBeginRead(1);
            if (good)
            {
                reader.ReadValue(out byte code);
                op = (PhoneOp)code;
                good = TryReadText(reader, PhoneRequest.MaxBytes, out json);
            }
            if (!RpcGuard.Allow(clientId, op == PhoneOp.Cars || op == PhoneOp.BrandCars ? RpcGuard.Kind.Report : RpcGuard.Kind.Action))
            {
                return;
            }
            PhoneRequest request = good ? Parse<PhoneRequest>(json) : null;
            if (request == null || !PhoneService.Current.Request(clientId, op, request))
            {
                RpcGuard.Invalid(clientId, "phone request");
            }
        }

        private void Tell(ulong clientId, PhoneSection section, object view)
        {
            if (hooked == null || !hooked.IsServer || !hooked.ConnectedClients.ContainsKey(clientId))
            {
                return;
            }
            string json = JsonUtility.ToJson(view);
            if (hooked.IsHost && clientId == hooked.LocalClientId)
            {
                PhoneClient.Receive(section, json);
                return;
            }
            SendText(TellMessage, clientId, (byte)section, json);
        }

        // ---------------------------------------------------------------- client

        private void OnClientStarted()
        {
            PhoneClient.Clear();
            if (hooked != null && !hooked.IsServer)
            {
                hooked.CustomMessagingManager.RegisterNamedMessageHandler(TellMessage, OnTold);
            }
        }

        private void OnClientStopped(bool wasHost)
        {
            PhoneClient.Clear();
        }

        private void OnTold(ulong senderId, FastBufferReader reader)
        {
            if (senderId != NetworkManager.ServerClientId || !reader.TryBeginRead(1))
            {
                return;
            }
            reader.ReadValue(out byte section);
            if (TryReadText(reader, MaxTellBytes, out string json))
            {
                PhoneClient.Receive((PhoneSection)section, json);
            }
        }

        /// <summary>The local player asks the server something. False when there is no connection.</summary>
        public static bool Ask(PhoneOp op, PhoneRequest request)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsConnectedClient || instance == null)
            {
                return false;
            }
            if (manager.IsHost)
            {
                // The same JSON copy as over the network, so the host cannot share objects with the server side by accident.
                PhoneRequest copy = Parse<PhoneRequest>(JsonUtility.ToJson(request));
                return PhoneService.Exists && PhoneService.Current.Request(manager.LocalClientId, op, copy);
            }
            instance.hooked = manager;
            instance.SendText(AskMessage, NetworkManager.ServerClientId, (byte)op, JsonUtility.ToJson(request));
            return true;
        }

        // ---------------------------------------------------------------- shared

        private void SendText(string message, ulong clientId, byte code, string json)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            using (FastBufferWriter writer = new FastBufferWriter(bytes.Length + 8, Allocator.Temp))
            {
                writer.WriteValueSafe(code);
                writer.WriteValueSafe(bytes.Length);
                writer.WriteBytesSafe(bytes);
                hooked.CustomMessagingManager.SendNamedMessage(message, clientId, writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        private static bool TryReadText(FastBufferReader reader, int maxBytes, out string text)
        {
            text = null;
            if (!reader.TryBeginRead(sizeof(int)))
            {
                return false;
            }
            reader.ReadValue(out int length);
            if (length < 0 || length > maxBytes || !reader.TryBeginRead(length))
            {
                return false;
            }
            byte[] bytes = new byte[length];
            reader.ReadBytes(ref bytes, length);
            text = Encoding.UTF8.GetString(bytes);
            return true;
        }

        private static T Parse<T>(string json) where T : class
        {
            try
            {
                return JsonUtility.FromJson<T>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
