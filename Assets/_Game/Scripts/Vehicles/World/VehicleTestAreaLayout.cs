using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Where everything of the car test area is. The city has no room for a car lot or a fast road, so the test area is a separate pad
    /// north of the city (beyond the backdrop), reached on foot through a sign on the town hall square and by car through gates at the
    /// west end of the north road. The server checks every request against these positions.
    /// </summary>
    public static class VehicleTestAreaLayout
    {
        public static readonly Vector3 Centre = new Vector3(0f, 0f, 600f);

        public const float GroundHalfX = 250f;
        public const float GroundHalfZ = 115f;
        public const float TrackStraightHalf = 160f;
        public const float TrackRadius = 70f;
        public const float TrackWidth = 14f;
        public const float TrackTop = 0.03f;
        public const float PavingTop = 0.02f;
        public const float LotTop = 0.025f;

        // Infield paving and the car lot (local to Centre).
        public static readonly Vector2 PavingHalf = new Vector2(150f, 55f);
        public static readonly Vector2 LotMin = new Vector2(-140f, -40f);
        public static readonly Vector2 LotMax = new Vector2(-60f, 40f);
        public const int SpotsPerRow = 6;
        public const float SpotSpacing = 7f;
        public const float SpotFirstX = -132f;
        public const float SpotRowZ = 24f;

        public static readonly Vector3 KioskLocal = new Vector3(-63f, 0f, 9f);
        public static readonly Vector3 ArrivalLocal = new Vector3(-69f, 0.1f, 4f);
        public const float ArrivalYaw = 90f;
        public static readonly Vector3 ToCitySignLocal = new Vector3(-63f, 0f, -9f);
        public static readonly Vector3 PumpALocal = new Vector3(6f, 0f, 26f);
        public static readonly Vector3 PumpBLocal = new Vector3(22f, 0f, 26f);
        public static readonly Vector3 ChargerLocal = new Vector3(44f, 0f, 26f);
        public static readonly Vector3 GarageCounterLocal = new Vector3(85f, 0f, -12f);

        // Car gates: drive into the box to change place.
        public static readonly Vector3 PadGateMinLocal = new Vector3(-149f, -2f, -7f);
        public static readonly Vector3 PadGateMaxLocal = new Vector3(-143f, 6f, 7f);
        public static readonly Vector3 PadCarArrivalLocal = new Vector3(-124f, 0.1f, 0f);
        public const float PadCarArrivalYaw = 90f;

        public static readonly Vector3 CityGateMin = new Vector3(-149.4f, -2f, 64f);
        public static readonly Vector3 CityGateMax = new Vector3(-143f, 6f, 70f);
        public static readonly Vector3 CityCarArrival = new Vector3(-128f, 0.1f, 65.5f);
        public const float CityCarArrivalYaw = 90f;

        // On foot: the sign on the town hall square, and where you arrive back in the city.
        public static readonly Vector3 CitySign = new Vector3(-15f, 0.15f, 66f);
        public static readonly Vector3 CityArrival = new Vector3(-17f, 0.2f, 66f);
        public const float CityArrivalYaw = 270f;

        public const float DeskReach = 5f;
        public const float PumpReach = 9f;
        public const float GarageReach = 16f;

        public static Vector3 World(Vector3 local)
        {
            return Centre + local;
        }

        public static int SpotCount => SpotsPerRow * 2;

        /// <summary>Parking spot i: two facing rows in the lot, noses toward the lane in the middle.</summary>
        public static void Spot(int i, out Vector3 position, out float yaw)
        {
            int row = i / SpotsPerRow;
            int column = i % SpotsPerRow;
            float z = row == 0 ? SpotRowZ : -SpotRowZ;
            position = World(new Vector3(SpotFirstX + column * SpotSpacing, 0.1f, z));
            yaw = row == 0 ? 180f : 0f;
        }

        public static bool InBox(Vector3 p, Vector3 min, Vector3 max)
        {
            return p.x >= min.x && p.x <= max.x && p.y >= min.y && p.y <= max.y && p.z >= min.z && p.z <= max.z;
        }
    }
}
