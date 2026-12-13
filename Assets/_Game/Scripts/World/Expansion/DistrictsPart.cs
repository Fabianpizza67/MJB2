using UnityEngine;
using static CityGame.World.MapLayout;

namespace CityGame.World.Expansion
{
    /// <summary>
    /// Buildings of the expansion: rows of canal houses (varied width, height, gable and colour from a fixed
    /// seed per row), the town hall with steps and clock tower, and the shopping street's empty shop shells.
    /// </summary>
    public static class DistrictsPart
    {
        private const float HouseDepth = 10f;
        private const float RowEdge = PlayHalfX - HedgeInner - 0.6f; // 148.8: rows stop before the hedge

        public static void Build(Transform root, CityPalette p)
        {
            Transform houses = PropKit.Group(root, "Houses");
            // Main canal, east and west of the original neighbourhood (gap at the X = +/-115 alleys).
            Row(houses, "MainNorthEast", 82f, 111.5f, 21f, true, 11, p);
            Row(houses, "MainNorthEast2", 118.5f, RowEdge, 21f, true, 12, p);
            Row(houses, "MainNorthWest", -111.5f, -82f, 21f, true, 13, p);
            Row(houses, "MainNorthWest2", -RowEdge, -118.5f, 21f, true, 14, p);
            Row(houses, "MainSouthEast", 82f, 111.5f, -21f, false, 15, p);
            Row(houses, "MainSouthEast2", 118.5f, RowEdge, -21f, false, 16, p);
            Row(houses, "MainSouthWest", -111.5f, -82f, -21f, false, 17, p);
            Row(houses, "MainSouthWest2", -RowEdge, -118.5f, -21f, false, 18, p);
            // North district either side of the town hall square and the shopping street.
            Row(houses, "NorthWest", -RowEdge, SquareMinX - 2f, NorthFrontLine, true, 21, p);
            Row(houses, "NorthEast", ShopsStartX + ShopCount * ShopWidth + 2f, RowEdge, NorthFrontLine, true, 22, p);
            // South district either side of the park.
            Row(houses, "SouthWest", -RowEdge, ParkMinX - 2f, -NorthFrontLine, false, 23, p);
            Row(houses, "SouthEast", ParkMaxX + 2f, RowEdge, -NorthFrontLine, false, 24, p);

            BuildTownHall(PropKit.Group(root, "TownHall"), p);
            BuildShops(PropKit.Group(root, "ShoppingStreet"), p);
        }

        /// <summary>Fills X from x0 to x1 with canal houses whose fronts stand on frontZ.</summary>
        private static void Row(Transform parent, string name, float x0, float x1, float frontZ, bool facesSouth, int seed, CityPalette p)
        {
            Transform row = PropKit.Group(parent, name);
            System.Random random = new System.Random(seed);
            float x = x0;
            int index = 0;
            int lastColor = -1;
            GableType lastGable = GableType.Flat;
            while (true)
            {
                float width = 4.6f + (float)random.NextDouble() * 2.4f;
                if (x + width > x1)
                {
                    width = x1 - x;
                    if (width < 4.6f)
                    {
                        break;
                    }
                    width = Mathf.Min(width, 7f);
                }
                int floors = 2 + random.Next(3);
                float floorHeight = 2.8f + (float)random.NextDouble() * 0.5f;
                int color = random.Next(CityMaterialSpecs.HouseBricks.Length);
                if (color == lastColor)
                {
                    color = (color + 1 + random.Next(3)) % CityMaterialSpecs.HouseBricks.Length;
                }
                GableType gable = (GableType)random.Next(4);
                if (gable == lastGable)
                {
                    gable = (GableType)(((int)gable + 1) % 4);
                }
                lastColor = color;
                lastGable = gable;

                GameObject go = new GameObject("CanalHouse_" + (++index));
                go.transform.SetParent(row, false);
                float cx = x + width * 0.5f;
                go.transform.SetLocalPositionAndRotation(new Vector3(cx, 0f, frontZ), facesSouth ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f));
                CanalHouse house = go.AddComponent<CanalHouse>();
                Color brick = CityMaterialSpecs.HouseBricks[color];
                house.Configure(width, HouseDepth, floors, floorHeight, brick, gable, random.Next(2) == 0);
                house.Materials = p.BuildingSet("Brick", brick, CityMaterialSpecs.DefaultAccent, false);
                house.Rebuild();
                RemoveSlabs(go.transform);
                x += width;
            }
        }

