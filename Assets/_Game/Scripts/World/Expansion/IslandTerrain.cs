using CityGame.World.Island;
using UnityEngine;
using static CityGame.World.MapLayout;

namespace CityGame.World.Expansion
{
    /// <summary>
    /// The ground of the residential island in the east: grass, the canal through the middle, quays, streets, cycle paths, footpaths, the two
    /// wide bridges from the old city and the three small ones. Always there (server and clients); the houses are in IslandWorld.
    /// </summary>
    public static class IslandTerrain
    {
        private const float X0 = IslandWestX;
        private const float X1 = IslandEastX;

        /// <summary>The quay streets go on over the two bridges to the new town.</summary>
        private const float StreetEast = X1;
        private const float LaneHalf = 3f;
        private const float LaneWalk = 6f;
        private const float RowInner = 51.5f;
        private const float RowOuter = 64.5f;

        /// <summary>The middle of the streets from north to south.</summary>
        public static readonly float[] Lanes = { 178f, 245f, 325f };
        public const float RoadBridgeX = 245f;
        public static readonly float[] BikeBridges = { 210f, 292f };

        public static void Build(Transform root, CityPalette p)
        {
            Transform island = PropKit.Group(root, "Island");
            Ground(PropKit.Group(island, "Ground"), p);
            Canals(PropKit.Group(island, "Canals"), p);
            Streets(PropKit.Group(island, "Streets"), p);
            Transform crossings = PropKit.Group(island, "Crossings");
            Crossings(crossings, p, "IslandBridge", PlayHalfX - HedgeInner - 0.2f, PlayHalfX, X0);
            Crossings(crossings, p, "TownBridge", X1, X1, EastWorldX);
            SouthStreets(PropKit.Group(island, "SouthStreets"), p);
            BridgeKit.Materials m = BridgeKit.FromPalette(p);
            Transform bridges = PropKit.Group(island, "Bridges");
            BridgeKit.Road(PropKit.Group(bridges, "IslandRoadBridge"), RoadBridgeX, 0f, m);
            for (int i = 0; i < BikeBridges.Length; i++)
            {
                BridgeKit.Bike(PropKit.Group(bridges, "IslandBikeBridge_" + i), BikeBridges[i], 0f, m);
            }
            Edges(PropKit.Group(island, "Edges"), p);
        }

        private static void Ground(Transform parent, CityPalette p)
        {
            Material grass = p.Get("Ground_GreyGreen");
            PropKit.Block(parent, "GroundIsland_N", X0, X1, -0.5f, 0f, QuayEdge, PlayHalfZ, grass);
            PropKit.Block(parent, "GroundIsland_S", X0, X1, -0.5f, 0f, -PlayHalfZ, -QuayEdge, grass);
        }

