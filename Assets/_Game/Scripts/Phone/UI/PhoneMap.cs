using CityGame.Settings;
using CityGame.Vehicles;
using CityGame.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The maps (city, island, car test area, new town, harbour, farmland, the coasts, the racetrack and the whole island) as small cached pictures. All but the city and the test area are always drawn plans, from the street data. Medium and High take one photo from above with a temporary camera,
    /// at noon light, the first time the map is opened. Low draws a simple plan from the map numbers instead, which costs no rendering.
    /// </summary>
    public static class PhoneMap
    {
        public const int City = 0;
        public const int Island = 1;
        public const int TestArea = 2;
        public const int Town = 3;
        public const int Coast = 4;
        public const int Farmland = 5;
        public const int WestCoast = 6;
        public const int SouthCoast = 7;
        public const int Racetrack = 8;
        public const int NorthCoast = 9;
        public const int Everything = 10;
        public const int Count = 11;

        /// <summary>Metres west of which the picture of the old city or Lindeneiland is used, and south of which the farmland.</summary>
        private const float TownFrom = MapLayout.EastWorldX - 2f;
        private const float CoastFrom = 655f;
        private const float FarmlandFrom = -172f;

        private const int PhotoWidth = 768;
        private const int PlanWidth = 384;
        private const int WarmWidth = 768;
        private const float CameraHeight = 120f;
        private const float NoonHours = 13f;

        /// <summary>Brighter than real noon: the picture is small and dark roofs must still be readable.</summary>
        private const float PhotoSun = 5f;

        public struct Place
        {
            public string name;
            public float x;
            public float z;

            public Place(string name, float x, float z)
            {
                this.name = name;
                this.x = x;
                this.z = z;
            }
        }

        public static readonly string[] Names = { "City", "Lindeneiland", "Test area", "New town", "Harbour", "Farmland", "West coast", "South coast", "Racetrack", "Marina", "Whole island" };

        /// <summary>What each picture covers, in metres (x, z).</summary>
        public static readonly Rect[] Areas =
        {
            Rect.MinMaxRect(-158f, -101f, 158f, 101f),
            Rect.MinMaxRect(150f, -101f, 374f, 101f),
            new Rect(VehicleTestAreaLayout.Centre.x - VehicleTestAreaLayout.GroundHalfX, VehicleTestAreaLayout.Centre.z - VehicleTestAreaLayout.GroundHalfZ,
                2f * VehicleTestAreaLayout.GroundHalfX, 2f * VehicleTestAreaLayout.GroundHalfZ),
            Rect.MinMaxRect(360f, -180f, 670f, 110f),
            Rect.MinMaxRect(640f, -180f, 1166f, 210f),
            Rect.MinMaxRect(-168f, -370f, 1026f, -98f),
            Rect.MinMaxRect(-450f, -450f, -140f, 140f),
            Rect.MinMaxRect(-300f, -580f, 620f, -340f),
            Rect.MinMaxRect(590f, -710f, 1210f, -320f),
            Rect.MinMaxRect(170f, 90f, 770f, 290f),
            Rect.MinMaxRect(-450f, -710f, 1210f, 290f)
        };

        public static readonly Place[][] Places =
        {
            new[]
            {
                new Place("Town hall", MapLayout.TownHallX, MapLayout.TownHallFrontZ),
                new Place("Arrival area", -45f, 64.5f),
                new Place("Supermarket", 14f, 21f),
                new Place("Shopping street", 39f, MapLayout.NorthFrontLine),
                new Place("Park", 0f, -80f),
                new Place("Bandstand", 30f, -85f),
                new Place("Sign to the test area", VehicleTestAreaLayout.CitySign.x, VehicleTestAreaLayout.CitySign.z),
                new Place("Car gate to the test area", -146f, 67f),
                IslandPlan.Named("Bank"),
                IslandPlan.Named("Chargers Parkweg"),
                new Place("Bridge to Lindeneiland", 149f, 13f)
            },
            new[]
            {
                IslandPlan.Named("Cafe"),
                IslandPlan.Named("Apartment block"),
                IslandPlan.Named("Locksmith"),
                IslandPlan.Named("Chargers Lindenkade"),
                IslandPlan.Named("Church"),
                new Place("Bridge to the city", 160f, 13f)
            },
            new[]
            {
                AtTest("Car lot and kiosk", VehicleTestAreaLayout.KioskLocal),
                AtTest("Fuel pumps", VehicleTestAreaLayout.PumpALocal),
                AtTest("Car charger", VehicleTestAreaLayout.ChargerLocal),
                AtTest("Garage", VehicleTestAreaLayout.GarageCounterLocal),
                AtTest("Sign to the city", VehicleTestAreaLayout.ToCitySignLocal),
                AtTest("Car gate to the city", VehicleTestAreaLayout.PadGateMaxLocal)
            },
            new[]
            {
                IslandPlan.Named("Supermarket Marktstraat"), new Place("Shops of the Marktstraat", 450f, -118f), new Place("Zonnekade", 456f, 13f), new Place("Schippersstraat", 456f, -58f),
                new Place("Car park Schippersstraat", 427f, -88f), new Place("Car park supermarket", 500f, -137f), IslandPlan.Named("Chargers supermarket"), new Place("Bridge to Lindeneiland", 373f, 13f)
            },
            new[]
            {
                IslandPlan.Named("Police station"), IslandPlan.Named("Post office"), IslandPlan.Named("Food bank"), IslandPlan.Named("Harbour office"), IslandPlan.Named("Ferry terminal"),
                IslandPlan.Named("Cargo quay"), IslandPlan.Named("Car dealer"), IslandPlan.Named("Garage"), IslandPlan.Named("Driving school"), IslandPlan.Named("Petrol station Havenweg"), IslandPlan.Named("Petrol station Dijkstraat"), IslandPlan.Named("Chargers beach"), IslandPlan.Named("Warehouse"), IslandPlan.Named("Beach"), IslandPlan.Named("Prison island"), IslandPlan.Named("Pier head")
            },
            new[]
            {
                IslandPlan.Named("Farmland"), IslandPlan.Named("Petrol station Molenweg"), IslandPlan.Named("South sea dyke"), IslandPlan.Named("Land kept for an airport (west)"), IslandPlan.Named("Land kept for an airport (east)")
            },
            new[] { IslandPlan.Named("West beach"), IslandPlan.Named("Meeuwenplaat") },
            new[] { IslandPlan.Named("South beach") },
            new[] { IslandPlan.Named("Racetrack") },
            new[] { IslandPlan.Named("Marina"), IslandPlan.Named("North beach"), IslandPlan.Named("Land kept for council buildings") },
            new Place[0]
        };

        /// <summary>The drawn plans in the warm colours of the phone, at every quality level.</summary>
        private static readonly Texture2D[] MadeWarm = new Texture2D[Count];
        private static readonly Texture[] Made = new Texture[Count];
        private static readonly bool[] MadeAsPhoto = new bool[Count];

        private static Place AtTest(string name, Vector3 local)
        {
            Vector3 at = VehicleTestAreaLayout.World(local);
            return new Place(name, at.x, at.z);
        }

        /// <summary>The area a point is in (the closest one when it is in neither).</summary>
        public static int AreaOf(float x, float z)
        {
            if (Areas[TestArea].yMin - 60f < z)
            {
                return TestArea;
            }
            if (!World.Coast.CoastData.IsOld(x, z) && !MapLayout.OnPrisonIsland(x, z))
            {
                if (z > MapLayout.MainNorthZ && x > 170f && x < 770f)
                {
                    return NorthCoast;
                }
                if (x < MapLayout.MainWestX)
                {
                    return WestCoast;
                }
                if (z < MapLayout.MainSouthZ || x > MapLayout.MainEastX && z < MapLayout.PrisonSouthZ)
                {
                    return x > 600f ? Racetrack : SouthCoast;
                }
            }
            if (x > TownFrom)
            {
                return z < FarmlandFrom ? Farmland : x < CoastFrom ? Town : Coast;
            }
            return z < MapLayout.SouthRingZ ? Farmland : x > MapLayout.OuterEastX ? Island : City;
        }

        public static bool UsesPhoto => QualityTier.Current != GraphicsPreset.Low;

        /// <summary>
        /// Call it outside of OnGUI (it can render): the picture, made the first time and again after a change to or from Low. Warm is the plan in the
        /// colours of the menus (the phone); otherwise the photo or plan of the car screens.
        /// </summary>
        public static Texture Get(int area, bool warm = false)
        {
            if (warm)
            {
                if (MadeWarm[area] == null)
                {
                    MadeWarm[area] = area == City || area == TestArea ? Plan(area, MapColours.Warm) : IslandPlan.Draw(Areas[area], MapColours.Warm);
                }
                return MadeWarm[area];
            }
            bool photo = UsesPhoto && (area == City || area == TestArea);
            RenderTexture lost = Made[area] as RenderTexture;
            if (Made[area] != null && MadeAsPhoto[area] == photo && (lost == null || lost.IsCreated()))
            {
                return Made[area];
            }
            Release(area);
            Made[area] = photo ? Photo(area) : area == City || area == TestArea ? Plan(area, MapColours.Classic) : IslandPlan.Draw(Areas[area], MapColours.Classic);
            MadeAsPhoto[area] = photo;
            return Made[area];
        }

        public static void Release(int area)
        {
            if (Made[area] is RenderTexture render)
            {
                render.Release();
            }
            if (Made[area] != null)
            {
                Object.Destroy(Made[area]);
            }
            Made[area] = null;
        }

        private static Texture Photo(int area)
        {
            Rect covers = Areas[area];
            RenderTexture target = new RenderTexture(PhotoWidth, Mathf.RoundToInt(PhotoWidth * covers.height / covers.width), 24)
            {
                name = "PhoneMap_" + Names[area], hideFlags = HideFlags.HideAndDontSave
            };
            GameObject go = new GameObject("PhoneMapCamera") { hideFlags = HideFlags.HideAndDontSave };
            Camera camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = covers.height * 0.5f;
            camera.aspect = covers.width / covers.height;
            camera.transform.SetPositionAndRotation(new Vector3(covers.center.x, CameraHeight, covers.center.y), Quaternion.Euler(90f, 0f, 0f));
            camera.nearClipPlane = 1f;
            camera.farClipPlane = CameraHeight + 10f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.25f, 0.4f, 0.5f);
            camera.cullingMask = ~(1 << CityLayers.DetailSmall);
            camera.targetTexture = target;
            UniversalAdditionalCameraData extra = go.AddComponent<UniversalAdditionalCameraData>();
            extra.renderPostProcessing = false;
            extra.renderShadows = false;

            DayNightCycle day = DayNightCycle.Instance;
            World.Island.IslandWorld.Instance?.ShowOldCity();
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            StreetLightPool lamps = Object.FindFirstObjectByType<StreetLightPool>();
            day?.ApplyLighting(NoonHours);
            lamps?.Refresh(Vector3.zero, GraphicsPreset.Low, 0f);
            // Ambient light only follows at the end of a frame, so the sun does all the work. ApplyLighting sets it back, and the
            // pool turns its street lights on again itself.
            if (RenderSettings.sun != null)
            {
                RenderSettings.sun.intensity = PhotoSun;
            }
            camera.Render();
            day?.ApplyLighting(day.DisplayHours);
            RenderSettings.fog = fog;
            camera.targetTexture = null;
            Object.Destroy(go);
            return target;
        }

        // ---------------------------------------------------------------- the drawn plan

        private static Texture2D Plan(int area, MapColours c)
        {
            Rect covers = Areas[area];
            int width = c == MapColours.Warm ? WarmWidth : PlanWidth;
            int height = Mathf.RoundToInt(width * covers.height / covers.width);
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float z = covers.yMin + (y + 0.5f) * covers.height / height;
                for (int x = 0; x < width; x++)
                {
                    float wx = covers.xMin + (x + 0.5f) * covers.width / width;
                    pixels[y * width + x] = area == City ? CityColour(wx, z, c) : TestColour(wx - VehicleTestAreaLayout.Centre.x, z - VehicleTestAreaLayout.Centre.z, c);
                }
            }
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "PhoneMapPlan_" + Names[area], wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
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
