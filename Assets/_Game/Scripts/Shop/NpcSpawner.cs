using System.Collections.Generic;
using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Shop
{
    /// <summary>
    /// Server: brings one NPC customer at a time. While no NPC exists and a player is within 40 m of the shop,
    /// a 60-120 s countdown runs; then the NPC appears at a street point that is outside every player's
    /// (widened) camera view. F6 in editor / development builds spawns one right away.
    /// </summary>
    public class NpcSpawner : NetworkBehaviour
    {
        private const float SightMargin = 10f;
        private const float MinPlayerDistance = 6f;
        private const float RetrySeconds = 2f;
        private const float NearShopDistance = 45f;

        [SerializeField] private ShopController shop;
        [SerializeField] private NetworkObject npcPrefab;
        [SerializeField] private InputActionAsset controls;
        [SerializeField] private Transform counterSpot;
        [SerializeField] private Transform[] streetPoints = new Transform[0];
        [SerializeField] private float playerRadius = 40f;
        [SerializeField] private Vector2 intervalSeconds = new Vector2(60f, 120f);

        private readonly List<int> candidates = new List<int>();
        private NpcCustomer current;
        private float countdown;
        private InputAction spawnAction;
        private System.Random random;

        /// <summary>Server: the NPC currently in the world, or null.</summary>
        public NpcCustomer Current => current;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                random = new System.Random(System.Environment.TickCount);
                ResetCountdown();
            }
            if (IsClient && Debug.isDebugBuild && controls != null)
            {
                spawnAction = controls.FindAction("System/DebugSpawnNpc", false);
                spawnAction?.Enable();
            }
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && current != null && current.IsSpawned)
            {
                current.NetworkObject.Despawn(true);
            }
            current = null;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }
            if (spawnAction != null && spawnAction.WasPressedThisFrame())
            {
                DebugSpawnRpc();
            }
            if (!IsServer || current != null || !shop.IsSpawned)
            {
                return;
            }
            if (!AnyPlayerNear())
            {
                return;
            }
            countdown -= Time.deltaTime;
            if (countdown > 0f)
            {
                return;
            }
            if (TrySpawn(false) == null)
            {
                countdown = RetrySeconds;
            }
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void DebugSpawnRpc(RpcParams rpcParams = default)
        {
            if (!Debug.isDebugBuild)
            {
                return;
            }
            ulong sender = rpcParams.Receive.SenderClientId;
            if (current != null)
            {
                PlayerMessages.Send(sender, "Debug: an NPC customer is already in the street.");
                return;
            }
            NpcCustomer npc = TrySpawn(true);
            PlayerMessages.Send(sender, npc != null ? "Debug: NPC customer spawned." : "Debug: no street point to spawn at.");
        }

        /// <summary>Server: spawns the NPC at a hidden street point (forced: the best point even if none is hidden).</summary>
        public NpcCustomer TrySpawn(bool forced)
        {
            if (current != null || npcPrefab == null)
            {
                return null;
            }
            int point = PickHiddenPoint(null);
            if (point < 0 && forced)
            {
                point = FarthestPoint(shop.Doors.SensorPosition);
            }
            if (point < 0)
            {
                return null;
            }

            Transform spawn = streetPoints[point];
            NetworkObject instance = Instantiate(npcPrefab, spawn.position, spawn.rotation);
            instance.Spawn(true);
            current = instance.GetComponent<NpcCustomer>();
            current.Begin(shop, this, counterSpot, random.Next());
            return current;
        }

        /// <summary>Server: a street point to walk out to, hidden from every player if possible.</summary>
        public Vector3 PickExitPoint(Vector3 from)
        {
            int point = PickHiddenPoint(from);
            if (point < 0)
            {
                point = FarthestPoint(from);
            }
            return point >= 0 ? streetPoints[point].position : from;
        }

        /// <summary>Server: the NPC is about to despawn.</summary>
        public void OnNpcGone(NpcCustomer npc)
        {
            if (current == npc)
            {
                current = null;
                ResetCountdown();
            }
        }

        private int PickHiddenPoint(Vector3? awayFrom)
        {
            candidates.Clear();
            for (int i = 0; i < streetPoints.Length; i++)
            {
                Vector3 position = streetPoints[i].position;
                if (awayFrom.HasValue && (position - awayFrom.Value).sqrMagnitude < 25f)
                {
                    continue;
                }
                if (PlayerWithin(position, MinPlayerDistance))
                {
                    continue;
                }
                Bounds body = new Bounds(position + Vector3.up * 0.9f, new Vector3(1f, 2f, 1f));
                if (!PlayerSight.AnyPlayerSees(body, SightMargin))
                {
                    candidates.Add(i);
                }
            }
            if (candidates.Count == 0)
            {
                return -1;
            }
            // Prefer hidden points near the shop so the customer does not walk for minutes.
            int nearCount = 0;
            Vector3 door = shop.Doors.SensorPosition;
            for (int i = 0; i < candidates.Count; i++)
            {
                if ((streetPoints[candidates[i]].position - door).sqrMagnitude <= NearShopDistance * NearShopDistance)
                {
                    candidates[nearCount] = candidates[i];
                    nearCount++;
                }
            }
            return candidates[random.Next(nearCount > 0 ? nearCount : candidates.Count)];
        }

        private int FarthestPoint(Vector3 from)
        {
            int best = -1;
            float bestDistance = -1f;
            for (int i = 0; i < streetPoints.Length; i++)
            {
                float distance = (streetPoints[i].position - from).sqrMagnitude;
                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }
            return best;
        }

        private bool AnyPlayerNear()
        {
            return PlayerWithin(shop.Doors.SensorPosition, playerRadius);
        }

        private bool PlayerWithin(Vector3 point, float radius)
        {
            IReadOnlyList<NetworkClient> clients = NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                NetworkObject player = clients[i].PlayerObject;
                if (player != null && (player.transform.position - point).sqrMagnitude <= radius * radius)
                {
                    return true;
                }
            }
            return false;
        }

        private void ResetCountdown()
        {
            float t = random != null ? (float)random.NextDouble() : 0.5f;
            countdown = Mathf.Lerp(intervalSeconds.x, intervalSeconds.y, t);
        }
    }
}
