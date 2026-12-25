using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The rooms of a detached house: a hall, a living room, a kitchen with a table, a bedroom, a bathroom and the garage.</summary>
    public sealed partial class HomeRooms
    {
        private const float VillaHall = 0.55f;
        private const float VillaMiddle = -5f;
        private const float VillaBed = -2.2f;
        private const float VillaBath = 0.95f;

        /// <summary>The door from the hall to the garage.</summary>
        private const float VillaSideDoor = -3.4f;

        public static void VillaDoors(IslandBuilding b, List<DoorSpec> list)
        {
            list.Add(new DoorSpec
            {
                kind = DoorKind.Entrance, building = b, part = -1, local = new Vector3(VillaBuilder.GarageDoor, 0f, -0.15f), width = VillaBuilder.GarageDoorWidth,
                height = VillaBuilder.GarageDoorHeight, twoLeaves = true, flat = HomeBook.NumberOf(b, 0)
            });
        }

        public static void Villa(CityMesh m, IslandBuilding b, List<DeskSpec> desks)
        {
            int number = HomeBook.NumberOf(b, 0);
            HomeLook look = HomeLooks.Of(number);
            System.Random random = new System.Random(b.seed * 13 + 5);
            RoomKit k = new RoomKit(m, b, 0.46f);
            HomeStyle style = new HomeStyle(random, look);
            float h = b.width * 0.5f - In;
            float back = -b.depth + In;
            float top = TownBuilder.RoomHeight(b);
            float inner = VillaBuilder.GarageWall - 0.07f;
            k.LightFrom(new Vector3(-3.2f, top - 0.5f, -2.6f), 0.8f);
            k.LightFrom(new Vector3(1.8f, top - 0.4f, -2.4f), 0.55f);
            k.LightFrom(new Vector3(-4.6f, top - 0.6f, back + 2.1f), 0.8f);
            k.LightFrom(new Vector3(-0.6f, top - 0.5f, back + 2.1f), 0.65f);
            k.LightFrom(new Vector3(5f, top - 0.3f, -4.8f), 0.6f);
            Garage(k, m, inner + 0.14f, h, back, top);
            k.Room(-h, inner, back, -In, 0f, top, style.floor, style.wall, HomeStyle.Ceiling, false, right: false, front: false);
            k.FrontInside(-h, inner, 0f, top, -In, b.door, DoorPlan.EntranceWidth(b), DoorPlan.EntranceHeight, style.wall);
            k.WallAlongZ(back, -In, 0f, top, VillaBuilder.GarageWall, 0.14f, style.wall, 0.95f, HoleHigh, VillaSideDoor);
            new HomeRooms(k, style, random, 1f, 0f, top, look.lived, number, desks).Detached(h, inner, b.door, back);
        }

        private static void Garage(RoomKit k, CityMesh m, float x0, float x1, float back, float top)
        {
            Look concrete = new Look(150, 148, 142, RoomSkin.Stone);
            Look walls = new Look(214, 210, 200, RoomSkin.Plaster);
            k.Skirting = false;
            k.Room(x0, x1, back, -In, 0f, top, concrete, walls, HomeStyle.Ceiling, false, left: false, front: false);
            k.FrontInside(x0, x1, 0f, top, -In, VillaBuilder.GarageDoor, VillaBuilder.GarageDoorWidth, VillaBuilder.GarageDoorHeight, walls);
            k.CeilingLamp((x0 + x1) * 0.5f, top, -4.8f, 0.24f);
            // A narrow rack with paint and tools at the back wall.
            k.ShelfAt((x0 + x1) * 0.5f, 0f, back, 0f, 2.2f, 0.35f, 1.7f, 4, 77, RoomKit.Pine, 6);
            k.Skirting = true;
        }

        private void Detached(float h, float inner, float door, float back)
        {
            const float t = 0.05f;
            WallZ(VillaMiddle, -In, VillaHall, 0.95f, -2.1f);
            WallX(-h, inner, VillaMiddle, 0.95f, -4.6f, -0.75f, 2.0f);
            WallZ(back, VillaMiddle, VillaBed, 1f);
            WallZ(back, VillaMiddle, VillaBath, 1f);
            PaperZ(VillaMiddle + t, -In, -h, 1f);
            // The hall.
            Look tiles = random.Next(2) == 0 ? new Look(190, 184, 172, RoomSkin.FloorTiles) : new Look(150, 132, 118, RoomSkin.FloorTiles);
            Ground(VillaHall + t, inner, VillaMiddle + t, -1.2f, tiles);
            if (!bare) k.Coats(X(inner), 0f, -1.7f, Turn(270f), 4, random.Next(99));
            if (!bare) k.Shoes(X(inner - 0.24f), 0f, -1.6f, Turn(265f), RoomKit.Black);
            if (!bare) k.Mirror(X(VillaHall + t), 0.9f, -3.9f, Turn(90f), 0.5f, 1.0f);
            Lamp(door, -2.6f, 0);
            k.FloorAgain();
            // The living room, at the street.
            Sitting(-h + 0.02f, -2.6f, 90f, VillaHall + h - 0.07f, 2.1f);
            if (!bare) k.Bookcase(X(-2.5f), 0f, VillaMiddle + t, 0f, 1.4f, 2.0f, 5, random.Next(999), style.wood);
            if (!bare) k.Plant(X(-h + 0.45f), 0f, -0.8f, 1.2f);
            if (!bare) k.Plant(X(-h + 0.45f), 0f, VillaMiddle + 0.5f, 1.0f);
            k.Window(X(-4.6f), 0.6f, -In, 2.2f, 1.7f, false, -1f, true, style.cloth);
            k.Window(X(-1.2f), 0.6f, -In, 1.5f, 1.7f, false, -1f, true, style.cloth);
            k.Radiator(X(-4.6f), 0f, -In, 180f, 1.6f);
            Lamp(-3.1f, -2.6f, 0);
            // The kitchen, with a table at the window on the garden.
            float room = VillaBed - t;
            k.Kitchen(X(room), 0f, back + 2.3f, Turn(270f), 2.4f, style.kitchen, style.top, HomeStyle.Tiles);
            Use(DeskKind.HomeKitchen, room - 0.66f, room, 1f, back + 1.1f, back + 3.5f);
            if (!bare) k.Fridge(X(room), 0f, back + 0.7f, Turn(270f), RoomKit.White);
            Dining(-5.0f, back + 1.7f, false);
            k.Window(X(-4.6f), 0.6f, back, 2.2f, 1.7f, false, 1f, false, style.cloth, true);
            // The bedroom and the bathroom.
            Sleeping((VillaBed + VillaBath) * 0.5f, back + 0.02f, 0f, 1.5f, true);
            if (!bare) k.Wardrobe(X(VillaBath - t), 0f, VillaMiddle - 1.2f, Turn(270f), 1.4f, style.wood);
            k.Window(X(-0.7f), 0.95f, back, 1.3f, 1.25f, false, 1f, true, style.cloth);
            Lamp((VillaBed + VillaBath) * 0.5f, back + 2.2f, 0);
            Bathroom(VillaBath + t, inner, back, VillaMiddle - t);
        }
    }
}
