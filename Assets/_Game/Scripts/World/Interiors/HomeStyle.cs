using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The colours of one home. Every home picks its own from its number in the data, the same on every computer.</summary>
    public sealed class HomeStyle
    {
        private static readonly Look[] Floors =
        {
            new Look(190, 142, 94, RoomSkin.Parquet), new Look(206, 166, 118, RoomSkin.Planks), new Look(150, 104, 70, RoomSkin.Planks), new Look(178, 124, 80, RoomSkin.Parquet),
            new Look(212, 190, 158, RoomSkin.Planks)
        };

        private static readonly Look[] Walls =
        {
            new Look(242, 230, 204, RoomSkin.Plaster), new Look(222, 228, 214, RoomSkin.Plaster), new Look(236, 216, 190, RoomSkin.Plaster), new Look(226, 230, 232, RoomSkin.Plaster),
            new Look(240, 236, 224, RoomSkin.Plaster)
        };

        private static readonly Look[] Papers =
        {
            new Look(196, 214, 196, RoomSkin.Flowers), new Look(226, 204, 176, RoomSkin.Stripes), new Look(186, 204, 220, RoomSkin.Flowers), new Look(232, 206, 196, RoomSkin.Flowers),
            new Look(212, 212, 186, RoomSkin.Stripes), new Look(196, 128, 98, RoomSkin.Brick)
        };

        private static readonly Look[] Kitchens =
        {
            new Look(238, 234, 222), new Look(134, 164, 156), new Look(108, 132, 160), new Look(196, 148, 98, RoomSkin.WoodGrain), new Look(222, 196, 142), new Look(84, 98, 92)
        };

        private static readonly Look[] Sofas =
        {
            new Look(94, 126, 142, RoomSkin.Fabric), new Look(172, 88, 66, RoomSkin.Fabric), new Look(122, 142, 104, RoomSkin.Fabric), new Look(188, 172, 148, RoomSkin.Fabric),
            new Look(116, 92, 124, RoomSkin.Fabric), new Look(206, 158, 76, RoomSkin.Fabric)
        };

        private static readonly Look[] Woods = { RoomKit.Oak, RoomKit.DarkWood, RoomKit.Pine, new Look(236, 230, 218), new Look(150, 98, 64, RoomSkin.WoodGrain) };

        private static readonly Look[] Cloths =
        {
            new Look(206, 104, 76, RoomSkin.Fabric), new Look(216, 190, 132, RoomSkin.Fabric), new Look(104, 140, 134, RoomSkin.Fabric), new Look(152, 166, 188, RoomSkin.Fabric),
            new Look(176, 92, 102, RoomSkin.Fabric), new Look(228, 220, 204, RoomSkin.Fabric)
        };

        public readonly Look floor;
        public readonly Look wall;
        public readonly Look paper;
        public readonly Look kitchen;
        public readonly Look top;
        public readonly Look sofa;
        public readonly Look pillow;
        public readonly Look wood;
        public readonly Look cloth;
        public readonly Look rug;
        public readonly Look shade;
        public readonly Look bath;
        public static readonly Look Ceiling = new Look(248, 244, 234, RoomSkin.Plaster);
        public static readonly Look Tiles = new Look(236, 238, 234, RoomSkin.Tiles);

        /// <summary>What a player can choose: number 0 is what the house had, the others are these.</summary>
        public static readonly string[] FloorNames = { "Oak parquet", "Light planks", "Dark planks", "Red-brown parquet", "Pale planks", "Grey stone tiles", "Soft carpet" };
        public static readonly string[] PaintNames = { "Cream", "Pale green", "Peach", "Cool grey", "Warm white", "Sky blue", "Sage", "Terracotta", "Dark blue" };
        public static readonly string[] PaperNames = { "Green flowers", "Sand stripes", "Blue flowers", "Pink flowers", "Olive stripes", "Bare brick", "No wallpaper" };

        private static readonly Look[] MoreFloors = { new Look(178, 178, 174, RoomSkin.FloorTiles), new Look(150, 138, 128, RoomSkin.Carpet) };

        private static readonly Look[] MorePaints =
        {
            new Look(190, 210, 226, RoomSkin.Plaster), new Look(172, 188, 160, RoomSkin.Plaster), new Look(204, 142, 112, RoomSkin.Plaster), new Look(92, 112, 142, RoomSkin.Plaster)
        };

        private static Look Pick(Look[] first, Look[] more, int choice, Look own)
        {
            int i = choice - 1;
            return i < 0 ? own : i < first.Length ? first[i] : more != null && i - first.Length < more.Length ? more[i - first.Length] : own;
        }

        public HomeStyle(System.Random random) : this(random, HomeLook.Untouched)
        {
        }

        public HomeStyle(System.Random random, HomeLook look)
        {
            floor = Floors[random.Next(Floors.Length)];
            wall = Walls[random.Next(Walls.Length)];
            paper = Papers[random.Next(Papers.Length)];
            kitchen = Kitchens[random.Next(Kitchens.Length)];
            top = random.Next(2) == 0 ? new Look(96, 92, 88, RoomSkin.Stone) : new Look(204, 162, 112, RoomSkin.WoodGrain);
            int s = random.Next(Sofas.Length);
            sofa = Sofas[s];
            pillow = Cloths[(s + 1 + random.Next(4)) % Cloths.Length];
            wood = Woods[random.Next(Woods.Length)];
            cloth = Cloths[random.Next(Cloths.Length)];
            rug = Sofas[(s + 1 + random.Next(4)) % Sofas.Length];
            shade = new[] { new Look(238, 226, 196), new Look(204, 96, 66), new Look(76, 112, 106), new Look(222, 176, 84) }[random.Next(4)];
            floor = Pick(Floors, MoreFloors, look.floor, floor);
            wall = Pick(Walls, MorePaints, look.wall, wall);
            paper = look.paper == PaperNames.Length ? wall : Pick(Papers, null, look.paper, paper);
            bath = new[] { new Look(120, 156, 168, RoomSkin.Tiles), new Look(150, 176, 150, RoomSkin.Tiles), new Look(196, 172, 150, RoomSkin.Tiles) }[random.Next(3)];
        }
    }
}
