using System.Collections.Generic;
using CityGame.Core;
using CityGame.Player;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles
{
    /// <summary>
    /// One car in the world, on every computer. The server owns it and runs the deciding simulation; the driver's computer predicts it
    /// (like walking) and everybody else plays it back slightly late. Seats, lock, lamps and status are network variables, so late
    /// joiners see everything at once. This file: shared state, coming and going, and where the car is drawn.
    /// VehicleNet.Driving.cs: input, prediction and the state messages. VehicleNet.Seats.cs: getting in and out, lamps and the lock.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(BoxCollider))]
    public sealed partial class VehicleNet : NetworkBehaviour
    {
        [SerializeField] private InputActionAsset controls;
        [SerializeField, Tooltip("How late cars driven by others are shown, in seconds.")]
        private float othersDelay = 0.1f;

        private readonly NetworkVariable<byte> model = new NetworkVariable<byte>();
        private readonly NetworkVariable<byte> paint = new NetworkVariable<byte>();
        private readonly NetworkVariable<FixedString32Bytes> plate = new NetworkVariable<FixedString32Bytes>();
        private readonly NetworkVariable<VehicleSeats> seats = new NetworkVariable<VehicleSeats>(VehicleSeats.None);
        private readonly NetworkVariable<bool> locked = new NetworkVariable<bool>();
        private readonly NetworkVariable<ushort> lamps = new NetworkVariable<ushort>();
        private readonly NetworkVariable<VehicleStatus> status = new NetworkVariable<VehicleStatus>();
        private readonly NetworkVariable<ushort> missingParts = new NetworkVariable<ushort>();
        private readonly NetworkVariable<ulong> interior = new NetworkVariable<ulong>();
        private readonly NetworkVariable<ulong> tuned = new NetworkVariable<ulong>();
        private readonly NetworkVariable<bool> examiner = new NetworkVariable<bool>();

        /// <summary>Every spawned car on this computer.</summary>
        public static readonly List<VehicleNet> All = new List<VehicleNet>(64);

        private static int syncedFrame = -1;

        private BoxCollider box;
        private Rigidbody body;
        private VehiclePhysicsWorld world;
        private VehicleSimulator simulator;
        private VehicleLayout layout;
        private Transform visualRoot;
        private VehicleSeatMount[] mounts;
        private VehicleVisual visual;
        private int tuningGeneration = -1;
        private int tuningLevel = -1;
        private ulong tuningTuned;
        private VehicleSeats appliedSeats = VehicleSeats.None;

        /// <summary>What is drawn this frame (for the visuals, the sound and the HUD).</summary>
        public VehicleSnapshot Shown { get; private set; }

        /// <summary>The car's database id on the server (0 in host mode until saved, and on clients).</summary>
        public long ServerId { get; set; }

        public int ModelIndex => model.Value;
        public VehicleModelConfig Model => VehicleConfigStore.Current.Model(model.Value);
        public int Paint => paint.Value;
        public string Plate
        {
            get
            {
                if (plateText == null || !plateRead.Equals(plate.Value))
                {
                    plateRead = plate.Value;
                    plateText = plateRead.ToString();
                }
                return plateText;
            }
        }

        private Unity.Collections.FixedString32Bytes plateRead;
        private string plateText;
        public VehicleSeats Seats => seats.Value;
        public bool Locked => locked.Value;
        public ushort Lamps => lamps.Value;

        /// <summary>The lamps that really shine: the same, with automatic lights on or off as the moment asks.</summary>
        public ushort EffectiveLamps => VehicleLamps.Effective(lamps.Value, VehicleVisual.Night, EngineOn);

        public bool HasSiren => Model.HasSiren;
        public VehicleStatus Status => status.Value;

        /// <summary>One bit for every part that fell off (see <see cref="VehicleLooseParts"/>).</summary>
        public ushort MissingParts => missingParts.Value;
        /// <summary>What the inside is made of.</summary>
        public CarInterior Interior => CarInterior.Unpack(interior.Value);

        /// <summary>What a garage changed about it.</summary>
        public CarTuning Tuning => CarTuning.Unpack(tuned.Value);

        /// <summary>How rich the choices for the inside of this car are.</summary>
        public CabinLevel InteriorLevel => CarTuningRules.InteriorLevel(Model, Tuning);

        public VehicleLayout Layout => layout;

        /// <summary>A driving test: the examiner sits in the passenger seat.</summary>
        public bool Examiner => examiner.Value;

        public void ServerSetExaminer()
        {
            examiner.Value = true;
        }
        public Transform VisualRoot => visualRoot;
        public VehicleVisual Visual => visual;
        public BoxCollider Box => box;
        public VehicleSimulator Simulator => simulator;

        /// <summary>The connection that drives, or VehicleSeats.Empty.</summary>
        public ulong Driver => seats.Value.Driver;

        /// <summary>True on the computer of the player in the driver's seat.</summary>
        public bool IsLocalDriver => IsSpawned && NetworkManager.LocalClientId == Driver && Driver != VehicleSeats.Empty;

        /// <summary>True when the local player sits anywhere in this car.</summary>
        public bool HasLocalPlayer => IsSpawned && seats.Value.SeatOf(NetworkManager.LocalClientId) >= 0;

        /// <summary>The car the local player sits in, or null.</summary>
        public static VehicleNet LocalVehicle
        {
            get
            {
                for (int i = 0; i < All.Count; i++)
                {
                    if (All[i].HasLocalPlayer)
                    {
                        return All[i];
                    }
                }
                return null;
            }
        }

        /// <summary>What <see cref="ServerSetup"/> was given, until the car is spawned.</summary>
        private System.Action setup;

        /// <summary>Server: sets what the car is before it is spawned. The values are written at the spawn: a network variable only knows its car from then on.</summary>
        public void ServerSetup(int modelIndex, int paintIndex, string plateText, bool isLocked, VehicleStatus startStatus, ushort partsGone, CarInterior inside, CarTuning worked = default)
        {
            setup = () =>
            {
                tuned.Value = worked.Pack();
                interior.Value = inside.Pack();
                missingParts.Value = partsGone;
                model.Value = (byte)Mathf.Clamp(modelIndex, 0, 255);
                paint.Value = (byte)Mathf.Clamp(paintIndex, 0, 255);
                plate.Value = new FixedString32Bytes(plateText ?? string.Empty);
                locked.Value = isLocked;
                status.Value = startStatus;
            };
        }

        /// <summary>Server: a garage changed something.</summary>
        public void ServerSetTuning(CarTuning value)
        {
            if (IsServer)
            {
                tuned.Value = value.Pack();
            }
        }

        /// <summary>Server: parts came off or were put back.</summary>
        public void ServerSetMissingParts(ushort partsGone)
        {
            if (IsServer)
            {
                missingParts.Value = partsGone;
            }
        }

        private void Awake()
        {
            box = GetComponent<BoxCollider>();
            body = GetComponent<Rigidbody>();
            if (body == null)
            {
                body = gameObject.AddComponent<Rigidbody>();
            }
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            world = new VehiclePhysicsWorld(box);
        }

        public override void OnNetworkSpawn()
        {
            setup?.Invoke();
            setup = null;
            All.Add(this);
            VehicleModelConfig config = Model;
            layout = new VehicleLayout(config);
            RefreshTuning(true);
            box.center = new Vector3(0f, simulator.Tuning.BoxCentreY, 0f);
            box.size = simulator.Tuning.BoxHalf * 2f;
            ShapeBoxes(config);

            visualRoot = new GameObject("Visual").transform;
            visualRoot.SetParent(transform, false);
            mounts = new VehicleSeatMount[layout.seats];
            CabinLayout cabinLayout = new CabinLayout(config, layout);
            for (int i = 0; i < mounts.Length; i++)
            {
                mounts[i] = new VehicleSeatMount(visualRoot, cabinLayout, i, this);
            }
            if (!HeadlessMode.Active)
            {
                visual = visualRoot.gameObject.AddComponent<VehicleVisual>();
                visual.Build(this);
                BuildSound();
            }
            BeginCargo();
            if (IsClient)
            {
                VehicleLocalControls.Ensure(controls);
            }

            VehicleState start = new VehicleState(transform.position, transform.eulerAngles.y);
            firstYaw = start.yaw;
            heard = false;
            Shown = VehicleSnapshot.From(start, default, 0f, 0f);
            seats.OnValueChanged += OnSeatsChanged;
            status.OnValueChanged += OnStatusChanged;
            cabin.OnValueChanged += OnCabinChanged;
            screenShare.OnValueChanged += OnScreenChanged;
            if (IsServer)
            {
                authority = new VehicleAuthority(simulator, start);
                authority.Stepped += OnServerStepped;
                NetworkManager.NetworkTickSystem.Tick += ServerTick;
            }
            else
            {
                playback = new VehiclePlayback(othersDelay);
                playback.Add(0d, Shown, true, Time.unscaledTimeAsDouble);
                NetworkManager.NetworkTickSystem.Tick += ClientTick;
            }
            if (IsServer && IsClient)
            {
                hostPlayback = new VehiclePlayback(othersDelay);
            }
            ApplySeats(seats.Value);
            ApplyCargo(cargo.Value);
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            seats.OnValueChanged -= OnSeatsChanged;
            status.OnValueChanged -= OnStatusChanged;
            cabin.OnValueChanged -= OnCabinChanged;
            screenShare.OnValueChanged -= OnScreenChanged;
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null)
            {
                NetworkManager.NetworkTickSystem.Tick -= ServerTick;
                NetworkManager.NetworkTickSystem.Tick -= ClientTick;
            }
            if (authority != null)
            {
                authority.Stepped -= OnServerStepped;
            }
            // Nobody stays mounted on a car that is gone.
            ApplySeats(VehicleSeats.None);
            EndCargo();
            EndTow();
            EndTrailer();
            VehiclePhysicsWorld.UnregisterVehicle(box);
            EndDriving();
        }

        private void OnStatusChanged(VehicleStatus before, VehicleStatus after)
        {
            RefreshTuning(false);
        }

        /// <summary>Picks the simulation numbers for the model and the driver's handling level (again after reloadconfig).</summary>
        private void RefreshTuning(bool force)
        {
            int level = Mathf.Clamp(status.Value.level, VehicleConfig.MinLevel, VehicleConfig.MaxLevel);
            if (!force && tuningGeneration == VehicleConfigStore.Generation && tuningLevel == level && tuningTuned == tuned.Value && simulator != null)
            {
                simulator.Condition = ConditionNow;
                return;
            }
            tuningGeneration = VehicleConfigStore.Generation;
            tuningLevel = level;
            tuningTuned = tuned.Value;
            VehicleTuning tuning = VehicleConfigStore.Tuning(model.Value, level, Tuning);
            if (simulator == null)
            {
                simulator = new VehicleSimulator(tuning, world) { Water = World.MapLayout.WaterLevel };
            }
            else
            {
                simulator.Tuning = tuning;
            }
            simulator.Condition = ConditionNow;
        }

        /// <summary>Every simulation step uses the colliders where they are this frame.</summary>
        private static void SyncPhysicsOnce()
        {
            if (syncedFrame != Time.frameCount)
            {
                syncedFrame = Time.frameCount;
                Physics.SyncTransforms();
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }
            if (tuningGeneration != VehicleConfigStore.Generation || tuningTuned != tuned.Value)
            {
                RefreshTuning(true);
            }
            simulator.Wetness = VehicleWeather.Wetness;
            RefreshRig();
            SyncPhysicsOnce();
            if (IsServer)
            {
                ServerUpdate();
            }
            if (IsCoupled && Truck != null)
            {
                // The truck puts it in its place, after it moved itself.
                UpdateCargo();
                return;
            }
            LetGo();
            if (IsLocalDriver)
            {
                DriveLocal();
            }
            else if (!IsServer)
            {
                ShowRemote();
            }
            else
            {
                ShowOnServer();
            }
            PullTrailer(Time.deltaTime);
            UpdateCargo();
            ShowTowBar();
        }

        /// <summary>Puts the car (collider) and its picture where they belong this frame.</summary>
        private void Place(Vector3 position, Quaternion rotation, Vector3 visualOffset)
        {
            transform.SetPositionAndRotation(position, rotation);
            visualRoot.SetPositionAndRotation(position + visualOffset, Shaken(rotation));
        }

        private void ShowRemote()
        {
            if (playback.Read(Time.unscaledTimeAsDouble, Time.unscaledDeltaTime, out VehicleSnapshot shown))
            {
                Shown = shown;
                Place(shown.position, Quaternion.Euler(shown.pitch, shown.yaw, shown.roll), Vector3.zero);
            }
        }

        /// <summary>Server: the collider is where the server decided. A host sees cars driven by others glide between their steps.</summary>
        private void ShowOnServer()
        {
            VehicleState s = authority.State;
            Quaternion rotation = s.Rotation;
            VehicleSnapshot snapshot = VehicleSnapshot.From(s, authority.Last, simulator.TyreSlip, simulator.EngineLoad, simulator.Scraping, simulator.MostHeardRpm);
            transform.SetPositionAndRotation(s.position, rotation);
            if (hostPlayback != null && Driver != VehicleSeats.Empty && Driver != NetworkManager.LocalClientId
                && hostPlayback.Read(Time.unscaledTimeAsDouble, Time.unscaledDeltaTime, out VehicleSnapshot shown))
            {
                Shown = shown;
                visualRoot.SetPositionAndRotation(shown.position, Shaken(Quaternion.Euler(shown.pitch, shown.yaw, shown.roll)));
                return;
            }
            Shown = snapshot;
            visualRoot.SetPositionAndRotation(s.position, Shaken(rotation));
        }

        // ---------------------------------------------------------------- seats on every computer

        private void OnSeatsChanged(VehicleSeats before, VehicleSeats after)
        {
            for (int i = 0; i < VehicleSeats.Max && visual != null; i++)
            {
                if (before[i] != after[i])
                {
                    visual.SwingDoor(i);
                    DoorSound();
                }
            }
            ApplySeats(after);
        }

        /// <summary>Mounts every seated player and unmounts those who left (on every computer, also late joiners).</summary>
        private void ApplySeats(VehicleSeats now)
        {
            for (int i = 0; i < VehicleSeats.Max; i++)
            {
                ulong was = appliedSeats[i];
                if (was != VehicleSeats.Empty && now.SeatOf(was) < 0)
                {
                    PlayerController leaving = ControllerOf(was);
                    if (leaving != null && leaving.Mount is VehicleSeatMount m && m.Vehicle == visualRoot)
                    {
                        leaving.SetMount(null);
                    }
                }
            }
            for (int i = 0; i < VehicleSeats.Max && mounts != null; i++)
            {
                ulong id = now[i];
                if (id != VehicleSeats.Empty && i < mounts.Length)
                {
                    PlayerController rider = ControllerOf(id);
                    if (rider != null)
                    {
                        rider.SetMount(mounts[i]);
                    }
                }
            }
            bool driverChanged = appliedSeats.Driver != now.Driver;
            appliedSeats = now;
            if (driverChanged)
            {
                OnDriverChanged();
            }
        }

        /// <summary>Players who spawn after the car (late joiners) are mounted as soon as they exist.</summary>
        private void LateUpdate()
        {
            if (!IsSpawned || mounts == null)
            {
                return;
            }
            ApplyCargo(cargo.Value);
            VehicleSeats now = seats.Value;
            for (int i = 0; i < mounts.Length; i++)
            {
                ulong id = now[i];
                if (id == VehicleSeats.Empty)
                {
                    continue;
                }
                PlayerController rider = ControllerOf(id);
                if (rider != null && !ReferenceEquals(rider.Mount, mounts[i]))
                {
                    rider.SetMount(mounts[i]);
                }
            }
            if (visual != null)
            {
                visual.Show(Shown, ShownLamps, status.Value, IsLocalDriver);
                UpdateVapour();
                Splash();
            }
            int mine = IsClient ? now.SeatOf(NetworkManager.LocalClientId) : -1;
            if (mine >= 0)
            {
                mounts[mine].Follow(Model.id, Shown, VehicleClientSettings.ReduceShake, Time.deltaTime);
            }
        }

        private static PlayerController ControllerOf(ulong clientId)
        {
            NetworkObject player = PlayerRegistry.Get(clientId);
            return player != null ? player.GetComponent<PlayerController>() : null;
        }

        /// <summary>The seat anchor of a seat, for tests and the HUD.</summary>
        public IPlayerMount MountOf(int seat)
        {
            return mounts != null && seat >= 0 && seat < mounts.Length ? mounts[seat] : null;
        }
    }

    /// <summary>The road wetness every computer uses for grip: the server's synced value, never a local guess.</summary>
    public static class VehicleWeather
    {
        public static float Wetness => World.WeatherState.Instance != null ? World.WeatherState.Instance.SyncedWetness : World.WeatherService.Wetness;
    }
}
