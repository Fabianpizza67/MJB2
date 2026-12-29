using CityGame.Characters.Animation;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Bikes
{
    /// <summary>The saddle, with feet that follow the pedals, or the rack behind it with the legs hanging down.</summary>
    public sealed class BikeMount : IPlayerMount
    {
        // From the body mesh: hip joint, knee and the sole under the heel, at the reference height.
        private const float HipJoint = 0.9f;
        private const float Thigh = 0.41f;
        private const float Shin = 0.45f;
        private const float HipsPivot = 0.95f;

        private readonly bool rider;
        private readonly bool sporty;
        private readonly float seatY;
        private readonly float seatZ;
        private SeatPose pose;
        private float scale = 1f;

        public BikeMount(Transform root, bool rider, bool sporty)
        {
            Vehicle = root;
            this.rider = rider;
            this.sporty = sporty;
            seatY = rider ? BikeMesh.SaddleY : BikeMesh.RackY;
            seatZ = rider ? BikeMesh.SaddleZ : BikeMesh.RackZ + 0.02f;
            Transform eye = new GameObject("Eye").transform;
            eye.SetParent(root, false);
            eye.localPosition = new Vector3(0f, seatY + 0.76f, seatZ + (rider ? sporty ? 0.24f : 0.12f : 0.08f));
            EyeAnchor = eye;
        }

        public Transform Vehicle { get; }
        public Vector3 SeatPosition => Vehicle.TransformPoint(new Vector3(0f, 0f, seatZ));
        public float SeatYaw => Vehicle.eulerAngles.y;
        public Transform EyeAnchor { get; }
        public Vector3 DoorPoint => EyeAnchor.position;
        public float LookUp => -75f;
        public float LookDown => 74f;
        public float FieldOfView => Vehicles.VehicleClientSettings.CabinFov;
        public Vector3 ExitSpot => Vehicle.position - Vehicle.right * 0.6f + Vector3.up * 0.05f;

        public bool Fit(byte bodyType, Vector3 size, SeatPose into)
        {
            pose = into;
            scale = Mathf.Max(0.5f, size.y);
            into.squeeze = Vector3.one;
            into.recline = 0f;
            into.fits = true;
            into.pose.Reset();
            into.pose.hipsOffset = new Vector3(0f, (seatY + 0.085f) / scale - HipsPivot, 0f);
            if (rider)
            {
                float lean = sporty ? 34f : 9f;
                into.pose.Set(Bone.Spine, lean, 0f, 0f);
                into.pose.Set(Bone.Head, -lean * 0.8f, 0f, 0f);
                float arm = sporty ? -92f : -58f;
                into.pose.Set(Bone.UpperArmLeft, arm, 0f, -4f);
                into.pose.Set(Bone.UpperArmRight, arm, 0f, 4f);
                into.pose.Set(Bone.ForearmLeft, sporty ? -12f : -26f, 0f, 0f);
                into.pose.Set(Bone.ForearmRight, sporty ? -12f : -26f, 0f, 0f);
                Pedal(0f, 0f);
                into.Grip(bodyType);
                return true;
            }
            into.pose.Set(Bone.Spine, 4f, 0f, 0f);
            into.pose.Set(Bone.ThighLeft, -66f, 0f, -20f);
            into.pose.Set(Bone.ThighRight, -66f, 0f, 20f);
            into.pose.Set(Bone.ShinLeft, 52f, 0f, 0f);
            into.pose.Set(Bone.ShinRight, 52f, 0f, 0f);
            // Hands on the hips of the one in front.
            into.pose.Set(Bone.UpperArmLeft, -40f, 0f, -8f);
            into.pose.Set(Bone.UpperArmRight, -40f, 0f, 8f);
            into.pose.Set(Bone.ForearmLeft, -42f, 0f, 0f);
            into.pose.Set(Bone.ForearmRight, -42f, 0f, 0f);
            into.Grip(bodyType);
            return true;
        }

        /// <summary>Puts the feet on the pedals (0 = the right one down).</summary>
        /// <param name="foot">1 when the rider stands still with the left foot on the ground.</param>
        public void Pedal(float degrees, float foot)
        {
            if (pose == null || !rider)
            {
                return;
            }
            Leg(Bone.ThighRight, Bone.ShinRight, 1f, degrees, 0f);
            Leg(Bone.ThighLeft, Bone.ShinLeft, -1f, degrees + 180f, foot);
        }

        private void Leg(Bone thigh, Bone shin, float side, float degrees, float ground)
        {
            float a = degrees * Mathf.Deg2Rad;
            float y = BikeMesh.Crank.y - Mathf.Cos(a) * BikeMesh.PedalRadius + 0.09f;
            float z = BikeMesh.Crank.z - Mathf.Sin(a) * BikeMesh.PedalRadius - seatZ - 0.04f;
            y = Mathf.Lerp(y, 0.14f, ground) / scale;
            z = Mathf.Lerp(z, 0.12f, ground) / scale;
            float down = HipJoint + pose.pose.hipsOffset.y - y;
            float reach = Mathf.Clamp(Mathf.Sqrt(down * down + z * z), 0.2f, Thigh + Shin - 0.01f);
            float at = Mathf.Atan2(z, down);
            float up = Mathf.Acos(Mathf.Clamp((reach * reach + Thigh * Thigh - Shin * Shin) / (2f * reach * Thigh), -1f, 1f));
            float knee = Mathf.PI - Mathf.Acos(Mathf.Clamp((Thigh * Thigh + Shin * Shin - reach * reach) / (2f * Thigh * Shin), -1f, 1f));
            pose.pose.Set(thigh, -(at + up) * Mathf.Rad2Deg, 0f, side * Mathf.Lerp(2f, 9f, ground));
            pose.pose.Set(shin, knee * Mathf.Rad2Deg, 0f, 0f);
        }
    }
}
