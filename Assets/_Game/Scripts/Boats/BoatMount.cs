using CityGame.Characters.Animation;
using CityGame.Player;
using CityGame.Player.Movement;
using CityGame.World;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>One place on a boat to sit.</summary>
    public sealed class BoatMount : IPlayerMount
    {
        private const float EyeHeight = 1.2f;
        private readonly Vector3 feet;
        private readonly float yaw;
        private readonly BoatNet boat;
        private readonly bool helm;

        public BoatMount(BoatNet boat, Vector3 feet, float yaw, bool helm)
        {
            Transform root = boat.transform;
            Vehicle = root;
            this.boat = boat;
            this.helm = helm;
            this.feet = feet;
            this.yaw = yaw;
            Transform eye = new GameObject("Eye").transform;
            eye.SetParent(root, false);
            eye.localPosition = feet + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, EyeHeight, 0.08f);
            eye.localRotation = Quaternion.Euler(0f, yaw, 0f);
            EyeAnchor = eye;
        }

        /// <summary>What the arms do here: hold the oars, hold the wheel, or nothing.</summary>
        public Stance Stance => !helm || boat.Capsized ? Stance.None : boat.Spec.UsesFuel ? Stance.Helm : Stance.Row;

        /// <summary>For the arms: where the stroke is (0 to 1), or how far the wheel is turned (-1 to 1).</summary>
        public float Arms => boat.Spec.UsesFuel ? boat.Helm.Turn : boat.Stroke;

        public Transform Vehicle { get; }
        public Vector3 SeatPosition => Vehicle.TransformPoint(feet);
        public float SeatYaw => Vehicle.eulerAngles.y + yaw;
        public Transform EyeAnchor { get; }
        public Vector3 DoorPoint => EyeAnchor.position;
        public float LookUp => -70f;
        public float LookDown => 74f;
        public float FieldOfView => Vehicles.VehicleClientSettings.CabinFov;

        public bool Fit(byte bodyType, Vector3 size, SeatPose into)
        {
            return false;
        }

        public Vector3 ExitSpot
        {
            get
            {
                Vector3 spot = Vehicle.position + Vehicle.right * 2.4f;
                spot.y = MapLayout.WaterLevel - SwimRules.FloatDepth;
                return spot;
            }
        }
    }
}
