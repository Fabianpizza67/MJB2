using UnityEngine;
using UnityEngine.Rendering;
using static CityGame.World.MapLayout;

namespace CityGame.World.Expansion
{
    /// <summary>
    /// The edge of the world: a hedge along the inner quay of the outer canal, invisible safety walls on the
    /// quay line (from below the canal bed to 12 m up), and the sea around the whole map with another shore far in
    /// the north, so there is never a visible edge or a way off the map.
    /// </summary>
    public static class BoundaryPart
    {
        private const float HedgeHeight = 1.4f;
        private const float WallBottom = -3f;
        private const float WallTop = 12f;

        public static void Build(Transform root, CityPalette p)
        {
            BuildHedges(PropKit.Group(root, "Hedges"), p);
            BuildWalls(PropKit.Group(root, "BoundaryWalls"));
            BuildFarBank(PropKit.Group(root, "Backdrop"), p);
        }

        private static void BuildHedges(Transform parent, CityPalette p)
        {
            float outer = PlayHalfX - 0.2f;
            float inner = PlayHalfX - HedgeInner - 0.2f;
            float zOuter = PlayHalfZ - 0.2f;
            float zInner = PlayHalfZ - HedgeInner - 0.2f;

            // East and west: on land only (the three canals flow through into the outer canal).
            float[] cuts =
            {
                -zInner, SouthCanalZ - QuayEdge, SouthCanalZ + QuayEdge, -QuayEdge, QuayEdge, NorthCanalZ - QuayEdge,
                NorthCanalZ + QuayEdge, zInner
            };
            for (int i = 0; i < cuts.Length; i += 2)
            {
                // Open where the two bridges to the island start.
                float z0 = Mathf.Approximately(cuts[i], QuayEdge) ? CrossingOuter : cuts[i];
                float z1 = Mathf.Approximately(cuts[i + 1], -QuayEdge) ? -CrossingOuter : cuts[i + 1];
                Hedge(parent, "HedgeEast_" + i, inner, outer, z0, z1, p);
                Hedge(parent, "HedgeWest_" + i, -outer, -inner, cuts[i], cuts[i + 1], p);
            }

            // North (skipping the back of the town hall, which stands on the line) and south, corners included.
            float hallHalf = 15.5f;
            Hedge(parent, "HedgeNorth_W", -outer, TownHallX - hallHalf, zInner, zOuter, p);
            Hedge(parent, "HedgeNorth_E", TownHallX + hallHalf, outer, zInner, zOuter, p);
            Hedge(parent, "HedgeSouth", -outer, outer, -zOuter, -zInner, p);
        }

        private static void Hedge(Transform parent, string name, float x0, float x1, float z0, float z1, CityPalette p)
        {
            PropKit.Block(parent, name, x0, x1, 0f, HedgeHeight, z0, z1, p.Get("Hedge_Green"));
            Nature.Greenery.HedgeTop(parent, x0, x1, z0, z1, HedgeHeight, p);
        }

        /// <summary>Invisible walls on the outer quay line, also across the canal mouths.</summary>
        private static void BuildWalls(Transform parent)
        {
            float height = WallTop - WallBottom;
            float centerY = (WallTop + WallBottom) * 0.5f;
            float spanZ = 2f * BoundaryZ + QuayWall;
            float spanX = 2f * BoundaryX + QuayWall;
            // In the east with openings for the two bridges to the island.
            BuildingKit.Blocker(parent, "BoundaryEast", new Vector3(BoundaryX, centerY, 0f), new Vector3(QuayWall, height, 2f * QuayEdge), Quaternion.identity);
            float part = spanZ * 0.5f - CrossingOuter;
            for (int side = -1; side <= 1; side += 2)
            {
                BuildingKit.Blocker(parent, side > 0 ? "BoundaryEastNorth" : "BoundaryEastSouth", new Vector3(BoundaryX, centerY, side * (CrossingOuter + part * 0.5f)),
                    new Vector3(QuayWall, height, part), Quaternion.identity);
            }
            BuildingKit.Blocker(parent, "BoundaryWest", new Vector3(-BoundaryX, centerY, 0f), new Vector3(QuayWall, height, spanZ), Quaternion.identity);
            BuildingKit.Blocker(parent, "BoundaryNorth", new Vector3(0f, centerY, BoundaryZ), new Vector3(spanX, height, QuayWall), Quaternion.identity);
            BuildingKit.Blocker(parent, "BoundarySouth", new Vector3(0f, centerY, -BoundaryZ), new Vector3(spanX, height, QuayWall), Quaternion.identity);
        }

