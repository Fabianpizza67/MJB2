using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Ambience
{
    /// <summary>When and how loud the sounds of the city are. Only sums, so everything here can be tested.</summary>
    public static class AmbienceRules
    {
        public const float WaterMetres = 26f;
        public const float GullMetres = 70f;
        public const float BellMetres = 420f;
        public const float MusicMetres = 32f;
        public const float ClosedMusicMetres = 7f;

        /// <summary>Nearer cars make their own sound.</summary>
        public const float TrafficNear = 60f;
        public const float TrafficFar = 380f;
        public const float TrafficSpeed = 3f;
        private const float MusicInside = 0.5f;
        private const float OpenCutoff = 6000f;
        private const float ClosedCutoff = 260f;
        private const float InsideCutoff = 22000f;

        /// <summary>Strokes for a stroke of the clock: 1 to 12.</summary>
        public static int Strokes(int hour)
        {
            int h = (hour % 24 + 24) % 12;
            return h == 0 ? 12 : h;
        }

        /// <summary>The hour that began between two looks at the clock, or -1. A clock that was set by hand jumps and does not ring.</summary>
        public static int HourStarted(float before, float now)
        {
            float step = Mathf.Repeat(now - before, 24f);
            return step > 0f && step < 0.25f && Mathf.FloorToInt(before) != Mathf.FloorToInt(now) ? Mathf.FloorToInt(now) % 24 : -1;
        }

        /// <summary>The nearest canal water, looked for in rings. False when there is none within the given distance.</summary>
        public static bool NearestWater(Vector3 from, float most, out Vector3 water)
        {
            water = Vector3.zero;
            for (float r = 0f; r <= most; r += r < 12f ? 2f : 6f)
            {
                int steps = r < 1f ? 1 : 16;
                for (int i = 0; i < steps; i++)
                {
                    float angle = i * Mathf.PI / 8f;
                    float x = from.x + Mathf.Cos(angle) * r;
                    float z = from.z + Mathf.Sin(angle) * r;
                    if (IsWater(x, z))
                    {
                        water = new Vector3(x, MapLayout.WaterLevel, z);
                        return true;
                    }
                }
            }
            return false;
        }

        public static bool IsWater(float x, float z)
        {
            if (x < -MapLayout.WorldHalfX || x > MapLayout.EastWorldX || Mathf.Abs(z) > MapLayout.WorldHalfZ)
            {
                return false;
            }
            return !MapLayout.InPlayArea(new Vector3(x, 0f, z)) || MapLayout.OverCanal(x, z);
        }

        public static float Water(float metres)
        {
            float k = Mathf.Clamp01(1f - metres / WaterMetres);
            return 0.4f * k * k;
        }

        /// <summary>One car's share of the far traffic. Nothing when it stands still, is near (it has its own sound) or is out of earshot.</summary>
        public static float Traffic(float metres, float speed)
        {
            if (speed < TrafficSpeed || metres < TrafficNear || metres > TrafficFar)
            {
                return 0f;
            }
            float away = 1f - (metres - TrafficNear) / (TrafficFar - TrafficNear);
            return Mathf.Clamp01((metres - TrafficNear) / 25f) * away * away * Mathf.Clamp01(speed / 16f);
        }

        /// <summary>From the shares of all cars to a volume: more cars are louder, but never above 0.35.</summary>
        public static float TrafficVolume(float shares)
        {
            return 0.35f * (1f - Mathf.Exp(-0.7f * shares));
        }

        public static bool Inside(IslandBuilding b, Vector3 world)
        {
            Vector3 at = b.Local(world);
            return Mathf.Abs(at.x) < b.width * 0.5f && at.z < 0f && at.z > -b.depth && at.y > -1f && at.y < b.Height;
        }

        /// <summary>Music of a cafe or shop: full inside, through an open door outside, and only a dull murmur right at a closed one.</summary>
        public static float Music(bool inside, bool open, float metresToDoor, out float cutoff)
        {
            if (inside)
            {
                cutoff = InsideCutoff;
                return MusicInside;
            }
            float k = Mathf.Clamp01(1f - metresToDoor / (open ? MusicMetres : ClosedMusicMetres));
            cutoff = open ? Mathf.Lerp(900f, OpenCutoff, k) : ClosedCutoff;
            return MusicInside * (open ? 0.75f : 0.16f) * k * k;
        }

        /// <summary>What walls leave of the sounds from outside.</summary>
        public static float Walls(bool inside, bool open)
        {
            return !inside ? 1f : open ? 0.45f : 0.18f;
        }

        /// <summary>The bell or a knock at an apartment: full inside that apartment, softer with the door or walls between.</summary>
        public static float AtDoor(bool insideThatFlat, bool insideAnother, bool knock)
        {
            float full = knock ? 1f : 0.7f;
            return insideThatFlat ? full : insideAnother ? full * 0.2f : full * (knock ? 0.8f : 0.35f);
        }
    }
}
