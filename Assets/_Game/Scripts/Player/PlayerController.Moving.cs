using CityGame.Characters.Animation;
using CityGame.Core;
using CityGame.Network;
using CityGame.Player.Movement;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Player
{
    /// <summary>Prediction for the own player, the deciding simulation on the server, and playback of other players.</summary>
    public partial class PlayerController
    {
        /// <summary>A correction up to this size glides, a larger one jumps.</summary>
        private const float SnapDistance = 2f;
        private const float GlideSeconds = 0.08f;

        /// <summary>Commands are repeated in this many later messages.</summary>
        private const int RepeatedMessages = 2;

        /// <summary>Without news from the server for this long the own player stops walking.</summary>
        private const float MaxSilence = 1f;

        /// <summary>Messages that say "stands still here", in case some get lost; then one per second.</summary>
        private const int RestMessages = 4;

        private MovePredictor predictor;
        private MoveAuthority authority;
        private RemotePlayback playback;

        // Own player.
        private readonly uint[] sentUpTo = new uint[RepeatedMessages + 1];
        private readonly PingMeter ping = new PingMeter();
        private Vector3 glide;
        private float heardAt;
        private int newestTick;
        private int seenPlacement = -1;

        // Server.
        private byte placement;
        private int restCount;
        private double sentMoveTime = -1d;
        private Vector3 sentPosition;
        private float sentYaw;
        private byte sentPlacement;
        private float lookPitch;
        private sbyte sentPitch;
        private bool ownSprint;

        /// <summary>Distance from where the own player really is to where the camera still shows it, after a correction.</summary>
        public Vector3 Glide => glide;

        /// <summary>Milliseconds to the server and back (0 until measured).</summary>
        public static int Ping { get; private set; }

        /// <summary>Frames per second of the server, as it told the own player.</summary>
        public static int ServerFrameRate { get; private set; }

        /// <summary>The own player's predictor, for the overlay and the tests. Null on a host.</summary>
        public static MovePredictor LocalPredictor { get; private set; }

        /// <summary>Largest correction of the own player since it entered the world, in metres (for tests).</summary>
        public static float LargestCorrection { get; private set; }

        /// <summary>Server: the deciding simulation of this player (also used by tests).</summary>
        public MoveAuthority Authority => authority;

        /// <summary>Server: where the player looks up or down, as its client said (clamped). Only shown, never simulated.</summary>
        public float LookPitch => lookPitch;

        /// <summary>Other players: the animation values that belong to the place shown now (an <see cref="AnimPack"/>).</summary>
        public uint ShownAnim => playback != null ? playback.Anim : 0u;

        /// <summary>The own player's movement as predicted (or decided, on a host). False for other players.</summary>
        public bool TryGetOwnMotion(out MoveState state, out bool sprint)
        {
            state = default;
            sprint = ownSprint;
            if (!IsOwner)
            {
                return false;
            }
            if (predictor != null)
            {
                state = predictor.Current;
                return true;
            }
            if (authority != null)
            {
                state = Walking.State;
                return true;
            }
            return false;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Plays a cheater: the own clock runs this many times too fast. The server must not believe it.</summary>
        public static float TestClockCheat { get; set; } = 1f;

        /// <summary>Plays a cheater: the own player walks this many times too fast on the own screen.</summary>
        public static float TestSpeedCheat { get; set; } = 1f;
#endif

        private void BeginMoving()
        {
            if (IsServer)
            {
                NetworkManager.NetworkTickSystem.Tick += SendStates;
                if (!IsOwner && !HeadlessMode.Active)
                {
                    playback = NewPlayback();
                }
            }
            else if (IsOwner)
            {
                predictor = new MovePredictor(simulator, new MoveState(transform.position));
                LocalPredictor = predictor;
                LargestCorrection = 0f;
                heardAt = Time.unscaledTime;
                NetworkManager.NetworkTickSystem.Tick += SendCommands;
            }
            else
            {
                // Stays solid, as it is on the server: the own player must not predict a walk through somebody.
                playback = NewPlayback();
            }
        }

        private RemotePlayback NewPlayback()
        {
            return new RemotePlayback(otherPlayersDelay, 1f / NetworkManager.NetworkTickSystem.TickRate);
        }

        private void EndMoving()
        {
            if (NetworkManager != null && NetworkManager.NetworkTickSystem != null)
            {
                NetworkManager.NetworkTickSystem.Tick -= SendStates;
                NetworkManager.NetworkTickSystem.Tick -= SendCommands;
            }
            if (predictor != null && LocalPredictor == predictor)
            {
                LocalPredictor = null;
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }
            if (deck != null)
            {
                UpdateDeck();
                return;
            }
            if (mount != null)
            {
                // Riding: the vehicle moves the player; nothing to simulate or play back.
                transform.SetPositionAndRotation(mount.SeatPosition, Quaternion.Euler(0f, mount.SeatYaw, 0f));
                return;
            }
            if (awaitingPlacement)
            {
                // Just got out: stand beside the seat until the server's placement arrives (or give up waiting after a while).
                if (Time.unscaledTime - awaitingSince < 1.5f)
                {
                    return;
                }
                awaitingPlacement = false;
            }
            if (IsOwner)
            {
                MoveOwn();
            }
            else if (IsServer)
            {
                authority.Elapse(Time.unscaledDeltaTime);
                transform.rotation = Quaternion.Euler(0f, authority.Yaw, 0f);
            }
            else if (playback.Read(Time.unscaledTimeAsDouble, Time.unscaledDeltaTime, out Vector3 position, out float yaw))
            {
                transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            }
            if (IsServer && transform.position.y < killHeight)
            {
                PlaceAtSpawnPoint();
            }
        }

        private void LateUpdate()
        {
            // On a host other players really move in small steps, whenever their input arrives: only the body glides.
            if (IsSpawned && IsServer && (mount == null || deck != null) && playback != null && visual != null
                && playback.Read(Time.unscaledTimeAsDouble, Time.unscaledDeltaTime, out Vector3 position, out float yaw))
            {
                Transform root = deck?.Vehicle;
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                visual.SetPositionAndRotation(root != null ? root.TransformPoint(position) : position, root != null ? root.rotation * turn : turn);
            }
        }

        private void MoveOwn()
        {
            ReadInput(out Vector2 move, out bool jump, out bool sprint, out bool climb);
            bool wantsToMove = move != Vector2.zero;
            ownSprint = sprint && wantsToMove;
            lookPitch = Mathf.Clamp(view.Pitch, -Look.MaxPitch, Look.MaxPitch);
            float seconds = Time.deltaTime;
            float yaw = view.Yaw;
            if (deck == null)
            {
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            if (IsServer)
            {
                for (float left = seconds; left > 0f; left -= MoveCommand.MaxSeconds)
                {
                    Walking.RunOwn(new MoveCommand(0, Mathf.Min(left, MoveCommand.MaxSeconds), move, yaw, jump, sprint, climb));
                    jump = false;
                }
            }
            else
            {
                if (Time.unscaledTime - heardAt > MaxSilence)
                {
                    // The connection hangs. Walking on would only end in a long jump back.
                    move = Vector2.zero;
                    jump = false;
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                seconds *= TestClockCheat;
                simulator.Cheat = TestSpeedCheat;
#endif
                predictor.Advance(seconds, move, yaw, jump, sprint, climb);
                glide *= Mathf.Exp(-Time.unscaledDeltaTime / GlideSeconds);
            }
            MoveDelayMeter.Local.Sample(wantsToMove && deck == null, transform.position, Time.frameCount, Time.unscaledTime, Time.unscaledDeltaTime);
        }

        /// <summary>Own player, every network tick: the new commands and, against packet loss, those of the last two messages.</summary>
        private void SendCommands()
        {
            uint newest = predictor.Newest;
            if (newest == sentUpTo[0])
            {
                return;
            }
            uint first = sentUpTo[RepeatedMessages] + 1;
            for (int i = RepeatedMessages; i > 0; i--)
            {
                sentUpTo[i] = sentUpTo[i - 1];
            }
            sentUpTo[0] = newest;
            ping.Sent(newest, Time.unscaledTime);
            CommandsRpc(MoveBatch.Collect(predictor, first, newest, view.Pitch, DeckNow));
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        private void CommandsRpc(MoveBatch batch, RpcParams rpcParams = default)
        {
            // Never trust the client: only the owner may drive this player, and only with sane commands.
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId || !RpcGuard.Allow(sender, RpcGuard.Kind.Input))
            {
                return;
            }
            if (batch.broken)
            {
                RpcGuard.Invalid(sender, "movement");
                return;
            }
            lookPitch = Mathf.Clamp(batch.pitch, -Look.MaxPitch, Look.MaxPitch);
            if (mount != null && deck == null || batch.deck != DeckNow)
            {
                // Commands for another place, or seated: walking commands that were still on their way are ignored (the walking body is switched off).
                return;
            }
            for (int i = 0; i < batch.count; i++)
            {
                Walking.Handle(batch[i]);
            }
            if (deck == null)
            {
                transform.rotation = Quaternion.Euler(0f, authority.Yaw, 0f);
            }
        }

        /// <summary>Server, every network tick: the true place to the owner and, while it changes, to everybody else.</summary>
        private void SendStates()
        {
            if (mount != null && deck == null)
            {
                // Everybody follows the seat of the vehicle; the vehicle sends its own states.
                return;
            }
            MoveAuthority walking = Walking;
            if (!IsOwner)
            {
                OwnerStateRpc(new OwnerState
                {
                    tick = NetworkManager.NetworkTickSystem.ServerTime.Tick, handled = walking.Handled, state = walking.State, placement = placement, deck = DeckNow,
                    serverFrameRate = (byte)Mathf.Clamp(Mathf.RoundToInt(1f / Mathf.Max(Time.smoothDeltaTime, 0.004f)), 1, 250)
                });
            }
            if (walking.MoveTime == sentMoveTime && placement == sentPlacement)
            {
                // No input arrived since the last tick, so there is nothing new to show.
                return;
            }
            Vector3 position = walking.State.position;
            sbyte pitch = AnimPack.PackPitch(lookPitch);
            bool moved = (position - sentPosition).sqrMagnitude > 0.000001f || Mathf.Abs(Mathf.DeltaAngle(walking.Yaw, sentYaw)) > 0.05f
                || placement != sentPlacement || Mathf.Abs(pitch - sentPitch) >= 2;
            restCount = moved ? 0 : restCount + 1;
            if (restCount > RestMessages && restCount % (int)NetworkManager.NetworkTickSystem.TickRate != 0)
            {
                return;
            }
            AnimPack anim = AnimPack.From(ServerVelocity(position), walking.State.verticalVelocity, walking.State.grounded, walking.Sprinting, lookPitch);
            OtherState state = new OtherState(walking.MoveTime, position, walking.Yaw, placement, !moved, anim, DeckNow);
            if (playback != null)
            {
                playback.Add(state.Time, position, walking.Yaw, !moved, placement != sentPlacement, Time.unscaledTimeAsDouble, anim.ToUInt());
            }
            sentPitch = pitch;
            sentMoveTime = walking.MoveTime;
            sentPosition = position;
            sentYaw = walking.Yaw;
            sentPlacement = placement;
            OtherStateRpc(state);
        }

        [Rpc(SendTo.Owner, Delivery = RpcDelivery.Unreliable)]
        private void OwnerStateRpc(OwnerState message)
        {
            if (predictor == null || (seenPlacement >= 0 && message.tick <= newestTick))
            {
                return;
            }
            newestTick = message.tick;
            heardAt = Time.unscaledTime;
            ping.Answered(message.handled, Time.unscaledTime);
            Ping = ping.Milliseconds;
            ServerFrameRate = message.serverFrameRate;
            if (mount != null && deck == null || message.deck != DeckNow)
            {
                // Riding: the placement that takes the player out of the seat is checked once the seat is free here too.
                return;
            }
            bool placed = message.placement != seenPlacement || !deckKnown;
            deckKnown = true;
            seenPlacement = message.placement;
            if (awaitingPlacement && !placed)
            {
                return;
            }
            awaitingPlacement = false;
            Vector3 correction = predictor.Answer(message.handled, message.state, placed);
            glide += correction;
            if (!placed)
            {
                LargestCorrection = Mathf.Max(LargestCorrection, correction.magnitude);
            }
            if (placed || glide.sqrMagnitude > SnapDistance * SnapDistance)
            {
                glide = Vector3.zero;
            }
        }

        [Rpc(SendTo.NotOwner, Delivery = RpcDelivery.Unreliable)]
        private void OtherStateRpc(OtherState message)
        {
            if (IsServer || playback == null || mount != null && deck == null || message.deck != DeckNow)
            {
                return;
            }
            bool placed = seenPlacement >= 0 && message.placement != seenPlacement;
            seenPlacement = message.placement;
            if (placed)
            {
                awaitingPlacement = false;
            }
            playback.Add(message.Time, message.position, message.Yaw, message.resting, placed, Time.unscaledTimeAsDouble, message.anim.ToUInt());
        }

        /// <summary>Server: horizontal speed since the last sent state, along the movement clock, in the look direction (x right, y forward).</summary>
        private Vector2 ServerVelocity(Vector3 position)
        {
            double seconds = Walking.MoveTime - sentMoveTime;
            if (sentMoveTime < 0d || seconds <= 0.0001d || placement != sentPlacement)
            {
                return Vector2.zero;
            }
            Vector3 world = (position - sentPosition) / (float)seconds;
            world.y = 0f;
            Vector3 local = Quaternion.Euler(0f, -Walking.Yaw, 0f) * world;
            return new Vector2(local.x, local.z);
        }
    }
}
