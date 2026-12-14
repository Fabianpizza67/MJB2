using CityGame.Network;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Player
{
    /// <summary>
    /// Server-authoritative movement.
    /// The owner only samples input and sends it to the server once per network tick.
    /// The server validates it, moves the CharacterController and the server-authority
    /// NetworkTransform replicates the result to every client.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(NetworkTransform))]
    public class PlayerController : NetworkBehaviour
    {
        private const string SpawnPointName = "SpawnPoint";
        private const float GroundStickVelocity = 2f;
        private const float GoldenAngle = 137.5f;

        [SerializeField] private InputActionAsset controls;
        [SerializeField] private PlayerView view;

        [Header("Movement (server)")]
        [SerializeField] private float walkSpeed = 4f;
        [SerializeField] private float sprintSpeed = 6.5f;
        [SerializeField] private float jumpHeight = 1.1f;
        [SerializeField] private float gravity = 20f;
        [SerializeField, Tooltip("Players spawn spread out around the spawn point.")]
        private float spawnSpread = 1.5f;
        [SerializeField, Tooltip("Below this height the player is put back at the spawn point.")]
        private float killHeight = -50f;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Automatic test clients walk with this (see AutoClient).</summary>
        public static Vector2 TestMove { get; set; }
#endif

        /// <summary>A place to put a player instead of the default spawn point. False = use the spawn point.</summary>
        public delegate bool SpawnOverride(ulong clientId, out Vector3 position, out float yaw);

        /// <summary>Online server: the saved position of a returning player. Null in host mode.</summary>
        public static SpawnOverride SavedSpawn { get; set; }

        /// <summary>Server: raised just before a player leaves the world (client id, position, yaw).</summary>
        public static event System.Action<ulong, Vector3, float> ServerLeaving;

        private CharacterController characterController;
        private NetworkTransform networkTransform;

        // Owner side.
        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction sprintAction;
        private bool jumpQueued;

        // Server side: latest validated input and simulation state.
        private Vector2 serverMove;
        private float serverYaw;
        private bool serverSprint;
        private bool serverJump;
        private float verticalVelocity;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            networkTransform = GetComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            PlayerRegistry.Add(OwnerClientId, NetworkObject);
            if (IsServer)
            {
                if (SavedSpawn != null && SavedSpawn(OwnerClientId, out Vector3 savedPosition, out float savedYaw))
                {
                    Place(savedPosition, savedYaw, false);
                }
                else
                {
                    PlaceAtSpawnPoint(false);
                }
            }
            else
            {
                // Only the server simulates; clients just display the replicated transform.
                characterController.enabled = false;
            }

            if (IsOwner)
            {
                moveAction = controls.FindAction("Player/Move", true);
                jumpAction = controls.FindAction("Player/Jump", true);
                sprintAction = controls.FindAction("Player/Sprint", true);
                moveAction.Enable();
                jumpAction.Enable();
                sprintAction.Enable();
                NetworkManager.NetworkTickSystem.Tick += SendInputOnTick;
            }
        }

        public override void OnNetworkDespawn()
        {
            PlayerRegistry.Remove(OwnerClientId, NetworkObject);
            if (IsServer)
            {
                ServerLeaving?.Invoke(OwnerClientId, transform.position, transform.eulerAngles.y);
            }
            if (!IsOwner)
            {
                return;
            }

            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null)
            {
                NetworkManager.NetworkTickSystem.Tick -= SendInputOnTick;
            }
            moveAction.Disable();
            jumpAction.Disable();
            sprintAction.Disable();
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsOwner && view.HasControl && jumpAction.WasPressedThisFrame())
            {
                // Remember the press until the next tick so short taps are never lost.
                jumpQueued = true;
            }

            if (IsServer)
            {
                Simulate(Time.deltaTime);
            }
        }

        private void LateUpdate()
        {
            if (IsSpawned && IsOwner)
            {
                bool wants = view.HasControl && moveAction.ReadValue<Vector2>() != Vector2.zero;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                wants |= TestMove != Vector2.zero;
#endif
                MoveDelayMeter.Local.Sample(wants, transform.position, Time.frameCount, Time.unscaledTime, Time.unscaledDeltaTime);
            }
        }

        private void SendInputOnTick()
        {
            Vector2 move = Vector2.zero;
            bool sprint = false;
            if (view.HasControl)
            {
                move = moveAction.ReadValue<Vector2>();
                sprint = sprintAction.IsPressed();
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (TestMove != Vector2.zero)
            {
                move = TestMove;
            }
#endif
            SubmitInputServerRpc(move, view.Yaw, jumpQueued, sprint);
            jumpQueued = false;
        }

        [ServerRpc]
        private void SubmitInputServerRpc(Vector2 move, float yaw, bool jump, bool sprint, ServerRpcParams rpcParams = default)
        {
            // Never trust the client: only the owner may drive this player and values must be sane.
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId || !RpcGuard.Allow(sender, RpcGuard.Kind.Input))
            {
                return;
            }
            if (!IsFinite(move.x) || !IsFinite(move.y) || !IsFinite(yaw))
            {
                RpcGuard.Invalid(sender, "movement");
                return;
            }

            serverMove = Vector2.ClampMagnitude(move, 1f);
            serverYaw = Mathf.Repeat(yaw, 360f);
            serverSprint = sprint;
            serverJump |= jump;
        }

        private void Simulate(float deltaTime)
        {
            transform.rotation = Quaternion.Euler(0f, serverYaw, 0f);

            Vector3 wishDirection = transform.right * serverMove.x + transform.forward * serverMove.y;
            float speed = serverSprint ? sprintSpeed : walkSpeed;

            bool grounded = characterController.isGrounded;
            if (grounded && verticalVelocity < 0f)
            {
                verticalVelocity = -GroundStickVelocity;
            }
            if (serverJump && grounded)
            {
                verticalVelocity = Mathf.Sqrt(2f * jumpHeight * gravity);
            }
            serverJump = false;

            verticalVelocity -= gravity * deltaTime;

            Vector3 velocity = wishDirection * speed;
            velocity.y = verticalVelocity;
            characterController.Move(velocity * deltaTime);

            if (transform.position.y < killHeight)
            {
                PlaceAtSpawnPoint(true);
            }
        }

        /// <summary>Server only: moves the player instantly (used by tests and future respawns).</summary>
        public void ServerTeleport(Vector3 position, float yaw)
        {
            if (!IsServer)
            {
                return;
            }
            serverYaw = yaw;
            serverMove = Vector2.zero;
            verticalVelocity = 0f;
            characterController.enabled = false;
            networkTransform.Teleport(position, Quaternion.Euler(0f, yaw, 0f), transform.localScale);
            characterController.enabled = true;
        }

        private void PlaceAtSpawnPoint(bool teleport)
        {
            Vector3 position = Vector3.zero;
            float spawnYaw = 0f;

            GameObject spawnPoint = GameObject.Find(SpawnPointName);
            if (spawnPoint != null)
            {
                position = spawnPoint.transform.position;
                spawnYaw = spawnPoint.transform.eulerAngles.y;
            }

            if (OwnerClientId > 0)
            {
                float angle = OwnerClientId * GoldenAngle * Mathf.Deg2Rad;
                position += new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spawnSpread;
            }

            Place(position, spawnYaw, teleport);
        }

        private void Place(Vector3 position, float yaw, bool teleport)
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            serverYaw = yaw;
            serverMove = Vector2.zero;
            verticalVelocity = 0f;

            characterController.enabled = false;
            if (teleport)
            {
                networkTransform.Teleport(position, rotation, transform.localScale);
            }
            else
            {
                transform.SetPositionAndRotation(position, rotation);
            }
            characterController.enabled = true;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
