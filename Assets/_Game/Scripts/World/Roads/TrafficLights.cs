using System;
using UnityEngine;

namespace CityGame.World.Roads
{
    public enum LightColour : byte
    {
        Red = 0,
        Orange = 1,
        Green = 2
    }

    public enum WalkSign : byte
    {
        Red = 0,
        Green = 1,
        /// <summary>Green blinks: finish crossing, do not start.</summary>
        Ending = 2
    }

    /// <summary>One street that comes into a junction with lights.</summary>
    public struct LightArm
    {
        /// <summary>Unique in the city: junction x 4 + arm. This is the number the server reports when somebody drives through red.</summary>
        public int id;
        public int junction;
        /// <summary>From the middle of the junction out along the street (x, z).</summary>
        public Vector2 outward;
        public Vector2 centre;
        /// <summary>Half the width of the paved street.</summary>
        public float halfWidth;
        /// <summary>From the middle of the junction to the pole, the walkers' crossing and the stop line.</summary>
        public float pole;
        public float crossingFrom;
        public float crossingTo;
        public float stop;
        /// <summary>Streets along z; the others run along x.</summary>
        public bool alongZ;
        /// <summary>False when no street leaves the junction on this side.</summary>
        public bool open;

        /// <summary>The right-hand side of somebody driving into the junction.</summary>
        public Vector2 Right => new Vector2(-outward.y, outward.x);

        public Vector2 At(float along, float right)
        {
            return centre + outward * along + Right * right;
        }
    }

    /// <summary>
    /// The traffic lights of the city. What a light shows is only a function of the shared server time, so every computer and the server
    /// agree without sending anything. The streets along x and those along z take turns; walkers cross a street while it is red.
    /// </summary>
    public static class TrafficLights
    {
        public const float MainGreen = 20f;
        public const float SideGreen = 12f;
        public const float OrangeSeconds = 3f;
        /// <summary>Everybody red, so the junction can empty.</summary>
        public const float ClearSeconds = 2f;
        public const float Cycle = MainGreen + SideGreen + 2f * (OrangeSeconds + ClearSeconds);
        /// <summary>Walkers start after the cars have red and stop well before they get green again.</summary>
        public const float WalkEnding = 4f;
        /// <summary>The next junction along the street is this much later, so a car at 50 km/h often finds green again.</summary>
        private const float JunctionOffset = 8f;

        private static readonly Vector2[] OldJunctions =
        {
            new Vector2(-115f, 13f), new Vector2(0f, 13f), new Vector2(115f, 13f), new Vector2(-115f, -13f), new Vector2(0f, -13f), new Vector2(115f, -13f)
        };

        /// <summary>The six of the old city, then those of Mainland.json.</summary>
        public static readonly Vector2[] Junctions = MakeJunctions();

        private static LightArm[] arms;

        /// <summary>Four per junction: east, west, then the two along z.</summary>
        public static LightArm[] Arms => arms ?? (arms = MakeArms());

        private static Vector2[] MakeJunctions()
        {
            float[] more = Island.MainlandData.Current.lights;
            Vector2[] made = new Vector2[OldJunctions.Length + more.Length / 5];
            OldJunctions.CopyTo(made, 0);
            for (int i = 0; i < more.Length / 5; i++)
            {
                made[OldJunctions.Length + i] = new Vector2(more[i * 5], more[i * 5 + 1]);
            }
            return made;
        }

        private static LightArm[] MakeArms()
        {
            LightArm[] made = new LightArm[Junctions.Length * 4];
            for (int j = 0; j < Junctions.Length; j++)
            {
                Vector2 c = Junctions[j];
                bool middle = Mathf.Approximately(c.x, 0f);
                int far = j - OldJunctions.Length;
                float[] more = Island.MainlandData.Current.lights;
                for (int a = 0; a < 4; a++)
                {
                    bool alongZ = a >= 2;
                    float sign = (a & 1) == 0 ? 1f : -1f;
                    bool bridge = alongZ && sign * c.y < 0f;
                    made[j * 4 + a] = new LightArm
                    {
                        id = j * 4 + a, junction = j, centre = c, alongZ = alongZ,
                        outward = alongZ ? new Vector2(0f, sign) : new Vector2(sign, 0f),
                        halfWidth = far >= 0 ? more[far * 5 + (alongZ ? 3 : 2)] : !alongZ ? 5f : bridge || middle ? 4f : 3f, open = far < 0 || ((int)more[far * 5 + 4] & (1 << a)) != 0,
                        pole = alongZ ? 7f : 6.6f, crossingFrom = alongZ ? 5.3f : 4.4f, crossingTo = alongZ ? 7.2f : 6.2f, stop = alongZ ? 8f : 8.6f
                    };
                }
            }
            return made;
        }

