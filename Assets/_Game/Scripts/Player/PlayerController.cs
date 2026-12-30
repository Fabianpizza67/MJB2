using CityGame.Characters;
using CityGame.Network;
using CityGame.Player.Deck;
using CityGame.Player.Movement;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Player
{
    /// <summary>
    /// The walking player. The server decides where everybody is; the own player moves at once on the own screen
    /// (prediction) and is corrected when the server disagrees. This file: settings, input, coming and going, and
    /// placing. PlayerController.Moving.cs: prediction, the server's side and showing other players.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public partial class PlayerController : NetworkBehaviour
    {
        private const string SpawnPointName = "SpawnPoint";
        private const float GoldenAngle = 137.5f;

        [SerializeField] private InputActionAsset controls;
        [SerializeField] private PlayerView view;
        [SerializeField, Tooltip("The visible body. On a host it glides between the steps in which other players arrive.")]
        private Transform visual;

        [Header("Movement (the same on client and server)")]
        [SerializeField] private float walkSpeed = 4f;
        [SerializeField] private float sprintSpeed = 6.5f;
        [SerializeField] private float jumpHeight = 1.1f;
        [SerializeField] private float gravity = 20f;
        [SerializeField, Tooltip("Players spawn spread out around the spawn point.")]
        private float spawnSpread = 1.5f;
        [SerializeField, Tooltip("Below this height the player is put back at the spawn point.")]
        private float killHeight = -50f;

        [Header("Other players")]
        [SerializeField, Tooltip("How late other players are shown, in seconds. Higher survives worse connections.")]
        private float otherPlayersDelay = 0.1f;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Automatic test clients walk with this (see AutoClient).</summary>
        public static Vector2 TestMove { get; set; }
        public static bool TestSprint { get; set; }
        public static bool TestJump { get; set; }
        public static bool TestClimb { get; set; }
#endif

        /// <summary>A place to put a player instead of the default spawn point. False = use the spawn point.</summary>
        public delegate bool SpawnOverride(ulong clientId, out Vector3 position, out float yaw);

        /// <summary>Online server: the saved position of a returning player. Null in host mode.</summary>
        public static SpawnOverride SavedSpawn { get; set; }

        /// <summary>Server: raised just before a player leaves the world (client id, position, yaw).</summary>
        public static event System.Action<ulong, Vector3, float> ServerLeaving;

        private CharacterController characterController;
        private WalkSimulator simulator;
        private IPlayerMount mount;
        private DeckMount deck;
        private DeckSimulator deckSimulator;
        private bool awaitingPlacement;
        private float awaitingSince;
        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction sprintAction;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            simulator = new WalkSimulator(characterController, walkSpeed, sprintSpeed, jumpHeight, gravity) { Water = World.MapLayout.WaterLevel };
            deckSimulator = new DeckSimulator(walkSpeed, sprintSpeed, jumpHeight, gravity);
        }

        public override void OnNetworkSpawn()
        {
            PlayerRegistry.Add(OwnerClientId, NetworkObject);
            if (IsServer)
            {
                authority = new MoveAuthority(simulator, new MoveState(transform.position)) { Water = World.MapLayout.WaterLevel };
                if (CharacterService.Current.TryWaitingSpawn(OwnerClientId, out Vector3 waitPosition, out float waitYaw))
                {
                    // No finished character yet: wait out of sight while the creator is open.
                    WaitingRoom.Ensure();
                    Place(waitPosition, waitYaw);
                }
                else if (SavedSpawn != null && SavedSpawn(OwnerClientId, out Vector3 savedPosition, out float savedYaw))
                {
                    Place(savedPosition, savedYaw);
                }
                else
                {
                    PlaceAtSpawnPoint();
                }
            }
            if (IsOwner)
            {
                moveAction = controls.FindAction("Player/Move", true);
                jumpAction = controls.FindAction("Player/Jump", true);
                sprintAction = controls.FindAction("Player/Sprint", true);
                moveAction.Enable();
                jumpAction.Enable();
                sprintAction.Enable();
                MoveDelayMeter.Local.Reset();
            }
            BeginMoving();
        }

        /// <summary>Slows this player down, see <see cref="WalkSimulator.Pace"/>. Set the same on the server and on the own computer.</summary>
        public float Pace
        {
            get => simulator.Pace;
            set
            {
                simulator.Pace = value;
                deckSimulator.Pace = value;
            }
        }

        /// <summary>The vehicle this player walks around in, or null.</summary>
        public DeckMount OnDeck => deck;

        /// <summary>The vehicle seat this player rides in, or null while walking (set on every computer from the vehicle's seats).</summary>
        public IPlayerMount Mount => mount;

        /// <summary>
        /// Puts the player in a seat or takes it out. While mounted the walking body is off (it cannot bump into its own car) and the
        /// player follows the seat. Taking it out waits for the server's placement (it always moves the player out first), so nobody
        /// slides back to where they got in.
        /// </summary>
        public void SetMount(IPlayerMount value)
        {
            if (ReferenceEquals(mount, value))
            {
                return;
            }
            DeckMount wasDeck = deck;
            bool leaving = mount != null && value == null;
            Vector3 exit = leaving ? mount.ExitSpot : Vector3.zero;
            mount = value;
            characterController.enabled = value == null;
            if (leaving && !IsServer)
            {
                awaitingPlacement = true;
                awaitingSince = Time.unscaledTime;
                transform.position = exit;
            }
            deck = value as DeckMount;
            ChangeDeck(wasDeck);
        }

        public override void OnNetworkDespawn()
        {
            PlayerRegistry.Remove(OwnerClientId, NetworkObject);
            if (IsServer)
            {
                // A player who leaves the game while in a car is saved beside it, never inside it.
                Vector3 leavingAt = mount != null ? mount.ExitSpot : transform.position;
                ServerLeaving?.Invoke(OwnerClientId, leavingAt, transform.eulerAngles.y);
            }
            EndMoving();
            if (IsOwner)
            {
                moveAction.Disable();
                jumpAction.Disable();
                sprintAction.Disable();
            }
        }

        private void ReadInput(out Vector2 move, out bool jump, out bool sprint, out bool climb)
        {
            move = Vector2.zero;
            jump = false;
            sprint = false;
            climb = false;
            if ((view.HasControl || Core.PhoneFocus.CanMove) && !Health.PlayerHealth.LocalCollapsed)
            {
                move = moveAction.ReadValue<Vector2>();
                jump = jumpAction.WasPressedThisFrame();
                climb = jumpAction.IsPressed();
                sprint = sprintAction.IsPressed();
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (TestMove != Vector2.zero)
            {
                move = TestMove;
                sprint = TestSprint;
                jump = TestJump;
                TestJump = false;
                climb = TestClimb;
            }
#endif
        }

        /// <summary>Server only: moves the player instantly (used by tests and future respawns).</summary>
        public void ServerTeleport(Vector3 position, float yaw)
        {
            if (IsServer)
            {
                Place(position, yaw);
            }
        }

        private void PlaceAtSpawnPoint()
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

            Place(position, spawnYaw);
        }

        private void Place(Vector3 position, float yaw)
        {
            placement++;
            authority.Place(position, yaw);
            simulator.Restore(authority.State);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
