using CityGame.Characters.Animation;
using CityGame.Player;
using CityGame.Rides;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>One place in the bus. Somebody who stands is fixed to their place too, so nobody slides or falls through the floor.</summary>
    public sealed class BusMount : IPlayerMount
    {
        private readonly RideNet bus;
        private readonly Vector3 feet;
        private readonly bool stands;

        public BusMount(RideNet bus, Vector3 feet, bool stands)
        {
            this.bus = bus;
            this.feet = feet;
            this.stands = stands;
            Transform eye = new GameObject("Eye").transform;
            eye.SetParent(bus.transform, false);
            eye.localPosition = feet + new Vector3(0f, stands ? 1.62f : 1.2f, 0.08f);
            EyeAnchor = eye;
        }

        public Transform Vehicle => bus.transform;
        public Vector3 SeatPosition => Vehicle.TransformPoint(feet);
        public float SeatYaw => Vehicle.eulerAngles.y;
        public Transform EyeAnchor { get; }
        public Vector3 DoorPoint => Vehicle.TransformPoint(new Vector3(1.2f, BusBody.Floor + 1.5f, 0.1f));
        public float LookUp => -70f;
        public float LookDown => 74f;
        public float FieldOfView => Vehicles.VehicleClientSettings.CabinFov;

        /// <summary>Beside a bus that stands; of a moving one at the nearest stop, where the server puts somebody who disconnects.</summary>
        public Vector3 ExitSpot
        {
            get
            {
                if (Mathf.Abs(bus.Shown.speed) < 0.5f)
                {
                    return Vehicle.TransformPoint(BusBody.Out[0]) + Vector3.up * 0.2f;
                }
                BusLine line = BusLine.City;
                return line.stops[line.NearestStop(new Vector2(Vehicle.position.x, Vehicle.position.z))].Waiting;
            }
        }

        public bool Fit(byte bodyType, Vector3 size, SeatPose into)
        {
            if (!stands)
            {
                return false;
            }
            into.squeeze = Vector3.one;
            into.recline = 0f;
            into.fits = true;
            into.pose.Reset();
            into.pose.hipsOffset = Vector3.zero;
            // One hand at the bar under the roof, feet a little apart.
            into.pose.Set(Bone.UpperArmRight, -158f, 0f, 8f);
            into.pose.Set(Bone.ForearmRight, -14f, 0f, 0f);
            into.pose.Set(Bone.UpperArmLeft, 4f, 0f, -7f);
            into.pose.Set(Bone.ThighLeft, 0f, 0f, -5f);
            into.pose.Set(Bone.ThighRight, 0f, 0f, 5f);
            return true;
        }
    }
}