        private static float Phase(int junction, double time)
        {
            double t = (time - junction % 3 * JunctionOffset) % Cycle;
            return (float)(t < 0d ? t + Cycle : t);
        }

        /// <summary>What cars on this arm see.</summary>
        public static LightColour Cars(in LightArm arm, double time)
        {
            return Cars(arm.junction, arm.alongZ, time);
        }

        public static LightColour Cars(int junction, bool alongZ, double time)
        {
            float t = Phase(junction, time);
            float start = alongZ ? MainGreen + OrangeSeconds + ClearSeconds : 0f;
            float green = alongZ ? SideGreen : MainGreen;
            float since = t - start;
            return since < 0f || since >= green + OrangeSeconds ? LightColour.Red : since < green ? LightColour.Green : LightColour.Orange;
        }

        /// <summary>What walkers see who cross this arm: the opposite of its cars.</summary>
        public static WalkSign Walkers(int junction, bool alongZ, double time)
        {
            float t = Phase(junction, time);
            // They walk while the other direction drives.
            float start = alongZ ? 0f : MainGreen + OrangeSeconds + ClearSeconds;
            float green = alongZ ? MainGreen : SideGreen;
            float since = t - start;
            return since < 0f || since >= green ? WalkSign.Red : since < green - WalkEnding ? WalkSign.Green : WalkSign.Ending;
        }

        /// <summary>All states of the city in one number, to compare two computers.</summary>
        public static string Describe(double time)
        {
            char[] text = new char[Junctions.Length * 4];
            for (int j = 0; j < Junctions.Length; j++)
            {
                text[j * 4] = "ROG"[(int)Cars(j, false, time)];
                text[j * 4 + 1] = "ROG"[(int)Cars(j, true, time)];
                text[j * 4 + 2] = "rge"[(int)Walkers(j, false, time)];
                text[j * 4 + 3] = "rge"[(int)Walkers(j, true, time)];
            }
            return new string(text);
        }

        /// <summary>Only a few junctions have a camera for the red light, always the same ones: mostly the police has to see it.</summary>
        public static bool HasCamera(int junction)
        {
            return junction % 9 == 3;
        }

        /// <summary>The arm whose stop line a car crossed while driving into the junction, or -1.</summary>
        public static int Crossed(Vector2 before, Vector2 after)
        {
            if (before == after)
            {
                return -1;
            }
            LightArm[] all = Arms;
            for (int i = 0; i < all.Length; i++)
            {
                if (!all[i].open)
                {
                    continue;
                }
                Vector2 c = all[i].centre;
                float far = Vector2.Dot(before - c, all[i].outward);
                float near = Vector2.Dot(after - c, all[i].outward);
                if (far < all[i].stop || near >= all[i].stop || far - near > 12f)
                {
                    continue;
                }
                float t = (far - all[i].stop) / Math.Max(0.0001f, far - near);
                // Only the right half of the street: the left half is for traffic that leaves the junction.
                float side = Vector2.Dot(Vector2.Lerp(before, after, t) - c, all[i].Right);
                if (side > -0.3f && side < all[i].halfWidth + 0.5f)
                {
                    return i;
                }
            }
            return -1;
        }
    }

    /// <summary>
    /// What the server noticed on the road. The law service listens and writes the fines.
    /// </summary>
    public static class TrafficEvents
    {
        /// <summary>Car id, <see cref="LightArm.id"/> and the server time of somebody driving through a red light.</summary>
        public static event Action<long, int, double> RedLightPassed;

        /// <summary>Car id, camera id, its speed and the limit there in km/h, and the server time. Fires for every car that passes a camera.</summary>
        public static event Action<long, int, float, int, double> SpeedCameraPassed;

        public static void RaiseRedLight(long car, int light, double time)
        {
            RedLightPassed?.Invoke(car, light, time);
        }

        public static void RaiseSpeedCamera(long car, int camera, float kmh, int limit, double time)
        {
            SpeedCameraPassed?.Invoke(car, camera, kmh, limit, time);
        }
    }
}
