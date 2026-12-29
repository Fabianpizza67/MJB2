using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>
    /// Where somebody in a vehicle looks, measured from their seat, in two bytes: 2 degree steps, 0 is straight ahead. A vehicle can turn as it likes, so this
    /// only changes when somebody really looks somewhere else. Every number is a valid look: there is nothing to refuse, only to limit.
    /// </summary>
    public static class SeatLook
    {
        public const float Step = 2f;
        public const float MostYaw = 150f;
        public const float MostPitch = 86f;

        public static ushort Pack(float yaw, float pitch)
        {
            if (float.IsNaN(yaw) || float.IsNaN(pitch) || float.IsInfinity(yaw) || float.IsInfinity(pitch))
            {
                return 0;
            }
            sbyte y = (sbyte)Mathf.RoundToInt(Mathf.Clamp(yaw, -MostYaw, MostYaw) / Step);
            sbyte p = (sbyte)Mathf.RoundToInt(Mathf.Clamp(pitch, -MostPitch, MostPitch) / Step);
            return (ushort)((byte)y | (byte)p << 8);
        }

        public static float Yaw(ushort packed)
        {
            return Mathf.Clamp((sbyte)(packed & 0xFF) * Step, -MostYaw, MostYaw);
        }

        public static float Pitch(ushort packed)
        {
            return Mathf.Clamp((sbyte)(packed >> 8) * Step, -MostPitch, MostPitch);
        }

        /// <summary>What the server passes on of a number from a client: the same look, within the limits.</summary>
        public static ushort Limit(ushort packed)
        {
            return Pack(Yaw(packed), Pitch(packed));
        }
    }
}
