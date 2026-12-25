using System;
using CityGame.Core;
using CityGame.Life;
using CityGame.Network;
using CityGame.Player;
using CityGame.Player.Deck;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Coast;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Boats
{
    /// <summary>
    /// One boat in the world. The one at the helm only sends how they steer; the server moves the boat and says who sits where. How it lies on the waves
    /// is worked out on every computer from the same waves.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed partial class BoatNet : NetworkBehaviour
    {
        public const string PrefabResource = "Life/Boat";
        private const float EnterReach = 4f;
        private const float InputSeconds = 0.6f;
        private const float SmoothSeconds = 0.14f;
        private const float CapsizeSpeed = 70f;
        private static readonly Collider[] Hits = new Collider[32];

        [SerializeField] private InputActionAsset controls;

        private readonly NetworkVariable<byte> model = new NetworkVariable<byte>();
        private readonly NetworkVariable<byte> paint = new NetworkVariable<byte>();
        private readonly NetworkVariable<bool> locked = new NetworkVariable<bool>();
        private readonly NetworkVariable<bool> capsized = new NetworkVariable<bool>();
        private readonly NetworkVariable<BoatCrew> crew = new NetworkVariable<BoatCrew>(BoatCrew.None);
        private readonly NetworkVariable<BoatPose> pose = new NetworkVariable<BoatPose>();

        private BoatEntry entry;
        private BoatPose now;
        private BoatPose shown;
        private BoatPose smoothing;
        private BoatMount[] mounts;
        private BoatCrew applied = BoatCrew.None;
        private BoatCrew before = BoatCrew.None;
        private BoxCollider box;
        private Func<BoatPose, bool> free;
        private float roll;
        private float throttle;
        private float steer;
        private float heardAt = float.NegativeInfinity;
        private float nextSend;

        public BoatSpec Spec => BoatSpec.All[Mathf.Min(model.Value, BoatSpec.All.Length - 1)];
        public BoatCrew Crew => crew.Value;
        public bool Locked => locked.Value;
        public bool Capsized => capsized.Value;

        /// <summary>Server: the true place.</summary>
        public BoatPose Now => now;

        /// <summary>The boat the local player sits in, or null.</summary>
        public static BoatNet Local { get; private set; }

        /// <summary>Server, before Spawn.</summary>
        public void Prepare(BoatEntry from)
        {
            entry = from;
            now = from.pose;
            transform.SetPositionAndRotation(new Vector3(now.x, MapLayout.WaterLevel, now.z), Quaternion.Euler(0f, now.yaw, 0f));
        }

        public override void OnNetworkSpawn()
        {
            box = GetComponent<BoxCollider>();
            if (IsServer)
            {
                model.Value = (byte)BoatSpec.IndexOf(entry.model);
                paint.Value = (byte)entry.paint;
                locked.Value = entry.locked;
                anchored.Value = entry.anchored;
                pose.Value = now;
                free = Fits;
            }
            shown = IsServer ? now : pose.Value;
            BoatSpec spec = Spec;
            box.size = new Vector3(spec.width, spec.height + spec.draft, spec.length);
            box.center = new Vector3(0f, (spec.height - spec.draft) * 0.5f, 0f);
            // The hull that people bump into is lower than the cabin roof, so they can step on board of a low one from a quay.
            mounts = new BoatMount[spec.seats.Length];
            for (int i = 0; i < mounts.Length; i++)
            {
                mounts[i] = new BoatMount(transform, spec.seats[i], spec.yaws != null ? spec.yaws[i] : 0f);
            }
            BeginDeck();
            if (!HeadlessMode.Active)
            {
                BeginView();
            }
            crew.OnValueChanged += OnCrew;
            ApplyCrew(crew.Value);
        }

        public override void OnNetworkDespawn()
        {
            crew.OnValueChanged -= OnCrew;
            ApplyCrew(BoatCrew.None);
            if (Local == this)
            {
                Local = null;
            }
        }

        // ---------------------------------------------------------------- server

        public void ServerCrew(BoatCrew value)
        {
            if (value.Driver != crew.Value.Driver)
            {
                throttle = 0f;
                steer = 0f;
            }
            crew.Value = value;
        }

        public void ServerLock(bool value)
        {
            locked.Value = value;
        }

        public void ServerCapsize()
        {
            capsized.Value = true;
        }

        public void ServerPlace(BoatPose at)
        {
            now = at;
            pose.Value = at;
        }

        private bool Fits(BoatPose at)
        {
            BoatSpec spec = Spec;
            Vector3 centre = new Vector3(at.x, MapLayout.WaterLevel + (spec.height - spec.draft) * 0.5f, at.z);
            Vector3 half = new Vector3(spec.width * 0.5f, (spec.height + spec.draft) * 0.5f, spec.length * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(centre, half, Hits, Quaternion.Euler(0f, at.yaw, 0f), VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (Hits[i] != box && !(Hits[i] is CharacterController))
                {
                    return false;
                }
            }
            return true;
        }

        private void ServerMove(float dt)
        {
            if (Time.unscaledTime - heardAt > InputSeconds)
            {
                throttle = 0f;
                steer = 0f;
            }
            if (capsized.Value || crew.Value.Driver == BoatCrew.Empty && now.speed == 0f)
            {
                now.speed = 0f;
                now.turning = 0f;
            }
            else if (entry.anchored)
            {
                // It swings to a stop on its chain.
                now.speed = Mathf.MoveTowards(now.speed, 0f, dt);
                BoatMotion.Step(ref now, Spec, 0f, 0f, true, dt, free);
            }
            else
            {
                entry.fuel = Mathf.Max(0f, entry.fuel - BoatMotion.Step(ref now, Spec, throttle, steer, entry.fuel > 0f, dt, free));
            }
            entry.pose = now;
            if (!pose.Value.Equals(now))
            {
                pose.Value = now;
            }
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        private void HelmRpc(float push, float turn, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != crew.Value.Driver || !RpcGuard.Allow(sender, RpcGuard.Kind.Input))
            {
                return;
            }
            if (float.IsNaN(push) || float.IsNaN(turn) || Mathf.Abs(push) > 1.01f || Mathf.Abs(turn) > 1.01f)
            {
                RpcGuard.Invalid(sender, "helm");
                return;
            }
            throttle = push;
            steer = turn;
            heardAt = Time.unscaledTime;
        }

        public void RequestEnter()
        {
            EnterRpc();
        }

        [Rpc(SendTo.Server)]
        private void EnterRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !LifeWorld.Exists || !ServerChecks.TryGetPlayer(sender, out NetworkObject player)
                || player.GetComponent<PlayerController>().Mount != null || !ServerChecks.CanReach(sender, box, EnterReach))
            {
                return;
            }
            Tell(sender, LifeWorld.Current.Boats.Enter(sender, entry));
        }

        [Rpc(SendTo.Server)]
        private void ExitRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (RpcGuard.Allow(sender, RpcGuard.Kind.Action) && LifeWorld.Exists)
            {
                Tell(sender, LifeWorld.Current.Boats.Exit(sender, false));
            }
        }

        private static void Tell(ulong client, string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                PlayerMessages.Send(client, text);
            }
        }

        // ---------------------------------------------------------------- every computer

        private void Update()
        {
            if (!IsSpawned || mounts == null)
            {
                return;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (HeadlessMode.Active && IsServer && NetworkObjectId % 16 == 0)
            {
                SeaWaves.Tick(0f);
            }
            if (IsServer)
            {
                ServerMove(dt);
                shown = now;
            }
            else
            {
                Follow(pose.Value, dt);
            }
            Float(dt);
            if (shown.speed != 0f && !HeadlessMode.Active)
            {
                BoatSpec spec = Spec;
                Vector3 way = shown.Forward * shown.speed;
                WaterEffects.Touch(GetInstanceID(), WaterThing.Boat, new Vector3(shown.x, 0f, shown.z) + way.normalized * (spec.length * 0.36f), way, spec.width, 0f);
            }
            if (Local == this)
            {
                LocalHelm();
            }
            if (!HeadlessMode.Active)
            {
                UpdateView();
            }
        }

        private void Follow(in BoatPose at, float dt)
        {
            Vector3 lead = at.Forward * (at.speed * SmoothSeconds);
            if (Mathf.Abs(shown.x - at.x) + Mathf.Abs(shown.z - at.z) > 12f)
            {
                shown = at;
                smoothing = default;
                return;
            }
            shown.x = Mathf.SmoothDamp(shown.x, at.x + lead.x, ref smoothing.x, SmoothSeconds, 100f, dt);
            shown.z = Mathf.SmoothDamp(shown.z, at.z + lead.z, ref smoothing.z, SmoothSeconds, 100f, dt);
            shown.yaw = Mathf.SmoothDampAngle(shown.yaw, at.yaw, ref smoothing.yaw, SmoothSeconds, 400f, dt);
            shown.speed = at.speed;
            shown.turning = at.turning;
        }

        /// <summary>On the waves: the height in the middle, the slope from bow to stern and from side to side.</summary>
        private void Float(float dt)
        {
            BoatSpec spec = Spec;
            float clock = SeaWaves.Clock;
            Vector3 f = shown.Forward * (spec.length * 0.4f);
            Vector3 r = new Vector3(shown.Forward.z, 0f, -shown.Forward.x) * (spec.width * 0.8f);
            float bow = SeaWaves.At(shown.x + f.x, shown.z + f.z, clock);
            float stern = SeaWaves.At(shown.x - f.x, shown.z - f.z, clock);
            float right = SeaWaves.At(shown.x + r.x, shown.z + r.z, clock);
            float left = SeaWaves.At(shown.x - r.x, shown.z - r.z, clock);
            float pitch = Mathf.Atan2(stern - bow, spec.length * 0.8f) * Mathf.Rad2Deg;
            float bank = Mathf.Atan2(right - left, spec.width * 1.6f) * Mathf.Rad2Deg - shown.turning * Mathf.Clamp01(shown.speed / spec.topSpeed) * 0.25f;
            float lift = spec.UsesFuel && !spec.capsizes ? 1f : 3.5f;
            pitch -= Mathf.Clamp01(shown.speed / spec.topSpeed) * lift;
            roll = capsized.Value ? Mathf.MoveTowards(roll, 172f, CapsizeSpeed * dt) : bank;
            transform.SetPositionAndRotation(new Vector3(shown.x, MapLayout.WaterLevel + (bow + stern) * 0.5f, shown.z), Quaternion.Euler(pitch, shown.yaw, roll));
        }

        private void LocalHelm()
        {
            BoatControls.Ensure(controls);
            if (crew.Value.Driver != NetworkManager.LocalClientId || Time.unscaledTime < nextSend)
            {
                return;
            }
            nextSend = Time.unscaledTime + 0.05f;
            BoatControls.Read(out float push, out float turn);
            HelmRpc(push, turn);
        }

        public void RequestExit()
        {
            ExitRpc();
        }

        private void OnCrew(BoatCrew before, BoatCrew after)
        {
            ApplyCrew(after);
        }

        private void ApplyCrew(BoatCrew value)
        {
            for (int i = 0; i < BoatCrew.Max; i++)
            {
                ulong was = applied[i];
                PlayerController leaving = was != BoatCrew.Empty && value.SeatOf(was) < 0 ? ControllerOf(was) : null;
                if (leaving != null && leaving.Mount != null && leaving.Mount.Vehicle == transform)
                {
                    leaving.SetMount(null);
                }
            }
            before = applied;
            applied = value;
            Local = IsClient && value.SeatOf(NetworkManager.LocalClientId) >= 0 ? this : Local == this ? null : Local;
            Sit();
        }

        private void LateUpdate()
        {
            // Also people who come into the world after the boat.
            if (IsSpawned && mounts != null)
            {
                Sit();
            }
        }

        private void Sit()
        {
            for (int i = 0; i < mounts.Length + walkers.Length; i++)
            {
                ulong id = applied[i];
                PlayerController rider = id != BoatCrew.Empty ? ControllerOf(id) : null;
                IPlayerMount mount = i < mounts.Length ? mounts[i] : walkers[i - mounts.Length];
                if (rider == null || ReferenceEquals(rider.Mount, mount))
                {
                    if (rider != null && IsServer && i >= mounts.Length)
                    {
                        walked[i - mounts.Length] = rider.DeckState.position;
                    }
                    continue;
                }
                if (mount is DeckMount walk)
                {
                    PlaceWalker(rider, walk, before.SeatOf(id));
                }
                rider.SetMount(mount);
            }
        }

        private static PlayerController ControllerOf(ulong clientId)
        {
            NetworkObject player = PlayerRegistry.Get(clientId);
            return player != null ? player.GetComponent<PlayerController>() : null;
        }
    }
}
