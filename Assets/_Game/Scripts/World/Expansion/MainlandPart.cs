using CityGame.World.Island;
using UnityEngine;
using static CityGame.World.MapLayout;

namespace CityGame.World.Expansion
{
    /// <summary>
    /// The ground of the big part of the map (new town, harbour, farmland) from Mainland.json, its canal and bridges, the small island with
    /// the prison, the quays along the sea and the invisible walls behind them. The houses, trees and lines are in IslandWorld.
    /// </summary>
    public static class MainlandPart
    {
        private const float Edge = 0.6f;
        private const float WallHeight = 15f;
        private const float WallMiddle = 4.5f;
        private static readonly float[] TownBridges = { 392f, 520f };

        public static void Build(Transform root, CityPalette p)
        {
            Transform main = PropKit.Group(root, "Mainland");
            Ground(PropKit.Group(main, "Ground"), p);
            Canal(PropKit.Group(main, "Canal"), p);
            Prison(PropKit.Group(main, "PrisonIsland"), p);
            Shore(PropKit.Group(main, "Shore"), p);
        }

        private static Material MaterialOf(GroundKind kind, CityPalette p)
        {
            switch (kind)
            {
                case GroundKind.Road:
                case GroundKind.Lot:
                    return p.Get("Asphalt");
                case GroundKind.Bike:
                    return p.Get("BikeLane_Red");
                case GroundKind.Walk:
                case GroundKind.LowKerb:
                    return p.Get("Sidewalk_LightGrey");
                case GroundKind.Square:
                    return p.Get("Cobble_Square");
                case GroundKind.Path:
                    return p.Get("Paving_Park");
                default:
                    return p.Get("Ground_GreyGreen");
            }
        }

        private static void Ground(Transform parent, CityPalette p)
        {
            float[] g = MainlandData.Current.ground;
            for (int i = 0; i + 5 <= g.Length; i += 5)
            {
                GroundKind kind = (GroundKind)(int)g[i];
                PropKit.Block(parent, kind.ToString(), g[i + 1], g[i + 2], -0.5f, MainlandData.TopOf(kind), g[i + 3], g[i + 4], MaterialOf(kind, p));
            }
        }

        private static void Canal(Transform parent, CityPalette p)
        {
            Material stone = p.Get("Stone_Quay");
            const float side = 5.5f;
            float end = TownCanalEnd - Edge;
            TerrainPart.WaterRect(parent, "Water", EastWorldX - QuayWall, end, -CanalHalf, CanalHalf, p.Get("Water_Canal"), p.Get("CanalBed"));
            for (int s = -1; s <= 1; s += 2)
            {
                float z0 = s > 0 ? CanalHalf : -side;
                float z1 = s > 0 ? side : -CanalHalf;
                float from = EastWorldX;
                for (int i = 0; i <= TownBridges.Length; i++)
                {
                    float to = i < TownBridges.Length ? TownBridges[i] - BridgeKit.RoadBridgeHalf : TownCanalEnd;
                    TerrainPart.Wall(parent, "QuayWall_" + s + "_" + i, from, to, z0, z1, stone);
                    if (i < TownBridges.Length)
                    {
                        from = TownBridges[i] + BridgeKit.RoadBridgeHalf;
                        PropKit.Block(parent, "QuayWall_UnderBridge_" + s + "_" + i, to, from, CanalBottom, -0.5f, z0, z1, stone);
                    }
                }
            }
            TerrainPart.Wall(parent, "QuayWallEnd", end, TownCanalEnd, -CanalHalf, CanalHalf, stone);
            BridgeKit.Materials m = BridgeKit.FromPalette(p);
            for (int i = 0; i < TownBridges.Length; i++)
            {
                BridgeKit.Road(PropKit.Group(parent, "TownRoadBridge_" + i), TownBridges[i], 0f, m);
            }
            float[] steps = { 380f, 430f, 480f, 540f, 590f };
            for (int i = 0; i < steps.Length; i++)
            {
                TerrainPart.StepsAt(PropKit.Group(parent, "Steps_" + i), steps[i], 0f, i % 2 == 0, stone);
            }
        }

