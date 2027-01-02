using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>A building that a company rents: an empty room, and the shelves, crates and registers that the owner put in it with what lies on them.</summary>
    public static partial class WorkRooms
    {
        private const float ShelfTop = 1.45f;
        private const float CounterTop = 0.96f;
        private const int Columns = ShopFloor.ShelfPlaces / 2;

        private static readonly float[] Boards = { 0.86f, 0.32f };
        private static readonly Color32 TagInk = new Color32(36, 38, 46, 255);

        private static float RentedLight(IslandBuilding b)
        {
            return b.kind == "warehouse" ? 0.42f : 0.48f;
        }

        private static void Rented(RoomKit k, IslandBuilding b, System.Random random, float half, float back, float top)
        {
            switch (b.kind)
            {
                case "warehouse":
                    k.Skirting = false;
                    Hull(k, b, half, back, top, new Look(176, 174, 166, RoomSkin.Concrete), new Look(196, 204, 206, RoomSkin.Metal), 3, 3, 1.05f, 2, new Look(82, 104, 120, RoomSkin.Metal));
                    break;
                case "office":
                    Hull(k, b, half, back, top, new Look(120, 134, 142, RoomSkin.Carpet), new Look(238, 234, 222, RoomSkin.Plaster), 3, 3, 0.75f, 0, RoomKit.White);
                    OfficeWindows(k, b, half);
                    break;
                default:
                    Look[] floors = { new Look(178, 126, 82, RoomSkin.Planks), new Look(200, 192, 178, RoomSkin.FloorTiles), new Look(188, 142, 96, RoomSkin.Parquet) };
                    Hull(k, b, half, back, top, floors[random.Next(floors.Length)], new Look(236, 230, 214, RoomSkin.Plaster), 2, 3, 0.75f, 1, new Look(62, 116, 106));
                    ShopWindows(k, b, top);
                    EmptyShopDecor(k, half, back, top);
                    break;
            }
            k.Rug(b.door, 0f, -1.0f, 1.5f, 0.9f, new Look(70, 64, 60), new Look(96, 88, 80));
        }

        /// <summary>The fittings of a shop and the goods in them, lit like the room they stand in. Tags are added as texts.</summary>
        public static void Fittings(CityMesh m, IslandBuilding b, IReadOnlyList<Fitting> fittings)
        {
            RoomKit k = new RoomKit(m, b, RentedLight(b));
            float half = b.width * 0.5f - (b.kind == "shop" ? 0.01f : 0f) - In;
            Lamps(k, half, -b.depth + In, TownBuilder.RoomHeight(b), b.kind == "shop" ? 2 : 3, 3, b.kind == "warehouse" ? 1.05f : 0.75f);
            for (int i = 0; i < fittings.Count; i++)
            {
                Fitting f = fittings[i];
                if (!f.placed || f.kind == FittingKind.Sign)
                {
                    continue;
                }
                Fitting(k, f);
            }
        }

        /// <summary>One fitting at its place.</summary>
        public static void Fitting(RoomKit k, Fitting f)
        {
            k.Begin(f.x, 0f, f.z, f.turn);
            switch (f.kind)
            {
                case FittingKind.Shelf: Shelf(k, f); break;
                case FittingKind.Register: Till(k); break;
                case FittingKind.Crate: Crates(k, f); break;
                case FittingKind.Workbench: Workbench(k); break;
                case FittingKind.Showroom: Showroom(k, f); break;
                default:
                    if (!ClothesFitting(k, f))
                    {
                        KitchenFitting(k, f);
                    }
                    break;
            }
            k.End();
        }

        /// <summary>How high small things can stand on it, 0 for a fitting that is no place for those.</summary>
        public static float TopOf(FittingKind kind)
        {
            return kind == FittingKind.Shelf ? ShelfTop + 0.03f : kind == FittingKind.Table ? TableTop : 0f;
        }

        public static float HeightOf(FittingKind kind)
        {
            return kind == FittingKind.Shelf ? ShelfTop : kind == FittingKind.Register ? CounterTop + 0.4f : kind == FittingKind.Crate ? 0.9f : kind == FittingKind.Workbench ? 1f : kind == FittingKind.Showroom ? ShowHeight
                : ClothesHeight(kind) > 0f ? ClothesHeight(kind) : KitchenHeight(kind);
        }

        private static void Shelf(RoomKit k, Fitting f)
        {
            const float w = 0.74f;
            Look wood = RoomKit.Oak;
            k.Box(-w, w, 0f, ShelfTop, -0.24f, -0.222f, wood.Shade(0.78f), false, Faces.Bottom);
            k.Box(-w, -w + 0.03f, 0f, ShelfTop, -0.222f, 0.24f, wood, false, Faces.Back | Faces.Bottom);
            k.Box(w - 0.03f, w, 0f, ShelfTop, -0.222f, 0.24f, wood, false, Faces.Back | Faces.Bottom);
            k.Box(-w + 0.03f, w - 0.03f, 0f, 0.1f, -0.22f, 0.2f, RoomKit.DarkWood, false, Faces.Back | Faces.Bottom);
            k.Box(-w, w, ShelfTop, ShelfTop + 0.03f, -0.24f, 0.24f, wood, false, Faces.None);
            float wide = 2f * (w - 0.03f) / Columns;
            for (int row = 0; row < Boards.Length; row++)
            {
                float y = Boards[row];
                k.Box(-w + 0.03f, w - 0.03f, y - 0.03f, y, -0.222f, 0.22f, wood, false, Faces.Back);
                for (int c = 0; c < Columns; c++)
                {
                    int place = row * Columns + c;
                    StockPlace s = place < f.places.Length ? f.places[place] : null;
                    // The first place is at the left of somebody who looks at the shelf.
                    float x = w - 0.03f - (c + 0.5f) * wide;
                    if (s == null)
                    {
                        continue;
                    }
                    ItemDef def = Items.Find(s.item);
                    k.Box(x - wide * 0.47f, x + wide * 0.47f, y - 0.075f, y + 0.012f, 0.22f, 0.228f, new Look(244, 238, 214), false, Faces.Back);
                    Tag(k, def.name, new Vector3(x, y - 0.012f, 0.231f), new Vector2(wide * 0.86f, 0.03f), SignTexts.Ink(TagInk));
                    Tag(k, CityGame.Economy.Money.Format(s.price), new Vector3(x, y - 0.049f, 0.231f), new Vector2(wide * 0.86f, 0.042f), SignTexts.Ink(s.Free > 0 ? new Color32(150, 40, 34, 255) : TagInk));
                    int seen = Mathf.Min(s.Free, 6);
                    for (int n = 0; n < seen; n++)
                    {
                        Good(k, def, x + (1 - n % 3) * 0.105f, y, 0.13f - n / 3 * 0.16f);
                    }
                }
            }
        }

        /// <summary>One thing on a shelf, in the colour of the item.</summary>
        internal static void Good(RoomKit k, ItemDef def, float x, float y, float z)
        {
            Color parsed = ColorUtility.TryParseHtmlString(def.colour, out Color c) ? c : Color.grey;
            Color32 colour = parsed;
            Look look = new Look(colour.r, colour.g, colour.b);
            switch (def.icon)
            {
                case "bottle":
                    k.Round(x, y, z, 0.035f, 0.035f, 0.15f, look, 8);
                    k.Round(x, y + 0.15f, z, 0.03f, 0.013f, 0.05f, look, 8);
                    break;
                case "can":
                    k.Round(x, y, z, 0.036f, 0.036f, 0.12f, look, 8);
                    break;
                case "cup":
                    k.Round(x, y, z, 0.03f, 0.04f, 0.11f, look, 8);
                    break;
                case "apple":
                    k.Round(x, y, z, 0.02f, 0.042f, 0.035f, look, 8, false);
                    k.Round(x, y + 0.035f, z, 0.042f, 0.018f, 0.04f, look, 8);
                    break;
                case "bread":
                    k.Soft(x - 0.045f, x + 0.045f, y, y + 0.06f, z - 0.07f, z + 0.07f, 0.02f, look);
                    break;
                case "carton":
                    k.Box(x - 0.04f, x + 0.04f, y, y + 0.17f, z - 0.04f, z + 0.04f, look, false, Faces.Bottom);
                    k.Box(x - 0.04f, x + 0.04f, y + 0.17f, y + 0.2f, z - 0.008f, z + 0.008f, look.Shade(1.1f), false, Faces.Bottom);
                    break;
                case "backpack":
                    k.Soft(x - 0.05f, x + 0.05f, y, y + 0.3f, z - 0.06f, z + 0.06f, 0.02f, look);
                    break;
                default:
                    k.Box(x - 0.045f, x + 0.045f, y, y + 0.08f, z - 0.06f, z + 0.06f, look, false, Faces.Bottom);
                    k.Box(x - 0.03f, x + 0.03f, y + 0.02f, y + 0.06f, z + 0.06f, z + 0.062f, RoomKit.White, false, Faces.Back);
                    break;
            }
        }

        private static void Tag(RoomKit k, string text, Vector3 at, Vector2 size, Color32 colour)
        {
            k.mesh.Text(text, at, 0f, size, colour);
        }

        private static void Till(RoomKit k)
        {
            Look body = new Look(62, 116, 106, RoomSkin.WoodGrain);
            k.Box(-0.72f, 0.72f, 0f, CounterTop - 0.04f, -0.22f, 0.22f, body, false, Faces.Bottom | Faces.Top);
            k.Box(-0.75f, 0.75f, CounterTop - 0.04f, CounterTop, -0.25f, 0.25f, RoomKit.White);
            k.Register(-0.4f, CounterTop, 0f, 180f);
            // The card reader and the text look at the customer.
            k.Box(0.2f, 0.32f, CounterTop, CounterTop + 0.05f, 0.04f, 0.2f, RoomKit.Black, false, Faces.Bottom);
            k.Glow(0.22f, 0.3f, CounterTop + 0.05f, CounterTop + 0.052f, 0.05f, 0.11f, new Look(150, 214, 190));
            Tag(k, "Pay here", new Vector3(0f, 0.6f, 0.225f), new Vector2(1.1f, 0.16f), Light);
        }

        private static void Crates(RoomKit k, Fitting f)
        {
            int full = 0;
            for (int i = 0; i < f.places.Length; i++)
            {
                full += f.places[i] != null && f.places[i].amount > 0 ? 1 : 0;
            }
            k.Crate(-0.25f, 0f, 0f, 0.48f, 0.44f, 0.48f);
            k.Crate(0.25f, 0f, 0f, 0.48f, 0.44f, 0.48f);
            if (full > 0)
            {
                k.Crate(-0.25f, 0.44f, 0f, 0.48f, 0.44f, 0.48f);
            }
            if (full > 4)
            {
                k.Crate(0.25f, 0.44f, 0f, 0.48f, 0.44f, 0.48f);
            }
        }
    }
}
