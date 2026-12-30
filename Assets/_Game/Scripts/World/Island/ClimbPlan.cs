using System.Collections.Generic;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>Drainpipes and ladders on the backs of buildings with a flat roof. Worked out from the map, so the server and every computer know the same ones.</summary>
    public static class ClimbPlan
    {
        private struct Line
        {
            public Vector3 foot;
            public Vector3 wall;
            public float top;
        }

        private const float Cell = 16f;
        private static readonly Dictionary<long, List<Line>> Cells = new Dictionary<long, List<Line>>();
        private static IslandData made;

        /// <summary>All of them, for the self-tests: the foot (x, y, z), and the way to the wall.</summary>
        public static int Count { get; private set; }

        /// <summary>This building has a line at its back. The top is just above the edge of the roof.</summary>
        public static bool Of(IslandBuilding b, out bool ladder, out float x, out float top)
        {
            ladder = b.floors > 2;
            x = b.width * 0.5f - (ladder ? 0.4f : 0.22f);
            top = b.Height + 0.55f;
            if (SignAt(b.World(new Vector3(x, 0f, -b.depth - 0.35f))))
            {
                // The pole of a street sign would be in the way: the other corner.
                x = -x;
            }
            switch (b.kind)
            {
                case "shop":
                case "market":
                case "post":
                case "foodbank":
                case "cafe":
                case "keys":
                case "office":
                case "units":
                case "ferry":
                case "harbour": return b.Height < 13f;
                default: return false;
            }
        }

        private static bool SignAt(Vector3 foot)
        {
            StreetSign[] signs = IslandData.Current.signs;
            for (int i = 0; i < signs.Length; i++)
            {
                float x = signs[i].x - foot.x;
                float z = signs[i].z - foot.z;
                if (x * x + z * z < 0.8f)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>How high the line goes that is within reach, or minus infinity. <paramref name="wall"/> is the way to face.</summary>
        public static float At(Vector3 feet, float near, out Vector3 wall)
        {
            Make();
            wall = Vector3.zero;
            if (!Cells.TryGetValue(Key(feet.x, feet.z), out List<Line> list))
            {
                return float.NegativeInfinity;
            }
            for (int i = 0; i < list.Count; i++)
            {
                Line l = list[i];
                float x = l.foot.x - feet.x;
                float z = l.foot.z - feet.z;
                if (x * x + z * z < near * near && feet.y > l.foot.y - 1f)
                {
                    wall = l.wall;
                    return l.top;
                }
            }
            return float.NegativeInfinity;
        }

        /// <summary>Every line: calls with its foot, the way to its wall and its top.</summary>
        public static void Each(System.Action<Vector3, Vector3, float> what)
        {
            Make();
            HashSet<Vector3> seen = new HashSet<Vector3>();
            foreach (List<Line> list in Cells.Values)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    if (seen.Add(list[i].foot))
                    {
                        what(list[i].foot, list[i].wall, list[i].top);
                    }
                }
            }
        }

        private static long Key(float x, float z)
        {
            return ((long)Mathf.FloorToInt(x / Cell) << 32) ^ (uint)Mathf.FloorToInt(z / Cell);
        }

        private static void Make()
        {
            IslandData data = IslandData.Current;
            if (made == data)
            {
                return;
            }
            made = data;
            Cells.Clear();
            Count = 0;
            for (int i = 0; i < data.buildings.Length; i++)
            {
                IslandBuilding b = data.buildings[i];
                if (!Of(b, out _, out float x, out float top))
                {
                    continue;
                }
                Vector3 foot = b.World(new Vector3(x, 0f, -b.depth - 0.35f));
                Line line = new Line { foot = foot, wall = Quaternion.Euler(0f, b.yaw, 0f) * Vector3.forward, top = b.World(new Vector3(0f, top, 0f)).y };
                Count++;
                // Also in the cells beside it when it is close to an edge.
                for (int dx = -1; dx <= 1; dx += 2)
                {
                    for (int dz = -1; dz <= 1; dz += 2)
                    {
                        long key = Key(foot.x + dx, foot.z + dz);
                        if (!Cells.TryGetValue(key, out List<Line> list))
                        {
                            Cells[key] = list = new List<Line>();
                        }
                        if (!list.Exists(o => o.foot == foot))
                        {
                            list.Add(line);
                        }
                    }
                }
            }
        }

        /// <summary>Draws the pipe or ladder of a building, in the space of that building.</summary>
        public static void Draw(CityMesh m, IslandBuilding b)
        {
            if (!Of(b, out bool ladder, out float x, out float top))
            {
                return;
            }
            float z = -b.depth;
            Color32 metal = ladder ? new Color32(120, 126, 130, 0) : new Color32(146, 150, 150, 0);
            m.Kind = SurfaceKind.Plain;
            if (!ladder)
            {
                m.Box(new Vector3(x - 0.05f, 0.05f, z - 0.13f), new Vector3(x + 0.05f, top - 0.35f, z - 0.03f), metal, false, Faces.Bottom);
                for (float y = 1f; y < top - 0.6f; y += 1.6f)
                {
                    m.Box(new Vector3(x - 0.08f, y, z - 0.15f), new Vector3(x + 0.08f, y + 0.06f, z), metal, false, Faces.Front);
                }
                return;
            }
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(x + s * 0.22f - 0.025f, 0.2f, z - 0.18f), new Vector3(x + s * 0.22f + 0.025f, top + 0.5f, z - 0.13f), metal);
            }
            for (float y = 0.4f; y < top; y += 0.32f)
            {
                m.Box(new Vector3(x - 0.2f, y, z - 0.17f), new Vector3(x + 0.2f, y + 0.03f, z - 0.14f), metal, false, Faces.Left | Faces.Right);
            }
        }
    }
}
