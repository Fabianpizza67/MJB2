using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The supermarket, the post office, the food bank, the harbour office and the ferry terminal. Their counters are used by the shops and the jobs.</summary>
    public static partial class WorkRooms
    {
        /// <summary>The two tills of the supermarket: the middle of the belt. The cashier stands on the west side.</summary>
        public static readonly Vector3[] Tills = { new Vector3(-5.2f, 0f, -4.4f), new Vector3(-2.0f, 0f, -4.4f) };

        private static void Market(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look wall = new Look(240, 238, 226, RoomSkin.Plaster);
            Look green = new Look(58, 132, 78);
            Hull(k, b, half, back, top, new Look(222, 218, 206, RoomSkin.FloorTiles), wall, 5, 4, 0.8f, 0, RoomKit.White);
            ShopWindows(k, b, top);
            k.Sides = 5;
            Look rack = new Look(228, 228, 222, RoomSkin.Metal);
            // Four double rows of shelves.
            int seed = 100;
            int[] goods = { 1, 1, 2, 1, 1, 2, 0, 1 };
            string[] names = { "Pasta en rijst", "Soep en saus", "Ontbijt", "Schoonmaak" };
            for (int r = 0; r < 4; r++)
            {
                float x = -8.4f + r * 4.1f;
                for (int p = 0; p < 2; p++)
                {
                    float z = -8.6f - p * 3.2f;
                    k.ShelfAt(x, 0f, z, 90f, 3.1f, 0.45f, 1.75f, 4, seed++, rack, goods[r * 2]);
                    k.ShelfAt(x, 0f, z, 270f, 3.1f, 0.45f, 1.75f, 4, seed++, rack, goods[r * 2 + 1]);
                }
                k.Box(x - 0.5f, x + 0.5f, 2.2f, 2.55f, -7.05f, -7.0f, green);
                m.Text(names[r], new Vector3(x, 2.375f, -6.99f), 0f, new Vector2(0.9f, 0.14f), Light);
                Shelf(desks, x - 0.45f, x + 0.45f, -11.9f, -7.0f);
            }
            // Coolers along the back, bread and fruit on the east side.
            for (int i = 0; i < 6; i++)
            {
                k.Cooler(-9.2f + i * 2.9f, 0f, back, 0f, 2.7f, 300 + i);
            }
            Shelf(desks, -10.6f, 6.8f, back, back + 0.7f);
            m.Text("Zuivel en dranken", new Vector3(-2f, 2.6f, back + 0.03f), 0f, new Vector2(4f, 0.35f), new Color32(52, 118, 70, 255));
            for (int i = 0; i < 3; i++)
            {
                k.ShelfAt(half, 0f, -4.2f - i * 2.5f, 270f, 2.4f, 0.55f, i == 0 ? 1.9f : 1.2f, i == 0 ? 4 : 2, 400 + i, RoomKit.Pine, 5);
            }
            Shelf(desks, half - 0.55f, half, -10.4f, -3f);
            m.Text("Brood", new Vector3(half - 0.02f, 2.3f, -4.2f), 270f, new Vector2(1.2f, 0.3f), new Color32(150, 92, 44, 255));
            m.Text("Fruit", new Vector3(half - 0.02f, 2.3f, -7.9f), 270f, new Vector2(1.2f, 0.3f), new Color32(52, 118, 70, 255));
            for (int i = 0; i < 2; i++)
            {
                k.Table(9.2f, 0f, -8.2f - i * 2.6f, 1.8f, 1.2f, 0.75f, RoomKit.Pine);
                k.Crate(8.8f, 0.75f, -8.2f - i * 2.6f, 0.7f, 0.2f, 0.9f);
                k.FruitBowl(8.8f, 0.94f, -8.0f - i * 2.6f);
                k.FruitBowl(8.8f, 0.94f, -8.45f - i * 2.6f);
                k.Crate(9.6f, 0.75f, -8.2f - i * 2.6f, 0.7f, 0.2f, 0.9f);
                k.FruitBowl(9.6f, 0.94f, -8.2f - i * 2.6f);
            }
            // The tills, a gate, baskets and the rack with backpacks.
            for (int i = 0; i < Tills.Length; i++)
            {
                k.Checkout(Tills[i].x, 0f, Tills[i].z, 90f);
                k.Stool(Tills[i].x - 0.75f, 0f, Tills[i].z - 0.45f, 0.6f, RoomKit.Black);
                k.Round(Tills[i].x - 0.3f, 0.9f, Tills[i].z + 0.95f, 0.02f, 0.02f, 1.1f, RoomKit.Chrome, 6);
                k.Glow(Tills[i].x - 0.42f, Tills[i].x - 0.18f, 2.0f, 2.24f, Tills[i].z + 0.9f, Tills[i].z + 1.0f, i == 0 ? new Look(110, 210, 120) : new Look(240, 150, 80));
                m.Text((i + 1).ToString(), new Vector3(Tills[i].x - 0.3f, 2.12f, Tills[i].z + 1.005f), 0f, new Vector2(0.2f, 0.2f), new Color32(30, 40, 36, 255));
                desks.Add(new DeskSpec { kind = DeskKind.MarketTill, min = new Vector3(Tills[i].x - 0.35f, 0f, Tills[i].z - 1f), max = new Vector3(Tills[i].x + 0.35f, 1.2f, Tills[i].z + 1f) });
            }
            k.Rail(1.2f, 0f, -5.6f, -2.8f);
            for (int i = 0; i < 6; i++)
            {
                k.Box(2.2f, 2.65f, 0.02f + i * 0.09f, 0.1f + i * 0.09f, -1.5f, -1.15f, i % 2 == 0 ? green : new Look(206, 70, 50), false, Faces.Bottom);
            }
            k.Block(2.2f, 2.65f, 0f, 0.6f, -1.5f, -1.15f);
            Backpacks(k, desks, 6.6f, -3.6f);
            k.Counter(-half + 0.4f, -half + 3.4f, 0f, -3.4f, -2.8f, 1.05f, green, RoomKit.White);
            m.Text("Service", new Vector3(-half + 1.9f, 0.6f, -2.76f), 0f, new Vector2(1.4f, 0.24f), Light);
            k.Computer(-half + 1.6f, 1.05f, -3.15f, 180f);
            k.Plant(half - 0.5f, 0f, -0.8f, 1.1f);
            k.Speaker(-half + 0.2f, 3.2f, -0.6f);
            k.Speaker(half - 0.2f, 3.2f, -0.6f);
            k.PinBoard(-half, 1.2f, -5.4f, 90f, 1.6f, 1.0f, 8);
            for (int i = 0; i < 3; i++)
            {
                k.Pallet(-half + 0.8f, 0.012f, back + 1.0f + i * 1.2f, 2 + i % 2, 60 + i);
                k.Block(-half + 0.3f, -half + 1.3f, 0f, 0.9f, back + 0.58f + i * 1.2f, back + 1.42f + i * 1.2f);
            }
        }

        private static void Shelf(List<DeskSpec> desks, float x0, float x1, float z0, float z1)
        {
            desks.Add(new DeskSpec { kind = DeskKind.MarketShelf, min = new Vector3(x0, 0f, z0), max = new Vector3(x1, 1.8f, z1) });
        }

        private static void Backpacks(RoomKit k, List<DeskSpec> desks, float x, float z)
        {
            k.Box(x - 1f, x + 1f, 0f, 0.12f, z - 0.4f, z + 0.4f, RoomKit.Black, false, Faces.Bottom);
            k.Box(x - 1f, x + 1f, 0.1f, 1.7f, z - 0.03f, z + 0.03f, RoomKit.Pine);
            Look[] looks = { new Look(70, 104, 140, RoomSkin.Fabric), new Look(178, 78, 56, RoomSkin.Fabric), new Look(92, 122, 84, RoomSkin.Fabric) };
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 6; i++)
                {
                    k.Begin(x - 0.65f + i % 3 * 0.65f, 0.35f + i / 3 * 0.68f, z + s * 0.03f, s > 0 ? 0f : 180f);
                    Look c = looks[i % 3];
                    k.Soft(-0.17f, 0.17f, 0f, 0.44f, 0.01f, 0.2f, 0.06f, c);
                    k.Soft(-0.13f, 0.13f, 0.03f, 0.22f, 0.18f, 0.27f, 0.04f, c.Shade(0.85f));
                    k.Box(-0.03f, 0.03f, 0.44f, 0.5f, 0.05f, 0.07f, RoomKit.Black);
                    k.End();
                }
            }
            k.Block(x - 1f, x + 1f, 0f, 1.7f, z - 0.3f, z + 0.3f);
            k.mesh.Text("Rugzakken", new Vector3(x, 1.82f, z), 0f, new Vector2(1.4f, 0.2f), Ink);
            Shelf(desks, x - 1f, x + 1f, z - 0.35f, z + 0.35f);
        }

        // ---------------------------------------------------------------- post office

        private static void Post(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look orange = new Look(232, 128, 42);
            Hull(k, b, half, back, top, new Look(206, 200, 190, RoomSkin.FloorTiles), new Look(242, 234, 216, RoomSkin.Plaster), 4, 3, 0.75f, 0, RoomKit.White);
            ShopWindows(k, b, top);
            k.Counter(-5.2f, 5.2f, 0f, -6.2f, -5.5f, 1.06f, new Look(186, 134, 88, RoomSkin.WoodGrain), RoomKit.White);
            desks.Add(new DeskSpec { kind = DeskKind.PostDesk, min = new Vector3(-5.2f, 0f, -6.2f), max = new Vector3(5.2f, 1.06f, -5.5f) });
            for (int i = 0; i < 3; i++)
            {
                float x = -3.6f + i * 3.6f;
                k.Register(x, 1.06f, -5.9f, 180f);
                k.Box(x - 1.7f, x - 1.67f, 1.06f, 1.7f, -6.2f, -5.5f, new Look(196, 218, 228));
            }
            k.Carton(1.4f, 1.06f, -5.85f, 0.4f, 0.28f, 0.34f);
            k.Box(-5.2f, 5.2f, top - 0.75f, top - 0.2f, back, back + 0.05f, orange);
            m.Text("Post  -  pakketten en brieven", new Vector3(0f, top - 0.475f, back + 0.06f), 0f, new Vector2(6f, 0.36f), Light);
            for (int i = 0; i < 4; i++)
            {
                k.ShelfAt(-6.3f + i * 4.2f, 0f, back, 0f, 3.6f, 0.6f, 2.1f, 3, 500 + i, RoomKit.Steel, 4);
            }
            for (int i = 0; i < 3; i++)
            {
                k.Pallet(-6.6f + i * 1.3f, 0.012f, back + 3.6f, 2, 70 + i);
                k.Block(-7.1f + i * 1.3f, -6.1f + i * 1.3f, 0f, 0.9f, back + 3.2f, back + 4.0f);
            }
            // Boxes with small doors on the west wall and a table to write at.
            for (int i = 0; i < 40; i++)
            {
                float y = 0.5f + i / 10 * 0.3f;
                float z = -1.6f - i % 10 * 0.32f;
                k.Box(-half, -half + 0.12f, y, y + 0.28f, z - 0.3f, z, i % 7 == 0 ? orange : RoomKit.Steel, false, Faces.Left);
                k.Box(-half + 0.12f, -half + 0.125f, y + 0.12f, y + 0.15f, z - 0.27f, z - 0.24f, RoomKit.Black, false, Faces.Left);
            }
            k.Table(4.6f, 0f, -2.6f, 1.6f, 0.7f, 1.0f, RoomKit.Oak);
            k.Papers(4.2f, 1.0f, -2.6f, 10f);
            k.Papers(4.9f, 1.0f, -2.55f, -12f);
            k.Bench(half, 0f, -3.2f, 270f, 2.2f, RoomKit.Oak);
            k.Plant(half - 0.45f, 0f, -0.8f, 1.2f);
            k.Bin(3.4f, 0f, -2.4f, orange);
            k.Clock(0f, 2.3f, back + 0.004f, 0f);
            k.PinBoard(half, 1.2f, -5.4f, 270f, 1.4f, 0.9f, 31);
        }

        // ---------------------------------------------------------------- food bank

        private static void FoodBank(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look green = new Look(84, 142, 92);
            Hull(k, b, half, back, top, new Look(196, 156, 110, RoomSkin.Planks), new Look(238, 228, 200, RoomSkin.Plaster), 3, 3, 0.75f, 1, green);
            ShopWindows(k, b, top);
            k.Counter(-4.6f, 2.6f, 0f, -7.0f, -6.3f, 0.98f, green, RoomKit.Pine);
            desks.Add(new DeskSpec { kind = DeskKind.FoodBank, min = new Vector3(-4.6f, 0f, -7.0f), max = new Vector3(2.6f, 0.98f, -6.3f) });
            for (int i = 0; i < 4; i++)
            {
                float x = -3.9f + i * 1.7f;
                k.Crate(x, 0.98f, -6.65f, 0.6f, 0.2f, 0.45f);
                if (i % 2 == 0) k.FruitBowl(x, 1.16f, -6.65f);
                else k.Soft(x - 0.2f, x + 0.2f, 1.16f, 1.28f, -6.78f, -6.52f, 0.05f, new Look(204, 148, 84));
            }
            k.Box(-4.6f, 2.6f, top - 0.8f, top - 0.25f, back, back + 0.05f, green);
            m.Text("Voedselbank  -  voor iedereen die het nodig heeft", new Vector3(-1f, top - 0.525f, back + 0.06f), 0f, new Vector2(6.4f, 0.32f), Light);
            for (int i = 0; i < 4; i++)
            {
                k.ShelfAt(-5.4f + i * 3.5f, 0f, back, 0f, 3.2f, 0.5f, 2.0f, 4, 600 + i, RoomKit.Pine, i % 2 == 0 ? 1 : 5);
            }
            for (int t = 0; t < 2; t++)
            {
                float z = -2.4f - t * 2.1f;
                k.Table(5.0f, 0f, z, 2.2f, 0.8f, 0.75f, RoomKit.Pine);
                for (int i = 0; i < 4; i++)
                {
                    k.ChairAt(4.4f + i % 2 * 1.2f, 0f, z + (i < 2 ? -0.65f : 0.65f), i < 2 ? 0f : 180f, green, true, RoomKit.Pine);
                }
                k.Plate(4.6f, 0.75f, z - 0.15f, new Look(200, 120, 60));
                k.Mug(5.4f, 0.75f, z + 0.1f, RoomKit.White);
            }
            for (int i = 0; i < 5; i++)
            {
                k.Carton(-half + 0.4f, 0.012f + i % 2 * 0.36f, -2.0f - i / 2 * 0.6f, 0.5f, 0.36f, 0.5f);
            }
            k.Block(-half, -half + 0.7f, 0f, 0.8f, -3.5f, -1.7f);
            k.PinBoard(-half, 1.3f, -4.8f, 90f, 1.6f, 1.0f, 44);
            k.Kitchen(half, 0f, -8.6f, 270f, 2.4f, new Look(236, 230, 214), RoomKit.Chrome, HomeStyle.Tiles);
            k.Plant(-half + 0.5f, 0f, -0.8f, 1.1f);
        }

        // ---------------------------------------------------------------- harbour office

        private static void HarbourOffice(RoomKit k, IslandBuilding b, List<DeskSpec> desks, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look blue = new Look(46, 104, 130, RoomSkin.WoodGrain);
            Look cloth = new Look(70, 110, 136, RoomSkin.Fabric);
            Hull(k, b, half, back, top, new Look(182, 138, 94, RoomSkin.Planks), new Look(226, 232, 230, RoomSkin.Plaster), 4, 3, 0.75f, 0, RoomKit.White);
            k.Counter(-3.2f, 3.2f, 0f, -5.4f, -4.7f, 1.06f, blue, RoomKit.Oak);
            desks.Add(new DeskSpec { kind = DeskKind.HarbourDesk, min = new Vector3(-3.2f, 0f, -5.4f), max = new Vector3(3.2f, 1.06f, -4.7f) });
            k.Computer(1.4f, 1.06f, -5.05f, 180f);
            k.Papers(-1.2f, 1.06f, -5.0f, 12f);
            k.OfficeChair(1.2f, 0f, -6.2f, 0f, cloth);
            m.Text("Havenkantoor", new Vector3(0f, 0.6f, -4.66f), 0f, new Vector2(2.4f, 0.26f), Light);
            // A big chart of the harbour with the ships.
            k.Box(-3f, 3f, 1.0f, 2.7f, back, back + 0.04f, RoomKit.DarkWood);
            k.Box(-2.92f, 2.92f, 1.08f, 2.62f, back + 0.04f, back + 0.045f, new Look(150, 196, 214));
            k.Box(-2.92f, 0.4f, 1.08f, 1.7f, back + 0.045f, back + 0.05f, new Look(214, 200, 150));
            k.Box(0.4f, 1.5f, 1.08f, 1.45f, back + 0.045f, back + 0.05f, new Look(214, 200, 150));
            k.Box(1.9f, 2.4f, 1.9f, 2.02f, back + 0.045f, back + 0.055f, new Look(204, 70, 50));
            k.Box(-0.4f, 0.0f, 1.85f, 1.94f, back + 0.045f, back + 0.055f, RoomKit.White);
            k.Desk(-6.4f, 0f, back, 0f, 1.7f, RoomKit.Oak);
            k.OfficeChair(-6.4f, 0f, back + 1.1f, 180f, cloth);
            // The wholesale desk: crates for the shops of players.
            k.Counter(4.9f, 8.0f, 0f, back + 1.5f, back + 2.2f, 1.06f, blue, RoomKit.Oak);
            desks.Add(new DeskSpec { kind = DeskKind.Wholesale, min = new Vector3(4.9f, 0f, back + 1.5f), max = new Vector3(8.0f, 1.06f, back + 2.2f) });
            k.Computer(7.3f, 1.06f, back + 1.85f, 180f);
            k.Crate(5.3f, 0f, back + 0.35f, 0.6f, 0.5f, 0.5f);
            k.Crate(5.95f, 0f, back + 0.35f, 0.6f, 0.5f, 0.5f);
            k.Carton(5.4f, 0.5f, back + 0.35f, 0.44f, 0.34f, 0.4f);
            m.Text("Groothandel  -  Wholesale", new Vector3(6.45f, 0.6f, back + 2.24f), 0f, new Vector2(2.7f, 0.22f), Light);
            k.Lockers(half, 0f, -3.2f, 270f, 6, new Look(76, 122, 142, RoomSkin.Metal));
            m.Text("Werkkleding", new Vector3(half - 0.5f, 2.1f, -3.2f), 270f, new Vector2(1.4f, 0.2f), Ink);
            for (int i = 0; i < 5; i++)
            {
                // Hard hats on a rail.
                k.Round(-half + 0.2f, 1.5f, -2.0f - i * 0.4f, 0.13f, 0.06f, 0.12f, i % 2 == 0 ? new Look(240, 180, 40) : new Look(226, 100, 40), 10);
            }
            k.Box(-half, -half + 0.34f, 1.46f, 1.5f, -3.9f, -1.7f, RoomKit.DarkWood);
            k.Sofa(-half + 0.02f, 0f, -2.8f, 90f, 1.7f, cloth, new Look(226, 150, 60, RoomSkin.Fabric));
            k.Plant(-half + 0.5f, 0f, -0.8f, 1.2f);
            k.Bookcase(-half, 0f, -7.4f, 90f, 1.4f, 2.0f, 5, 81, RoomKit.Oak);
            k.Clock(4.4f, 2.4f, back + 0.004f, 0f);
            k.PinBoard(half, 1.2f, -7.2f, 270f, 1.6f, 0.9f, 17);
            OfficeWindows(k, b, half);
        }

        private static void OfficeWindows(RoomKit k, IslandBuilding b, float half)
        {
            int columns = Mathf.Max(2, Mathf.RoundToInt(b.width / 2.6f));
            for (int c = 0; c < columns; c++)
            {
                float x = -b.width * 0.5f + (c + 0.5f) * b.width / columns;
                if (Mathf.Abs(x - b.door) > 1.9f && Mathf.Abs(x) < half - 0.9f)
                {
                    k.Window(x, 0.9f, -In, 1.3f, 1.4f, false, -1f, false, null, true);
                    k.Radiator(x, 0f, -In, 180f, 1.0f);
                }
            }
        }

        // ---------------------------------------------------------------- ferry terminal

        private static void Ferry(RoomKit k, IslandBuilding b, float half, float back, float top)
        {
            CityMesh m = k.mesh;
            Look blue = new Look(40, 108, 146);
            Look seat = new Look(70, 134, 166, RoomSkin.Fabric);
            Hull(k, b, half, back, top, new Look(214, 212, 204, RoomSkin.Stone), new Look(236, 240, 238, RoomSkin.Plaster), 5, 3, 0.8f, 0, RoomKit.White);
            ShopWindows(k, b, top);
            for (int r = 0; r < 3; r++)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    float z = -3.0f - r * 1.8f;
                    for (int i = 0; i < 5; i++)
                    {
                        k.ChairAt(s * (4.0f + i * 0.62f), 0f, z, r % 2 == 0 ? 0f : 180f, seat, true, RoomKit.Chrome);
                    }
                }
            }
            k.Counter(-4f, 4f, 0f, back + 1.8f, back + 2.5f, 1.06f, new Look(80, 132, 158, RoomSkin.WoodGrain), RoomKit.White);
            k.Box(-4.4f, 4.4f, 3.0f, 3.6f, back, back + 0.05f, blue);
            m.Text("Welkom  -  Welcome", new Vector3(0f, 3.3f, back + 0.06f), 0f, new Vector2(5f, 0.4f), Light);
            for (int i = 0; i < 3; i++)
            {
                k.Computer(-2.6f + i * 2.6f, 1.06f, back + 2.1f, 180f);
            }
            // The board with sailings.
            k.Box(half - 0.08f, half, 1.7f, 3.1f, -5.6f, -2.4f, RoomKit.Black);
            m.Text("Vertrek   Departures", new Vector3(half - 0.09f, 2.9f, -4f), 270f, new Vector2(2.6f, 0.2f), new Color32(255, 206, 90, 255));
            string[] lines = { "08:00   Vasteland", "12:00   Vasteland", "16:00   Vasteland", "20:00   Vasteland" };
            for (int i = 0; i < lines.Length; i++)
            {
                m.Text(lines[i], new Vector3(half - 0.09f, 2.6f - i * 0.22f, -4f), 270f, new Vector2(2.4f, 0.16f), new Color32(255, 226, 150, 255));
            }
            // A map of the city, suitcases, plants and a kiosk that is closed.
            k.Box(-half, -half + 0.05f, 1.1f, 2.7f, -5.4f, -2.6f, RoomKit.Oak);
            k.Box(-half + 0.05f, -half + 0.055f, 1.16f, 2.64f, -5.34f, -2.66f, new Look(150, 200, 214));
            k.Box(-half + 0.055f, -half + 0.06f, 1.5f, 2.3f, -5.0f, -3.0f, new Look(196, 212, 150));
            k.Box(-half + 0.06f, -half + 0.063f, 1.86f, 1.9f, -5.0f, -3.0f, new Look(240, 236, 220));
            m.Text("You are here", new Vector3(-half + 0.07f, 1.32f, -3.2f), 90f, new Vector2(1f, 0.14f), Ink);
            for (int i = 0; i < 4; i++)
            {
                Look c = i % 2 == 0 ? new Look(172, 74, 58) : new Look(70, 96, 132);
                k.Soft(6.6f + i * 0.55f, 7.0f + i * 0.55f, 0.03f, 0.62f + 0.1f * (i % 2), -0.95f, -0.7f, 0.05f, c);
                k.Box(6.76f + i * 0.55f, 6.84f + i * 0.55f, 0.6f + 0.1f * (i % 2), 0.9f, -0.86f, -0.84f, RoomKit.Black);
            }
            k.Counter(-half + 0.5f, -half + 3.4f, 0f, back + 1.5f, back + 2.1f, 1.1f, new Look(196, 92, 62), RoomKit.Oak);
            k.CoffeeMachine(-half + 1.4f, 1.1f, back + 1.8f, 180f);
            k.ShelfAt(-half + 1.9f, 1.0f, back, 0f, 2.8f, 0.3f, 1.4f, 3, 90, RoomKit.Oak, 2);
            m.Text("Kiosk", new Vector3(-half + 1.9f, 0.6f, back + 2.14f), 0f, new Vector2(1.0f, 0.24f), Light);
            for (int i = 0; i < 4; i++)
            {
                k.Plant(-half + 0.6f + i * (half * 2f - 1.2f) / 3f, 0f, i == 0 || i == 3 ? -0.8f : back + 0.5f, 1.4f);
            }
            k.Clock(0f, 2.6f, back + 0.004f, 0f);
        }
    }
}
