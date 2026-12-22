using UnityEngine;

namespace CityGame.World
{
    public enum BridgeType
    {
        Road,
        Bike
    }

    public struct BridgeSpot
    {
        public string name;
        public float x;
        public float canalZ;
        public BridgeType type;

        public BridgeSpot(string name, float x, float canalZ, BridgeType type)
        {
            this.name = name;
            this.x = x;
            this.canalZ = canalZ;
            this.type = type;
        }
    }

    /// <summary>
    /// The whole map in world metres (X east, Z north). The original neighbourhood (City_Base) covers
    /// X -80..80, Z -50..50 with the main canal along Z = 0. The expansion wraps around it:
    /// the main canal continues east and west, two new canals run parallel to it at Z = +/-55.6, and a
    /// ring of wider water (the outer canal) forms the edge of the playable area.
    /// </summary>
    public static class MapLayout
    {
        // Shared section sizes (same as City/Build Base).
        public const float CanalHalf = 5f;
        public const float QuayWall = 0.6f;
        public const float QuayEdge = CanalHalf + QuayWall;
        public const float CanalBottom = -2f;
        public const float WaterLevel = -0.4f;
        public const float SidewalkTop = 0.15f;
        public const float RoadTop = 0.02f;

        // Original neighbourhood.
        public const float BaseHalfX = 80f;
        public const float BaseHalfZ = 50f;

        // Canals parallel to the main one.
        public const float NorthCanalZ = 55.6f;
        public const float SouthCanalZ = -55.6f;

        // Playable area: the inner quay line of the outer canal ring.
        public const float PlayHalfX = 150.6f;
        public const float PlayHalfZ = 93.4f;
        public const float OuterCanalWidth = 10f;
        public const float OuterEastX = PlayHalfX + QuayWall + OuterCanalWidth * 0.5f;   // 156.2
        public const float OuterNorthZ = PlayHalfZ + QuayWall + OuterCanalWidth * 0.5f;  // 99.0
        public const float WorldHalfX = PlayHalfX + 2f * QuayWall + OuterCanalWidth;     // 161.8
        public const float WorldHalfZ = PlayHalfZ + 2f * QuayWall + OuterCanalWidth;     // 104.6

        // Invisible safety walls (on the outer quay line) and the hedge just inside them.
        public const float BoundaryX = PlayHalfX + QuayWall * 0.5f;
        public const float BoundaryZ = PlayHalfZ + QuayWall * 0.5f;
        public const float HedgeInner = 1.2f;

        // The other shore, far away in the north over the sea (scenery only, never reachable). It hides the car test area behind it.
        public const float SeaRoom = 640f;
        public const float FarShoreZ = 335f;

        // North district (town hall square and shopping street), south district (park).
        public const float NorthQuayStreetStart = NorthCanalZ + QuayEdge;   // 61.2
        public const float NorthRoadStart = 64f;
        public const float NorthRoadEnd = 70f;
        public const float NorthFrontLine = 73f;
        public const float SquareMinX = -58f;
        public const float SquareMaxX = -12f;
        public const float TownHallX = -35f;
        public const float TownHallFrontZ = 83.4f;
        public const float ShopsStartX = -6f;
        public const int ShopCount = 10;
        public const float ShopWidth = 9f;
        public const float ParkMinX = -100f;
        public const float ParkMaxX = 100f;
        public const float ParkNorthZ = -73f;
        public const float ParkSouthZ = -(PlayHalfZ - HedgeInner);

        /// <summary>Paved alleys from the main streets to the new canals (X centre, width).</summary>
        public static readonly Vector2[] Connectors =
        {
            new Vector2(0f, 8f), new Vector2(-62f, 4f), new Vector2(50f, 4f), new Vector2(115f, 6f), new Vector2(-115f, 6f)
        };

        /// <summary>The new bridges (the original two stay at X = 0 and X = 40 over the main canal).</summary>
        public static readonly BridgeSpot[] NewBridges =
        {
            new BridgeSpot("NorthRoadBridge", 0f, NorthCanalZ, BridgeType.Road),
            new BridgeSpot("NorthBikeBridge_TownHall", -35f, NorthCanalZ, BridgeType.Bike),
            new BridgeSpot("NorthBikeBridge_Shops", 60f, NorthCanalZ, BridgeType.Bike),
            new BridgeSpot("SouthRoadBridge", 0f, SouthCanalZ, BridgeType.Road),
            new BridgeSpot("SouthBikeBridge_West", -50f, SouthCanalZ, BridgeType.Bike),
            new BridgeSpot("SouthBikeBridge_East", 50f, SouthCanalZ, BridgeType.Bike),
            new BridgeSpot("EastRoadBridge", 115f, 0f, BridgeType.Road),
            new BridgeSpot("WestRoadBridge", -115f, 0f, BridgeType.Road)
        };

