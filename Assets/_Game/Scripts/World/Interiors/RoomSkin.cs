using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>The textures of rooms, in the order in which they are in RoomTextures.asset and in the lists of the shader CityGame/Island.</summary>
    public enum RoomSkin : byte
    {
        None = 0,
        Plaster = 1,
        Planks = 2,
        Parquet = 3,
        Tiles = 4,
        FloorTiles = 5,
        Carpet = 6,
        Brick = 7,
        Stripes = 8,
        Flowers = 9,
        Concrete = 10,
        WoodGrain = 11,
        Metal = 12,
        Fabric = 13,
        OldPaper = 14,
        OldFloor = 15,
        Stone = 16,
        Marble = 17,
        Herringbone = 18,
        HexTiles = 19,
        Leather = 20,
        Linoleum = 21,
        Boards = 22,
        CeilingTiles = 23,
        Damask = 24
    }

    /// <summary>What something looks like: a colour and a texture. A plain colour is a look too.</summary>
    public readonly struct Look
    {
        public readonly Color32 colour;
        public readonly RoomSkin skin;

        public Look(byte r, byte g, byte b, RoomSkin skin = RoomSkin.None)
        {
            colour = new Color32(r, g, b, 0);
            this.skin = skin;
        }

        public Look(Color32 colour, RoomSkin skin)
        {
            this.colour = colour;
            this.skin = skin;
        }

        public static implicit operator Look(Color32 colour)
        {
            return new Look(colour, RoomSkin.None);
        }

        /// <summary>The same look, lighter or darker.</summary>
        public Look Shade(float by)
        {
            return new Look((byte)Mathf.Clamp(colour.r * by, 0f, 255f), (byte)Mathf.Clamp(colour.g * by, 0f, 255f), (byte)Mathf.Clamp(colour.b * by, 0f, 255f), skin);
        }
    }
}