        private static void Canals(Transform parent, CityPalette p)
        {
            Material stone = p.Get("Stone_Quay");
            Material bed = p.Get("CanalBed");
            Material water = p.Get("Water_Canal");
            float east = X1 + QuayWall;
            TerrainPart.WaterRect(parent, "Water", X0 - QuayWall, east, -CanalHalf, CanalHalf, water, bed);
            TerrainPart.WaterRect(parent, "WaterFarEast", east, east + OuterCanalWidth, -PlayHalfZ - QuayWall, PlayHalfZ + QuayWall, water, bed);
            float b0 = RoadBridgeX - BridgeKit.RoadBridgeHalf;
            float b1 = RoadBridgeX + BridgeKit.RoadBridgeHalf;
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side > 0 ? "North" : "South";
                float z0 = side > 0 ? CanalHalf : -QuayEdge;
                float z1 = side > 0 ? QuayEdge : -CanalHalf;
                TerrainPart.Wall(parent, "QuayWall" + label + "_A", X0, b0, z0, z1, stone);
                PropKit.Block(parent, "QuayWall" + label + "_UnderBridge", b0, b1, CanalBottom, 0f, z0, z1, stone);
                TerrainPart.Wall(parent, "QuayWall" + label + "_B", b1, X1, z0, z1, stone);
                // The outer quays: west (lower under the crossing), east, and north or south.
                float cross0 = side > 0 ? QuayEdge : -CrossingOuter;
                float cross1 = side > 0 ? CrossingOuter : -QuayEdge;
                float far0 = side > 0 ? CrossingOuter : -PlayHalfZ;
                float far1 = side > 0 ? PlayHalfZ : -CrossingOuter;
                TerrainPart.Wall(parent, "WestQuay" + label, X0 - QuayWall, X0, far0, far1, stone);
                TerrainPart.Wall(parent, "WestQuayCorner" + label, X0 - QuayWall, X0, z0, z1, stone);
                PropKit.Block(parent, "WestQuay" + label + "_UnderBridge", X0 - QuayWall, X0, CanalBottom, 0f, cross0, cross1, stone);
                TerrainPart.Wall(parent, "EastQuay" + label, X1, east, side > 0 ? CrossingOuter : -PlayHalfZ, side > 0 ? PlayHalfZ : -CrossingOuter, stone);
                PropKit.Block(parent, "EastQuay" + label + "_UnderBridge", X1, east, CanalBottom, -0.5f, side > 0 ? CanalHalf : -CrossingOuter, side > 0 ? CrossingOuter : -CanalHalf, stone);
                float from = X0 - QuayWall;
                for (int i = 0; side < 0 && i < SouthBridges.Length; i++)
                {
                    TerrainPart.Wall(parent, "OuterQuaySouth_" + i, from, SouthBridges[i] - BridgeKit.RoadBridgeHalf, -PlayHalfZ - QuayWall, -PlayHalfZ, stone);
                    from = SouthBridges[i] + BridgeKit.RoadBridgeHalf;
                    PropKit.Block(parent, "OuterQuaySouth_UnderBridge_" + i, from - 2f * BridgeKit.RoadBridgeHalf, from, CanalBottom, -0.5f, -PlayHalfZ - QuayWall, -PlayHalfZ, stone);
                }
                TerrainPart.Wall(parent, "OuterQuay" + label, from, east, side > 0 ? PlayHalfZ : -PlayHalfZ - QuayWall, side > 0 ? PlayHalfZ + QuayWall : -PlayHalfZ, stone);
            }
            Transform steps = PropKit.Group(parent, "QuaySteps");
            TerrainPart.StepsAt(PropKit.Group(steps, "Steps_0"), 196f, 0f, true, stone);
            TerrainPart.StepsAt(PropKit.Group(steps, "Steps_1"), 270f, 0f, false, stone);
            TerrainPart.StepsAt(PropKit.Group(steps, "Steps_2"), 338f, 0f, true, stone);
        }

        private static void Streets(Transform parent, CityPalette p)
        {
            Material asphalt = p.Get("Asphalt");
            Material bike = p.Get("BikeLane_Red");
            Material walk = p.Get("Sidewalk_LightGrey");
            float b0 = RoadBridgeX - BridgeKit.RoadBridgeHalf;
            float b1 = RoadBridgeX + BridgeKit.RoadBridgeHalf;
            for (int side = -1; side <= 1; side += 2)
            {
                Transform quay = PropKit.Group(parent, side > 0 ? "QuayStreetNorth" : "QuayStreetSouth");
                TerrainPart.Band(quay, "QuaySidewalk_A", X0, b0, SidewalkTop, side, QuayEdge, 8f, walk);
                TerrainPart.Band(quay, "CrossingRoad", b0, b1, RoadTop, side, QuayEdge, 8f, asphalt);
                TerrainPart.Band(quay, "QuaySidewalk_B", b1, StreetEast, SidewalkTop, side, QuayEdge, 8f, walk);
                TerrainPart.Band(quay, "BikeLaneCanalSide", X0, StreetEast, RoadTop, side, 8f, 10f, bike);
                TerrainPart.Band(quay, "Road", X0, StreetEast, RoadTop, side, 10f, 16f, asphalt);
                TerrainPart.Band(quay, "BikeLaneHouseSide", X0, StreetEast, RoadTop, side, 16f, 18f, bike);
                Cut(quay, "HouseSidewalk", X0, 352.5f, side, 18f, 21f, walk);
                TerrainPart.Band(quay, "HouseSidewalkEast", 358.5f, StreetEast, SidewalkTop, side, 18f, 21f, walk);

                Transform back = PropKit.Group(parent, side > 0 ? "BackStreetNorth" : "BackStreetSouth");
                float west = Lanes[0] - LaneWalk;
                float east = Lanes[2] + LaneWalk;
                Cut(back, "WalkInner", west, east, side, RowInner, 55f, walk);
                TerrainPart.Band(back, "Road", west, east, RoadTop, side, 55f, 61f, asphalt);
                Cut(back, "WalkOuter", west, east, side, 61f, RowOuter, walk);

                for (int i = 0; i < Lanes.Length; i++)
                {
                    float x = Lanes[i];
                    Transform lane = PropKit.Group(parent, (side > 0 ? "LaneNorth_" : "LaneSouth_") + i);
                    TerrainPart.Band(lane, "Road", x - LaneHalf, x + LaneHalf, RoadTop, side, 18f, 55f, asphalt);
                    TerrainPart.Band(lane, "WalkWest", x - LaneWalk, x - LaneHalf, SidewalkTop, side, 21f, RowInner, walk);
                    TerrainPart.Band(lane, "WalkEast", x + LaneHalf, x + LaneWalk, SidewalkTop, side, 21f, RowInner, walk);
                    if (side < 0 && i != 1)
                    {
                        // These two go on to the farmland.
                        continue;
                    }
                    // A footpath on to the path behind the houses.
                    TerrainPart.Band(lane, "PathMouth", x - LaneHalf, x + LaneHalf, SidewalkTop * 0.5f, side, 61f, RowOuter, walk);
                    TerrainPart.Band(lane, "Path", x - 1.5f, x + 1.5f, 0.04f, side, RowOuter, 82.5f, walk);
                }
                TerrainPart.Band(parent, side > 0 ? "PathNorth" : "PathSouth", west, 340f, 0.04f, side, 82.5f, 85.5f, walk);
                // The car parks behind the last houses, with their way in from the quay street.
                PropKit.Block(parent, "CarPark_" + side, 337f, 358.5f, 0f, 0.03f, side > 0 ? 25.5f : -43.5f, side > 0 ? 43.5f : -25.5f, asphalt);
                TerrainPart.Band(parent, "CarParkWay_" + side, 358.5f - 6f, 358.5f, 0.05f, side, 18f, 25.5f, asphalt);
            }
        }