        // The residential island in the east (streets in IslandTerrain, houses in Island.json). Two wide bridges join it to the old city.
        public const float IslandWestX = WorldHalfX;                                      // 161.8
        public const float IslandEastX = 361.8f;
        public const float EastWorldX = IslandEastX + 2f * QuayWall + OuterCanalWidth;    // 373

        /// <summary>The outer edge of the two bridges to the island: the whole street from the quay to the house fronts.</summary>
        public const float CrossingOuter = 21f;

        /// <summary>True for points on one of the two bridges between the old city and the island.</summary>
        public static bool OnCrossing(float x, float z)
        {
            return x >= PlayHalfX && x <= IslandWestX && Mathf.Abs(z) > QuayEdge && Mathf.Abs(z) < CrossingOuter;
        }

        // The big part (streets and houses from Resources/World/Mainland.json and Island.json): east and south of everything above.
        public const float MainWestX = -162f;
        public const float MainEastX = 1020f;
        public const float MainSouthZ = -365f;
        public const float MainNorthZ = 105f;
        /// <summary>The canal in the new town ends here.</summary>
        public const float TownCanalEnd = 600f;
        /// <summary>The two streets that go over the south canal ring, x of their middle.</summary>
        public static readonly float[] SouthBridges = { 178f, 325f };
        public const float SouthRingZ = -(PlayHalfZ + QuayEdge);                          // -99: the middle of the water under them
        /// <summary>The places where people stay away from the outer edge.</summary>
        private const float EdgeRoom = 0.5f;

        // The small island in the east with the prison, and its bridge.
        public const float PrisonWestX = 1080f;
        public const float PrisonEastX = 1160f;
        public const float PrisonSouthZ = -170f;
        public const float PrisonNorthZ = -90f;
        public const float PrisonBridgeZ = -130f;
        public const float PrisonBridgeHalf = 4f;

        /// <summary>The bridges from Lindeneiland to the new town: the whole street, like the ones from the old city.</summary>
        public static bool OnEastCrossing(float x, float z)
        {
            return x >= IslandEastX && x <= EastWorldX && Mathf.Abs(z) > QuayEdge && Mathf.Abs(z) < CrossingOuter;
        }

        public static bool OnSouthCrossing(float x, float z)
        {
            return z <= -PlayHalfZ && z >= -WorldHalfZ && (Mathf.Abs(x - SouthBridges[0]) < BridgeKit.RoadBridgeHalf || Mathf.Abs(x - SouthBridges[1]) < BridgeKit.RoadBridgeHalf);
        }

        /// <summary>The new town, the harbour and the farmland.</summary>
        public static bool OnMainland(float x, float z)
        {
            bool north = x > EastWorldX && x < MainEastX - EdgeRoom && z < MainNorthZ - EdgeRoom;
            bool south = x > MainWestX + EdgeRoom && x < MainEastX - EdgeRoom && z < -WorldHalfZ;
            return z > MainSouthZ + EdgeRoom && (north || south);
        }

        public static bool OnPrisonIsland(float x, float z)
        {
            bool bridge = x >= MainEastX - EdgeRoom && x <= PrisonWestX + EdgeRoom && Mathf.Abs(z - PrisonBridgeZ) < PrisonBridgeHalf;
            return bridge || x > PrisonWestX + EdgeRoom && x < PrisonEastX - EdgeRoom && z > PrisonSouthZ + EdgeRoom && z < PrisonNorthZ - EdgeRoom;
        }

        /// <summary>True for points inside the playable area: the old city, the islands, the big part and the bridges between them.</summary>
        public static bool InPlayArea(Vector3 point)
        {
            bool onLand = Mathf.Abs(point.x) < PlayHalfX || point.x > IslandWestX && point.x < IslandEastX || OnCrossing(point.x, point.z);
            return onLand && Mathf.Abs(point.z) < PlayHalfZ || OnEastCrossing(point.x, point.z) || OnMainland(point.x, point.z) || OnSouthCrossing(point.x, point.z)
                || OnPrisonIsland(point.x, point.z);
        }

        /// <summary>True for points over canal water inside the play area.</summary>
        public static bool OverCanal(float x, float z)
        {
            if (x > IslandEastX)
            {
                return Mathf.Abs(z) < CanalHalf && x < TownCanalEnd;
            }
            if (x > PlayHalfX || z < -PlayHalfZ)
            {
                return Mathf.Abs(z) < CanalHalf || x < IslandWestX && z > -PlayHalfZ && !OnCrossing(x, z);
            }
            return Mathf.Abs(z) < CanalHalf || Mathf.Abs(z - NorthCanalZ) < CanalHalf || Mathf.Abs(z - SouthCanalZ) < CanalHalf;
        }
    }
}
