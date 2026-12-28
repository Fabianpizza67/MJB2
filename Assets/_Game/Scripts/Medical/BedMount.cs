using CityGame.Characters.Animation;
using CityGame.Player;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>Lying in a hospital bed. Works like a seat: every computer puts the body in the bed by its number.</summary>
    public sealed class BedMount : IPlayerMount
    {
        private readonly GameObject eye;
        private readonly GameObject body;

        /// <param name="number">The number of the bed plus one, as in LifeStatus.</param>
        public BedMount(int number)
        {
            Number = number;
            SeatPosition = HospitalPlaces.Bed(number - 1, out float yaw);
            SeatYaw = yaw;
            ExitSpot = HospitalPlaces.BesideBed(number - 1, out _);
            body = new GameObject("InBed");
            body.transform.SetPositionAndRotation(SeatPosition, Quaternion.Euler(0f, yaw, 0f));
            eye = new GameObject("BedEye");
            eye.transform.SetParent(body.transform, false);
            eye.transform.localPosition = new Vector3(0f, 0.42f, -0.68f);
            Camera view = Camera.main;
            FieldOfView = view != null ? view.fieldOfView : 65f;
        }

        public int Number { get; }

        public void End()
        {
            if (body != null)
            {
                Object.Destroy(body);
            }
        }

        public Vector3 SeatPosition { get; }
        public float SeatYaw { get; }
        public Transform EyeAnchor => eye != null ? eye.transform : null;
        public Transform Vehicle => body.transform;
        public Vector3 DoorPoint => eye.transform.position;
        public float LookUp => -75f;
        public float LookDown => 45f;
        public float FieldOfView { get; }
        public Vector3 ExitSpot { get; }

        public bool Fit(byte bodyType, Vector3 size, SeatPose into)
        {
            return false;
        }
    }
}
