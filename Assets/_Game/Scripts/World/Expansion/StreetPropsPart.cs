using UnityEngine;
using static CityGame.World.MapLayout;

namespace CityGame.World.Expansion
{
    /// <summary>Street lights, trees and benches along the new streets and quays, and moored boat placeholders.</summary>
    public static class StreetPropsPart
    {
        public static void Build(Transform root, CityPalette p)
        {
            BuildLights(PropKit.Group(root, "Streetlights"), p);
            BuildTrees(PropKit.Group(root, "Trees"), p);
            BuildBenches(PropKit.Group(root, "Benches"), p);
            BuildBoats(PropKit.Group(root, "Boats"), p);
        }

        private static void BuildLights(Transform parent, CityPalette p)
        {
            // Main canal streets east and west, on the house-side sidewalks like the originals.
            float[] mainX = { 100f, 125f, 145f };
            for (int i = 0; i < mainX.Length; i++)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    PropKit.Streetlight(parent, new Vector3(s * mainX[i], SidewalkTop, 18.35f), -1f, p);
                    PropKit.Streetlight(parent, new Vector3(s * mainX[i], SidewalkTop, -18.35f), 1f, p);
                }
            }

            // Far-side quay streets of the new canals, every 25 m (not on the town hall square).
            for (float x = -137.5f; x <= 140f; x += 25f)
            {
                if (x > SquareMinX - 1f && x < SquareMaxX + 1f)
                {
                    continue;
                }
                PropKit.Streetlight(parent, new Vector3(x, SidewalkTop, NorthRoadEnd + 1.35f), -1f, p);
                PropKit.Streetlight(parent, new Vector3(x, SidewalkTop, -(NorthRoadEnd + 1.35f)), 1f, p);
            }

            // Near-side promenades, every 30 m, arm towards the canal.
            for (float x = -135f; x <= 140f; x += 30f)
            {
                if (NearConnector(x, 3f))
                {
                    continue;
                }
                PropKit.Streetlight(parent, new Vector3(x, SidewalkTop, BaseHalfZ - 2.4f), 1f, p);
                PropKit.Streetlight(parent, new Vector3(x, SidewalkTop, -(BaseHalfZ - 2.4f)), -1f, p);
            }

