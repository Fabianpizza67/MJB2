using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Where it is dry: every building of the map as an upright box, and the open roofs (petrol stations, the hospital, bus shelters). Worked out from the map itself, so
    /// it is right before a house is drawn or has colliders, and on Low too. Looking a place up costs one step in a list of its own piece of the map.
    /// </summary>
    public static class RainRoofs
    {
        private const float Cell = 32f;
        /// <summary>Cellars and plinths belong to a building too.</summary>
        private const float Below = 4f;

        private struct Roof
        {
            public float x;
            public float z;
            public float cos;
            public float sin;
            public float x0;
            public float x1;
            public float z0;
            public float z1;
            public float low;
            public float top;
        }

        private static Dictionary<long, List<Roof>> cells;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            cells = null;
        }

        /// <summary>True when no rain can be at this place: in a building or under an open roof.</summary>
        public static bool Covers(Vector3 at)
        {
            Ready();
            if (!cells.TryGetValue(Key(Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.z / Cell)), out List<Roof> here))
            {
                return false;
            }
            for (int i = 0; i < here.Count; i++)
            {
                Roof r = here[i];
                if (at.y > r.top || at.y < r.low)
                {
                    continue;
                }
                float dx = at.x - r.x;
                float dz = at.z - r.z;
                // Back into the building's own space, like IslandBuilding.Local.
                float x = dx * r.cos - dz * r.sin;
                float z = dx * r.sin + dz * r.cos;
                if (x > r.x0 && x < r.x1 && z > r.z0 && z < r.z1)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>A roof somewhere else: a box in its own space (x to the side, z forward) at a place that is turned by yaw degrees.</summary>
        public static void Add(Vector3 place, float yaw, float x0, float x1, float z0, float z1, float top)
        {
            Ready();
            Put(place.x, place.z, yaw, x0, x1, z0, z1, place.y - Below, place.y + top);
        }

        private static void Ready()
        {
            if (cells != null)
            {
                return;
            }
            cells = new Dictionary<long, List<Roof>>();
            IslandData map = IslandData.Current;
            for (int i = 0; i < map.buildings.Length; i++)
            {
                IslandBuilding b = map.buildings[i];
                Put(b.x, b.z, b.yaw, -b.width * 0.5f, b.width * 0.5f, -b.depth, 0f, b.FloorY - Below, b.FloorY + b.Height);
                if (b.kind == Interiors.HospitalPlaces.Kind)
                {
                    Put(b.x, b.z, b.yaw, b.door - HospitalFront.PorchWide, b.door + HospitalFront.PorchWide, 0f, HospitalFront.PorchDeep, b.FloorY - Below, b.FloorY + HospitalFront.PorchLow);
                    Put(b.x, b.z, b.yaw, HospitalFront.BayLeft, HospitalFront.BayRight, 0f, HospitalFront.BayDeep, b.FloorY - Below, b.FloorY + HospitalFront.BayLow);
                }
            }
            for (int i = 0; i < map.stations.Length; i++)
            {
                FillingStation s = map.stations[i];
                if (s.HasRoof)
                {
                    Rect roof = StationKit.RoofArea;
                    Put(s.x, s.z, s.yaw, roof.xMin, roof.xMax, roof.yMin, roof.yMax, -Below, StationKit.RoofHeight);
                }
            }
        }

        private static void Put(float x, float z, float yaw, float x0, float x1, float z0, float z1, float low, float top)
        {
            float turn = yaw * Mathf.Deg2Rad;
            Roof r = new Roof { x = x, z = z, cos = Mathf.Cos(turn), sin = Mathf.Sin(turn), x0 = x0, x1 = x1, z0 = z0, z1 = z1, low = low, top = top };
            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minZ = float.MaxValue;
            float maxZ = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                float a = (i & 1) == 0 ? x0 : x1;
                float b = i < 2 ? z0 : z1;
                float wx = x + a * r.cos + b * r.sin;
                float wz = z - a * r.sin + b * r.cos;
                minX = Mathf.Min(minX, wx);
                maxX = Mathf.Max(maxX, wx);
                minZ = Mathf.Min(minZ, wz);
                maxZ = Mathf.Max(maxZ, wz);
            }
            for (int cx = Mathf.FloorToInt(minX / Cell); cx <= Mathf.FloorToInt(maxX / Cell); cx++)
            {
                for (int cz = Mathf.FloorToInt(minZ / Cell); cz <= Mathf.FloorToInt(maxZ / Cell); cz++)
                {
                    long key = Key(cx, cz);
                    if (!cells.TryGetValue(key, out List<Roof> here))
                    {
                        here = new List<Roof>(4);
                        cells[key] = here;
                    }
                    here.Add(r);
                }
            }
        }

        private static long Key(int x, int z)
        {
            return ((long)x << 32) ^ (uint)z;
        }
    }
}
