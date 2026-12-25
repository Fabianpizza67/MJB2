using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The ground floor of an apartment block: a hall with a lift and letter boxes, and an apartment on both sides.</summary>
    public sealed partial class HomeRooms
    {
        public static void UnitDoors(IslandBuilding b, List<DoorSpec> list)
        {
            list.Add(Front(b, -1, 90f));
            list.Add(Front(b, 1, 270f));
        }

        private static DoorSpec Front(IslandBuilding b, int s, float turn)
        {
            DoorSpec door = InteriorPlans.Inner(b, new Vector3(s * UnitHall, 0f, UnitDoorZ), turn, 0.92f, DoorKind.Flat);
            door.flat = HomeBook.NumberOf(b, s);
            return door;
        }

        public static void Units(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            System.Random random = new System.Random(b.seed * 5 + 1);
            RoomKit k = new RoomKit(m, b, 0.46f);
            float h = b.width * 0.5f - In;
            float back = -b.depth + In;
            float top = TownBuilder.RoomHeight(b);
            k.LightFrom(new Vector3(0f, top - 0.3f, -3f), 0.75f);
            k.LightFrom(new Vector3(0f, top - 0.3f, -8.5f), 0.65f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.LightFrom(new Vector3(s * 4.6f, top - 0.6f, -3.2f), 0.75f);
                k.LightFrom(new Vector3(s * 8.6f, top - 0.6f, -3.2f), 0.75f);
                k.LightFrom(new Vector3(s * 8.4f, top - 0.6f, back + 2.4f), 0.75f);
                k.LightFrom(new Vector3(s * 3.8f, top - 0.6f, back + 2.2f), 0.65f);
            }
            Look walls = new Look(232, 226, 210, RoomSkin.Plaster);
            Look stone = new Look(196, 190, 178, RoomSkin.Stone);
            k.Room(-h, h, back, -In, 0f, top, stone, walls, HomeStyle.Ceiling, false, front: false);
            k.FrontInside(-h, h, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, walls);
            k.WallAlongZ(back, -In, 0f, top, -UnitHall, 0.14f, walls, 0.92f, 2.1f, UnitDoorZ);
            k.WallAlongZ(back, -In, 0f, top, UnitHall, 0.14f, walls, 0.92f, 2.1f, UnitDoorZ);
            Lobby(k, m, b, random, top, back);
            for (int s = -1; s <= 1; s += 2)
            {
                int number = HomeBook.NumberOf(b, s);
                HomeLook look = HomeLooks.Of(number);
                System.Random own = new System.Random(b.seed * 11 + s);
                new HomeRooms(k, new HomeStyle(own, look), own, s, s * (UnitHall + 0.07f), top, look.lived, number, desks).Unit(h - UnitHall - 0.07f, back);
            }
        }

        private static void Lobby(RoomKit k, CityMesh m, IslandBuilding b, System.Random random, float top, float back)
        {
            HomeRooms lobby = new HomeRooms(k, new HomeStyle(random), random, 1f, 0f, top);
            const float w = UnitHall - 0.07f;
            k.Box(-w, w, 0.013f, 0.021f, -7f, -1.4f, new Look(112, 94, 84, RoomSkin.Carpet), false, Faces.Bottom);
            // The lift and the door to the stairs, both shut.
            k.Begin(-0.9f, 0f, back, 0f);
            k.Box(-0.6f, 0.6f, 0f, 2.25f, 0f, 0.05f, RoomKit.Steel, false, Faces.Back | Faces.Bottom);
            k.Box(-0.5f, -0.005f, 0f, 2.12f, 0.05f, 0.06f, RoomKit.Chrome, false, Faces.Back | Faces.Bottom);
            k.Box(0.005f, 0.5f, 0f, 2.12f, 0.05f, 0.06f, RoomKit.Chrome, false, Faces.Back | Faces.Bottom);
            k.Glow(-0.12f, 0.12f, 2.16f, 2.22f, 0.05f, 0.056f, new Look(255, 150, 70));
            k.Box(0.7f, 0.8f, 1.0f, 1.2f, 0f, 0.02f, RoomKit.Steel, false, Faces.Back);
            k.Glow(0.735f, 0.765f, 1.08f, 1.11f, 0.02f, 0.025f, new Look(255, 220, 140));
            k.End();
            lobby.ShutDoor(1.05f, back, 0f, new Look(96, 118, 128));
            m.Text("Lift", new Vector3(-0.9f, 2.36f, back + 0.02f), 0f, new Vector2(0.4f, 0.14f), new Color32(50, 54, 60, 255));
            m.Text("Stairs", new Vector3(1.05f, 2.3f, back + 0.02f), 0f, new Vector2(0.6f, 0.14f), new Color32(50, 54, 60, 255));
            for (int i = 0; i < 16; i++)
            {
                float by = 0.8f + i / 4 * 0.26f;
                float bz = -1.3f - i % 4 * 0.38f;
                k.Box(w - 0.12f, w, by, by + 0.24f, bz - 0.36f, bz, RoomKit.Steel, false, Faces.Right);
                k.Box(w - 0.125f, w - 0.12f, by + 0.16f, by + 0.18f, bz - 0.3f, bz - 0.06f, RoomKit.Black, false, Faces.Right);
            }
            k.PinBoard(-w, 1.2f, -2.2f, 90f, 1.1f, 0.8f, random.Next(99));
            k.Plant(-w + 0.4f, 0f, -0.8f, 1.2f);
            k.Bench(-w, 0f, -6.4f, 90f, 1.4f, RoomKit.Oak);
            k.PictureAt(w, 1.65f, -7f, 270f, 1.3f, 0.8f, new Look(96, 138, 96), new Look(180, 208, 222));
            k.CeilingLamp(0f, top, -3f, 0.28f);
            k.CeilingLamp(0f, top, -8.5f, 0.28f);
            m.Text(b.name, new Vector3(-w + 0.02f, 2.25f, -2.2f), 90f, new Vector2(1.6f, 0.2f), new Color32(70, 60, 50, 255));
            m.Text("A", new Vector3(-w + 0.02f, 1.6f, UnitDoorZ - 0.75f), 90f, new Vector2(0.2f, 0.2f), new Color32(70, 60, 50, 255));
            m.Text("B", new Vector3(w - 0.02f, 1.6f, UnitDoorZ + 0.75f), 270f, new Vector2(0.2f, 0.2f), new Color32(70, 60, 50, 255));
        }

        /// <summary>One apartment of about 9 by 12 m: a big living room with a kitchen, a bedroom, a study and a bathroom. u 0 is the wall of the hall.</summary>
        private void Unit(float w, float back)
        {
            float wall = back + 4.9f;
            Ground(0f, w, back, -In, style.floor);
            float bath = 2.3f;
            float bed = w - 3.7f;
            WallX(0f, w, wall, 0.9f, 1.2f, bath + 0.8f, bed + 0.8f);
            WallZ(back, wall, bath, 1f);
            WallZ(back, wall, bed, 1f);
            PaperZ(wall, -In, w, -1f);
            // The bathroom is next to the hall. The living room: sofas at the outer wall, the table at the street, the kitchen along the back wall.
            Sitting(w - 0.03f, -2.6f, 270f, 4.4f, 2.1f);
            if (!bare) k.Armchair(X(w - 2.3f), 0f, -0.75f, 180f, style.pillow, style.sofa);
            Dining(1.9f, -1.9f, false);
            if (!bare) k.Bookcase(X(0.02f), 0f, -2.4f, Turn(90f), 1.4f, 2.0f, 5, random.Next(999), style.wood);
            if (!bare) k.Coats(X(0.01f), 0f, -5.4f, Turn(90f), 3, random.Next(99));
            if (!bare) k.Shoes(X(0.3f), 0f, -5.3f, Turn(80f), RoomKit.Black);
            k.Kitchen(X(bath + 2.5f), 0f, wall + 0.05f, 0f, 2.4f, style.kitchen, style.top, HomeStyle.Tiles);
            Use(DeskKind.HomeKitchen, bath + 1.3f, bath + 3.7f, 1f, wall + 0.05f, wall + 0.71f);
            if (!bare) k.Fridge(X(bath + 4.05f), 0f, wall + 0.05f, 0f, RoomKit.White);
            if (!bare) k.Plant(X(w - 0.45f), 0f, wall + 0.5f, 1.3f);
            if (!bare) k.Plant(X(w - 0.45f), 0f, -0.75f, 1.0f);
            for (int i = 0; i < 3; i++)
            {
                k.Window(X(1.9f + i * 2.7f), 0.9f, -In, 1.4f, 1.35f, false, -1f, true, style.cloth);
                k.Radiator(X(1.9f + i * 2.7f), 0f, -In, 180f, 1.1f);
            }
            // A study in the middle, the bedroom outside.
            if (!bare) k.Shoes(X(0.3f), 0f, -5.65f, Turn(95f), style.pillow);
            float study = (bath + bed) * 0.5f;
            if (!bare) k.Desk(X(study), 0f, back, 0f, 1.4f, style.wood);
            if (!bare) k.OfficeChair(X(study), 0f, back + 1.05f, 180f, style.cloth);
            if (!bare) k.Bookcase(X(bed - 0.05f), 0f, back + 1.6f, Turn(270f), 1.2f, 2.0f, 5, random.Next(999), style.wood);
            if (!bare) k.Rug(X(study), 0f, back + 2.6f, 1.7f, 1.5f, style.rug, style.pillow);
            if (!bare) k.Dresser(X(bath + 0.05f), 0f, back + 2.9f, Turn(90f), 1.0f, 0.9f, 3, style.wood);
            Lamp(study, back + 2.2f, 0);
            if (!bare) Art(bath + 0.054f, 1.6f, back + 1.6f, 90f);
            Sleeping(w - 0.02f, back + 1.7f, 270f, 1.5f, true);
            if (!bare) k.Wardrobe(X(bed + 0.05f), 0f, back + 1.2f, Turn(90f), 1.6f, style.wood);
            if (!bare) k.Rug(X(w - 1.9f), 0f, back + 3.4f, 1.8f, 1.1f, style.rug, style.pillow);
            k.Window(X(w - 1.8f), 0.95f, back, 1.4f, 1.25f, false, 1f, true, style.cloth);
            Lamp(w - 1.8f, back + 2.4f, 0);
            Lamp(w - 2.4f, -3.2f, 0);
            Lamp(bath + 2.4f, wall + 1.4f, 0);
            Bathroom(0f, bath - 0.05f, back, wall - 0.05f);
        }
    }
}
