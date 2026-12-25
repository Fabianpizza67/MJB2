using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Windows that crack in a crash or are smashed on purpose, and tyres that a spike strip runs flat.</summary>
    public sealed partial class VehicleService
    {
        /// <summary>What the garage asks for one pane goes by these points, like every other part.</summary>
        private const float SmashedShare = 14f;

        /// <summary>After a crash: the windows on the side of the hit take most, and glass far away only a little.</summary>
        private static void HurtWindows(byte[] parts, float points, bool front, bool rear, bool left, bool right)
        {
            bool none = !front && !rear && !left && !right;
            Hurt(parts, VehicleParts.WindowFront, points * (front || none ? 1.5f : 0.3f));
            Hurt(parts, VehicleParts.WindowRear, points * (rear ? 1.5f : 0.15f));
            Hurt(parts, VehicleParts.WindowFrontLeft, points * (left ? 1.5f : front ? 0.35f : 0.1f));
            Hurt(parts, VehicleParts.WindowRearLeft, points * (left ? 1.3f : rear ? 0.35f : 0.1f));
            Hurt(parts, VehicleParts.WindowFrontRight, points * (right ? 1.5f : front ? 0.35f : 0.1f));
            Hurt(parts, VehicleParts.WindowRearRight, points * (right ? 1.3f : rear ? 0.35f : 0.1f));
        }

        public static bool IsBroken(VehicleEntry entry, int window)
        {
            return entry.saved.damage[window] == 0;
        }

        /// <summary>Somebody smashes one window. False when there was no glass left in it.</summary>
        public bool SmashWindow(VehicleEntry entry, int window)
        {
            byte[] parts = entry.saved.damage;
            if (window < VehicleParts.FirstWindow || window >= VehicleParts.Count || parts[window] == 0)
            {
                return false;
            }
            parts[window] = 0;
            Hurt(parts, VehicleParts.Windows, SmashedShare);
            entry.dirty = true;
            entry.net?.ServerSetStatus(StatusOf(entry, entry.net.Status.level));
            Save(entry);
            return true;
        }

        /// <summary>The side window of the front or rear seats that is closest to a place beside the car.</summary>
        public static int WindowNear(VehicleEntry entry, Vector3 from)
        {
            if (entry.net == null)
            {
                return VehicleParts.WindowFrontLeft;
            }
            Vector3 local = entry.net.transform.InverseTransformPoint(from);
            bool back = local.z < -0.2f && entry.net.Layout.seats > 2;
            return local.x < 0f ? back ? VehicleParts.WindowRearLeft : VehicleParts.WindowFrontLeft : back ? VehicleParts.WindowRearRight : VehicleParts.WindowFrontRight;
        }

        /// <summary>Runs tyres flat (bits: front left, front right, rear left, rear right). The car still drives, slowly and pulling to one side, until it is repaired.</summary>
        public bool PopTyres(VehicleEntry entry, int which)
        {
            byte[] parts = entry.saved.damage;
            bool any = false;
            for (int i = 0; i < 4; i++)
            {
                if ((which & 1 << i) != 0 && parts[VehicleParts.WheelFrontLeft + i] > 0)
                {
                    parts[VehicleParts.WheelFrontLeft + i] = 0;
                    any = true;
                }
            }
            if (any)
            {
                entry.dirty = true;
                entry.net?.ServerSetStatus(StatusOf(entry, entry.net.Status.level));
                Save(entry);
            }
            return any;
        }
    }
}