            // Lanterns around the town hall square.
            for (int i = 0; i < 4; i++)
            {
                float x = SquareMinX + 4f + i * (SquareMaxX - SquareMinX - 8f) / 3f;
                PropKit.ParkLamp(parent, new Vector3(x, SidewalkTop, NorthQuayStreetStart + 1.5f), p);
                PropKit.ParkLamp(parent, new Vector3(x, SidewalkTop, TownHallFrontZ - 4f), p);
            }
        }

        private static void BuildTrees(Transform parent, CityPalette p)
        {
            System.Random random = new System.Random(777);
            // Main canal quay sidewalks east and west (like the original quay trees).
            for (float x = 86f; x < 148f; x += 12f)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    float wx = s * x;
                    // Keeps the bridges and the traffic lights of these junctions free.
                    if (Mathf.Abs(Mathf.Abs(wx) - 115f) < 8f)
                    {
                        continue;
                    }
                    PropKit.Tree(parent, new Vector3(wx, SidewalkTop, 7.45f), random, 1f, p);
                    PropKit.Tree(parent, new Vector3(wx, SidewalkTop, -7.45f), random, 1f, p);
                }
            }
            // On the grass behind the promenades.
            for (float x = -142f; x < 146f; x += 16f)
            {
                if (NearConnector(x, 5f))
                {
                    continue;
                }
                PropKit.Tree(parent, new Vector3(x, 0f, BaseHalfZ - 5.5f), random, 0.9f + (float)random.NextDouble() * 0.4f, p);
                PropKit.Tree(parent, new Vector3(x + 8f, 0f, -(BaseHalfZ - 5.5f)), random, 0.9f + (float)random.NextDouble() * 0.4f, p);
            }
            // Along the far-side quays of the new canals.
            for (float x = -140f; x < 146f; x += 15f)
            {
                bool square = x > SquareMinX && x < SquareMaxX;
                if (!square && !NearBridge(x, NorthCanalZ, 4f))
                {
                    PropKit.Tree(parent, new Vector3(x, SidewalkTop, NorthQuayStreetStart + 1.4f), random, 0.85f, p);
                }
                if (!NearBridge(x, SouthCanalZ, 4f))
                {
                    PropKit.Tree(parent, new Vector3(x, SidewalkTop, -(NorthQuayStreetStart + 1.4f)), random, 0.85f, p);
                }
            }
        }

        private static void BuildBenches(Transform parent, CityPalette p)
        {
            for (float x = -128f; x < 140f; x += 24f)
            {
                if (NearConnector(x, 4f) || NearBridge(x, NorthCanalZ, 5f))
                {
                    continue;
                }
                PropKit.Bench(parent, new Vector3(x, SidewalkTop, BaseHalfZ - 0.6f), Vector3.forward, p);
                PropKit.Bench(parent, new Vector3(x, SidewalkTop, -(BaseHalfZ - 0.6f)), Vector3.back, p);
            }
            // Benches facing the fountain on the town hall square.
            for (int i = 0; i < 4; i++)
            {
                float x = SquareMinX + 8f + i * 10f;
                PropKit.Bench(parent, new Vector3(x, SidewalkTop, NorthQuayStreetStart + 4f), Vector3.forward, p);
            }
        }

        /// <summary>Moored boats: hull with a pointed bow, a low cabin with windows. Hull has a collider.</summary>
        private static void BuildBoats(Transform parent, CityPalette p)
        {
            // x, canal Z, side (+1 against north quay), length
            Vector4[] boats =
            {
                new Vector4(86f, 0f, 1f, 8f), new Vector4(126f, 0f, -1f, 10f), new Vector4(-90f, 0f, -1f, 7f), new Vector4(-130f, 0f, 1f, 9f),
                new Vector4(-130f, NorthCanalZ, -1f, 9f), new Vector4(-90f, NorthCanalZ, 1f, 7f), new Vector4(-12f, NorthCanalZ, -1f, 8f),
                new Vector4(40f, NorthCanalZ, 1f, 10f), new Vector4(110f, NorthCanalZ, -1f, 8f),
                new Vector4(-100f, SouthCanalZ, 1f, 8f), new Vector4(-25f, SouthCanalZ, -1f, 9f), new Vector4(75f, SouthCanalZ, 1f, 7f),
                new Vector4(130f, SouthCanalZ, -1f, 10f)
            };
            string[] hulls = { "Boat_Green", "Boat_Blue", "Boat_Wood" };
            for (int i = 0; i < boats.Length; i++)
            {
                Vector4 b = boats[i];
                float z = b.y + b.z * (CanalHalf - 1.5f);
                Boat(parent, new Vector3(b.x, 0f, z), b.w, p.Get(hulls[i % hulls.Length]), p);
            }
        }

        private static void Boat(Transform parent, Vector3 position, float length, Material hull, CityPalette p)
        {
            Transform boat = PropKit.Group(parent, "Boat");
            boat.localPosition = position;
            const float width = 2.4f;
            float bottom = WaterLevel - 0.45f;
            float top = WaterLevel + 0.5f;
            BuildingKit.Box(boat, "Hull", new Vector3(0f, (bottom + top) * 0.5f, 0f), new Vector3(length, top - bottom, width), hull, true);
            float bow = width / Mathf.Sqrt(2f);
            BuildingKit.Box(boat, "Bow", new Vector3(length * 0.5f, (bottom + top) * 0.5f, 0f), new Vector3(bow, top - bottom, bow),
                Quaternion.Euler(0f, 45f, 0f), hull, false);
            BuildingKit.Box(boat, "Gunwale", new Vector3(0f, top + 0.04f, 0f), new Vector3(length + 0.05f, 0.08f, width + 0.05f), p.Get("Boat_Wood"), false);
            float cabinLength = length * 0.42f;
            BuildingKit.Box(boat, "Cabin", new Vector3(-length * 0.12f, top + 0.5f, 0f), new Vector3(cabinLength, 0.9f, width * 0.75f), p.Get("Trim_White"), false);
            BuildingKit.Box(boat, "CabinWindows", new Vector3(-length * 0.12f, top + 0.62f, 0f), new Vector3(cabinLength * 0.9f, 0.3f, width * 0.76f), p.Get("Glass_Dark"), false);
            BuildingKit.Box(boat, "CabinRoof", new Vector3(-length * 0.12f, top + 0.98f, 0f), new Vector3(cabinLength + 0.1f, 0.06f, width * 0.8f), p.Get("Boat_Wood"), false);
        }

        public static bool NearConnector(float x, float margin)
        {
            for (int i = 0; i < Connectors.Length; i++)
            {
                if (Mathf.Abs(x - Connectors[i].x) < Connectors[i].y * 0.5f + margin)
                {
                    return true;
                }
            }
            return false;
        }

        public static bool NearBridge(float x, float canalZ, float margin)
        {
            for (int i = 0; i < NewBridges.Length; i++)
            {
                BridgeSpot b = NewBridges[i];
                float half = b.type == BridgeType.Road ? BridgeKit.RoadBridgeHalf : BridgeKit.BikeBridgeHalf;
                if (Mathf.Approximately(b.canalZ, canalZ) && Mathf.Abs(x - b.x) < half + margin)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