        /// <summary>
        /// Floor slabs of buildings nobody can enter are never seen (dark glass, closed doors): removing them
        /// saves a material per merged cell and their triangles. The shop shells keep theirs (visible floors).
        /// </summary>
        private static void RemoveSlabs(Transform building)
        {
            Transform generated = building.Find(ProceduralBuilding.GeneratedName);
            for (int i = generated.childCount - 1; i >= 0; i--)
            {
                Transform child = generated.GetChild(i);
                if (child.name == "GroundSlab" || child.name.StartsWith("Slab_"))
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        private static void BuildTownHall(Transform parent, CityPalette p)
        {
            const float width = 30f;
            const float depth = 9f;
            const float plinth = 0.6f;
            const int floors = 3;
            const float floorHeight = 3.8f;
            float x0 = TownHallX - width * 0.5f;
            float x1 = TownHallX + width * 0.5f;
            Material stone = p.Get(CityMaterialSpecs.ColorName("Facade", CityMaterialSpecs.TownHallStone));
            Material steps = p.Get("Stone_Light");

            // Raised plinth with three wide steps up from the square.
            PropKit.Block(parent, "Plinth", x0 - 0.2f, x1 + 0.2f, 0f, plinth, TownHallFrontZ - 1.6f, TownHallFrontZ + depth, steps);
            for (int i = 0; i < 3; i++)
            {
                float z0 = TownHallFrontZ - 2.8f + i * 0.4f;
                PropKit.Block(parent, "Step_" + i, x0, x1, 0f, SidewalkTop + (i + 1) * 0.15f, z0, z0 + 0.4f, steps);
            }

            GameObject go = new GameObject("TownHallBuilding");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(TownHallX, plinth, TownHallFrontZ);
            PublicBuilding hall = go.AddComponent<PublicBuilding>();
            hall.Configure(width, depth, floors, floorHeight, CityMaterialSpecs.TownHallStone, false, 6, 2.4f, "Stadhuis",
                CityMaterialSpecs.TownHallSign, new Color(0.92f, 0.80f, 0.48f));
            hall.Materials = p.BuildingSet("Facade", CityMaterialSpecs.TownHallStone, CityMaterialSpecs.TownHallSign, false);
            hall.Rebuild();
            RemoveSlabs(go.transform);

            BuildClockTower(parent, new Vector3(TownHallX, plinth + floors * floorHeight + 0.15f, TownHallFrontZ + depth * 0.5f), stone, p);
        }

        /// <summary>Square tower on the town hall roof with four clock faces, an open belfry and a copper spire.</summary>
        private static void BuildClockTower(Transform parent, Vector3 roofCenter, Material stone, CityPalette p)
        {
            Transform tower = PropKit.Group(parent, "ClockTower");
            tower.localPosition = roofCenter;
            const float half = 2.75f;
            const float body = 9f;
            Material trim = p.Get("Trim_White");
            Material face = p.Get("Clock_Face");
            Material gold = p.Get("Clock_Gold");
            Material hands = p.Get("Railing_Metal");
            Material copper = p.Get("Copper_Green");

            BuildingKit.Box(tower, "Body", new Vector3(0f, body * 0.5f, 0f), new Vector3(half * 2f, body, half * 2f), stone, false);
            BuildingKit.Box(tower, "Cornice", new Vector3(0f, body + 0.15f, 0f), new Vector3(half * 2f + 0.3f, 0.3f, half * 2f + 0.3f), trim, false);

            float clockY = body - 2f;
            for (int side = 0; side < 4; side++)
            {
                Quaternion facing = Quaternion.Euler(0f, side * 90f, 0f);
                Vector3 outward = facing * Vector3.back;
                Quaternion discRotation = facing * Quaternion.Euler(90f, 0f, 0f);
                PropKit.Disc(tower, "ClockRim", new Vector3(0f, clockY, 0f) + outward * (half + 0.02f), discRotation, 3f, 0.06f, gold);
                PropKit.Disc(tower, "ClockFace", new Vector3(0f, clockY, 0f) + outward * (half + 0.06f), discRotation, 2.6f, 0.04f, face);
                // Hands at ten past ten, the classic clock-maker's pose.
                Vector3 front = new Vector3(0f, clockY, 0f) + outward * (half + 0.1f);
                BuildingKit.Box(tower, "HourHand", front + facing * new Vector3(-0.3f, 0.18f, 0f), new Vector3(0.7f, 0.09f, 0.03f),
                    facing * Quaternion.Euler(0f, 0f, -30f), hands, false);
                BuildingKit.Box(tower, "MinuteHand", front + facing * new Vector3(0.38f, 0.22f, 0f), new Vector3(0.95f, 0.06f, 0.03f),
                    facing * Quaternion.Euler(0f, 0f, 30f), hands, false);
            }

            // Open belfry: four corner posts under a flat slab.
            float belfryBase = body + 0.3f;
            for (int i = 0; i < 4; i++)
            {
                float sx = (i % 2 == 0 ? -1f : 1f) * (half - 0.4f);
                float sz = (i < 2 ? -1f : 1f) * (half - 0.4f);
                BuildingKit.Box(tower, "BelfryPost", new Vector3(sx, belfryBase + 1.6f, sz), new Vector3(0.6f, 3.2f, 0.6f), stone, false);
            }
            BuildingKit.Box(tower, "BelfryRoof", new Vector3(0f, belfryBase + 3.35f, 0f), new Vector3(half * 2f, 0.3f, half * 2f), trim, false);

            // Spire: shrinking copper tiers turned 45 degrees, topped with a golden ball.
            float y = belfryBase + 3.5f;
            for (int tier = 0; tier < 5; tier++)
            {
                float size = 3.6f - tier * 0.7f;
                float height = 1.4f;
                BuildingKit.Box(tower, "Spire_" + tier, new Vector3(0f, y + height * 0.5f, 0f), new Vector3(size, height, size),
                    Quaternion.Euler(0f, 45f, 0f), copper, false);
                y += height;
            }
            PropKit.Sphere(tower, "Ball", new Vector3(0f, y + 0.3f, 0f), Vector3.one * 0.6f, gold);
        }

        private static void BuildShops(Transform parent, CityPalette p)
        {
            string[] awnings = { "Awning_Red", "Awning_Green", "Awning_Blue" };
            for (int i = 0; i < ShopCount; i++)
            {
                float cx = ShopsStartX + ShopWidth * (i + 0.5f);
                int floors = i % 3 == 0 ? 3 : 2;
                const float floorHeight = 3.8f;
                Color facade = CityMaterialSpecs.ShopFacades[i % CityMaterialSpecs.ShopFacades.Length];

                GameObject go = new GameObject("ShopShell_" + (i + 1));
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(cx, 0f, NorthFrontLine);
                PublicBuilding shell = go.AddComponent<PublicBuilding>();
                shell.Configure(ShopWidth, 10f, floors, floorHeight, facade, true, 0, 1.6f, i % 2 == 0 ? "Te huur" : "To rent",
                    CityMaterialSpecs.ShopSign, Color.white);
                shell.Materials = p.BuildingSet("Facade", facade, CityMaterialSpecs.ShopSign, true);
                shell.Rebuild();

                // Empty interior: the floor is the ground slab; two glowing ceiling panels are its only light.
                Material light = p.Get("ShellLight");
                BuildingKit.Box(go.transform, "CeilingLight_A", new Vector3(0f, floorHeight - 0.24f, 3f), new Vector3(4f, 0.05f, 0.8f), light, false);
                BuildingKit.Box(go.transform, "CeilingLight_B", new Vector3(0f, floorHeight - 0.24f, 7f), new Vector3(4f, 0.05f, 0.8f), light, false);

                Awning(go.transform, ShopWidth - 1.4f, p.Get(awnings[i % awnings.Length]), p.Get("Awning_Cream"));
            }
        }

        /// <summary>Striped awning sloping out from just under the sign (no collider, head height 2.3 m).</summary>
        private static void Awning(Transform shop, float width, Material a, Material b)
        {
            const int stripes = 6;
            const float depth = 1.4f;
            const float top = 2.78f;
            const float bottom = 2.32f;
            float slope = Mathf.Atan2(top - bottom, depth) * Mathf.Rad2Deg;
            float length = Mathf.Sqrt(depth * depth + (top - bottom) * (top - bottom));
            Quaternion tilt = Quaternion.Euler(-slope, 0f, 0f);
            float stripe = width / stripes;
            for (int s = 0; s < stripes; s++)
            {
                float x = -width * 0.5f + (s + 0.5f) * stripe;
                BuildingKit.Box(shop, "Awning", new Vector3(x, (top + bottom) * 0.5f, -depth * 0.5f), new Vector3(stripe, 0.04f, length),
                    tilt, s % 2 == 0 ? a : b, false);
            }
            BuildingKit.Box(shop, "AwningValance", new Vector3(0f, bottom - 0.1f, -depth), new Vector3(width, 0.22f, 0.03f), a, false);
        }
    }
}