        private static void Prison(Transform parent, CityPalette p)
        {
            Material asphalt = p.Get("Asphalt");
            Material walk = p.Get("Sidewalk_LightGrey");
            Material grass = p.Get("Ground_GreyGreen");
            Material railing = p.Get("Railing_Metal");
            const float z = PrisonBridgeZ;
            float x0 = MainEastX;
            // The bridge: two lanes, a pavement on both sides, railings, and a row of piers in the water.
            PropKit.Block(parent, "Deck", x0, PrisonWestX, -0.6f, 0f, z - PrisonBridgeHalf, z + PrisonBridgeHalf, p.Get("Stone_Quay"));
            PropKit.Block(parent, "Road", x0, PrisonWestX, 0f, RoadTop, z - 3f, z + 3f, asphalt);
            for (int s = -1; s <= 1; s += 2)
            {
                TerrainPart.Band(parent, "Walk_" + s, x0, PrisonWestX, SidewalkTop, 1f, z + s * 3f, z + s * PrisonBridgeHalf, walk);
                BridgeKit.RailingAlongX(parent, "Railing_" + s, z + s * (PrisonBridgeHalf - 0.15f), x0 + Edge, PrisonWestX - 0.2f, SidewalkTop, railing);
            }
            for (float x = x0 + 12f; x < PrisonWestX - 4f; x += 12f)
            {
                PropKit.Block(parent, "Pier", x - 0.6f, x + 0.6f, CanalBottom, -0.6f, z - 3.2f, z + 3.2f, p.Get("Stone_Quay"));
            }
            // The island: a road with a turning place before the gate, pavement around the building and grass.
            float road = 1104f;
            PropKit.Block(parent, "GrassNorth", PrisonWestX, PrisonEastX, -0.5f, 0f, z + 4f, PrisonNorthZ, grass);
            PropKit.Block(parent, "GrassSouth", PrisonWestX, PrisonEastX, -0.5f, 0f, PrisonSouthZ, z - 4f, grass);
            PropKit.Block(parent, "GrassEast", road, PrisonEastX, -0.5f, 0f, z - 4f, z + 4f, grass);
            PropKit.Block(parent, "Road", PrisonWestX, road, -0.5f, RoadTop, z - 3f, z + 3f, asphalt);
            PropKit.Block(parent, "WalkNorth", PrisonWestX, road, -0.5f, SidewalkTop, z + 3f, z + 4f, walk);
            PropKit.Block(parent, "WalkSouth", PrisonWestX, road, -0.5f, SidewalkTop, z - 4f, z - 3f, walk);
            PropKit.Block(parent, "Forecourt", 1096f, 1108f, 0f, SidewalkTop, z + 4f, -100f, walk);
            PropKit.Block(parent, "CarPark", 1082f, 1100f, 0f, 0.03f, z - 14f, z - 4f, asphalt);
        }

