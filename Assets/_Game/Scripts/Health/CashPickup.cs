using CityGame.Economy;
using CityGame.Network;
using CityGame.Phones;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Health
{
    /// <summary>Cash on the ground. Anybody near can take all of it; after a few minutes it is gone. The server decides who was first.</summary>
    public sealed class CashPickup : NetworkBehaviour
    {
        public const string PrefabResource = "Health/CashPickup";
        private const float GroundSearch = 6f;

        private readonly NetworkVariable<long> cents = new NetworkVariable<long>();

        /// <summary>Server: the amount until it is spawned.</summary>
        private long dropped;

        /// <summary>Server: how much of it is stolen. That goes to whoever picks it up.</summary>
        private long stolen;

        private Collider box;
        private float goneAt;
        private string prompt;

        /// <summary>Cached: the amount never changes.</summary>
        public string Prompt => prompt;

        public long Cents => cents.Value;

        /// <summary>Server: takes the cash from the account and puts it on the ground below the place. False when nothing was taken.</summary>
        public static bool Drop(string account, long amount, Vector3 position)
        {
            GameObject prefab = Resources.Load<GameObject>(PrefabResource);
            if (prefab == null)
            {
                Debug.LogError("[Health] Resources/" + PrefabResource + ".prefab is missing (run City/Build Health Assets).");
                return false;
            }
            if (!Wallets.Service.TryTransfer(account, MoneyKind.Cash, Wallets.External, MoneyKind.Cash, amount, "dropped cash"))
            {
                return false;
            }
            long stolen = DirtyCash.Dropped != null ? DirtyCash.Dropped() : 0;
            if (Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, GroundSearch, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                position = hit.point;
            }
            CashPickup pickup = Instantiate(prefab, position, Quaternion.identity).GetComponent<CashPickup>();
            pickup.dropped = amount;
            pickup.stolen = stolen;
            pickup.goneAt = Time.unscaledTime + PlayerConfigStore.Current.health.cash_pickup_seconds;
            pickup.NetworkObject.Spawn(true);
            return true;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                cents.Value = dropped;
            }
            box = GetComponent<Collider>();
            prompt = "Pick up " + Money.Format(cents.Value);
        }

        private void Update()
        {
            if (IsServer && IsSpawned && Time.unscaledTime >= goneAt)
            {
                NetworkObject.Despawn(true);
            }
        }

        /// <summary>The local player wants it.</summary>
        public void Ask()
        {
            TakeRpc();
        }

        [Rpc(SendTo.Server)]
        private void TakeRpc(RpcParams rpcParams = default)
        {
            ulong clientId = rpcParams.Receive.SenderClientId;
            if (RpcGuard.Allow(clientId, RpcGuard.Kind.Action))
            {
                ServerTake(clientId);
            }
        }

        /// <summary>Server: gives the cash to a player who is near and on their feet.</summary>
        public bool ServerTake(ulong clientId)
        {
            if (!IsSpawned || PlayerHealth.IsCollapsed(clientId) || !ServerChecks.CanReach(clientId, box))
            {
                return false;
            }
            long amount = cents.Value;
            string account = Wallets.PlayerAccount(clientId);
            if (!Wallets.Service.AddCash(account, amount, "found cash"))
            {
                return false;
            }
            DirtyCash.Found?.Invoke(account, stolen);
            NetworkObject.Despawn(true);
            PlayerMessages.Send(clientId, "You picked up " + Money.Format(amount) + ".");
            return true;
        }
    }
}
