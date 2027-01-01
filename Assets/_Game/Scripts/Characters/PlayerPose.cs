using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Characters.Seats;
using CityGame.Core;
using CityGame.Player;
using CityGame.Player.Deck;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Characters
{
    /// <summary>
    /// Sitting and emotes of one player, and the source of its animation. Everyone receives the seat (2 bytes) and the
    /// emote (1 byte) as network variables, so late joiners see them at once; movement and look come with the state
    /// messages (<see cref="AnimPack"/>). The own player animates at once from its own prediction.
    /// This file: the state every peer sees and the own player's input. PlayerPose.Server.cs: requests and checks. PlayerPose.Look.cs: where
    /// somebody in a vehicle looks.
    /// </summary>
    public sealed partial class PlayerPose : NetworkBehaviour, IAnimSource
    {
        private const float MaxShownSpeed = 12f;

        [SerializeField] private InputActionAsset controls;

        private readonly NetworkVariable<short> seat = new NetworkVariable<short>(-1);
        private readonly NetworkVariable<byte> emote = new NetworkVariable<byte>();

        private static readonly List<PlayerPose> All = new List<PlayerPose>(64);

        private PlayerCharacter character;
        private PlayerController controller;
        private PlayerView view;
        private InputAction interactAction;
        private InputAction moveAction;
        private Vector3 lastPosition;
        private bool hasLastPosition;
        private DeckMount lastBoard;
        private bool standingUp;
        private float nextEmoteAllowed;

        /// <summary>The own player's pose (null until spawned).</summary>
        public static PlayerPose Local { get; private set; }

        /// <summary>Seat id, or -1 when not seated (as the server decided).</summary>
        public int Seat => seat.Value;

        /// <summary>Seated as far as this computer knows: the own player stops sitting the moment it walks.</summary>
        public bool IsSeated => seat.Value >= 0 && !standingUp;

        /// <summary>The emote playing now, or <see cref="Emotes.None"/>.</summary>
        public byte Emote => (byte)(emote.Value & 7);

        public Transform Anchor => transform;
        public bool IsLocal => IsOwner;
        public CharacterModel Model => character != null ? character.Model : null;

        /// <summary>Seconds until the own player may start another emote.</summary>
        public float EmoteCooldownLeft => Mathf.Max(0f, nextEmoteAllowed - Time.unscaledTime);

        private void Awake()
        {
            character = GetComponent<PlayerCharacter>();
            controller = GetComponent<PlayerController>();
            view = GetComponent<PlayerView>();
        }

        public override void OnNetworkSpawn()
        {
            All.Add(this);
            seat.OnValueChanged += OnSeatChanged;
            if (IsOwner)
            {
                Local = this;
                if (controls != null)
                {
                    interactAction = controls.FindAction("Player/Interact", true);
                    moveAction = controls.FindAction("Player/Move", true);
                }
                CharacterAnimSystem.ViewCamera = GetComponentInChildren<Camera>(true);
            }
            if (IsServer)
            {
                OnServerSpawn();
            }
            if (!HeadlessMode.Active)
            {
                SeatRegistry.Ensure();
                CharacterAnimSystem.Register(this);
            }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            seat.OnValueChanged -= OnSeatChanged;
            CharacterAnimSystem.Unregister(this);
            if (IsServer)
            {
                OnServerDespawn();
            }
            if (Local == this)
            {
                Local = null;
            }
        }

        /// <summary>True when any player visibly sits on this seat (clients use it to pick a free one).</summary>
        public static bool SeenOccupied(int seatId)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Seat == seatId)
                {
                    return true;
                }
            }
            return false;
        }

        private void OnSeatChanged(short before, short after)
        {
            standingUp = false;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }
            if (IsServer)
            {
                ServerUpdate();
                ServerLook();
            }
            if (IsOwner)
            {
                OwnerLook();
            }
            if (IsOwner && seat.Value >= 0 && !standingUp && !UiFocus.IsOpen && moveAction != null)
            {
                if (moveAction.ReadValue<Vector2>() != Vector2.zero)
                {
                    // Walking stands up; the server sees the same input and frees the seat by itself.
                    standingUp = true;
                }
                else if (interactAction.WasPressedThisFrame() && Cursor.lockState == CursorLockMode.Locked && !UsesFromSeat)
                {
                    RequestStand();
                }
            }
        }

        /// <summary>The own player on furniture, or false. Where the eyes are then is up to the view.</summary>
        public bool OnFurniture(out SeatInfo info)
        {
            info = default;
            return IsSeated && SeatRegistry.TryGet(seat.Value, out info) && info.indoors;
        }

        /// <summary>From a sofa the key works the television or lamp that is looked at, and does not stand up as well.</summary>
        private bool UsesFromSeat => OnFurniture(out _) && PlayerInteractor.Local != null && PlayerInteractor.Local.Target is Housing.Scene.HomePieceUse piece && !piece.IsSeat;

        // ---------------------------------------------------------------- own player: requests

        public void RequestSit(int seatId)
        {
            if (IsOwner && seatId >= 0 && seatId <= short.MaxValue)
            {
                SitRpc((short)seatId);
            }
        }

        public void RequestStand()
        {
            if (IsOwner && seat.Value >= 0)
            {
                standingUp = true;
                StandRpc();
            }
        }

        /// <summary>False while the cooldown runs (the server checks it again).</summary>
        public bool RequestEmote(byte id)
        {
            if (!IsOwner || !Emotes.IsValid(id) || Time.unscaledTime < nextEmoteAllowed)
            {
                return false;
            }
            nextEmoteAllowed = Time.unscaledTime + Emotes.Cooldown;
            EmoteRpc(id);
            return true;
        }

        // ---------------------------------------------------------------- animation source

        public void FillInputs(ref AnimInputs inputs)
        {
            Transform visuals = Model != null && Model.transform.parent != null ? Model.transform.parent : transform;
            inputs.lookYaw = visuals.eulerAngles.y;
            if (IsOwner && controller != null && controller.TryGetOwnMotion(out Player.Movement.MoveState state, out bool sprint))
            {
                DeckMount board = controller.OnDeck;
                Vector3 position = controller.MotionPlace;
                hasLastPosition &= board == lastBoard;
                lastBoard = board;
                Vector3 world = Vector3.zero;
                float dt = Time.deltaTime;
                if (hasLastPosition && dt > 0f)
                {
                    world = Vector3.ClampMagnitude((position - lastPosition) / dt, MaxShownSpeed);
                    world.y = 0f;
                }
                lastPosition = position;
                hasLastPosition = true;
                Vector3 local = Quaternion.Euler(0f, board != null ? -board.Yaw : -inputs.lookYaw, 0f) * world;
                inputs.velocity = new Vector2(local.x, local.z);
                inputs.verticalVelocity = state.verticalVelocity;
                inputs.grounded = state.grounded;
                inputs.climbing = Player.Movement.ClimbRules.IsClimbing(state.verticalVelocity, state.grounded);
                inputs.sprint = sprint;
                inputs.lookPitch = view != null ? Mathf.Clamp(view.Pitch, -Look.MaxPitch, Look.MaxPitch) : 0f;
            }
            else if (controller != null)
            {
                AnimPack.FromUInt(controller.ShownAnim).ApplyTo(ref inputs);
            }

            // The seat position stays after standing up, so the body can slide back from it.
            inputs.seated = false;
            inputs.carried = false;
            IPlayerMount mount = controller != null ? controller.Mount : null;
            bool lying = false;
            bool bunk = mount is Vehicles.VehicleSeatMount place && place.Resting;
            if (bunk || mount is Medical.BedMount || mount is Life.EscortMount lies && lies.Lies || mount is Life.RideMount rides && rides.Lies)
            {
                // Lying in a bed, on a stretcher or in somebody's arms.
                inputs.lookYaw = mount.SeatYaw;
                inputs.lookPitch = 0f;
                inputs.velocity = Vector2.zero;
                inputs.verticalVelocity = 0f;
                inputs.grounded = true;
                inputs.sprint = false;
            }
            else if (mount is Life.EscortMount escort)
            {
                // Led by an officer: on their feet, walking along.
                inputs.lookYaw = escort.SeatYaw;
                inputs.velocity = escort.Velocity;
                inputs.verticalVelocity = 0f;
                inputs.grounded = true;
                inputs.sprint = false;
            }
            else if (mount is Life.RideMount officer && officer.Walks)
            {
                inputs.lookYaw = officer.SeatYaw;
                inputs.velocity = officer.Velocity;
                inputs.verticalVelocity = 0f;
                inputs.grounded = true;
                inputs.sprint = false;
            }
            else if (mount is DeckMount deck)
            {
                Quaternion carrier = deck.Vehicle.rotation;
                inputs.carried = true;
                inputs.carryYaw = carrier.eulerAngles.y;
                inputs.carryTilt = carrier * Quaternion.Euler(0f, -inputs.carryYaw, 0f);
                inputs.lookYaw = inputs.carryYaw + deck.Yaw;
            }
            else if (mount != null)
            {
                // A vehicle seat uses the same seated pose as a bench.
                inputs.seated = true;
                inputs.seatPosition = mount.SeatPosition;
                inputs.seatYaw = mount.SeatYaw;
                inputs.seatTurn = mount.Vehicle.rotation;
                inputs.fit = FitIn(mount);
                LookFromSeat(mount, ref inputs);
                inputs.velocity = Vector2.zero;
                inputs.verticalVelocity = 0f;
                inputs.grounded = true;
                inputs.sprint = false;
            }
            else if (IsSeated && SeatRegistry.TryGet(seat.Value, out SeatInfo info))
            {
                inputs.seated = true;
                inputs.fit = null;
                inputs.seatPosition = info.position;
                inputs.seatYaw = info.yaw;
                lying = info.lies;
                if (lying)
                {
                    inputs.lookYaw = info.yaw;
                    inputs.lookPitch = 0f;
                }
            }
            byte packed = emote.Value;
            bool walking = IsOwner && inputs.velocity.sqrMagnitude > 0.25f;
            inputs.emote = walking ? Emotes.None : (byte)(packed & 7);
            inputs.emoteSerial = (byte)(packed >> 3);
            Life.PlayerLife life = character != null ? character.Life : null;
            inputs.holding = character != null && character.Holding || life != null && life.Status.item != 0;
            inputs.stance = life != null ? life.Status.Stance : Stance.None;
            inputs.limp = life == null || mount != null ? (sbyte)0 : life.Status.Marked(Life.LifeStatus.LimpLeftMark) ? (sbyte)-1 : life.Status.Marked(Life.LifeStatus.LimpRightMark) ? (sbyte)1 : (sbyte)0;
            inputs.blow = life != null ? life.Status.blow : (byte)0;
            inputs.blowKind = life != null ? life.Status.blowKind : Crime.BlowKind.Punch;
            inputs.climbing &= mount == null;
            if (inputs.climbing && inputs.stance != Stance.Down)
            {
                inputs.stance = Stance.Climb;
            }
            if (bunk || lying)
            {
                inputs.stance = Stance.Bed;
            }
            if (mount != null && inputs.seated && (inputs.stance == Stance.Down || inputs.stance == Stance.Bed))
            {
                // Badly hurt in a car: just sitting there.
                inputs.stance = Stance.None;
            }
            if (inputs.stance == Stance.None && controller.OnDeck != null && controller.OnDeck.Deck.Shape.height < 1.6f)
            {
                inputs.stance = Stance.Stoop;
            }
            if (inputs.stance == Stance.None && mount is Boats.BoatMount boat)
            {
                inputs.stance = boat.Stance;
                inputs.arms = boat.Arms;
            }
            if (inputs.stance == Stance.None && !inputs.seated && !inputs.carried && Player.Movement.SwimRules.Swimming(transform.position.y, CityGame.World.MapLayout.WaterLevel))
            {
                inputs.stance = Stance.Swim;
                Vector3 way = new Vector3(inputs.velocity.x, 0f, inputs.velocity.y);
                CityGame.World.Coast.WaterEffects.Touch(GetInstanceID(), CityGame.World.Coast.WaterThing.Person, transform.position, transform.rotation * way, 0.55f, -inputs.verticalVelocity);
            }
        }

        private readonly SeatPose fit = new SeatPose();
        private IPlayerMount fitMount;
        private Vector3 fitSize;
        private byte fitBody;
        private bool fitted;

        /// <summary>The made-to-measure pose for a seat; worked out again only for another seat or another body.</summary>
        private SeatPose FitIn(IPlayerMount mount)
        {
            CharacterModel model = Model;
            if (model == null)
            {
                return null;
            }
            if (mount != fitMount || model.BaseScale != fitSize || model.BodyType != fitBody)
            {
                fitMount = mount;
                fitSize = model.BaseScale;
                fitBody = model.BodyType;
                fitted = mount.Fit(fitBody, fitSize, fit);
                if (IsOwner)
                {
                    Vehicles.VehicleSeatMount.LocalHeight = model.HeightScale;
                }
            }
            return fitted ? fit : null;
        }
    }
}
