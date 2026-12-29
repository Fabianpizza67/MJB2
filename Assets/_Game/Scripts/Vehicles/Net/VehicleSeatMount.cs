using CityGame.Characters.Animation;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// One seat as something a player can ride in. The eye anchor is a child of the car's picture, so riders move smoothly. For the local
    /// player the eye also follows the seat adjustment, their height and, unless that is switched off, the pull of braking and accelerating.
    /// </summary>
    public sealed class VehicleSeatMount : IPlayerMount
    {
        /// <summary>Room between the eyes and the lining; the near plane of the camera is 0.1 m away.</summary>
        public const float HeadRoom = 0.11f;
        private const float MostPull = 0.028f;
        private const float PullPerG = 0.045f;
        private const float PullSeconds = 0.18f;
        private const float HeightShift = 0.4f;

        private readonly Transform root;
        private readonly CabinLayout cabin;
        private readonly Vector3 feet;
        private readonly Vector3 exit;
        private readonly Vector3 eye;
        private readonly Vector3 door;
        private readonly int seat;
        private readonly VehicleNet car;
        private readonly Vector3 bed;
        private float lastSpeed;
        private Vector3 pull;
        private bool followed;

        public VehicleSeatMount(Transform root, CabinLayout cabin, int seat, VehicleNet car)
        {
            this.root = root;
            this.car = car;
            bed = cabin.style.shape == VehicleShape.Semi ? InteriorMeshes.InBed(cabin) : Vector3.zero;
            this.cabin = cabin;
            this.seat = seat;
            VehicleLayout layout = cabin.seats;
            feet = layout.SeatFeet(seat);
            exit = layout.exit[seat];
            eye = layout.eye[seat];
            float side = exit.x < 0f ? -1f : 1f;
            door = new Vector3(side * (cabin.style.halfWidth + 0.12f), Mathf.Min(eye.y, cabin.roofY - 0.16f), eye.z - 0.06f);
            Transform anchor = new GameObject("Eye" + seat).transform;
            anchor.SetParent(root, false);
            anchor.localPosition = EyeAt(cabin, eye, Vector2.zero, 0f);
            EyeAnchor = anchor;
        }

        public Transform Vehicle => root;

        /// <summary>In the bunk behind the seats of a truck instead of on the seat.</summary>
        public bool Resting => car != null && car.IsSpawned && car.Cabin.Resting(seat);
        public Vector3 SeatPosition => root.TransformPoint(Resting ? bed : feet);
        public float SeatYaw => root.eulerAngles.y + (Resting ? 270f : 0f);
        public Transform EyeAnchor { get; }
        public Vector3 DoorPoint => root.TransformPoint(door);
        public float LookUp => -48f;
        public float LookDown => 74f;
        public float FieldOfView => VehicleClientSettings.CabinFov;

        public bool Fit(byte bodyType, Vector3 size, SeatPose into)
        {
            SeatFit.Solve(cabin, seat, bodyType, size, into);
            return true;
        }

        /// <summary>How tall the local player is compared with the average (1); set by the character.</summary>
        public static float LocalHeight { get; set; } = 1f;

        /// <summary>
        /// Where the eyes of somebody are: the seat's own place, moved by the seat adjustment (x forward, y up), a little higher for tall people,
        /// never closer to the lining or the glass than <see cref="HeadRoom"/> and never in the steering wheel.
        /// </summary>
        public static Vector3 EyeAt(CabinLayout cabin, Vector3 eye, Vector2 seat, float taller)
        {
            Vector3 at = eye + new Vector3(0f, seat.y + taller, seat.x);
            at.z = Mathf.Min(at.z, cabin.wheelCentre.z - 0.24f);
            at.y = Mathf.Min(at.y, Mathf.Min(cabin.CeilingAt(at.z), cabin.CeilingAt(at.z + HeadRoom)) - HeadRoom);
            return at;
        }

        /// <summary>The local player's own seat, every frame after the car moved.</summary>
        public void Follow(string model, in VehicleSnapshot shown, bool still, float dt)
        {
            Vector3 wanted = Vector3.zero;
            if (!still && followed && dt > 0.0001f)
            {
                float forward = Mathf.Clamp((shown.speed - lastSpeed) / dt / 9.81f, -1.2f, 1.2f);
                float yawRate = Mathf.DeltaAngle(lastYaw, shown.yaw) / dt * Mathf.Deg2Rad;
                float sideways = Mathf.Clamp(yawRate * shown.speed / 9.81f, -1.2f, 1.2f);
                // The head goes where the body wants to go on: forward while braking, outward in a bend.
                wanted = new Vector3(-sideways * 0.6f, 0f, -forward) * PullPerG;
                wanted = Vector3.ClampMagnitude(wanted, MostPull);
            }
            lastSpeed = shown.speed;
            lastYaw = shown.yaw;
            followed = true;
            pull = still ? Vector3.zero : Vector3.Lerp(pull, wanted, 1f - Mathf.Exp(-dt / PullSeconds));
            float taller = (LocalHeight - 1f) * HeightShift;
            // In the bunk the head lies on the pillow, a little up to look around.
            EyeAnchor.localPosition = Resting ? bed + new Vector3(0.66f, 0.34f, 0f) : EyeAt(cabin, eye, VehicleClientSettings.SeatOf(model), taller) + pull;
            if (still)
            {
                // Comfort: the view keeps the horizon level instead of rocking with the body's pitch and roll.
                EyeAnchor.rotation = Quaternion.Euler(0f, root.eulerAngles.y, 0f);
            }
            else
            {
                EyeAnchor.localRotation = Quaternion.identity;
            }
        }

        private float lastYaw;

        public Vector3 ExitSpot
        {
            get
            {
                Vector3 spot = root.TransformPoint(exit);
                spot.y = root.position.y + 0.05f;
                return spot;
            }
        }
    }
}