        /// <summary>A pavement along x with openings for the three streets from north to south.</summary>
        private static void Cut(Transform parent, string name, float x0, float x1, float side, float near, float far, Material walk)
        {
            float from = x0;
            for (int i = 0; i <= Lanes.Length; i++)
            {
                float to = i < Lanes.Length ? Lanes[i] - LaneHalf : x1;
                TerrainPart.Band(parent, name + "_" + i, from, to, SidewalkTop, side, near, far, walk);
                if (i < Lanes.Length)
                {
                    from = Lanes[i] + LaneHalf;
                }
            }
        }

        /// <summary>The two lanes that go on past the houses and over the south water to the farmland.</summary>
        private static void SouthStreets(Transform parent, CityPalette p)
        {
            Material asphalt = p.Get("Asphalt");
            Material walk = p.Get("Sidewalk_LightGrey");
            BridgeKit.Materials m = BridgeKit.FromPalette(p);
            for (int i = 0; i < SouthBridges.Length; i++)
            {
                float x = SouthBridges[i];
                TerrainPart.Band(parent, "Road_" + i, x - LaneHalf, x + LaneHalf, RoadTop, -1f, 61f, PlayHalfZ, asphalt);
                for (int side = -1; side <= 1; side += 2)
                {
                    // The footpath behind the houses crosses here.
                    float x0 = side > 0 ? x + LaneHalf : x - LaneHalf - 1.5f;
                    TerrainPart.Band(parent, "WalkNear_" + i, x0, x0 + 1.5f, SidewalkTop, -1f, 61f, 82.5f, walk);
                    TerrainPart.Band(parent, "WalkFar_" + i, x0, x0 + 1.5f, SidewalkTop, -1f, 85.5f, PlayHalfZ, walk);
                }
                BridgeKit.Road(PropKit.Group(parent, "SouthRoadBridge_" + i), x, SouthRingZ, m);
            }
        }

        /// <summary>The whole street goes over the water: one wide, flat bridge on each side of the canal, from x1 to x2; the pavement starts at x0.</summary>
        private static void Crossings(Transform parent, CityPalette p, string name, float x0, float x1, float x2)
        {
            Material stone = p.Get("Stone_Quay");
            Material asphalt = p.Get("Asphalt");
            Material bike = p.Get("BikeLane_Red");
            Material walk = p.Get("Sidewalk_LightGrey");
            Material railing = p.Get("Railing_Metal");
            for (int side = -1; side <= 1; side += 2)
            {
                Transform deck = PropKit.Group(parent, (side > 0 ? "North" : "South") + name);
                TerrainPart.Band(deck, "Deck", x1, x2, 0f, side, QuayEdge, CrossingOuter, stone, -0.5f);
                Transform street = PropKit.Group(parent, (side > 0 ? "NorthStreet" : "SouthStreet") + name);
                TerrainPart.Band(street, "QuaySidewalk", x0, x2, SidewalkTop, side, QuayEdge, 8f, walk);
                TerrainPart.Band(street, "BikeLaneCanalSide", x0, x2, RoadTop, side, 8f, 10f, bike);
                TerrainPart.Band(street, "Road", x0, x2, RoadTop, side, 10f, 16f, asphalt);
                TerrainPart.Band(street, "BikeLaneHouseSide", x0, x2, RoadTop, side, 16f, 18f, bike);
                TerrainPart.Band(street, "HouseSidewalk", x0, x2, SidewalkTop, side, 18f, CrossingOuter, walk);
                BridgeKit.RailingAlongX(deck, "RailingCanal", side * (QuayEdge + 0.1f), x1, x2, SidewalkTop, railing);
                BridgeKit.RailingAlongX(deck, "RailingOuter", side * (CrossingOuter - 0.1f), x1, x2, SidewalkTop, railing);
            }
        }

