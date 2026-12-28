using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// The rooms that are only seen as a picture behind the windows of houses you cannot enter: living rooms, bedrooms, kitchens, studies, and a few
    /// shops and offices, all from the furniture of the real rooms. Open at the front. Only the editor makes them (LookAssets.Rooms).
    /// </summary>
    public static class MadeUpRooms
    {
        public const float Wide = 4f;
        public const float High = 2.7f;
        public const float Deep = 4.4f;
        public const int Homes = 12;
        public const int Work = 4;

        public static CityMesh Make(int number)
        {
            IslandBuilding at = new IslandBuilding { kind = "made-up", width = Wide, depth = Deep, floors = 1, floorHeight = High };
            CityMesh m = new CityMesh();
            System.Random random = new System.Random(4711 + number * 97);
            HomeStyle s = new HomeStyle(random);
            RoomKit k = new RoomKit(m, at, 0.62f);
            const float h = Wide * 0.5f;
            k.LightFrom(new Vector3(0f, High - 0.6f, -2.2f), 1.15f);
            k.LightFrom(new Vector3(0f, High - 0.9f, -0.4f), 0.5f);
            bool papered = number % 3 == 1;
            k.Room(-h, h, -Deep, 0f, 0f, High, s.floor, papered ? s.paper : s.wall, HomeStyle.Ceiling, false, front: false);
            switch (number)
            {
                case 0: Living(k, s, 1f, random); break;
                case 1: Living(k, s, -1f, random); break;
                case 2: Reading(k, s, 1f, random); break;
                case 3: Sleeping(k, s, 1f, 1.5f, random); break;
                case 4: Dining(k, s, random); break;
                case 5: Kitchen(k, s, 1f); break;
                case 6: Study(k, s, 1f, random); break;
                case 7: Living(k, s, 1f, random); break;
                case 8: Sleeping(k, s, -1f, 1.2f, random); break;
                case 9: Reading(k, s, -1f, random); break;
                case 10: Dining(k, s, random); break;
                case 11: Kitchen(k, s, -1f); break;
                case 12: Shop(k, 3); break;
                case 13: Shop(k, 8); break;
                case 14: Office(k); break;
                default: Shop(k, 15); break;
            }
            return m;
        }

        private static void Living(RoomKit k, HomeStyle s, float side, System.Random random)
        {
            k.Rug(0f, 0f, -2.3f, 2.4f, 1.7f, s.rug, s.pillow);
            k.Sofa(side * 1.95f, 0f, -2.4f, side > 0f ? 270f : 90f, 2.0f, s.sofa, s.pillow);
            k.CoffeeTable(side * 0.4f, 0f, -2.4f, 0.55f, 1.0f, s.wood);
            k.Mug(side * 0.4f, 0.42f, -2.3f, s.kitchen);
            k.Bookcase(-side * 0.9f, 0f, -Deep, 0f, 1.5f, 2.1f, 5, random.Next(999), s.wood);
            k.PictureAt(side * 0.95f, 1.35f, -Deep + 0.01f, 0f, 1.1f, 0.75f, new Look(96, 140, 92), new Look(220, 196, 150));
            k.Plant(-side * 1.6f, 0f, -0.9f, 1.2f);
            k.FloorLamp(side * 1.65f, 0f, -3.8f, s.shade);
            k.Pendant(0f, High, -2.3f, 0.6f, s.shade);
        }

        private static void Reading(RoomKit k, HomeStyle s, float side, System.Random random)
        {
            k.Rug(side * 0.3f, 0f, -2.6f, 2.0f, 2.0f, s.rug, s.cloth);
            k.Armchair(side * 1.1f, 0f, -3.3f, side > 0f ? 320f : 40f, s.sofa, s.pillow);
            k.Armchair(-side * 0.9f, 0f, -3.5f, side > 0f ? 30f : 330f, s.cloth, s.pillow);
            k.RoundTable(side * 0.1f, 0f, -2.6f, 0.35f, s.wood);
            k.Vase(side * 0.1f, 0.74f, -2.6f, RoomKit.White, s.pillow);
            k.Dresser(-side * 2.0f, 0f, -2.0f, side > 0f ? 90f : 270f, 1.4f, 0.8f, 3, s.wood);
            k.TableLamp(-side * 1.75f, 0.8f, -1.7f, s.pillow, s.shade);
            k.PictureAt(0f, 1.3f, -Deep + 0.01f, 0f, 0.7f, 0.9f, new Look(80, 116, 140), new Look(208, 190, 150));
            k.PictureAt(side * 1.1f, 1.45f, -Deep + 0.01f, 0f, 0.5f, 0.5f, new Look(150, 86, 74), new Look(220, 200, 170));
            k.HangingPlant(side * 1.4f, High, -1.0f, 0.7f, random.Next(99));
            k.CeilingLamp(0f, High, -2.3f, 0.24f);
        }

        private static void Sleeping(RoomKit k, HomeStyle s, float side, float width, System.Random random)
        {
            k.BedAt(side * 0.6f, 0f, -Deep + 0.02f, 0f, width, 2.0f, s.cloth, s.wood);
            k.Dresser(side * 0.6f - (width * 0.5f + 0.3f), 0f, -Deep, 0f, 0.42f, 0.5f, 2, s.wood);
            k.TableLamp(side * 0.6f - (width * 0.5f + 0.3f), 0.5f, -Deep + 0.2f, s.pillow, s.shade);
            k.Wardrobe(-side * 2.0f, 0f, -2.6f, side > 0f ? 90f : 270f, 1.4f, s.wood);
            k.PictureAt(side * 0.6f, 1.5f, -Deep + 0.01f, 0f, 0.8f, 0.55f, new Look(120, 132, 90), new Look(214, 196, 160));
            k.Rug(-side * 0.6f, 0f, -1.8f, 1.2f, 1.6f, s.rug, s.pillow);
            k.Pendant(0f, High, -2.4f, 0.5f, s.shade);
        }

        private static void Dining(RoomKit k, HomeStyle s, System.Random random)
        {
            k.Table(0f, 0f, -2.5f, 1.5f, 0.85f, 0.75f, s.wood);
            for (int i = 0; i < 4; i++)
            {
                float x = i < 2 ? -0.38f : 0.38f;
                bool back = i % 2 == 0;
                k.ChairAt(x, 0f, back ? -3.15f : -1.85f, back ? 0f : 180f, s.cloth, true, s.wood);
            }
            k.FruitBowl(0f, 0.75f, -2.5f);
            k.Pendant(0f, High, -2.5f, 0.9f, s.shade);
            k.Dresser(-1.0f, 0f, -Deep, 0f, 1.5f, 0.85f, 3, s.wood);
            k.Vase(-1.3f, 0.85f, -Deep + 0.25f, s.kitchen, s.pillow);
            k.Clock(0.9f, 1.8f, -Deep + 0.01f, 0f);
            k.PictureAt(-1.0f, 1.45f, -Deep + 0.01f, 0f, 0.9f, 0.6f, new Look(182, 134, 84), new Look(226, 210, 176));
            k.Plant(1.55f, 0f, -3.9f, 1.4f);
        }

        private static void Kitchen(RoomKit k, HomeStyle s, float side)
        {
            k.Kitchen(-side * 0.4f, 0f, -Deep, 0f, 2.8f, s.kitchen, s.top, HomeStyle.Tiles);
            k.Fridge(side * 1.6f, 0f, -Deep, 0f, RoomKit.White);
            k.Table(side * 0.6f, 0f, -1.7f, 1.0f, 0.75f, 0.75f, s.wood);
            k.ChairAt(side * 0.6f, 0f, -2.4f, 0f, s.cloth, true, s.wood);
            k.ChairAt(-side * 0.3f, 0f, -1.7f, 90f, s.cloth, true, s.wood);
            k.Vase(side * 0.6f, 0.75f, -1.7f, RoomKit.White, s.pillow);
            k.Pendant(side * 0.6f, High, -1.7f, 0.8f, s.shade);
            k.CeilingLamp(0f, High, -3.2f, 0.22f);
        }

        private static void Study(RoomKit k, HomeStyle s, float side, System.Random random)
        {
            k.Desk(side * 0.7f, 0f, -Deep + 0.05f, 0f, 1.5f, s.wood);
            k.Computer(side * 0.7f, 0.75f, -Deep + 0.35f, 0f);
            k.OfficeChair(side * 0.7f, 0f, -Deep + 1.2f, 200f, s.cloth);
            k.Bookcase(-side * 1.1f, 0f, -Deep, 0f, 1.5f, 2.2f, 6, random.Next(999), s.wood);
            k.Rug(0f, 0f, -2.1f, 2.2f, 1.6f, s.rug, s.pillow);
            k.Plant(side * 1.7f, 0f, -1.4f, 1.0f);
            k.CeilingLamp(0f, High, -2.2f, 0.26f);
        }

        private static void Shop(RoomKit k, int seed)
        {
            k.ShelfAt(0f, 0f, -Deep, 0f, 3.6f, 0.4f, 2.1f, 5, seed, RoomKit.Oak, seed % 7);
            k.ShelfAt(-2.0f, 0f, -2.3f, 90f, 2.6f, 0.35f, 1.9f, 5, seed + 1, RoomKit.Oak, (seed + 2) % 7);
            k.Counter(0.9f, 1.8f, 0f, -3.2f, -1.6f, 0.95f, RoomKit.Pine, RoomKit.DarkWood);
            k.Register(1.35f, 0.95f, -2.4f, 270f);
            k.Panel(-0.8f, High, -2.2f, 0.3f, 1.4f);
            k.Panel(0.9f, High, -2.2f, 0.3f, 1.4f);
            k.Plant(1.6f, 0f, -0.7f, 0.9f);
        }

        private static void Office(RoomKit k)
        {
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.95f : 0.95f;
                k.Desk(x, 0f, -2.6f, 0f, 1.4f, RoomKit.Pine);
                k.Computer(x, 0.75f, -2.35f, 0f);
                k.OfficeChair(x, 0f, -1.6f, 180f, new Look(70, 96, 120, RoomSkin.Fabric));
            }
            k.Filing(-1.5f, 0f, -Deep, 0f, RoomKit.Steel);
            k.PinBoard(0.3f, 1.1f, -Deep + 0.01f, 0f, 1.6f, 1.0f, 5);
            k.WaterCooler(1.6f, -Deep + 0.2f, 0f);
            k.Panel(0f, High, -2.2f, 0.6f, 1.2f);
        }
    }
}
