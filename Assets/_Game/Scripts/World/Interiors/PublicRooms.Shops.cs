using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The cafe and the locksmith.</summary>
    public static partial class PublicRooms
    {
        public static void Cafe(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.40f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            const float top = 3.1f;
            Look wall = new Look(226, 188, 134, RoomSkin.Plaster);
            Look paper = new Look(214, 176, 120, RoomSkin.Damask);
            Look panel = new Look(124, 80, 52, RoomSkin.WoodGrain);
            Look shade = new Look(196, 76, 48);
            Look wallTiles = new Look(232, 236, 232, RoomSkin.Tiles);
            k.Trim = new Look(108, 70, 48, RoomSkin.WoodGrain);
            Vector2[] tables =
            {
                new Vector2(-5.6f, -2.0f), new Vector2(-3.0f, -2.0f), new Vector2(3.0f, -2.0f), new Vector2(5.6f, -2.0f), new Vector2(-5.6f, -4.7f), new Vector2(-3.0f, -4.7f),
                new Vector2(-2.3f, -7.1f)
            };
            for (int i = 0; i < tables.Length; i++)
            {
                k.LightFrom(new Vector3(tables[i].x, 1.9f, tables[i].y), 0.62f);
            }
            k.LightFrom(new Vector3(2.4f, 2.3f, -5.4f), 0.7f);
            k.LightFrom(new Vector3(5.4f, 2.3f, -5.4f), 0.7f);
            k.LightFrom(new Vector3(3.6f, 2.6f, -9.8f), 0.9f);
            k.LightFrom(new Vector3(-5.2f, 2.6f, -10.2f), 0.7f);
            k.Room(-half, half, back, -In, 0f, top, new Look(176, 124, 80, RoomSkin.Herringbone), wall, new Look(222, 198, 160, RoomSkin.Plaster), false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, wall);
            m.Solid(new Vector3(-half, top, back), new Vector3(half, top + 0.2f, -In));
            // Beams under the ceiling, wallpaper on the side walls and wood on their lower half.
            for (int i = 0; i < 3; i++)
            {
                k.Box(-half, half, top - 0.16f, top, -2.1f - i * 1.9f, -1.94f - i * 1.9f, panel, false, Faces.Top | Faces.Left | Faces.Right);
            }
            k.Box(-half, -half + 0.012f, 1.1f, top, CafeToiletZ, -In, paper, false, Faces.Left | Faces.Bottom | Faces.Top);
            k.Box(half - 0.012f, half, 1.1f, top, -7.6f, -In, paper, false, Faces.Right | Faces.Bottom | Faces.Top);
            k.LowerZ(CafeToiletZ, -In, 0f, 1.05f, -half, 1f, panel);
            k.LowerZ(-7.6f, -In, 0f, 1.05f, half, -1f, panel);
            for (int i = 0; i < tables.Length; i++)
            {
                Look seat = i % 2 == 0 ? new Look(142, 58, 42, RoomSkin.Leather) : new Look(58, 92, 76, RoomSkin.Leather);
                Vector2 t = tables[i];
                k.RoundTable(t.x, 0f, t.y, 0.48f, RoomKit.Oak);
                k.Chair(t.x - 0.8f, 0f, t.y, 1, 0, seat);
                k.Chair(t.x + 0.8f, 0f, t.y, -1, 0, seat);
                k.Pendant(t.x, top, t.y, 0.95f, shade);
                if (i % 3 == 0) k.Vase(t.x, 0.75f, t.y, new Look(232, 226, 210), new Look(236, 170, 60));
                else k.Round(t.x, 0.75f, t.y, 0.03f, 0.035f, 0.07f, new Look(255, 214, 140), 8, true, true);
                if (i % 2 == 1)
                {
                    k.Mug(t.x - 0.26f, 0.75f, t.y + 0.1f, RoomKit.White);
                    k.Plate(t.x + 0.24f, 0.75f, t.y - 0.08f, new Look(206, 150, 84));
                }
                else
                {
                    k.Box(t.x - 0.32f, t.x - 0.18f, 0.75f, 0.752f, t.y - 0.1f, t.y + 0.1f, new Look(236, 226, 196));
                }
            }
            // The bar with stools, and the kitchen behind it.
            k.Counter(1.0f, 6.6f, 0f, -5.7f, -5.0f, 1.12f, panel, RoomKit.Oak);
            desks.Add(new DeskSpec { kind = DeskKind.CafeCounter, min = new Vector3(1.0f, 0f, -5.7f), max = new Vector3(6.6f, 1.12f, -5.0f) });
            for (int i = 0; i < 5; i++)
            {
                k.Stool(1.6f + i * 1.1f, 0f, -4.45f, 0.8f, new Look(178, 64, 48, RoomSkin.Fabric));
            }
            k.Round(3.8f, 0.2f, -4.85f, 0.02f, 0.02f, 0.01f, RoomKit.Brass, 6);
            k.Box(1.1f, 6.5f, 0.16f, 0.19f, -4.86f, -4.83f, RoomKit.Brass);
            k.Pendant(2.4f, top, -5.3f, 0.6f, shade);
            k.Pendant(5.4f, top, -5.3f, 0.6f, shade);
            k.CoffeeMachine(5.6f, 1.12f, -5.4f, 180f);
            k.CakeCase(2.6f, 1.12f, -5.32f, 180f, 1.3f);
            k.Register(4.2f, 1.12f, -5.4f, 180f);
            k.WallAlongX(-0.6f, half, 0f, top, -7.6f, 0.14f, wall, 1.1f, 2.1f, 0.4f);
            k.ShelfAt(4.6f, 1.15f, -7.52f, 0f, 3.4f, 0.28f, 1.3f, 3, 77, panel, 2);
            k.MenuBoard(1.95f, 1.15f, -7.52f, 0f, 1.6f, 1.25f, "Vandaag", new[] { "Koffie", "Appeltaart", "Broodjes", "Soep", "Fris en water" });
            k.WallAlongZ(back, -7.6f, 0f, top, -0.6f, 0.14f, wall, 1f, 2.1f);
            // Kitchen: tiles, stoves, sink and a long steel table.
            k.Box(-0.52f, half, 0.0f, 2.0f, back, back + 0.014f, wallTiles, false, Faces.Back | Faces.Bottom);
            k.Box(-0.52f, half, 0.013f, 0.02f, back, -7.67f, new Look(176, 178, 172, RoomSkin.FloorTiles), false, Faces.Sides | Faces.Bottom);
            k.Kitchen(4.2f, 0f, back, 0f, 5.2f, RoomKit.Steel, RoomKit.Chrome, wallTiles);
            k.Table(3.6f, 0f, -9.55f, 2.6f, 0.8f, 0.9f, RoomKit.Steel);
            k.Plate(3.0f, 0.9f, -9.5f, new Look(214, 170, 96));
            k.Plate(3.4f, 0.9f, -9.6f, new Look(190, 70, 50));
            k.FruitBowl(4.4f, 0.9f, -9.5f);
            k.Fridge(-0.05f, 0f, back, 0f, RoomKit.Steel, false);
            k.ShelfAt(half - 0.01f, 0f, -9.0f, 270f, 1.5f, 0.35f, 1.9f, 4, 41, RoomKit.Steel, 1);
            k.Panel(3.6f, top, -9.8f, 0.5f, 1.8f);
            // The toilets: two doors, a wall between.
            k.WallAlongX(-half, -3.4f, 0f, top, CafeToiletZ, 0.12f, wall, 0.86f, 2.1f, -6.05f, -4.35f);
            k.WallAlongZ(back, CafeToiletZ, 0f, top, -3.4f, 0.12f, wall, 1f, 2.1f);
            k.WallAlongZ(back, CafeToiletZ - 0.06f, 0f, top, -5.2f, 0.1f, RoomKit.White, 1f, 2.1f);
            k.Box(-half, -3.46f, 0f, 1.5f, back, back + 0.014f, wallTiles, false, Faces.Back | Faces.Bottom);
            k.Box(-half, -3.46f, 0.013f, 0.02f, back, CafeToiletZ - 0.06f, new Look(120, 140, 150, RoomSkin.Tiles), false, Faces.Sides | Faces.Bottom);
            k.Toilet(-6.05f, 0f, back, 0f);
            k.Toilet(-4.35f, 0f, back, 0f);
            k.Basin(-half + 0.02f, 0f, back + 1.6f, 90f);
            k.Basin(-3.48f, 0f, back + 1.6f, 270f);
            k.Panel(-5.2f, top, -10.2f, 1.6f, 0.3f);
            m.Text("Toilets", new Vector3(-5.2f, 2.42f, CafeToiletZ + 0.08f), 0f, new Vector2(1.3f, 0.2f), Gold);
            m.Text("Cafe De Linde", new Vector3(4.2f, 2.8f, -7.5f), 0f, new Vector2(3f, 0.26f), Gold);
            k.PictureAt(-half + 0.014f, 1.9f, -3.3f, 90f, 1.1f, 0.75f, new Look(90, 130, 80), new Look(180, 210, 224));
            k.PictureAt(-half + 0.014f, 1.9f, -6.6f, 90f, 0.6f, 0.8f, new Look(110, 60, 50), new Look(210, 180, 130));
            k.PictureAt(half - 0.014f, 1.9f, -3.4f, 270f, 1.1f, 0.75f, new Look(196, 140, 70), new Look(236, 206, 160));
            k.Clock(-1.6f, 2.3f, CafeToiletZ + 0.5f, 0f);
            k.Bookcase(-2.4f, 0f, CafeToiletZ + 0.1f, 0f, 1.2f, 1.2f, 3, 91, panel);
            k.Coats(-half + 0.02f, 0f, -8.0f, 90f, 3, 4);
            k.Plant(-half + 0.5f, 0f, -0.75f, 1.2f);
            k.Plant(half - 0.5f, 0f, -0.75f, 1.2f);
            k.Speaker(-half + 0.2f, 2.6f, -0.6f);
            k.Speaker(half - 0.2f, 2.6f, -0.6f);
            CafeDecor(k, half, top, panel);
            int columns = Mathf.RoundToInt(b.width / 2.6f);
            for (int c = 0; c < columns; c++)
            {
                float x = -b.width * 0.5f + (c + 0.5f) * b.width / columns;
                if (Mathf.Abs(x - b.door) > 2.1f)
                {
                    k.Window(x, 0.55f, -In, 1.9f, 2.0f, false, -1f, false);
                }
            }
        }

        public static void KeyShop(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            RoomKit k = new RoomKit(m, b, 0.44f);
            float half = b.width * 0.5f - In;
            float back = -b.depth + In;
            const float top = 2.9f;
            Look wall = new Look(220, 208, 172, RoomSkin.Plaster);
            Look orange = new Look(220, 148, 44);
            k.LightFrom(new Vector3(-1.8f, 2.2f, -3f), 0.85f);
            k.LightFrom(new Vector3(1.8f, 2.2f, -3f), 0.85f);
            k.LightFrom(new Vector3(0f, 2.2f, -6.6f), 0.85f);
            k.Room(-half, half, back, -In, 0f, top, new Look(156, 146, 128, RoomSkin.FloorTiles), wall, Ceiling, false, front: false);
            k.FrontInside(-half, half, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, wall);
            m.Solid(new Vector3(-half, top, back), new Vector3(half, top + 0.2f, -In));
            k.Box(-half, -half + 0.014f, 0f, top, back, -In, new Look(178, 96, 70, RoomSkin.Brick), false, Faces.Left | Faces.Bottom | Faces.Top);
            k.Pendant(-1.8f, top, -3f, 0.5f, orange);
            k.Pendant(1.8f, top, -3f, 0.5f, orange);
            k.Pendant(0f, top, -6.6f, 0.5f, orange);
            k.Counter(-2.6f, half, 0f, -5.6f, -4.9f, 1.05f, RoomKit.DarkWood, RoomKit.Oak);
            desks.Add(new DeskSpec { kind = DeskKind.KeyCounter, min = new Vector3(-2.6f, 0f, -5.6f), max = new Vector3(half, 1.05f, -4.9f) });
            k.Register(-1.9f, 1.05f, -5.3f, 180f);
            m.Text("Key copies while you wait", new Vector3(0.7f, 0.6f, -4.86f), 0f, new Vector2(2.6f, 0.24f), Gold);
            // The key wall: rows of small brass keys on a green board.
            k.Box(-2.25f, 2.85f, 1.15f, 2.55f, back, back + 0.03f, RoomKit.DarkWood);
            k.Box(-2.2f, 2.8f, 1.2f, 2.5f, back, back + 0.04f, new Look(52, 94, 76, RoomSkin.Fabric));
            for (int row = 0; row < 4; row++)
            {
                for (int i = 0; i < 18; i++)
                {
                    float x = -2.05f + i * 0.275f;
                    float y = 1.33f + row * 0.29f;
                    Look key = (i + row) % 4 == 0 ? RoomKit.Chrome : RoomKit.Brass;
                    k.Box(x - 0.012f, x + 0.012f, y, y + 0.12f, back + 0.04f, back + 0.055f, key, false, Faces.Back);
                    k.Box(x - 0.035f, x + 0.035f, y + 0.1f, y + 0.165f, back + 0.04f, back + 0.055f, key.Shade(1.1f), false, Faces.Back);
                    k.Box(x + 0.012f, x + 0.03f, y + 0.015f, y + 0.035f, back + 0.04f, back + 0.055f, key, false, Faces.Back);
                }
            }
            k.Shelf(-2.2f, 2.8f, 0f, back, 0.35f, 1.1f, 2, 1f, 31, RoomKit.DarkWood);
            // The key machine and tool shelves for the shop.
            KeyMachine(k, 3.25f, 1.05f, -5.27f);
            k.Mug(1.6f, 1.05f, -5.2f, new Look(70, 116, 150));
            k.Papers(0.6f, 1.05f, -5.2f, 10f);
            for (int i = 0; i < 2; i++)
            {
                float x0 = 0.2f + i * 1.9f;
                k.Shelf(x0, x0 + 1.6f, 0f, -2.6f, 0.4f, 1.6f, 4, 1f, 50 + i, RoomKit.Steel);
                k.Shelf(x0, x0 + 1.6f, 0f, -2.64f, 0.4f, 1.6f, 4, -1f, 60 + i, RoomKit.Steel);
            }
            k.PinBoard(-half + 0.016f, 1.2f, -3.4f, 90f, 1.4f, 0.9f, 5);
            k.Clock(-half + 0.016f, 2.4f, -3.4f, 90f);
            k.Chair(-half + 0.4f, 0f, -2.2f, 1, 0, new Look(70, 110, 140, RoomSkin.Fabric));
            k.Chair(-half + 0.4f, 0f, -2.85f, 1, 0, new Look(70, 110, 140, RoomSkin.Fabric));
            k.Bin(-half + 0.3f, 0f, -1.4f, RoomKit.Black);
            k.Window(2.2f, 0.55f, -In, 1.9f, 1.9f, false, -1f, false);
            k.Plant(-half + 0.4f, 0f, -4.4f, 0.9f);
            k.Coffers(-half, half, back, -In, top, 3, 3, new Look(128, 88, 60, RoomSkin.WoodGrain), 0.14f);
            k.HangingSign(0.8f, top, -4.2f, 0f, 1.9f, "Sleutels en sloten", new Look(52, 94, 76), 0.3f);
            k.WallSign(half, 1.75f, -1.7f, 270f, 1.4f, 0.4f, "Hang- en sluitwerk", new Look(178, 96, 46), RoomKit.DarkWood);
            k.Poster(half, 1.2f, -4.1f, 270f, 0.55f, 0.8f, "Veilig wonen", RoomKit.White, new Look(60, 100, 140), 4);
            k.Extinguisher(half, -3.2f, 270f);
            k.Basket(-0.8f, 1.05f, -5.2f, 0.42f, 0.3f, RoomKit.Brass, 2);
        }

        private static void KeyMachine(RoomKit k, float x, float y, float z)
        {
            k.Begin(x, y, z, 0f);
            Look blue = new Look(66, 104, 150, RoomSkin.Metal);
            k.Soft(-0.35f, 0.35f, 0f, 0.14f, -0.22f, 0.22f, 0.03f, blue);
            k.Soft(-0.33f, -0.05f, 0.14f, 0.38f, -0.18f, 0.12f, 0.04f, blue);
            k.Box(-0.03f, 0.3f, 0.14f, 0.2f, -0.05f, 0.05f, RoomKit.Steel);
            k.Round(0.06f, 0.2f, 0f, 0.05f, 0.05f, 0.05f, RoomKit.Chrome, 10);
            k.Round(0.2f, 0.2f, 0f, 0.03f, 0.03f, 0.07f, RoomKit.Black, 8);
            k.Box(-0.26f, -0.18f, 0.2f, 0.26f, 0.12f, 0.13f, new Look(210, 60, 46));
            k.End();
        }
    }
}
