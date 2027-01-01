using System;
using System.Collections.Generic;
using CityGame.Housing;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>The colours and materials that somebody can give a piece. Their numbers are stored, so these lists only grow at the end.</summary>
    public static partial class FurnitureLooks
    {
        public sealed class Paint
        {
            public readonly string name;
            public readonly Color32 colour;
            public readonly RoomSkin skin;

            public Paint(string name, byte r, byte g, byte b)
            {
                this.name = name;
                colour = new Color32(r, g, b, 255);
            }

            public Paint(string name, RoomSkin skin)
            {
                this.name = name;
                this.skin = skin;
            }
        }

        /// <summary>Number 1 is the first one: 0 is the colour that the piece was made in.</summary>
        public static readonly Paint[] Colours =
        {
            new Paint("White", 240, 238, 230), new Paint("Cream", 236, 222, 190), new Paint("Light grey", 190, 192, 192), new Paint("Dark grey", 92, 96, 100), new Paint("Black", 42, 42, 46),
            new Paint("Sand", 206, 184, 146), new Paint("Light wood", 214, 178, 128), new Paint("Oak", 182, 136, 90), new Paint("Brown", 122, 82, 54), new Paint("Dark brown", 78, 52, 38),
            new Paint("Red", 184, 52, 46), new Paint("Wine red", 112, 34, 48), new Paint("Brick", 172, 94, 68), new Paint("Orange", 222, 128, 54), new Paint("Yellow", 236, 194, 76),
            new Paint("Gold", 204, 168, 92), new Paint("Light green", 158, 186, 128), new Paint("Green", 84, 132, 84), new Paint("Dark green", 42, 82, 66), new Paint("Olive", 124, 124, 72),
            new Paint("Mint", 166, 210, 194), new Paint("Sea green", 62, 132, 136), new Paint("Light blue", 158, 196, 220), new Paint("Blue", 70, 118, 172), new Paint("Dark blue", 42, 62, 104),
            new Paint("Lilac", 178, 160, 204), new Paint("Purple", 104, 70, 130), new Paint("Pink", 228, 168, 182), new Paint("Bright pink", 206, 78, 130), new Paint("Copper", 190, 122, 88)
        };

        /// <summary>Number 1 is the first one: 0 is the material that the piece was made of.</summary>
        public static readonly Paint[] Materials =
        {
            new Paint("Smooth paint", RoomSkin.None), new Paint("Wood", RoomSkin.WoodGrain), new Paint("Metal", RoomSkin.Metal), new Paint("Cloth", RoomSkin.Fabric), new Paint("Leather", RoomSkin.Leather),
            new Paint("Marble", RoomSkin.Marble), new Paint("Stone", RoomSkin.Stone), new Paint("Stripes", RoomSkin.Stripes), new Paint("Flowers", RoomSkin.Flowers), new Paint("Damask", RoomSkin.Damask),
            new Paint("Concrete", RoomSkin.Concrete), new Paint("Carpet", RoomSkin.Carpet)
        };

        private static readonly Dictionary<string, RoomSkin> Skins = Names();

        private static Dictionary<string, RoomSkin> Names()
        {
            Dictionary<string, RoomSkin> all = new Dictionary<string, RoomSkin>(StringComparer.Ordinal);
            foreach (RoomSkin skin in (RoomSkin[])Enum.GetValues(typeof(RoomSkin)))
            {
                all[skin.ToString()] = skin;
            }
            return all;
        }

        private static RoomSkin SkinOf(FurnitureDesign d)
        {
            return d.skin != null && Skins.TryGetValue(d.skin, out RoomSkin skin) ? skin : RoomSkin.None;
        }

        /// <summary>The colour and material of a piece: what its owner chose, else its own.</summary>
        private static Look PaintOf(FurnitureDesign d, HomePiece p, RoomSkin skin)
        {
            Color32 c = p != null && p.colour > 0 && p.colour <= Colours.Length ? Colours[p.colour - 1].colour : Own(d);
            return new Look(c.r, c.g, c.b, p != null && p.cloth > 0 && p.cloth <= Materials.Length ? Materials[p.cloth - 1].skin : skin);
        }

        private static readonly Dictionary<int, bool> Changing = new Dictionary<int, bool>();

        /// <summary>Another colour or material can be seen on this piece. Found out by drawing it in two of them. Main thread.</summary>
        public static bool Changes(FurnitureDesign d, int star, bool material)
        {
            int key = d.index * 8 + star * 2 + (material ? 1 : 0);
            if (!Changing.TryGetValue(key, out bool changes))
            {
                List<CityMesh.Vertex> a = Try(d, star, material ? 0 : 11, material ? 5 : 0);
                List<CityMesh.Vertex> b = Try(d, star, material ? 0 : 24, material ? 6 : 0);
                changes = a.Count != b.Count;
                for (int i = 0; !changes && i < a.Count; i++)
                {
                    Color32 ca = a[i].colour;
                    Color32 cb = b[i].colour;
                    Color32 pa = a[i].pane;
                    Color32 pb = b[i].pane;
                    changes = ca.r != cb.r || ca.g != cb.g || ca.b != cb.b || ca.a != cb.a || a[i].uv != b[i].uv || pa.r != pb.r || pa.g != pb.g || pa.b != pb.b || pa.a != pb.a;
                }
                Changing[key] = changes;
            }
            return changes;
        }

        private static List<CityMesh.Vertex> Try(FurnitureDesign d, int star, int colour, int cloth)
        {
            CityMesh m = new CityMesh { Cut = 100f, EdgeCut = 0f };
            RoomKit k = new RoomKit(m, new IslandBuilding { kind = "ghost" }, 0.8f);
            Draw(k, d, star, new HomePiece { id = 1, item = d.id, state = PieceState.Placed, colour = colour, cloth = cloth, things = new Companies.StockPlace[d.SlotsFor(star)] });
            return m.vertices;
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Color32> OwnColours = new System.Collections.Concurrent.ConcurrentDictionary<string, Color32>();

        private static Color32 Own(FurnitureDesign d)
        {
            if (!OwnColours.TryGetValue(d.id, out Color32 c))
            {
                c = ColorUtility.TryParseHtmlString(d.colour, out Color parsed) ? (Color32)parsed : new Color32(150, 120, 90, 255);
                OwnColours[d.id] = c;
            }
            return c;
        }
    }
}
