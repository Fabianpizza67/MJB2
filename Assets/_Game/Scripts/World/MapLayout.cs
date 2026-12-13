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

        // Far bank beyond the outer canal (scenery only, never reachable).
        public const float FarBankX = 225f;
        public const float FarBankZ = 175f;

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

        /// <summary>True for points inside the playable area.</summary>
        public static bool InPlayArea(Vector3 point)
        {
            return Mathf.Abs(point.x) < PlayHalfX && Mathf.Abs(point.z) < PlayHalfZ;
        }

        /// <summary>True for points over canal water (main, north, south canal) inside the play area.</summary>
        public static bool OverCanal(float x, float z)
        {
            return Mathf.Abs(z) < CanalHalf || Mathf.Abs(z - NorthCanalZ) < CanalHalf || Mathf.Abs(z - SouthCanalZ) < CanalHalf;
        }
    }
}
