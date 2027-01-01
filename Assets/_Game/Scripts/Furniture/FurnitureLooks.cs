using CityGame.Housing;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>How the designs look: drawn with the same parts as the furniture of the town. Better made is darker wood with brass. Any thread.</summary>
    public static partial class FurnitureLooks
    {
        public static readonly Look Carton = new Look(184, 142, 92);

        /// <summary>All furniture of a home in one mesh, lit by the lamps of the house and by floor lamps.</summary>
        public static void Home(CityMesh mesh, HomePiece[] pieces, IslandBuilding b, Vector3[] lamps)
        {
            RoomKit k = new RoomKit(mesh, b, 0.46f);
            // Furniture is small: its faces do not need the cuts that show the light on a wall.
            mesh.Cut = 100f;
            mesh.EdgeCut = 0f;
            for (int i = 0; i < lamps.Length; i++)
            {
                k.LightFrom(lamps[i], 0.8f, false);
            }
            for (int i = 0; i < pieces.Length; i++)
            {
                FurnitureDesign d = FurnitureBook.Of(pieces[i].item);
                if (d.light > 0f && pieces[i].on)
                {
                    k.LightFrom(new Vector3(pieces[i].x, pieces[i].y + d.lightY, pieces[i].z), d.light, false);
                }
            }
            for (int i = 0; i < pieces.Length; i++)
            {
                HomePiece p = pieces[i];
                k.Begin(p.x, p.y, p.z, p.turn);
                Draw(k, FurnitureBook.Of(p.item), FurnitureBook.StarOf(p.item), p);
                k.End();
            }
        }

        private static bool More(PieceBrush s)
        {
            switch (s.d.group)
            {
                case "living": return Living(s) || Walls(s);
                case "bedroom": return Bedroom(s);
                case "kitchen": return Kitchen(s);
                case "bathroom": return Bathroom(s) || Living(s);
                case "office": return Office(s);
                case "garden": return Garden(s);
                case "light": return Lights(s);
                case "plants": return Plants(s);
                case "wall": return Walls(s);
                case "small": return SmallThings(s);
                case "tech": return Tech(s);
                default: return Club(s);
            }
        }

        /// <summary>One piece around the middle of its floor, looking to +z. <paramref name="p"/> can be null for one in a showroom.</summary>
        public static void Draw(RoomKit k, FurnitureDesign d, int star, HomePiece p)
        {
            float back = -d.depth * 0.5f;
            Look own = PaintOf(d, p, RoomSkin.None);
            Look wood = PaintOf(d, p, RoomSkin.WoodGrain).Shade(star == 3 ? 0.72f : star == 2 ? 0.88f : 1.06f);
            Look pillow = star == 3 ? new Look(206, 170, 96) : star == 2 ? new Look(212, 196, 164) : own.Shade(1.2f);
            switch (d.id)
            {
                case "f_stool":
                    Stool(k, d, wood);
                    break;
                case "f_chair":
                    k.ChairAt(0f, 0f, 0f, 0f, star == 1 ? wood : pillow, false, wood);
                    break;
                case "f_armchair":
                    k.Armchair(0f, 0f, back, 0f, own, pillow);
                    break;
                case "f_sofa":
                    k.Sofa(0f, 0f, back, 0f, d.width, own, pillow);
                    break;
                case "f_table":
                    k.Table(0f, 0f, 0f, d.width, d.depth, d.height, wood);
                    OnTable(k, d, p);
                    break;
                case "f_coffee_table":
                    k.CoffeeTable(0f, 0f, 0f, d.width, d.depth, wood);
                    OnTable(k, d, p);
                    break;
                case "f_bed":
                    k.BedAt(0f, 0f, back, 0f, d.width, d.depth - 0.03f, own, star == 1 ? RoomKit.Pine : star == 2 ? RoomKit.Oak : RoomKit.DarkWood);
                    break;
                case "f_wardrobe":
                    k.Wardrobe(0f, 0f, back, 0f, d.width - 0.06f, wood);
                    break;
                case "f_dresser":
                    k.Dresser(0f, 0f, back, 0f, d.width - 0.03f, d.height, 3, wood);
                    break;
                case "f_bookcase":
                    k.Bookcase(0f, 0f, back, 0f, d.width, d.height, 5, p != null ? (int)(p.id % 1000) : 7, wood);
                    break;
                case "f_desk":
                    Desk(k, d, wood);
                    break;
                case "f_fridge":
                    k.Fridge(0f, 0f, back, 0f, star == 3 ? RoomKit.Steel : own, p != null);
                    break;
                case "f_safe":
                    Safe(k, d, own);
                    break;
                case "f_lamp":
                    k.FloorLamp(0f, 0f, 0f, own);
                    break;
                case "f_player":
                    Player(k, d, wood, p != null && p.tune > 0);
                    break;
                case "f_plant":
                    PlantStand(k, d, wood);
                    break;
                case "f_easel":
                    Easel(k, d, wood, p);
                    break;
                default:
                    if (!More(new PieceBrush(k, d, star, p, PaintOf(d, p, SkinOf(d)).Shade(d.skin == nameof(RoomSkin.WoodGrain) ? star == 3 ? 0.74f : star == 2 ? 0.88f : 1f : 1f))))
                    {
                        k.Carton(0f, 0f, 0f, d.width, d.height, d.depth);
                    }
                    break;
            }
        }

        private static void Stool(RoomKit k, FurnitureDesign d, Look wood)
        {
            float w = d.width * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                k.Round(i % 2 == 0 ? -w + 0.07f : w - 0.07f, 0f, i < 2 ? -w + 0.07f : w - 0.07f, 0.016f, 0.022f, d.height - 0.05f, wood.Shade(0.8f), 6, false);
            }
            k.Round(0f, d.height - 0.05f, 0f, w - 0.02f, w - 0.02f, 0.05f, wood, 14);
        }

        private static void Desk(RoomKit k, FurnitureDesign d, Look wood)
        {
            float w = d.width * 0.5f;
            float z = d.depth * 0.5f;
            float top = d.height;
            k.Soft(-w, w, top - 0.04f, top, -z, z, 0.015f, wood);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * (w - 0.05f) - 0.02f, s * (w - 0.05f) + 0.02f, 0f, top - 0.04f, -z + 0.04f, -z + 0.08f, RoomKit.Black, false, Faces.Top | Faces.Bottom);
                k.Box(s * (w - 0.05f) - 0.02f, s * (w - 0.05f) + 0.02f, 0f, top - 0.04f, z - 0.08f, z - 0.04f, RoomKit.Black, false, Faces.Top | Faces.Bottom);
            }
            k.Box(-w + 0.08f, w - 0.08f, top - 0.2f, top - 0.04f, -z + 0.05f, z - 0.03f, wood.Shade(0.9f), false, Faces.Top);
            for (int i = 0; i < 3; i++)
            {
                float a = -w + 0.1f + i * (d.width - 0.2f) / 3f;
                k.Box(a + 0.01f, a + (d.width - 0.2f) / 3f - 0.01f, top - 0.19f, top - 0.05f, z - 0.03f, z - 0.018f, wood, false, Faces.Back);
                k.Box(a + 0.14f, a + 0.24f, top - 0.13f, top - 0.115f, z - 0.018f, z, RoomKit.Brass, false, Faces.Back);
            }
        }

        private static void Safe(RoomKit k, FurnitureDesign d, Look steel)
        {
            float w = d.width * 0.5f;
            float z = d.depth * 0.5f - 0.03f;
            k.Soft(-w, w, 0f, d.height, -d.depth * 0.5f, z, 0.025f, steel);
            k.Box(-w + 0.05f, w - 0.05f, 0.05f, d.height - 0.05f, z, z + 0.012f, steel.Shade(1.18f), false, Faces.Back);
            k.Begin(-0.05f, d.height * 0.55f, z + 0.012f, 0f);
            k.Box(-0.045f, 0.045f, -0.045f, 0.045f, 0f, 0.02f, RoomKit.Black, false, Faces.Back);
            k.Box(-0.006f, 0.006f, 0.01f, 0.042f, 0.02f, 0.024f, RoomKit.White, false, Faces.Back);
            k.Box(0.12f, 0.14f, -0.07f, 0.07f, 0f, 0.018f, RoomKit.Chrome, false, Faces.Back);
            k.End();
        }

        private static void Player(RoomKit k, FurnitureDesign d, Look wood, bool on)
        {
            float w = d.width * 0.5f;
            float z = d.depth * 0.5f - 0.02f;
            float low = 0.14f;
            float top = d.height - 0.08f;
            for (int i = 0; i < 4; i++)
            {
                k.Round(i % 2 == 0 ? -w + 0.05f : w - 0.05f, 0f, i < 2 ? -z + 0.04f : z - 0.05f, 0.014f, 0.02f, low, RoomKit.Black, 6, false);
            }
            k.Box(-w, w, low, top, -z, z, wood, false, Faces.None);
            for (int s = -1; s <= 1; s += 2)
            {
                // The speakers, behind cloth.
                k.Box(s * w * 0.5f - w * 0.42f, s * w * 0.5f + w * 0.42f, low + 0.04f, top - 0.04f, z, z + 0.012f, new Look(58, 50, 44), false, Faces.Back);
            }
            // The record, and the arm.
            k.Round(-0.08f, top, 0f, 0.15f, 0.15f, 0.015f, RoomKit.Black, 18);
            k.Round(-0.08f, top + 0.015f, 0f, 0.05f, 0.05f, 0.002f, new Look(196, 66, 48), 12);
            k.Box(0.1f, 0.12f, top, top + 0.05f, -0.12f, -0.1f, RoomKit.Chrome, false, Faces.Bottom);
            k.Box(-0.02f, 0.12f, top + 0.045f, top + 0.052f, -0.115f, -0.105f, RoomKit.Chrome);
            if (on)
            {
                k.Glow(w - 0.09f, w - 0.05f, top, top + 0.012f, z - 0.07f, z - 0.03f, new Look(120, 226, 130));
            }
        }

        private static void PlantStand(RoomKit k, FurnitureDesign d, Look wood)
        {
            float w = d.width * 0.5f - 0.05f;
            Look stand = new Look(150, 112, 74, RoomSkin.WoodGrain);
            for (int i = 0; i < 4; i++)
            {
                k.Round(i % 2 == 0 ? -w : w, 0f, i < 2 ? -w : w, 0.012f, 0.016f, 0.45f, stand, 5, false);
            }
            k.Box(-w - 0.01f, w + 0.01f, 0.43f, 0.46f, -w - 0.01f, w + 0.01f, stand);
            k.Plant(0f, 0.46f, 0f, 0.95f);
        }

        private static void Easel(RoomKit k, FurnitureDesign d, Look wood, HomePiece p)
        {
            float w = d.pictureWidth * 0.5f;
            float foot = 0.55f;
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * (w - 0.06f) - 0.018f, s * (w - 0.06f) + 0.018f, 0f, d.height, 0.02f, 0.055f, wood.Shade(0.85f), false, Faces.Bottom);
            }
            k.Box(-0.018f, 0.018f, 0f, d.height - 0.2f, -0.26f, -0.225f, wood.Shade(0.8f), false, Faces.Bottom);
            k.Box(-0.018f, 0.018f, d.height - 0.24f, d.height - 0.2f, -0.25f, 0.03f, wood.Shade(0.8f));
            k.Box(-w, w, foot - 0.045f, foot, 0.02f, 0.13f, wood);
            // The canvas, with the picture on its front.
            k.Box(-w, w, foot, foot + d.pictureHeight, 0.056f, 0.086f, RoomKit.White, false, Faces.Bottom);
            k.Picture(p != null ? p.picture : 0, -w + 0.005f, w - 0.005f, foot + 0.005f, foot + d.pictureHeight - 0.005f, 0.0875f);
        }

        private static void OnTable(RoomKit k, FurnitureDesign d, HomePiece p)
        {
            for (int i = 0; p != null && i < p.things.Length; i++)
            {
                ItemDef def = p.things[i] != null ? Items.Find(p.things[i].item) : null;
                if (def != null)
                {
                    float x = (i - (p.things.Length - 1) * 0.5f) * (d.width - 0.3f) / Mathf.Max(1, p.things.Length - 1);
                    WorkRooms.Good(k, def, x, d.height, i % 2 == 0 ? 0.08f : -0.1f);
                    if (p.things[i].amount > 1)
                    {
                        WorkRooms.Good(k, def, x + 0.11f, d.height, i % 2 == 0 ? 0.02f : -0.04f);
                    }
                }
            }
        }
    }
}
