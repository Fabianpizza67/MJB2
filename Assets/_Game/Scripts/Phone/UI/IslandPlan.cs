using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Expansion;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The one drawn map of the whole world, from the street data: it is right even when a part is far away and not loaded. Paints any piece at any
    /// size (see <see cref="PhoneMap"/>); it only reads, so it may run on another thread once <see cref="Ready"/> was called.
    /// </summary>
    public static class IslandPlan
    {
        /// <summary>North of this there is only the car test area.</summary>
        private const float TestFrom = 480f;

        /// <summary>On the main thread: reads the files the map is drawn from.</summary>
        public static void Ready()
        {
            _ = IslandData.Current;
            _ = MainlandData.Current;
            _ = World.Coast.CoastData.Current;
        }

        private static bool Special(IslandBuilding b)
        {
            return b.kind != "canal" && b.kind != "row" && b.kind != "canalhome" && b.kind != "rowhome" && b.kind != "units" && b.kind != "villa" && b.kind != "farm";
        }

        private static Color32 ColourOf(GroundKind kind, MapColours c)
        {
            switch (kind)
            {
                case GroundKind.Road: return c.road;
                case GroundKind.Lot: return c.lot;
                case GroundKind.Bike:
                case GroundKind.Path: return c.path;
                case GroundKind.Walk:
                case GroundKind.LowKerb:
                case GroundKind.Square:
                case GroundKind.Concrete: return c.paving;
                case GroundKind.Sand: return c.sand;
                case GroundKind.Wheat: return c.wheat;
                case GroundKind.Soil: return c.soil;
                case GroundKind.Greens: return c.greens;
                default: return c.green;
            }
        }

        public static void Paint(Color32[] pixels, int width, int height, Rect covers, MapColours c)
        {
            float scale = width / covers.width;
            void Fill(float x0, float x1, float z0, float z1, Color32 colour)
            {
                int left = Mathf.Clamp(Mathf.RoundToInt((Mathf.Min(x0, x1) - covers.xMin) * scale), 0, width);
                int right = Mathf.Clamp(Mathf.RoundToInt((Mathf.Max(x0, x1) - covers.xMin) * scale), 0, width);
                int low = Mathf.Clamp(Mathf.RoundToInt((Mathf.Min(z0, z1) - covers.yMin) * scale), 0, height);
                int high = Mathf.Clamp(Mathf.RoundToInt((Mathf.Max(z0, z1) - covers.yMin) * scale), 0, height);
                for (int y = low; y < high; y++)
                {
                    for (int x = left; x < right; x++)
                    {
                        pixels[y * width + x] = colour;
                    }
                }
            }

            Fill(covers.xMin, covers.xMax, covers.yMin, covers.yMax, c.water);
            CoastPlan.Land(pixels, width, height, covers, c);
            float cityWest = Mathf.Max(covers.xMin, -MapLayout.PlayHalfX);
            for (int side = -1; side <= 1; side += 2)
            {
                Fill(MapLayout.IslandWestX, MapLayout.IslandEastX, side * MapLayout.QuayEdge, side * MapLayout.PlayHalfZ, c.green);
                Fill(cityWest, MapLayout.PlayHalfX, side * MapLayout.QuayEdge, side * MapLayout.PlayHalfZ, c.paving);
                Fill(cityWest, 332f, side * MapLayout.QuayEdge, side * 21f, c.paving);
                Fill(172f, 331f, side * 51.5f, side * 64.5f, c.paving);
                for (int i = 0; i < IslandTerrain.Lanes.Length; i++)
                {
                    Fill(IslandTerrain.Lanes[i] - 6f, IslandTerrain.Lanes[i] + 6f, side * 21f, side * 52f, c.paving);
                }
            }
            MainlandData main = MainlandData.Current;
            for (int pass = 0; pass < 2; pass++)
            {
                float[] pieces = pass == 0 ? main.ground : main.covers;
                for (int i = 0; i + 5 <= pieces.Length; i += 5)
                {
                    Fill(pieces[i + 1], pieces[i + 2], pieces[i + 3], pieces[i + 4], ColourOf((GroundKind)(int)pieces[i], c));
                }
            }
            Fill(MapLayout.PrisonWestX, MapLayout.PrisonEastX, MapLayout.PrisonSouthZ, MapLayout.PrisonNorthZ, c.green);
            Fill(MapLayout.MainEastX, 1104f, MapLayout.PrisonBridgeZ - 3f, MapLayout.PrisonBridgeZ + 3f, c.road);
            for (int i = 0; i < MapLayout.SouthBridges.Length; i++)
            {
                Fill(MapLayout.SouthBridges[i] - 3f, MapLayout.SouthBridges[i] + 3f, -MapLayout.WorldHalfZ, -58f, c.road);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Fill(332f, MapLayout.EastWorldX, side * MapLayout.QuayEdge, side * 21f, c.paving);
            }
            OldParts(pixels, width, height, covers, c);
            IslandData data = IslandData.Current;
            for (int i = 0; i < data.buildings.Length; i++)
            {
                IslandBuilding b = data.buildings[i];
                Vector3 a = b.World(new Vector3(-b.width * 0.5f, 0f, 0f));
                Vector3 far = b.World(new Vector3(b.width * 0.5f, 0f, -b.depth));
                Fill(a.x, far.x, a.z, far.z, Special(b) ? c.building : c.houses);
            }
            for (int i = 0; i < data.streets.Length; i++)
            {
                StreetLine s = data.streets[i];
                if (s.coast)
                {
                    CoastPlan.Line(pixels, width, height, covers, s.points, Mathf.Max(s.width, 2.2f / scale), false, s.kind == "path" ? c.path : c.road);
                    continue;
                }
                bool path = s.kind == "path";
                float half = path ? 1.5f : s.width * 0.5f;
                for (int p = 0; p + 3 < s.points.Length; p += 2)
                {
                    Fill(Mathf.Min(s.points[p], s.points[p + 2]) - half, Mathf.Max(s.points[p], s.points[p + 2]) + half,
                        Mathf.Min(s.points[p + 1], s.points[p + 3]) - half, Mathf.Max(s.points[p + 1], s.points[p + 3]) + half, path ? c.path : c.road);
                }
            }
            CoastPlan.Things(pixels, width, height, covers, c);
        }

        /// <summary>The old city and the car test area have no street data of their own kind: they are drawn from the numbers of the map.</summary>
        private static void OldParts(Color32[] pixels, int width, int height, Rect covers, MapColours c)
        {
            Vector3 test = VehicleTestAreaLayout.Centre;
            if (covers.yMax < TestFrom && (covers.xMin > MapLayout.PlayHalfX || covers.xMax < -MapLayout.PlayHalfX || covers.yMin > MapLayout.PlayHalfZ || covers.yMax < -MapLayout.PlayHalfZ))
            {
                return;
            }
            for (int y = 0; y < height; y++)
            {
                float z = covers.yMin + (y + 0.5f) * covers.height / height;
                for (int x = 0; x < width; x++)
                {
                    float wx = covers.xMin + (x + 0.5f) * covers.width / width;
                    if (Mathf.Abs(wx) < MapLayout.PlayHalfX && Mathf.Abs(z) < MapLayout.PlayHalfZ)
                    {
                        pixels[y * width + x] = CityColour(wx, z, c);
                    }
                    else if (Mathf.Abs(wx - test.x) < VehicleTestAreaLayout.GroundHalfX && Mathf.Abs(z - test.z) < VehicleTestAreaLayout.GroundHalfZ)
                    {
                        pixels[y * width + x] = TestColour(wx - test.x, z - test.z, c);
                    }
                }
            }
        }

        private static Color32 CityColour(float x, float z, MapColours c)
        {
            float ax = Mathf.Abs(x);
            if (ax > MapLayout.PlayHalfX || Mathf.Abs(z) > MapLayout.PlayHalfZ)
            {
                return c.water;
            }
            for (int i = 0; i < MapLayout.NewBridges.Length; i++)
            {
                BridgeSpot bridge = MapLayout.NewBridges[i];
                if (Mathf.Abs(x - bridge.x) < (bridge.type == BridgeType.Road ? 4f : 2f) && Mathf.Abs(z - bridge.canalZ) < 7f)
                {
                    return bridge.type == BridgeType.Road ? c.road : c.paving;
                }
            }
            if (Mathf.Abs(z) < 7f && (ax < 4f || Mathf.Abs(x - 40f) < 2f))
            {
                return c.road;
            }
            if (MapLayout.OverCanal(x, z))
            {
                return c.water;
            }
            if (Mathf.Abs(x - MapLayout.TownHallX) < 15f && z > MapLayout.TownHallFrontZ || Mathf.Abs(x - 14f) < 8f && z > 17f && z < 28f)
            {
                return c.building;
            }
            bool square = x > MapLayout.SquareMinX && x < MapLayout.SquareMaxX;
            if (Mathf.Abs(Mathf.Abs(z) - 13f) < 3.5f || (Mathf.Abs(z - 67f) < 3f && !square) || Mathf.Abs(z + 66f) < 3f)
            {
                return c.road;
            }
            if (z < MapLayout.ParkNorthZ && x > MapLayout.ParkMinX && x < MapLayout.ParkMaxX)
            {
                bool path = Mathf.Abs(z + 76.5f) < 1.5f || ax < 1.5f || Mathf.Abs(ax - 60f) < 1.5f;
                return path ? c.paving : new Vector2(x + 30f, z + 85.5f).sqrMagnitude < 25f ? c.water : c.green;
            }
            for (int i = 0; i < MapLayout.Connectors.Length; i++)
            {
                if (Mathf.Abs(x - MapLayout.Connectors[i].x) < MapLayout.Connectors[i].y * 0.5f)
                {
                    return c.paving;
                }
            }
            bool rows = Mathf.Abs(z) > 17f && Mathf.Abs(z) < 27f || Mathf.Abs(z) > 38f && Mathf.Abs(z) < 48f && ax < MapLayout.BaseHalfX || Mathf.Abs(z) > 73f && !square;
            return rows ? c.houses : c.paving;
        }

        private static Color32 TestColour(float x, float z, MapColours c)
        {
            // Distance to the line the oval follows.
            float over = Mathf.Max(Mathf.Abs(x) - VehicleTestAreaLayout.TrackStraightHalf, 0f);
            float ring = Mathf.Abs(Mathf.Sqrt(over * over + z * z) - VehicleTestAreaLayout.TrackRadius);
            if (ring < VehicleTestAreaLayout.TrackWidth * 0.5f)
            {
                return c.road;
            }
            if (x > VehicleTestAreaLayout.LotMin.x && x < VehicleTestAreaLayout.LotMax.x && z > VehicleTestAreaLayout.LotMin.y && z < VehicleTestAreaLayout.LotMax.y)
            {
                return c.building;
            }
            return Mathf.Abs(x) < VehicleTestAreaLayout.PavingHalf.x && Mathf.Abs(z) < VehicleTestAreaLayout.PavingHalf.y ? c.paving : c.green;
        }
    }
}
