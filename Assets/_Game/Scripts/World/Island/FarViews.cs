using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>
    /// Places far from the player that have to be there as well, because a television shows them. At most two at the same time and only the houses close to the camera, so
    /// it costs little memory; the player's own camera never draws them.
    /// </summary>
    public static class FarViews
    {
        public const int Most = 2;

        private struct View
        {
            public object key;
            public Vector3 at;
            public float radius;
        }

        private static readonly View[] Views = new View[Most];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            for (int i = 0; i < Most; i++)
            {
                Views[i] = default;
            }
        }

        /// <summary>False when two others are there already.</summary>
        public static bool Set(object key, Vector3 at, float radius)
        {
            int free = -1;
            for (int i = 0; i < Most; i++)
            {
                if (Views[i].key == key)
                {
                    Views[i].at = at;
                    Views[i].radius = radius;
                    return true;
                }
                free = Views[i].key == null ? i : free;
            }
            if (free < 0)
            {
                return false;
            }
            Views[free] = new View { key = key, at = at, radius = radius };
            return true;
        }

        public static void Drop(object key)
        {
            for (int i = 0; i < Most; i++)
            {
                if (Views[i].key == key)
                {
                    Views[i] = default;
                }
            }
        }

        /// <summary>How far outside the circle of a television this cell is, 0 or less when it is in one.</summary>
        internal static float Beyond(IslandCell cell)
        {
            float best = float.MaxValue;
            for (int i = 0; i < Most; i++)
            {
                best = Views[i].key != null ? Mathf.Min(best, cell.Distance(Views[i].at) - Views[i].radius) : best;
            }
            return best;
        }

        internal static float Beyond(in Bounds box)
        {
            float best = float.MaxValue;
            for (int i = 0; i < Most; i++)
            {
                best = Views[i].key != null ? Mathf.Min(best, Mathf.Sqrt(box.SqrDistance(Views[i].at)) - Views[i].radius) : best;
            }
            return best;
        }
    }
}