        /// <summary>The sea on all sides, and far in the north another shore with rows of simple blocks of varying height.</summary>
        private static void BuildFarBank(Transform parent, CityPalette p)
        {
            Material water = p.Get("Water_Canal");
            Material bed = p.Get("CanalBed");
            float west = MainWestX - SeaRoom;
            float east = MainEastX + SeaRoom;
            const float edge = 0.6f;
            TerrainPart.WaterRect(parent, "SeaNorth", west, east, MainNorthZ + edge, FarShoreZ, water, bed);
            TerrainPart.WaterRect(parent, "SeaSouth", west, east, MainSouthZ - SeaRoom, MainSouthZ - edge, water, bed);
            TerrainPart.WaterRect(parent, "SeaWest", west, MainWestX - edge, MainSouthZ - edge, MainNorthZ + edge, water, bed);
            // Around the island of the prison.
            float land = MainEastX + edge;
            TerrainPart.WaterRect(parent, "SeaEast_Near", land, PrisonWestX - edge, MainSouthZ - edge, MainNorthZ + edge, water, bed);
            TerrainPart.WaterRect(parent, "SeaEast_North", PrisonWestX - edge, PrisonEastX + edge, PrisonNorthZ + edge, MainNorthZ + edge, water, bed);
            TerrainPart.WaterRect(parent, "SeaEast_South", PrisonWestX - edge, PrisonEastX + edge, MainSouthZ - edge, PrisonSouthZ - edge, water, bed);
            TerrainPart.WaterRect(parent, "SeaEast_Far", PrisonEastX + edge, east, MainSouthZ - edge, MainNorthZ + edge, water, bed);

            Material farA = p.Get("Backdrop_Far");
            Material farB = p.Get("Backdrop_FarDark");
            PropKit.Block(parent, "FarShore", west, east, -0.5f, 1f, FarShoreZ, FarShoreZ + 90f, p.Get("Ground_GreyGreen"), false);
            System.Random random = new System.Random(4242);
            float[] rowOffsets = { 12f, 28f, 48f };
            float[] minHeights = { 9f, 16f, 24f };
            float[] maxHeights = { 16f, 28f, 44f };
            for (int row = 0; row < rowOffsets.Length; row++)
            {
                SkylineRow(parent, "SkylineNorth_" + row, west, east, FarShoreZ + rowOffsets[row], true, 1f, minHeights[row], maxHeights[row], random, farA, farB);
            }

            MeshRenderer[] renderers = parent.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                renderers[i].receiveShadows = false;
            }
        }

        /// <summary>A row of blocks along X (alongX) or along Z, starting at the given line and going outwards.</summary>
        private static void SkylineRow(Transform parent, string name, float from, float to, float line, bool alongX, float outward,
            float minHeight, float maxHeight, System.Random random, Material a, Material b)
        {
            Transform row = PropKit.Group(parent, name);
            float t = from;
            while (t < to)
            {
                float width = 7f + (float)random.NextDouble() * 12f;
                float depth = 8f + (float)random.NextDouble() * 8f;
                float height = Mathf.Lerp(minHeight, maxHeight, (float)random.NextDouble());
                float end = Mathf.Min(t + width, to);
                float near = line;
                float far = line + outward * depth;
                Material material = random.Next(2) == 0 ? a : b;
                if (alongX)
                {
                    PropKit.Block(row, "Block", t, end, 0f, height, Mathf.Min(near, far), Mathf.Max(near, far), material, false);
                }
                else
                {
                    PropKit.Block(row, "Block", Mathf.Min(near, far), Mathf.Max(near, far), 0f, height, t, end, material, false);
                }
                t = end + (float)random.NextDouble() * 2.5f;
            }
        }
    }
}