        /// <summary>A low sea wall on the edge of the land with an invisible wall behind it, so nobody drives or falls into the sea.</summary>
        private static void Shore(Transform parent, CityPalette p)
        {
            Material stone = p.Get("Stone_Quay");
            // North: the beach has no wall that can be seen, the ferry quay and the cargo quay have a low edge.
            float north = MainNorthZ;
            Stone(parent, EastWorldX, 662f, north, north + Edge, 0.45f, stone);
            Stone(parent, 662f, 742f, north, north + Edge, -0.3f, stone);
            Stone(parent, 742f, 772f, north, north + Edge, 0.45f, stone);
            Stone(parent, 772f, 862f, north, north + Edge, 0.02f, stone);
            Stone(parent, 862f, 878f, north, north + Edge, 0.45f, stone);
            Stone(parent, 878f, MainEastX + Edge, north, north + Edge, 0.02f, stone);
            Hidden(parent, EastWorldX - QuayWall, MainEastX + Edge, north + 0.05f, north + Edge);
            // East, with the way to the bridge of the prison.
            float east = MainEastX;
            float bridge0 = PrisonBridgeZ - PrisonBridgeHalf;
            float bridge1 = PrisonBridgeZ + PrisonBridgeHalf;
            Stone(parent, east, east + Edge, 14f, north, 0.02f, stone);
            Stone(parent, east, east + Edge, bridge1, 14f, 0.45f, stone);
            Stone(parent, east, east + Edge, MainSouthZ - Edge, bridge0, 0.45f, stone);
            PropKit.Block(parent, "Foot", east, east + Edge, CanalBottom, -0.6f, bridge0, bridge1, stone);
            Hidden(parent, east + 0.05f, east + Edge, bridge1, north + Edge);
            Hidden(parent, east + 0.05f, east + Edge, MainSouthZ - Edge, bridge0);
            // South and west.
            Stone(parent, MainWestX - Edge, east, MainSouthZ - Edge, MainSouthZ, 0.45f, stone);
            Hidden(parent, MainWestX - Edge, east + Edge, MainSouthZ - Edge, MainSouthZ - 0.05f);
            Stone(parent, MainWestX - Edge, MainWestX, MainSouthZ, -WorldHalfZ, 0.45f, stone);
            Hidden(parent, MainWestX - Edge, MainWestX - 0.05f, MainSouthZ, -WorldHalfZ + QuayWall);
            // Along the water between the old islands and the big part, open at the bridges.
            float ringZ = -WorldHalfZ;
            float from = MainWestX;
            for (int i = 0; i <= SouthBridges.Length; i++)
            {
                float to = i < SouthBridges.Length ? SouthBridges[i] - BridgeKit.RoadBridgeHalf : EastWorldX;
                Hidden(parent, from, to, ringZ + 0.1f, ringZ + 0.5f);
                from = i < SouthBridges.Length ? SouthBridges[i] + BridgeKit.RoadBridgeHalf : from;
            }
            Hidden(parent, EastWorldX - 0.5f, EastWorldX - 0.1f, -CrossingOuter - (WorldHalfZ - CrossingOuter), -CrossingOuter);
            Hidden(parent, EastWorldX - 0.5f, EastWorldX - 0.1f, -QuayEdge, QuayEdge);
            Hidden(parent, EastWorldX - 0.5f, EastWorldX - 0.1f, CrossingOuter, north + Edge);
            // The island of the prison.
            Stone(parent, PrisonWestX - Edge, PrisonEastX + Edge, PrisonNorthZ, PrisonNorthZ + Edge, 0.45f, stone);
            Stone(parent, PrisonWestX - Edge, PrisonEastX + Edge, PrisonSouthZ - Edge, PrisonSouthZ, 0.45f, stone);
            Stone(parent, PrisonEastX, PrisonEastX + Edge, PrisonSouthZ, PrisonNorthZ, 0.45f, stone);
            Stone(parent, PrisonWestX - Edge, PrisonWestX, PrisonSouthZ, bridge0, 0.45f, stone);
            Stone(parent, PrisonWestX - Edge, PrisonWestX, bridge1, PrisonNorthZ, 0.45f, stone);
            PropKit.Block(parent, "Foot", PrisonWestX - Edge, PrisonWestX, CanalBottom, -0.6f, bridge0, bridge1, stone);
            Hidden(parent, PrisonWestX - Edge, PrisonEastX + Edge, PrisonNorthZ + 0.05f, PrisonNorthZ + Edge);
            Hidden(parent, PrisonWestX - Edge, PrisonEastX + Edge, PrisonSouthZ - Edge, PrisonSouthZ - 0.05f);
            Hidden(parent, PrisonEastX + 0.05f, PrisonEastX + Edge, PrisonSouthZ, PrisonNorthZ);
            Hidden(parent, PrisonWestX - Edge, PrisonWestX - 0.05f, PrisonSouthZ, bridge0);
            Hidden(parent, PrisonWestX - Edge, PrisonWestX - 0.05f, bridge1, PrisonNorthZ);
            Hidden(parent, east, PrisonWestX, bridge0 - 0.3f, bridge0);
            Hidden(parent, east, PrisonWestX, bridge1, bridge1 + 0.3f);
        }

        private static void Stone(Transform parent, float x0, float x1, float z0, float z1, float top, Material stone)
        {
            PropKit.Block(parent, "SeaWall", x0, x1, CanalBottom, top, z0, z1, stone);
        }

        private static void Hidden(Transform parent, float x0, float x1, float z0, float z1)
        {
            BuildingKit.Blocker(parent, "EdgeWall", new Vector3((x0 + x1) * 0.5f, WallMiddle, (z0 + z1) * 0.5f), new Vector3(x1 - x0, WallHeight, z1 - z0), Quaternion.identity);
        }
    }
}