        /// <summary>Hedges along the water and the invisible walls behind them.</summary>
        private static void Edges(Transform parent, CityPalette p)
        {
            Material hedge = p.Get("Hedge_Green");
            const float high = 1.4f;
            float zOuter = PlayHalfZ - 0.2f;
            float zInner = PlayHalfZ - HedgeInner - 0.2f;
            float xEast = X1 - 0.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side > 0 ? "N" : "S";
                float from = X0 + 0.2f;
                for (int i = 0; side < 0 && i < SouthBridges.Length; i++)
                {
                    TerrainPart.Band(parent, "HedgeOuterSouth_" + i, from, SouthBridges[i] - 4.5f, high, side, zInner, zOuter, hedge);
                    from = SouthBridges[i] + 4.5f;
                }
                TerrainPart.Band(parent, "HedgeOuter_" + label, from, xEast, high, side, zInner, zOuter, hedge);
                TerrainPart.Band(parent, "HedgeWest_" + label, X0 + 0.2f, X0 + HedgeInner, high, side, CrossingOuter, zInner, hedge);
                TerrainPart.Band(parent, "HedgeEast_" + label, xEast - HedgeInner, xEast, high, side, CrossingOuter, zInner, hedge);
            }
            const float height = 15f;
            const float y = 4.5f;
            float wallWest = X0 - QuayWall * 0.5f;
            float wallEast = X1 + QuayWall * 0.5f;
            Walls(parent, "IslandWallEast", wallEast, 0f, QuayWall, 2f * QuayEdge, y, height);
            for (int side = -1; side <= 1; side += 2)
            {
                string label = side > 0 ? "N" : "S";
                float middle = (CrossingOuter + BoundaryZ) * 0.5f;
                Walls(parent, "IslandWallWest_" + label, wallWest, side * middle, QuayWall, BoundaryZ - CrossingOuter, y, height);
                Walls(parent, "IslandWallEast_" + label, wallEast, side * middle, QuayWall, BoundaryZ - CrossingOuter, y, height);
                float from = wallWest - QuayWall * 0.5f;
                for (int i = 0; side < 0 && i < SouthBridges.Length; i++)
                {
                    float to = SouthBridges[i] - BridgeKit.RoadBridgeHalf;
                    Walls(parent, "IslandWallOuterSouth_" + i, (from + to) * 0.5f, -BoundaryZ, to - from, QuayWall, y, height);
                    from = SouthBridges[i] + BridgeKit.RoadBridgeHalf;
                }
                float end = wallEast + QuayWall * 0.5f;
                Walls(parent, "IslandWallOuter_" + label, (from + end) * 0.5f, side * BoundaryZ, end - from, QuayWall, y, height);
                float townWall = EastWorldX - QuayWall * 0.5f;
                Walls(parent, "TownWallCanal_" + label, (wallEast + townWall) * 0.5f, side * (QuayEdge - 0.15f), townWall - wallEast, 0.3f, y, height);
                Walls(parent, "TownWallOuter_" + label, (wallEast + townWall) * 0.5f, side * (CrossingOuter + 0.15f), townWall - wallEast, 0.3f, y, height);
                Walls(parent, "CrossingWallCanal_" + label, (BoundaryX + wallWest) * 0.5f, side * (QuayEdge - 0.15f), wallWest - BoundaryX, 0.3f, y, height);
                Walls(parent, "CrossingWallOuter_" + label, (BoundaryX + wallWest) * 0.5f, side * (CrossingOuter + 0.15f), wallWest - BoundaryX, 0.3f, y, height);
            }
            Walls(parent, "IslandWallCanal", wallWest, 0f, QuayWall, 2f * QuayEdge, y, height);
        }

        private static void Walls(Transform parent, string name, float x, float z, float width, float depth, float y, float height)
        {
            BuildingKit.Blocker(parent, name, new Vector3(x, y, z), new Vector3(width, height, depth), Quaternion.identity);
        }
    }
}
