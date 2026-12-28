using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>
    /// Where the windows of a building with real rooms are, in the building's own space. The rooms put their windows at the same places, so that
    /// you look in and out through one hole. Worked out once per building. Any thread.
    /// </summary>
    public static class WindowPlan
    {
        public struct Spot
        {
            public float x;
            public float y;
            public float width;
            public float height;
            public bool front;
        }

        private const float Aside = 1.25f;
        private const float Above = 0.9f;

        private static readonly ConcurrentDictionary<IslandBuilding, List<Spot>> Known = new ConcurrentDictionary<IslandBuilding, List<Spot>>();

        public static List<Spot> Of(IslandBuilding b)
        {
            return Known.GetOrAdd(b, Make);
        }

        private static List<Spot> Make(IslandBuilding b)
        {
            if (b.kind == "hall")
            {
                return Hall(b);
            }
            CityMesh m = new CityMesh();
            HomeBuilder.Build(m, b);
            return m.windows;
        }

        /// <summary>The town hall is made by PublicBuilding: eleven columns, a door in the middle.</summary>
        private static List<Spot> Hall(IslandBuilding b)
        {
            List<Spot> spots = new List<Spot>();
            const int columns = 11;
            float each = b.width / columns;
            for (int f = 0; f < 2; f++)
            {
                for (int c = 0; c < columns; c++)
                {
                    if (f > 0 || c != columns / 2)
                    {
                        spots.Add(new Spot { x = -b.width * 0.5f + (c + 0.5f) * each, y = f == 0 ? 0.65f : 4.45f, width = 1.4f, height = f == 0 ? 1.8f : 2.5f, front = true });
                    }
                }
            }
            return spots;
        }

        /// <summary>Moves a window of a room to the nearest one in the outer wall, if there is one close.</summary>
        public static void Snap(IslandBuilding b, bool front, ref float x, ref float y, ref float width, ref float height)
        {
            List<Spot> spots = Of(b);
            int best = -1;
            float near = Aside;
            for (int i = 0; i < spots.Count; i++)
            {
                Spot s = spots[i];
                float d = Mathf.Abs(s.x - x);
                if (s.front == front && d < near && Mathf.Abs(s.y - y) < Above)
                {
                    near = d;
                    best = i;
                }
            }
            if (best >= 0)
            {
                x = spots[best].x;
                y = spots[best].y;
                width = spots[best].width;
                height = spots[best].height;
            }
        }
    }
}
