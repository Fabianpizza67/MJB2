using System.Collections.Generic;
using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Shop
{
    /// <summary>
    /// Server-run doors of the shop: the automatic sliding front door (opens while a player or NPC is within
    /// the sensor radius) and the swinging "Staff only" door to the storage room (only staff may open it,
    /// it closes again by itself). Every peer animates the door leaves from the synced state, and the
    /// server's colliders are what block movement.
    /// </summary>
    public class ShopDoors : NetworkBehaviour
    {
        private const float SensorInterval = 0.1f;

        /// <summary>Extra transforms that open the front door (NPCs register here on the server).</summary>
        public static readonly List<Transform> ExtraOpeners = new List<Transform>();

        [Header("Front sliding door")]
        [SerializeField] private Transform frontLeft;
        [SerializeField] private Transform frontRight;
        [SerializeField] private Transform frontSensor;
        [SerializeField] private float sensorRadius = 2.5f;
        [SerializeField] private float closedOffset = 0.5f;
        [SerializeField] private float openOffset = 1.45f;
        [SerializeField] private float slideSpeed = 2.4f;

        [Header("Staff door")]
        [SerializeField] private Transform staffPivot;
        [SerializeField] private Collider staffPanel;
        [SerializeField] private float staffOpenAngle = -95f;
        [SerializeField] private float swingSpeed = 220f;
        [SerializeField] private float staffAutoCloseSeconds = 5f;
        [SerializeField, Tooltip("The staff door never closes while someone is this close (no trapping players in it).")]
        private float staffClearRadius = 1.3f;

        private readonly NetworkVariable<bool> frontOpen = new NetworkVariable<bool>();
        private readonly NetworkVariable<bool> staffOpen = new NetworkVariable<bool>();

        private float sensorTimer;
        private float staffOpenedAt;

        /// <summary>Server: decides who may open the staff door. Set by the shop; null means nobody.</summary>
        public System.Func<ulong, bool> StaffAccess { get; set; }

        public bool FrontOpen => frontOpen.Value;
        public bool StaffOpen => staffOpen.Value;
        public Vector3 SensorPosition => frontSensor.position;
        public Collider StaffPanel => staffPanel;

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                UpdateServer();
            }
            Animate(Time.deltaTime);
        }

        private void UpdateServer()
        {
            sensorTimer -= Time.deltaTime;
            if (sensorTimer > 0f)
            {
                return;
            }
            sensorTimer = SensorInterval;

            bool someoneAtFront = AnyoneNear(frontSensor.position, sensorRadius);
            if (frontOpen.Value != someoneAtFront)
            {
                frontOpen.Value = someoneAtFront;
            }

            if (staffOpen.Value && Time.time - staffOpenedAt > staffAutoCloseSeconds
                && !AnyoneNear(staffPanel.bounds.center, staffClearRadius))
            {
                staffOpen.Value = false;
            }
        }

        private void Animate(float deltaTime)
        {
            float target = frontOpen.Value ? openOffset : closedOffset;
            Vector3 left = frontLeft.localPosition;
            Vector3 right = frontRight.localPosition;
            left.x = Mathf.MoveTowards(left.x, -target, slideSpeed * deltaTime);
            right.x = Mathf.MoveTowards(right.x, target, slideSpeed * deltaTime);
            frontLeft.localPosition = left;
            frontRight.localPosition = right;

            float angle = staffOpen.Value ? staffOpenAngle : 0f;
            Quaternion targetRotation = Quaternion.Euler(0f, angle, 0f);
            staffPivot.localRotation = Quaternion.RotateTowards(staffPivot.localRotation, targetRotation, swingSpeed * deltaTime);
        }

        /// <summary>Server: true when a player or a registered NPC stands within radius (flat distance).</summary>
        public bool AnyoneNear(Vector3 point, float radius)
        {
            float radiusSquared = radius * radius;
            IReadOnlyList<NetworkClient> clients = NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                NetworkObject player = clients[i].PlayerObject;
                if (player != null && FlatDistanceSquared(player.transform.position, point) <= radiusSquared)
                {
                    return true;
                }
            }
            for (int i = 0; i < ExtraOpeners.Count; i++)
            {
                if (ExtraOpeners[i] != null && FlatDistanceSquared(ExtraOpeners[i].position, point) <= radiusSquared)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Client: asks the server to open or close the staff door.</summary>
        public void RequestToggleStaffDoor()
        {
            ToggleStaffDoorRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ToggleStaffDoorRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !ServerChecks.CanReach(sender, staffPanel))
            {
                return;
            }
            if (StaffAccess == null || !StaffAccess(sender))
            {
                PlayerMessages.Send(sender, "Staff only. Only the shop owner can open this door.");
                return;
            }
            staffOpen.Value = !staffOpen.Value;
            staffOpenedAt = Time.time;
        }

        private static float FlatDistanceSquared(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;
            return x * x + z * z;
        }
    }
}
