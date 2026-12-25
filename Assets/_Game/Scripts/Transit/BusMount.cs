using CityGame.Characters.Animation;
using CityGame.Player;
using CityGame.Rides;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>A seat in the bus. Who stands is on a DeckMount and walks around.</summary>
    public sealed class BusMount : IPlayerMount
    {
        private readonly RideNet bus;
        private readonly Vector3 feet;

        public BusMount(RideNet bus, Vector3 feet)
        {
            this.bus = bus;
            this.feet = feet;
            Transform eye = new GameObject("Eye").transform;
            eye.SetParent(bus.transform, false);
            eye.localPosition = feet + new Vector3(0f, 1.2f, 0.08f);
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
            return false;
        }
    }
}
