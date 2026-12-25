using CityGame.Core;
using CityGame.Life;
using CityGame.Network;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Rides
{
    /// <summary>
    /// Something with wheels that is moved by <see cref="RideMotion"/>: a bike or a bus. The driver only sends what they do, numbered per step. The
    /// server does the steps and decides; the driver's own computer does them at once too and is put right when the server says something else.
    /// This file: places on board, moving and showing. RideNet.Driving.cs: the steps of the driver.
    /// </summary>
    public abstract partial class RideNet : NetworkBehaviour
    {
        public const ulong Nobody = ulong.MaxValue;
        private const float SmoothSeconds = 0.12f;

        [SerializeField] private InputActionAsset controls;

        private readonly NetworkVariable<RideState> state = new NetworkVariable<RideState>();
        private readonly NetworkList<ulong> riders = new NetworkList<ulong>();

        private RideState now;
        private RideState shown;
        private Vector3 slide;
        private float yawSlide;
        private float pitchSlide;
        private IPlayerMount[] mounts;
        private ulong[] applied;

        protected BoxCollider Box { get; private set; }
        protected RideWorld City { get; private set; }
        public abstract RideSpec Spec { get; }

        /// <summary>The one the local player is on, or null.</summary>
        public static RideNet Local { get; private set; }

        /// <summary>Server: the true place.</summary>
        public RideState Now => now;

        /// <summary>What is seen on this computer.</summary>
        public RideState Shown => shown;

        public ulong Driver => Rider(0);
        public int Places => mounts != null ? mounts.Length : 0;

        protected abstract IPlayerMount[] MakeMounts();

        protected IPlayerMount MountAt(int place)
        {
            return mounts[place];
        }

        /// <summary>Lets somebody on or off (server). Null when there is nothing to say.</summary>
        protected abstract string ServerEnter(ulong client, int place);
        protected abstract string ServerExit(ulong client);

        /// <summary>A key of the local player on board.</summary>
        public abstract void LocalKey(RideKey key);

        /// <summary>Server, once per frame, when nobody on board drives.</summary>
        protected virtual void ServerAlone(float dt)
        {
            StepAlone(dt);
        }

        /// <summary>Server, once per frame after moving.</summary>
        protected virtual void ServerFrame()
        {
        }

        /// <summary>Server: after every change of <see cref="Now"/>.</summary>
        protected virtual void ServerMoved()
        {
        }

        /// <summary>The place on screen, before people are put on their seats.</summary>
        protected virtual void Pose(float dt)
        {
            transform.SetPositionAndRotation(shown.Position, shown.Rotation);
        }

        /// <summary>Somebody is put on a place now, on every computer.</summary>
        protected virtual void Placing(PlayerController rider, int place)
        {
        }

        /// <summary>The local player got on just now.</summary>
        protected virtual void LocalAboard(bool drives)
        {
        }

        /// <summary>Nothing happens to it: it costs nothing until somebody gets on.</summary>
        protected virtual bool MaySleep => false;

        /// <summary>Server, before Spawn.</summary>
        protected void PrepareAt(RideState at)
        {
            now = at;
            transform.SetPositionAndRotation(at.Position, at.Rotation);
        }

        public override void OnNetworkSpawn()
        {
            Box = GetComponent<BoxCollider>();
            City = new RideWorld(Box);
            mounts = MakeMounts();
            applied = new ulong[mounts.Length];
            for (int i = 0; i < applied.Length; i++)
            {
                applied[i] = Nobody;
            }
            if (IsServer)
            {
                for (int i = 0; i < mounts.Length; i++)
                {
                    riders.Add(Nobody);
                }
                state.Value = now;
            }
            shown = IsServer ? now : state.Value;
            Pose(0f);
            riders.OnListChanged += OnRiders;
            state.OnValueChanged += OnState;
            Seat();
            RideControls.Ensure(controls);
        }

        public override void OnNetworkDespawn()
        {
            riders.OnListChanged -= OnRiders;
            state.OnValueChanged -= OnState;
            for (int i = 0; mounts != null && i < mounts.Length; i++)
            {
                Free(applied[i]);
                applied[i] = Nobody;
            }
            if (Local == this)
            {
                Local = null;
            }
        }

        // ---------------------------------------------------------------- who is on board

        public ulong Rider(int place)
        {
            return place < riders.Count ? riders[place] : Nobody;
        }

        public int PlaceOf(ulong client)
        {
            for (int i = 0; i < riders.Count; i++)
            {
                if (riders[i] == client)
                {
                    return i;
                }
            }
            return -1;
        }

        public int Aboard
        {
            get
            {
                int n = 0;
                for (int i = 0; i < riders.Count; i++)
                {
                    n += riders[i] != Nobody ? 1 : 0;
                }
                return n;
            }
        }

        public void ServerRider(int place, ulong client)
        {
            riders[place] = client;
            if (place == 0)
            {
                BeginDriver();
            }
            enabled = true;
            Seat();
        }

        public void ServerPlace(RideState at)
        {
            at.handled = now.handled;
            now = at;
            state.Value = at;
            enabled = true;
            ServerMoved();
        }

        private void OnRiders(NetworkListEvent<ulong> change)
        {
            enabled = true;
        }

        private void OnState(RideState before, RideState after)
        {
            enabled = true;
            if (IsLocalDriver)
            {
                Correct(after);
            }
        }

        /// <summary>Everybody on their place, also people who came into the world later.</summary>
        private void Seat()
        {
            for (int i = 0; i < applied.Length; i++)
            {
                ulong id = Rider(i);
                if (applied[i] != id && applied[i] != Nobody && PlaceOf(applied[i]) < 0)
                {
                    Free(applied[i]);
                }
                if (applied[i] != id && i == 0)
                {
                    BeginLocal();
                }
                applied[i] = id;
            }
            for (int i = 0; i < applied.Length; i++)
            {
                PlayerController rider = applied[i] != Nobody ? ControllerOf(applied[i]) : null;
                if (rider != null && !ReferenceEquals(rider.Mount, mounts[i]))
                {
                    Placing(rider, i);
                    rider.SetMount(mounts[i]);
                }
            }
            bool mine = IsClient && PlaceOf(NetworkManager.LocalClientId) >= 0;
            if (mine)
            {
                if (Local != this)
                {
                    Local = this;
                    LocalAboard(applied[0] == NetworkManager.LocalClientId);
                }
            }
            else if (Local == this)
            {
                Local = null;
            }
        }

        private void Free(ulong client)
        {
            PlayerController player = client != Nobody ? ControllerOf(client) : null;
            if (player != null && player.Mount != null && player.Mount.Vehicle == transform)
            {
                player.SetMount(null);
            }
        }

        protected static PlayerController ControllerOf(ulong client)
        {
            NetworkObject player = PlayerRegistry.Get(client);
            return player != null ? player.GetComponent<PlayerController>() : null;
        }

        // ---------------------------------------------------------------- requests

        /// <param name="place">A place the player asks for, or -1.</param>
        public void RequestEnter(int place = -1)
        {
            EnterRpc((sbyte)place);
        }

        public void RequestExit()
        {
            ExitRpc();
        }

        protected virtual float EnterReach => 4f;

        [Rpc(SendTo.Server)]
        private void EnterRpc(sbyte place, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (RpcGuard.Allow(sender, RpcGuard.Kind.Action) && LifeWorld.Exists && ServerChecks.TryGetPlayer(sender, out NetworkObject player)
                && player.GetComponent<PlayerController>().Mount == null && ServerChecks.CanReach(sender, Box, EnterReach))
            {
                Tell(sender, ServerEnter(sender, place));
            }
        }

        [Rpc(SendTo.Server)]
        private void ExitRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (RpcGuard.Allow(sender, RpcGuard.Kind.Action) && LifeWorld.Exists && PlaceOf(sender) >= 0)
            {
                Tell(sender, ServerExit(sender));
            }
        }

        protected static void Tell(ulong client, string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                PlayerMessages.Send(client, text);
            }
        }

        // ---------------------------------------------------------------- every frame

        private void Update()
        {
            if (!IsSpawned || mounts == null)
            {
                return;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (IsServer)
            {
                if (Driver != Nobody)
                {
                    ServerSteps(dt);
                }
                else
                {
                    ServerAlone(dt);
                }
                if (!state.Value.Equals(now))
                {
                    state.Value = now;
                    ServerMoved();
                }
                ServerFrame();
            }
            if (IsLocalDriver)
            {
                shown = LocalSteps(dt);
            }
            else if (IsServer && !IsClient)
            {
                shown = now;
            }
            else
            {
                Follow(IsServer ? now : state.Value, dt);
            }
            Pose(dt);
        }

        private void LateUpdate()
        {
            if (!IsSpawned || mounts == null)
            {
                return;
            }
            Seat();
            if (MaySleep && Aboard == 0 && (shown.Position - (IsServer ? now : state.Value).Position).sqrMagnitude < 0.0001f && state.Value.speed == 0f)
            {
                enabled = false;
            }
        }

        private void Follow(in RideState at, float dt)
        {
            Vector3 to = at.Position + at.Forward * (at.speed * SmoothSeconds);
            Vector3 from = shown.Position;
            shown.speed = at.speed;
            shown.steer = at.steer;
            if ((from - to).sqrMagnitude > 100f)
            {
                shown = at;
                slide = Vector3.zero;
                yawSlide = pitchSlide = 0f;
                return;
            }
            Vector3 next = at.speed == 0f && (from - to).sqrMagnitude < 0.00001f ? to : Vector3.SmoothDamp(from, to, ref slide, SmoothSeconds, 100f, Mathf.Max(0.0001f, dt));
            shown.x = next.x;
            shown.y = next.y;
            shown.z = next.z;
            shown.yaw = Mathf.SmoothDampAngle(shown.yaw, at.yaw, ref yawSlide, SmoothSeconds, 400f, Mathf.Max(0.0001f, dt));
            shown.pitch = Mathf.SmoothDampAngle(shown.pitch, at.pitch, ref pitchSlide, SmoothSeconds, 400f, Mathf.Max(0.0001f, dt));
        }
    }
}
