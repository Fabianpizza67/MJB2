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

        public BoatMount(Transform root, Vector3 feet)
        {
            Vehicle = root;
            this.feet = feet;
            Transform eye = new GameObject("Eye").transform;
            eye.SetParent(root, false);
            eye.localPosition = feet + new Vector3(0f, EyeHeight, 0.08f);
            EyeAnchor = eye;
        }

        public Transform Vehicle { get; }
        public Vector3 SeatPosition => Vehicle.TransformPoint(feet);
        public float SeatYaw => Vehicle.eulerAngles.y;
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
