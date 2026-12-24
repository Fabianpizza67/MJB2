using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// Shops, offices, warehouses and barns from templates. The name of a shop says what it sells. The supermarket, post office, food bank, harbour
    /// office and ferry terminal are in the other files. Any thread.
    /// </summary>
    public static partial class WorkRooms
    {
        private const float In = HomeBuilder.Wall + 0.012f;
        private static readonly Look Ceiling = new Look(246, 243, 234, RoomSkin.Plaster);
        private static readonly Color32 Ink = new Color32(46, 48, 58, 255);
        private static readonly Color32 Light = new Color32(255, 246, 220, 255);

        public static void Build(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            float half = b.width * 0.5f - (b.kind == "shop" ? 0.01f : 0f) - In;
            float back = -b.depth + In;
            float top = TownBuilder.RoomHeight(b);
            System.Random random = new System.Random(b.seed * 3 + 5);
            RoomKit k = new RoomKit(m, b, b.kind == "warehouse" || b.kind == "barn" ? 0.42f : 0.48f);
            if (RentedRooms.Has(b))
            {
                Rented(k, b, random, half, back, top);
                return;
            }
            if (Trade(k, b, desks, half, back, top))
            {
                return;
            }
            switch (b.kind)
            {
                case "market": Market(k, b, desks, half, back, top); break;
                case "post": Post(k, b, desks, half, back, top); break;
                case "foodbank": FoodBank(k, b, desks, half, back, top); break;
                case "harbour": HarbourOffice(k, b, desks, half, back, top); break;
                case "ferry": Ferry(k, b, half, back, top); break;
                case "office": Office(k, b, random, half, back, top); break;
                case "warehouse": Warehouse(k, b, random, half, back, top); break;
                case "barn": Barn(k, b, random, half, back, top); break;
                default: Shop(k, b, random, half, back, top); break;
            }
        }

        /// <summary>Light from lamps in a grid; <see cref="Hang"/> makes the lamps themselves.</summary>
        private static void Lamps(RoomKit k, float half, float back, float top, int across, int deep, float power, bool real = true)
        {
            for (int i = 0; i < across; i++)
            {
                for (int j = 0; j < deep; j++)
                {
                    k.LightFrom(LampAt(half, back, top, across, deep, i, j) + Vector3.down * 0.5f, power, real);
                }
            }
        }

        private static Vector3 LampAt(float half, float back, float top, int across, int deep, int i, int j)
        {
            return new Vector3(Mathf.Lerp(-half, half, (i + 0.5f) / across), top, Mathf.Lerp(-In, back, (j + 0.5f) / deep));
        }

        private static void Hang(RoomKit k, float half, float back, float top, int across, int deep, int kind, Look shade)
        {
            for (int i = 0; i < across; i++)
            {
                for (int j = 0; j < deep; j++)
                {
                    Vector3 p = LampAt(half, back, top, across, deep, i, j);
                    if (kind == 0) k.Panel(p.x, top, p.z, 0.6f, 1.2f);
                    else if (kind == 1) k.Pendant(p.x, top, p.z, 0.6f, shade);
                    else k.Pendant(p.x, top, p.z, 1.1f, shade);
                }
            }
        }

        /// <summary>The empty room: floor, walls, ceiling, the wall with the door and lamps.</summary>
        private static void Hull(RoomKit k, IslandBuilding b, float half, float back, float top, Look floor, Look wall, int across, int deep, float power, int lampKind, Look shade, bool real = true)
        {
            Lamps(k, half, back, top, across, deep, power, real);
            k.Room(-half, half, back, -In, 0f, top, floor, wall, Ceiling, false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceTop(b), wall);
            Hang(k, half, back, top, across, deep, lampKind, shade);
        }

        /// <summary>Shop windows seen from inside, at the places where the outside has them.</summary>
        private static void ShopWindows(RoomKit k, IslandBuilding b, float top)
        {
            float half = b.width * 0.5f;
            int columns = Mathf.Max(2, Mathf.RoundToInt(b.width / 2.9f));
            float open = DoorPlan.EntranceWidth(b) * 0.5f;
            for (int c = 0; c < columns; c++)
            {
                float x = -half + (c + 0.5f) * 2f * half / columns;
                if (Mathf.Abs(x - b.door) > open + 1.35f && Mathf.Abs(x) < half - 1.2f)
                {
                    k.Window(x, 0.55f, -In, 2.0f, Mathf.Min(2.1f, b.floorHeight - 1.3f), false, -1f, false);
                }
            }
        }

        // ---------------------------------------------------------------- shops

        private static void Shop(RoomKit k, IslandBuilding b, System.Random random, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look[] walls =
            {
                new Look(240, 226, 196, RoomSkin.Plaster), new Look(206, 222, 214, RoomSkin.Plaster), new Look(232, 210, 186, RoomSkin.Damask), new Look(190, 122, 92, RoomSkin.Brick),
                new Look(214, 222, 232, RoomSkin.Plaster)
            };
            Look[] floors = { new Look(178, 126, 82, RoomSkin.Planks), new Look(214, 206, 192, RoomSkin.HexTiles), new Look(188, 142, 96, RoomSkin.Herringbone), new Look(206, 200, 188, RoomSkin.Stone) };
            Look wood = new[] { RoomKit.Oak, RoomKit.DarkWood, RoomKit.Pine, new Look(236, 230, 216) }[random.Next(4)];
            Look accent = new[] { new Look(188, 72, 56), new Look(62, 116, 106), new Look(210, 152, 56), new Look(72, 96, 146) }[random.Next(4)];
            Hull(k, b, half, back, top, floors[random.Next(floors.Length)], walls[random.Next(walls.Length)], 2, 3, 0.75f, 1, accent);
            ShopWindows(k, b, top);
            // The counter is at the back, on the side away from the door; behind it a wall to the store room, whose door stays shut.
            float side = b.door > 0.1f ? -1f : b.door < -0.1f ? 1f : random.Next(2) == 0 ? 1f : -1f;
            float cx = side * (half - 1.9f);
            k.Counter(cx - 1.5f, cx + 1.5f, 0f, back + 1.5f, back + 2.1f, 1.02f, wood, RoomKit.White);
            k.Register(cx - side * 0.9f, 1.02f, back + 1.8f, 180f);
            k.Box(cx - 1.7f, cx + 1.7f, top - 0.62f, top - 0.2f, back, back + 0.05f, accent);
            m.Text(b.name, new Vector3(cx, top - 0.41f, back + 0.06f), 0f, new Vector2(2.8f, 0.3f), Light);
            k.Plant(-side * (half - 0.4f), 0f, -0.7f, 1.0f);
            float free = -side;
            ShopDecor(k, b, half, back, top, side, wood, accent);
            // Panelling and pictures on the wall of the counter, a mat at the door.
            k.PictureAt(side * (half - 0.004f), 1.8f, back + 3.4f, side > 0f ? 270f : 90f, 0.9f, 0.7f, accent, new Look(226, 214, 186));
            k.PictureAt(side * (half - 0.004f), 1.8f, back + 4.6f, side > 0f ? 270f : 90f, 0.7f, 0.9f, new Look(120, 150, 128), new Look(232, 222, 200));
            k.Rug(b.door, 0f, -1.0f, 1.5f, 0.9f, new Look(70, 64, 60), new Look(96, 88, 80));
            k.Plant(side * (half - 0.4f), 0f, back + 2.6f, 0.9f);
            switch (b.name)
            {
                case "Bakkerij":
                    k.CakeCase(cx + side * 0.3f, 1.02f, back + 1.82f, 180f, 1.5f);
                    k.ShelfAt(cx, 1.0f, back, 0f, 3f, 0.34f, 1.3f, 3, b.seed, wood, 5);
                    k.ShelfAt(free * half, 0f, back * 0.55f, free > 0f ? 270f : 90f, 3.2f, 0.45f, 1.7f, 4, b.seed + 1, wood, 5);
                    Island(k, 0f, back * 0.42f, 2.2f, wood, 5, b.seed);
                    break;
                case "Bloemen":
                    Flowers(k, random, half, back, free, wood);
                    break;
                case "Boekhandel":
                    k.ShelfAt(cx, 1.0f, back, 0f, 3f, 0.3f, 1.4f, 4, b.seed, wood, 3);
                    Along(k, half, back, free, wood, 3, b.seed);
                    k.Armchair(-0.6f * free, 0f, -1.9f, 160f, new Look(150, 78, 60, RoomSkin.Fabric), accent);
                    k.Rug(0f, 0f, -2.8f, 2f, 1.6f, accent, new Look(210, 184, 130));
                    k.Books(cx + 0.2f, 1.02f, back + 1.8f, 10f, 5, 3);
                    break;
                case "Fietsen":
                    for (int i = 0; i < 4; i++)
                    {
                        Bike(k, free * (half - 1.2f), -1.6f - i * 1.5f, free > 0f ? 250f : 110f, i % 2 == 0 ? accent : new Look(60, 64, 72));
                    }
                    k.ShelfAt(cx, 1.0f, back, 0f, 3f, 0.3f, 1.3f, 3, b.seed, RoomKit.Steel, 4);
                    k.ShelfAt(side * half, 0f, back * 0.45f, side > 0f ? 270f : 90f, 3f, 0.4f, 1.9f, 4, b.seed + 2, RoomKit.Steel, 4);
                    break;
                case "Kleding":
                case "Schoenen":
                    Clothes(k, random, half, back, free, side, wood, b.name == "Schoenen");
                    break;
                case "Muziek":
                    Along(k, half, back, free, wood, 3, b.seed);
                    for (int i = 0; i < 3; i++)
                    {
                        Guitar(k, side * (half - 0.02f), 1.0f, -2.2f - i * 0.8f, side > 0f ? 270f : 90f, i == 1 ? accent : new Look(190, 120, 62, RoomSkin.WoodGrain));
                    }
                    k.Speaker(cx + 1.2f, 1.22f, back + 1.8f);
                    Island(k, 0f, back * 0.42f, 2.2f, wood, 3, b.seed);
                    break;
                default:
                    int goods = b.name == "Kaaswinkel" || b.name == "Thee en Koffie" ? 1 : b.name == "Drogist" ? 2 : 0;
                    k.ShelfAt(cx, 1.0f, back, 0f, 3f, 0.3f, 1.4f, 4, b.seed, wood, goods);
                    Along(k, half, back, free, wood, goods, b.seed);
                    Island(k, 0f, back * 0.42f, 2.4f, wood, goods == 1 ? 5 : goods, b.seed + 9);
                    if (b.name == "Kaaswinkel")
                    {
                        for (int i = 0; i < 6; i++)
                        {
                            k.Round(cx - 0.4f + i % 3 * 0.42f, 1.02f + i / 3 * 0.13f, back + 1.8f, 0.19f, 0.19f, 0.12f, new Look(236, 190, 84), 14);
                        }
                    }
                    break;
            }
        }

        /// <summary>Wall shelves along the free side of a shop.</summary>
        private static void Along(RoomKit k, float half, float back, float side, Look wood, int goods, int seed)
        {
            float length = -back - 3.2f;
            int pieces = Mathf.Max(1, Mathf.RoundToInt(length / 2.2f));
            for (int i = 0; i < pieces; i++)
            {
                k.ShelfAt(side * half, 0f, -2.1f - (i + 0.5f) * length / pieces, side > 0f ? 270f : 90f, length / pieces - 0.06f, 0.42f, 2.05f, 5, seed + i * 13, wood, goods);
            }
        }

        /// <summary>A low double shelf in the middle.</summary>
        private static void Island(RoomKit k, float x, float z, float width, Look wood, int goods, int seed)
        {
            k.ShelfAt(x, 0f, z, 0f, width, 0.42f, 1.25f, 3, seed + 3, wood, goods);
            k.ShelfAt(x, 0f, z, 180f, width, 0.42f, 1.25f, 3, seed + 4, wood, goods);
        }

        private static void Flowers(RoomKit k, System.Random random, float half, float back, float free, Look wood)
        {
            Look[] petals = { new Look(226, 84, 76), new Look(244, 196, 76), new Look(236, 150, 176), new Look(250, 246, 236), new Look(150, 104, 180), new Look(240, 134, 58) };
            for (int row = 0; row < 3; row++)
            {
                float z = -2.2f - row * 1.9f;
                float x = free * (half - 1.0f);
                k.Table(x, 0f, z, 1.5f, 0.8f, 0.55f + 0.12f * (row % 2), wood);
                for (int i = 0; i < 6; i++)
                {
                    float px = x - 0.55f + i % 3 * 0.55f;
                    float pz = z - 0.2f + i / 3 * 0.4f;
                    float y = 0.55f + 0.12f * (row % 2);
                    k.Round(px, y, pz, 0.09f, 0.12f, 0.2f, RoomKit.Steel, 10, false);
                    Look petal = petals[random.Next(petals.Length)];
                    for (int f = 0; f < 7; f++)
                    {
                        float a = f * 0.9f;
                        float r = f == 0 ? 0f : 0.09f;
                        k.Round(px + Mathf.Cos(a) * r, y + 0.2f, pz + Mathf.Sin(a) * r, 0.02f, 0.045f, 0.12f + 0.02f * (f % 3), new Look(86, 136, 72), 5, false);
                        k.Round(px + Mathf.Cos(a) * r, y + 0.32f + 0.02f * (f % 3), pz + Mathf.Sin(a) * r, 0.03f, 0.045f, 0.035f, petal, 6);
                    }
                }
            }
            for (int i = 0; i < 4; i++)
            {
                k.Plant(-free * (half - 0.5f), 0f, -2.4f - i * 1.05f, 0.8f + 0.2f * (i % 3));
            }
            k.Vase(free * -0.8f, 1.02f, back + 1.8f, RoomKit.White, petals[0]);
        }

        private static void Clothes(RoomKit k, System.Random random, float half, float back, float free, float side, Look wood, bool shoes)
        {
            Look[] cloth = { new Look(178, 74, 60, RoomSkin.Fabric), new Look(70, 98, 136, RoomSkin.Fabric), new Look(222, 206, 170, RoomSkin.Fabric), new Look(92, 124, 98, RoomSkin.Fabric), new Look(60, 60, 70, RoomSkin.Fabric), new Look(216, 164, 80, RoomSkin.Fabric) };
            if (shoes)
            {
                for (int l = 0; l < 4; l++)
                {
                    float y = 0.35f + l * 0.42f;
                    k.Box(Mathf.Min(free * half, free * (half - 0.32f)), Mathf.Max(free * half, free * (half - 0.32f)), y - 0.03f, y, back + 2.6f, -1.6f, wood);
                    for (float z = -1.9f; z > back + 2.8f; z -= 0.42f)
                    {
                        k.Begin(free * (half - 0.17f), y - 0.012f, z, 0f);
                        k.Shoes(0f, 0f, 0f, free > 0f ? 270f : 90f, new Look(cloth[random.Next(cloth.Length)].colour, RoomSkin.None));
                        k.End();
                    }
                }
                k.Bench(0f, 0f, back * 0.45f, 0f, 1.8f, wood);
                k.Mirror(side * (half - 0.004f), 0.25f, back * 0.4f, side > 0f ? 270f : 90f, 0.7f, 1.6f);
                k.Rug(0f, 0f, back * 0.45f + 0.3f, 2.4f, 2f, cloth[1], cloth[2]);
                return;
            }
            // Racks with hanging clothes, a table with folded ones and a mirror.
            for (int r = 0; r < 3; r++)
            {
                float z = -2.4f - r * 1.9f;
                float x = free * (half - 1.1f);
                k.Begin(x, 0f, z, 0f);
                k.Round(-0.85f, 0f, 0f, 0.02f, 0.02f, 1.5f, RoomKit.Chrome, 6);
                k.Round(0.85f, 0f, 0f, 0.02f, 0.02f, 1.5f, RoomKit.Chrome, 6);
                k.Box(-0.87f, 0.87f, 1.48f, 1.51f, -0.015f, 0.015f, RoomKit.Chrome);
                k.Shadow(-0.75f, 0.75f, -0.15f, 0.15f, 0.2f, 0.3f);
                for (int i = 0; i < 11; i++)
                {
                    float a = -0.75f + i * 0.15f;
                    k.Soft(a - 0.035f, a + 0.035f, 0.62f + 0.05f * random.Next(3), 1.42f, -0.22f, 0.22f, 0.03f, cloth[random.Next(cloth.Length)]);
                }
                k.Block(-0.87f, 0.87f, 0f, 1.5f, -0.2f, 0.2f);
                k.End();
            }
            k.Table(-free * 0.6f, 0f, back * 0.42f, 1.5f, 0.9f, 0.78f, wood);
            for (int i = 0; i < 6; i++)
            {
                float x = -free * 0.6f - 0.48f + i % 3 * 0.48f;
                float z = back * 0.42f - 0.2f + i / 3 * 0.4f;
                for (int l = 0; l < 3; l++)
                {
                    k.Soft(x - 0.17f, x + 0.17f, 0.78f + l * 0.05f, 0.828f + l * 0.05f, z - 0.14f, z + 0.14f, 0.02f, cloth[(i + l) % cloth.Length]);
                }
            }
            k.Mirror(side * (half - 0.004f), 0.25f, back * 0.4f, side > 0f ? 270f : 90f, 0.7f, 1.6f);
        }

        private static void Guitar(RoomKit k, float x, float y, float z, float turn, Look look)
        {
            k.Begin(x, y, z, turn);
            k.Soft(-0.19f, 0.19f, 0f, 0.26f, 0.02f, 0.11f, 0.08f, look);
            k.Soft(-0.14f, 0.14f, 0.2f, 0.44f, 0.02f, 0.11f, 0.08f, look);
            k.Box(-0.05f, 0.05f, 0.2f, 0.24f, 0.11f, 0.112f, RoomKit.Black, false, Faces.Back);
            k.Box(-0.025f, 0.025f, 0.3f, 0.92f, 0.08f, 0.115f, RoomKit.DarkWood);
            k.Box(-0.04f, 0.04f, 0.92f, 1.06f, 0.07f, 0.1f, RoomKit.DarkWood);
            k.End();
        }

        private static void Bike(RoomKit k, float x, float z, float turn, Look look)
        {
            k.Begin(x, 0f, z, turn);
            k.Shadow(-0.04f, 0.04f, -0.7f, 0.7f, 0.14f, 0.28f);
            for (int w = -1; w <= 1; w += 2)
            {
                k.Use(RoomKit.Black);
                for (int i = 0; i < 14; i++)
                {
                    float a = i * Mathf.PI / 7f;
                    float c = a + Mathf.PI / 7f;
                    Vector3 hub = new Vector3(0f, 0.34f, w * 0.54f);
                    Vector3 p = hub + new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * 0.34f;
                    Vector3 q = hub + new Vector3(0f, Mathf.Sin(c), Mathf.Cos(c)) * 0.34f;
                    Vector3 pi = hub + (p - hub) * 0.88f;
                    Vector3 qi = hub + (q - hub) * 0.88f;
                    k.mesh.Face(pi, qi, q, p, Vector3.right, new Color32(44, 44, 48, 0));
                    k.mesh.Face(pi, qi, q, p, Vector3.left, new Color32(44, 44, 48, 0));
                }
            }
            Tube(k, new Vector3(0f, 0.34f, -0.54f), new Vector3(0f, 0.36f, -0.08f), look);
            Tube(k, new Vector3(0f, 0.34f, -0.54f), new Vector3(0f, 0.82f, -0.2f), look);
            Tube(k, new Vector3(0f, 0.36f, -0.08f), new Vector3(0f, 0.86f, -0.22f), look);
            Tube(k, new Vector3(0f, 0.36f, -0.08f), new Vector3(0f, 0.8f, 0.36f), look);
            Tube(k, new Vector3(0f, 0.78f, -0.2f), new Vector3(0f, 0.84f, 0.36f), look);
            Tube(k, new Vector3(0f, 0.34f, 0.54f), new Vector3(0f, 1.0f, 0.32f), look);
            k.Soft(-0.07f, 0.07f, 0.88f, 0.95f, -0.36f, -0.1f, 0.03f, RoomKit.DarkWood);
            k.Box(-0.29f, 0.29f, 1.0f, 1.03f, 0.26f, 0.29f, RoomKit.Chrome);
            k.Block(-0.1f, 0.1f, 0f, 1f, -0.85f, 0.85f);
            k.End();
        }

        private static void Tube(RoomKit k, Vector3 a, Vector3 b, Look look)
        {
            k.Use(look);
            Vector3 along = (b - a).normalized;
            Vector3 up = Vector3.Cross(along, Vector3.right).normalized * 0.017f;
            Vector3 wide = Vector3.right * 0.017f;
            k.mesh.Face(a - up + wide, b - up + wide, b + up + wide, a + up + wide, Vector3.right, look.colour);
            k.mesh.Face(a - up - wide, b - up - wide, b + up - wide, a + up - wide, Vector3.left, look.colour);
            k.mesh.Face(a + up - wide, b + up - wide, b + up + wide, a + up + wide, up, look.colour);
        }

        // ---------------------------------------------------------------- offices

        private static void Office(RoomKit k, IslandBuilding b, System.Random random, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look carpet = new[] { new Look(120, 134, 142, RoomSkin.Carpet), new Look(144, 126, 108, RoomSkin.Carpet), new Look(104, 128, 116, RoomSkin.Carpet) }[random.Next(3)];
            Look wall = new[] { new Look(238, 234, 222, RoomSkin.Plaster), new Look(218, 226, 226, RoomSkin.Plaster), new Look(234, 222, 202, RoomSkin.Plaster) }[random.Next(3)];
            Look cloth = new[] { new Look(74, 104, 136, RoomSkin.Fabric), new Look(168, 88, 62, RoomSkin.Fabric), new Look(84, 116, 100, RoomSkin.Fabric) }[random.Next(3)];
            Look wood = random.Next(2) == 0 ? RoomKit.Oak : new Look(232, 228, 218);
            Hull(k, b, half, back, top, carpet, wall, 3, 3, 0.75f, 0, RoomKit.White);
            // The reception with a waiting corner, a meeting room on the right and desks at the back.
            k.Counter(-1.6f, 1.6f, 0f, -4.6f, -3.9f, 1.08f, RoomKit.Oak, RoomKit.White);
            k.Computer(0.6f, 1.08f, -4.25f, 180f);
            k.OfficeChair(0.3f, 0f, -5.3f, 0f, cloth);
            k.Vase(-1.1f, 1.08f, -4.2f, RoomKit.White, new Look(230, 110, 70));
            m.Text(b.name, new Vector3(0f, 0.6f, -3.86f), 0f, new Vector2(2.4f, 0.26f), Light);
            float glass = half - 4.6f;
            k.WallAlongZ(-6.2f, -In, 0f, top, glass, 0.1f, wall, 1.0f, 2.1f, -5.2f);
            k.WallAlongX(glass, half, 0f, top, -6.2f, 0.1f, wall, 1f, 2.1f);
            float mid = (glass + half) * 0.5f;
            k.Table(mid, 0f, -3.0f, 2.6f, 1.1f, 0.75f, wood);
            for (int i = 0; i < 6; i++)
            {
                k.OfficeChair(mid - 0.85f + i % 3 * 0.85f, 0f, i < 3 ? -2.05f : -3.95f, i < 3 ? 180f : 0f, cloth);
                k.Papers(mid - 0.85f + i % 3 * 0.85f, 0.75f, i < 3 ? -2.7f : -3.3f, i * 11f);
            }
            k.Box(half - 0.05f, half, 1.0f, 2.1f, -3.9f, -2.1f, RoomKit.Black);
            k.Glow(half - 0.055f, half - 0.05f, 1.04f, 2.06f, -3.86f, -2.14f, new Look(150, 186, 206));
            k.Sofa(-half + 0.02f, 0f, -2.3f, 90f, 1.7f, cloth, new Look(222, 176, 88, RoomSkin.Fabric));
            k.CoffeeTable(-half + 1.6f, 0f, -2.3f, 0.6f, 1.0f, wood);
            k.Plant(-half + 0.45f, 0f, -0.8f, 1.3f);
            k.Plant(glass - 0.4f, 0f, -0.8f, 1.2f);
            k.PictureAt(-half + 0.004f, 1.7f, -2.3f, 90f, 1.3f, 0.8f, new Look(90, 130, 110), new Look(200, 212, 216));
            int across = b.width > 15f ? 4 : 3;
            for (int i = 0; i < across; i++)
            {
                float x = Mathf.Lerp(-half + 1.5f, half - 1.5f, (float)i / (across - 1));
                k.Desk(x, 0f, back, 0f, 1.6f, wood);
                k.OfficeChair(x, 0f, back + 1.1f, 170f + random.Next(20), cloth);
                k.PinBoard(x, 1.15f, back, 0f, 1.3f, 0.7f, b.seed + i);
                if (i % 2 == 0)
                {
                    k.Desk(x, 0f, back + 3.9f, 180f, 1.6f, wood);
                    k.OfficeChair(x, 0f, back + 2.8f, 8f, cloth);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                k.Filing(-half, 0f, -5.4f - i * 0.5f, 90f, RoomKit.Steel);
            }
            k.Clock(0f, 2.4f, back + 0.004f, 0f);
            k.Coats(glass - 0.05f, 0f, -2.6f, 270f, 3, b.seed);
            int columns = Mathf.Max(2, Mathf.RoundToInt(b.width / 2.6f));
            for (int c = 0; c < columns; c++)
            {
                float x = -b.width * 0.5f + (c + 0.5f) * b.width / columns;
                if (Mathf.Abs(x) > 1.9f && Mathf.Abs(x) < half - 1f && Mathf.Abs(x - glass) > 1f)
                {
                    k.Window(x, 0.9f, -In, 1.6f, 1.6f, false, -1f, false, null, true);
                }
            }
        }

        // ---------------------------------------------------------------- warehouses and barns

        private static void Warehouse(RoomKit k, IslandBuilding b, System.Random random, float half, float back, float top)
        {
            k.Skirting = false;
            Look shade = new Look(82, 104, 120, RoomSkin.Metal);
            Hull(k, b, half, back, top, new Look(176, 174, 166, RoomSkin.Concrete), new Look(196, 204, 206, RoomSkin.Metal), 3, 3, 1.05f, 2, shade);
            // Yellow lines on the floor and steel columns along the walls.
            Look yellow = new Look(228, 184, 52);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * 2.2f - 0.05f, s * 2.2f + 0.05f, 0.012f, 0.018f, back + 1.5f, -1.5f, yellow, false, Faces.Bottom);
                for (float z = -2f; z > back; z -= 4f)
                {
                    k.Box(s * half - (s > 0 ? 0.18f : 0f), s * half + (s > 0 ? 0f : 0.18f), 0f, top, z - 0.1f, z + 0.1f, new Look(196, 92, 52, RoomSkin.Metal), false, Faces.Bottom | Faces.Top);
                }
            }
            for (float z = -4f; z > back; z -= 4f)
            {
                k.Box(-half, half, top - 0.35f, top - 0.05f, z - 0.08f, z + 0.08f, new Look(196, 92, 52, RoomSkin.Metal), false, Faces.Left | Faces.Right);
            }
            int levels = top > 5.3f ? 3 : 2;
            float deep = -back;
            // Racks on the side that is away from the bays where the cargo workers put their crates (see WorkSpots).
            for (int r = 0; r < 2; r++)
            {
                k.PalletRack(half - 0.25f - r * 3.6f, 0f, -deep * 0.5f, 270f, deep - 6f, levels, b.seed + r * 7);
            }
            for (int i = 0; i < 6; i++)
            {
                float x = -half + 1.2f + i % 2 * 1.4f;
                float z = back + 1.2f + i / 2 * 1.3f;
                k.Pallet(x, 0.012f, z, 1 + random.Next(3), random.Next());
                k.Block(x - 0.5f, x + 0.5f, 0f, 1f, z - 0.42f, z + 0.42f);
            }
            for (int i = 0; i < 3; i++)
            {
                // Empty marked bays.
                float z = -4.2f - i * 2.6f;
                if (z < back + 5.4f)
                {
                    break;
                }
                k.Box(-half + 0.4f, -half + 3.4f, 0.012f, 0.018f, z - 0.03f, z + 0.03f, yellow, false, Faces.Bottom);
                k.Box(-half + 0.4f, -half + 3.4f, 0.012f, 0.018f, z - 2.2f, z - 2.14f, yellow, false, Faces.Bottom);
                k.mesh.Text((i + 1).ToString(), new Vector3(-half + 0.02f, 2.1f, z - 1.1f), 90f, new Vector2(0.5f, 0.5f), new Color32(236, 190, 60, 255));
            }
            Forklift(k, -0.9f, back + 3.4f, 25f);
            k.Desk(-half + 1.2f, 0f, -1.4f, 180f, 1.4f, RoomKit.Steel);
            k.Bin(-half + 2.3f, 0f, -1.1f, RoomKit.Black);
            k.PinBoard(-half, 1.3f, -2.6f, 90f, 1.3f, 0.8f, b.seed);
        }

        private static void Forklift(RoomKit k, float x, float z, float turn)
        {
            k.Begin(x, 0f, z, turn);
            Look yellow = new Look(232, 172, 40, RoomSkin.Metal);
            k.Shadow(-0.5f, 0.5f, -1.0f, 0.7f, 0.25f);
            for (int s = 0; s < 4; s++)
            {
                float wx = s % 2 == 0 ? -0.52f : 0.36f;
                float wz = s < 2 ? -0.7f : 0.45f;
                k.Soft(wx, wx + 0.16f, 0f, 0.44f, wz - 0.22f, wz + 0.22f, 0.12f, RoomKit.Black);
            }
            k.Soft(-0.46f, 0.46f, 0.2f, 0.75f, -1.15f, 0.65f, 0.06f, yellow);
            k.Soft(-0.44f, 0.44f, 0.7f, 1.05f, -1.15f, -0.5f, 0.08f, yellow);
            k.Soft(-0.24f, 0.24f, 0.75f, 0.85f, -0.45f, 0.05f, 0.04f, RoomKit.Black);
            k.Soft(-0.24f, 0.24f, 0.8f, 1.3f, -0.52f, -0.42f, 0.04f, RoomKit.Black);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * 0.42f - 0.03f, s * 0.42f + 0.03f, 0.75f, 2.05f, 0.5f, 0.56f, RoomKit.Black);
                k.Box(s * 0.42f - 0.03f, s * 0.42f + 0.03f, 1.0f, 2.05f, -0.7f, -0.64f, RoomKit.Black);
                k.Box(s * 0.26f - 0.04f, s * 0.26f + 0.04f, 0.1f, 2.2f, 0.7f, 0.78f, RoomKit.Steel);
                k.Box(s * 0.26f - 0.05f, s * 0.26f + 0.05f, 0.08f, 0.12f, 0.78f, 1.75f, RoomKit.Steel);
            }
            k.Box(-0.46f, 0.46f, 2.05f, 2.1f, -0.72f, 0.58f, yellow);
            k.Block(-0.5f, 0.5f, 0f, 2.1f, -1.15f, 0.8f);
            k.End();
        }

        private static void Barn(RoomKit k, IslandBuilding b, System.Random random, float half, float back, float top)
        {
            k.Skirting = false;
            Look planks = new Look(150, 108, 72, RoomSkin.WoodGrain);
            Hull(k, b, half, back, top, new Look(168, 148, 116, RoomSkin.Concrete), planks, 2, 3, 0.9f, 2, RoomKit.Black);
            for (float z = -3f; z > back; z -= 3.4f)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    k.Box(s * 3.2f - 0.12f, s * 3.2f + 0.12f, 0f, top, z - 0.12f, z + 0.12f, RoomKit.DarkWood, true, Faces.Bottom | Faces.Top);
                }
                k.Box(-half, half, top - 0.3f, top, z - 0.1f, z + 0.1f, RoomKit.DarkWood, false, Faces.Top | Faces.Left | Faces.Right);
            }
            Look straw = new Look(222, 188, 104, RoomSkin.Carpet);
            // Bales in steps on the left, stalls with straw on the right.
            for (int i = 0; i < 16; i++)
            {
                int row = i / 4;
                int level = i % 4 == 3 ? 1 : 0;
                float x = -half + 0.7f + (i % 4 == 3 ? 0.5f : i % 4 * 1.05f);
                float z = -3.2f - row * 1.0f;
                Bale(k, x, level * 0.5f, z, straw.Shade(0.94f + 0.04f * (i % 4)));
            }
            for (int i = 0; i < 3; i++)
            {
                float z0 = -3.2f - i * 3.4f;
                k.Box(3.4f, half, 0f, 1.3f, z0 - 0.06f, z0 + 0.06f, planks.Shade(0.8f), true, Faces.Bottom);
                k.FloorOn(3.4f, half, z0 - 3.3f, z0 - 0.1f, straw);
                k.Box(half - 0.7f, half - 0.1f, 0.3f, 0.75f, z0 - 2.6f, z0 - 0.7f, RoomKit.Steel, true, Faces.Bottom);
                k.Soft(half - 0.66f, half - 0.14f, 0.6f, 0.86f, z0 - 2.55f, z0 - 0.75f, 0.12f, straw);
                k.FloorAgain();
            }
            for (int i = 0; i < 5; i++)
            {
                Bale(k, -half + 0.7f + i * 1.05f, 0f, back + 0.55f, straw);
                if (i < 4) Bale(k, -half + 1.2f + i * 1.05f, 0.5f, back + 0.55f, straw.Shade(1.05f));
            }
            // Tools on the wall and milk cans.
            for (int i = 0; i < 4; i++)
            {
                k.Round(half - 0.6f - i * 0.45f, 0.012f, -1.0f, 0.16f, 0.17f, 0.45f, RoomKit.Steel, 12, false);
                k.Round(half - 0.6f - i * 0.45f, 0.46f, -1.0f, 0.17f, 0.1f, 0.12f, RoomKit.Steel, 12);
                k.Box(-half + 0.04f, -half + 0.08f, 0.5f, 1.9f, -1.0f - i * 0.4f, -0.96f - i * 0.4f, RoomKit.Pine);
                k.Box(-half + 0.03f, -half + 0.1f, 0.4f, 0.6f, -1.1f - i * 0.4f, -0.86f - i * 0.4f, RoomKit.Steel);
            }
            k.Block(half - 2.2f, half - 0.4f, 0f, 0.6f, -1.2f, -0.8f);
            k.ShelfAt(half, 0f, back + 1.4f, 270f, 2.0f, 0.45f, 1.8f, 3, b.seed, RoomKit.DarkWood, 4);
        }

        private static void Bale(RoomKit k, float x, float y, float z, Look straw)
        {
            k.Soft(x - 0.5f, x + 0.5f, y, y + 0.49f, z - 0.45f, z + 0.45f, 0.05f, straw);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(x + s * 0.22f - 0.012f, x + s * 0.22f + 0.012f, y, y + 0.495f, z - 0.455f, z + 0.455f, new Look(170, 90, 60), false, Faces.Bottom);
            }
            k.Block(x - 0.5f, x + 0.5f, y, y + 0.5f, z - 0.45f, z + 0.45f);
        }
    }
}
