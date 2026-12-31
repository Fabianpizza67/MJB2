using CityGame.Characters;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>What stands in a clothing shop: racks with the clothes on them, fitting rooms, the foot of a mannequin, and self-checkouts.</summary>
    public static partial class WorkRooms
    {
        private const float RackTop = 1.7f;
        private const float CabinTop = 2.1f;
        private const float MannequinTop = 1.95f;
        private const float CheckoutTop = 1.45f;

        /// <summary>The height on which a mannequin stands.</summary>
        public const float MannequinFoot = 0.1f;
        private const int RackColumns = ShopFloor.RackPlaces / 2;
        private static readonly float[] Rails = { 1.56f, 0.8f };

        private static bool ClothesFitting(RoomKit k, Fitting f)
        {
            switch (f.kind)
            {
                case FittingKind.ClothesRack: Rack(k, f); return true;
                case FittingKind.FittingRoom: Cabin(k); return true;
                case FittingKind.SelfCheckout: Checkout(k); return true;
                case FittingKind.MannequinMan:
                case FittingKind.MannequinWoman:
                    k.Shadow(-0.24f, 0.24f, -0.24f, 0.24f);
                    k.Round(0f, 0f, 0f, 0.33f, 0.31f, MannequinFoot, new Look(228, 224, 214), 20);
                    return true;
                default: return false;
            }
        }

        private static float ClothesHeight(FittingKind kind)
        {
            return kind == FittingKind.ClothesRack ? RackTop : kind == FittingKind.FittingRoom ? CabinTop : ShopFloor.IsMannequin(kind) ? MannequinTop : kind == FittingKind.SelfCheckout ? CheckoutTop : 0f;
        }

        // ---------------------------------------------------------------- the rack

        private static void Rack(RoomKit k, Fitting f)
        {
            const float w = 0.73f;
            k.Shadow(-w, w, -0.22f, 0.22f);
            for (int s = -1; s <= 1; s += 2)
            {
                k.Box(s * w - 0.015f, s * w + 0.015f, 0f, RackTop, -0.015f, 0.015f, RoomKit.Black, false, Faces.Bottom);
                k.Box(s * w - 0.02f, s * w + 0.02f, 0f, 0.035f, -0.24f, 0.24f, RoomKit.Black, false, Faces.Bottom);
            }
            k.Box(-w, w, 0.1f, 0.125f, -0.2f, 0.2f, RoomKit.Oak);
            k.Box(-w, w, RackTop - 0.03f, RackTop, -0.015f, 0.015f, RoomKit.Black);
            float wide = 2f * (w - 0.02f) / RackColumns;
            for (int row = 0; row < Rails.Length; row++)
            {
                float rail = Rails[row];
                k.Box(-w, w, rail - 0.01f, rail + 0.01f, -0.01f, 0.01f, RoomKit.Chrome);
                for (int c = 0; c < RackColumns; c++)
                {
                    int place = row * RackColumns + c;
                    StockPlace s = place < f.places.Length ? f.places[place] : null;
                    ItemDef def = s != null ? Items.Find(s.item) : null;
                    if (def?.clothes == null)
                    {
                        continue;
                    }
                    // The first place is at the left of somebody who looks at the rack.
                    float x = w - 0.02f - (c + 0.5f) * wide;
                    int seen = Mathf.Min(s.Free, 3);
                    bool board = !Hangs(def.clothes.slot);
                    if (board)
                    {
                        k.Box(x - wide * 0.45f, x + wide * 0.45f, rail - 0.42f, rail - 0.4f, -0.2f, 0.2f, RoomKit.Oak);
                    }
                    for (int n = 0; n < seen; n++)
                    {
                        float z = 0.13f - n * 0.12f;
                        if (board)
                        {
                            Lying(k, def, x, rail - 0.4f, z);
                        }
                        else
                        {
                            Hanging(k, def, x + n * 0.012f, rail, z);
                        }
                    }
                    k.Box(x - wide * 0.46f, x + wide * 0.46f, rail + 0.015f, rail + 0.115f, 0.215f, 0.222f, new Look(244, 238, 214), false, Faces.Back);
                    k.Box(x - 0.006f, x + 0.006f, rail, rail + 0.03f, 0f, 0.216f, RoomKit.Black, false, Faces.Back);
                    Tag(k, def.clothes.name, new Vector3(x, rail + 0.09f, 0.225f), new Vector2(wide * 0.86f, 0.034f), SignTexts.Ink(TagInk));
                    Tag(k, Money.Format(s.price), new Vector3(x, rail + 0.045f, 0.225f), new Vector2(wide * 0.86f, 0.05f), SignTexts.Ink(s.Free > 0 ? new Color32(150, 40, 34, 255) : TagInk));
                }
            }
        }

        private static bool Hangs(ClothesSlot slot)
        {
            return slot == ClothesSlot.Top || slot == ClothesSlot.Jacket || slot == ClothesSlot.Bottom || slot == ClothesSlot.Bag;
        }

        private static Look ColourOf(ItemDef def)
        {
            Color32 c = ClothesCatalog.Colours[ClothesCatalog.ColourOf(def.id)];
            return new Look(c.r, c.g, c.b, RoomSkin.Fabric);
        }

        /// <summary>A flat shape with some thickness: the corners go around, and the first one sees all the others.</summary>
        private static void Plate(RoomKit k, Look look, float x, float y, float z, float thick, params Vector2[] around)
        {
            k.Use(look);
            Vector2 middle = Vector2.zero;
            for (int i = 0; i < around.Length; i++)
            {
                middle += around[i] / around.Length;
            }
            Vector3 at = new Vector3(x, y, z);
            Vector3 deep = new Vector3(0f, 0f, thick * 0.5f);
            for (int i = 0; i < around.Length; i++)
            {
                Vector3 a = at + (Vector3)around[i];
                Vector3 b = at + (Vector3)around[(i + 1) % around.Length];
                if (i > 0 && i < around.Length - 1)
                {
                    k.mesh.Triangle(at + (Vector3)around[0] + deep, a + deep, b + deep, Vector3.forward, look.colour);
                    k.mesh.Triangle(at + (Vector3)around[0] - deep, a - deep, b - deep, Vector3.back, look.colour);
                }
                Vector3 outward = (a + b) * 0.5f - at - (Vector3)middle;
                k.mesh.Face(a - deep, b - deep, b + deep, a + deep, outward.normalized, look.Shade(0.86f).colour);
            }
        }

        private static Vector2 P(float x, float y)
        {
            return new Vector2(x, y);
        }

        /// <summary>One piece on a hanger, with its front to the customer.</summary>
        private static void Hanging(RoomKit k, ItemDef def, float x, float rail, float z)
        {
            Look look = ColourOf(def);
            Look dark = look.Shade(0.72f);
            const float thick = 0.045f;
            float y = rail - 0.03f;
            k.Box(x - 0.004f, x + 0.004f, y - 0.03f, rail + 0.012f, z - 0.004f, z + 0.004f, RoomKit.Steel);
            switch (def.icon)
            {
                case "handbag":
                case "rucksack":
                    bool sack = def.icon == "rucksack";
                    k.Box(x - 0.09f, x - 0.078f, y - 0.24f, y, z - 0.01f, z + 0.01f, dark);
                    k.Box(x + 0.078f, x + 0.09f, y - 0.24f, y, z - 0.01f, z + 0.01f, dark);
                    k.Box(x - 0.09f, x + 0.09f, y - 0.012f, y, z - 0.01f, z + 0.01f, dark);
                    k.Soft(x - 0.12f, x + 0.12f, y - (sack ? 0.52f : 0.42f), y - 0.2f, z - 0.045f, z + 0.045f, 0.025f, look);
                    k.Box(x - 0.09f, x + 0.09f, y - (sack ? 0.48f : 0.3f), y - (sack ? 0.36f : 0.285f), z + 0.045f, z + 0.052f, dark);
                    return;
                case "trousers":
                case "shorts":
                case "skirt":
                    k.Box(x - 0.11f, x + 0.11f, y - 0.04f, y - 0.03f, z - 0.006f, z + 0.006f, RoomKit.Oak);
                    y -= 0.04f;
                    if (def.icon == "skirt")
                    {
                        bool longer = def.clothes.number == 8;
                        Plate(k, look, x, y, z, thick, P(-0.09f, 0f), P(0.09f, 0f), P(0.15f, longer ? -0.56f : -0.34f), P(-0.15f, longer ? -0.56f : -0.34f));
                    }
                    else
                    {
                        float end = def.icon == "shorts" ? -0.3f : -0.6f;
                        Plate(k, look, x, y, z, thick, P(-0.1f, 0f), P(0.1f, 0f), P(0.11f, -0.16f), P(-0.11f, -0.16f));
                        Plate(k, look, x, y, z, thick, P(-0.11f, -0.16f), P(-0.006f, -0.16f), P(-0.02f, end), P(-0.105f, end));
                        Plate(k, look, x, y, z, thick, P(0.006f, -0.16f), P(0.11f, -0.16f), P(0.105f, end), P(0.02f, end));
                    }
                    k.Box(x - 0.1f, x + 0.1f, y - 0.03f, y, z + 0.02f, z + 0.026f, dark);
                    return;
            }
            bool coat = def.icon == "coat";
            float hem = coat ? -0.62f : def.clothes.slot == ClothesSlot.Jacket ? -0.42f : -0.38f;
            Plate(k, look, x, y, z, thick, P(-0.045f, -0.02f), P(0.045f, -0.02f), P(0.105f, -0.055f), P(coat ? 0.125f : 0.1f, hem), P(coat ? -0.125f : -0.1f, hem), P(-0.105f, -0.055f));
            if (def.icon != "tanktop")
            {
                float down = def.icon == "tshirt" ? -0.19f : -0.4f;
                float aside = def.icon == "tshirt" ? 0.17f : 0.155f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Plate(k, look.Shade(0.93f), x, y, z - 0.004f, thick * 0.8f, P(s * 0.085f, -0.045f), P(s * 0.12f, -0.07f), P(s * aside, down), P(s * (aside - 0.05f), down - 0.012f), P(s * 0.088f, -0.15f));
                }
            }
            Plate(k, dark, x, y, z + 0.022f, 0.006f, P(-0.045f, -0.018f), P(0.045f, -0.018f), P(0f, def.clothes.slot == ClothesSlot.Jacket ? -0.12f : -0.06f));
            if (def.clothes.slot == ClothesSlot.Jacket || def.clothes.number == 3 || def.clothes.number == 4)
            {
                k.Box(x - 0.004f, x + 0.004f, y + hem + 0.01f, y - 0.08f, z + 0.022f, z + 0.027f, dark);
            }
            else if (def.clothes.number == 7)
            {
                for (float line = -0.12f; line > hem + 0.03f; line -= 0.07f)
                {
                    k.Box(x - 0.098f, x + 0.098f, y + line - 0.012f, y + line + 0.012f, z + 0.022f, z + 0.026f, RoomKit.White);
                }
            }
        }

        /// <summary>Hats, glasses, shoes and jewellery lie on a small board.</summary>
        private static void Lying(RoomKit k, ItemDef def, float x, float y, float z)
        {
            Look look = ColourOf(def);
            Look dark = look.Shade(0.72f);
            switch (def.icon)
            {
                case "cap":
                    k.Round(x, y, z, 0.075f, 0.07f, 0.05f, look, 12, false);
                    k.Round(x, y + 0.05f, z, 0.07f, 0.03f, 0.035f, look, 12);
                    k.Box(x - 0.055f, x + 0.055f, y + 0.004f, y + 0.012f, z + 0.05f, z + 0.13f, dark);
                    return;
                case "beanie":
                    k.Round(x, y, z, 0.078f, 0.078f, 0.04f, dark, 12, false);
                    k.Round(x, y + 0.04f, z, 0.074f, 0.03f, 0.075f, look, 12);
                    return;
                case "headband":
                    k.Round(x, y, z, 0.07f, 0.07f, 0.045f, look, 14, false, false, true);
                    return;
                case "hat":
                    k.Round(x, y, z, 0.125f, 0.12f, 0.012f, look, 16);
                    k.Round(x, y + 0.012f, z, 0.075f, 0.065f, 0.075f, look, 14);
                    k.Round(x, y + 0.012f, z, 0.077f, 0.076f, 0.018f, dark, 14, false);
                    return;
                case "glasses":
                case "sunglasses":
                    for (int s = -1; s <= 1; s += 2)
                    {
                        k.Box(x + s * 0.036f - 0.03f, x + s * 0.036f + 0.03f, y + 0.01f, y + 0.055f, z, z + 0.006f, look);
                        k.Box(x + s * 0.036f - 0.023f, x + s * 0.036f + 0.023f, y + 0.017f, y + 0.048f, z + 0.006f, z + 0.008f, def.icon == "glasses" ? new Look(206, 222, 228) : RoomKit.Black);
                        k.Box(x + s * 0.066f - 0.003f, x + s * 0.066f + 0.003f, y + 0.036f, y + 0.046f, z - 0.09f, z, look);
                    }
                    k.Box(x - 0.008f, x + 0.008f, y + 0.036f, y + 0.046f, z, z + 0.006f, look);
                    return;
                case "shoe":
                case "boot":
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float at = x + s * 0.05f;
                        k.Box(at - 0.036f, at + 0.036f, y, y + 0.014f, z - 0.09f, z + 0.1f, dark);
                        k.Soft(at - 0.033f, at + 0.033f, y + 0.014f, y + 0.055f, z - 0.085f, z + 0.095f, 0.015f, look);
                        k.Soft(at - 0.033f, at + 0.033f, y + 0.03f, y + (def.icon == "boot" ? 0.19f : 0.085f), z - 0.085f, z - 0.005f, 0.012f, look);
                    }
                    return;
                default:
                    // Jewellery lies on a little cushion.
                    k.Soft(x - 0.06f, x + 0.06f, y, y + 0.035f, z - 0.045f, z + 0.045f, 0.012f, new Look(62, 52, 74, RoomSkin.Fabric));
                    k.Round(x, y + 0.036f, z, 0.034f, 0.034f, 0.008f, new Look(look.colour.r, look.colour.g, look.colour.b, RoomSkin.Metal), 14, false, false, true);
                    k.Box(x - 0.01f, x + 0.01f, y + 0.036f, y + 0.05f, z + 0.026f, z + 0.044f, look);
                    return;
            }
        }

        // ---------------------------------------------------------------- the fitting room

        private static void Cabin(RoomKit k)
        {
            const float w = 0.6f;
            Look wood = RoomKit.Oak;
            Look curtain = new Look(134, 52, 62, RoomSkin.Fabric);
            k.Shadow(-w, w, -w, w);
            k.Box(-w, w, 0f, CabinTop, -w, -w + 0.03f, wood, false, Faces.Bottom);
            k.Box(-w, -w + 0.03f, 0f, CabinTop, -w + 0.03f, w, wood, false, Faces.Bottom);
            k.Box(w - 0.03f, w, 0f, CabinTop, -w + 0.03f, w, wood, false, Faces.Bottom);
            k.Box(-w, w, CabinTop - 0.14f, CabinTop, w - 0.04f, w, wood);
            Tag(k, "Fitting room", new Vector3(0f, CabinTop - 0.07f, w + 0.004f), new Vector2(0.9f, 0.09f), Light);
            // Half of it is a curtain in folds, the other half shows the mirror inside.
            const int folds = 9;
            for (int i = 0; i < folds; i++)
            {
                float x0 = -w + 0.035f + i * 0.075f;
                float z = w - 0.1f + (i % 2 == 0 ? 0.022f : 0f);
                k.Box(x0, x0 + 0.077f, 0.12f, CabinTop - 0.14f, z - 0.02f, z, i % 2 == 0 ? curtain : curtain.Shade(0.86f));
            }
            k.Box(0.1f, w - 0.06f, 0.35f, 1.85f, -w + 0.03f, -w + 0.045f, RoomKit.Chrome);
            k.Box(0.13f, w - 0.09f, 0.38f, 1.82f, -w + 0.045f, -w + 0.05f, new Look(186, 206, 214));
            k.Box(-w + 0.03f, w - 0.03f, 0f, 0.012f, -w + 0.03f, w, new Look(108, 100, 112, RoomSkin.Carpet), false, Faces.Bottom);
            // A mirror on the outside as well, to see it from a distance.
            k.Box(w, w + 0.012f, 0.3f, 1.85f, -0.32f, 0.32f, RoomKit.Chrome);
            k.Box(w + 0.012f, w + 0.016f, 0.33f, 1.82f, -0.29f, 0.29f, new Look(186, 206, 214));
        }

        // ---------------------------------------------------------------- the self-checkout

        private static void Checkout(RoomKit k)
        {
            Look body = new Look(226, 228, 226);
            Look green = new Look(62, 116, 106);
            k.Shadow(-0.34f, 0.34f, -0.22f, 0.22f);
            k.Box(-0.35f, 0.35f, 0f, 0.86f, -0.22f, 0.2f, body, false, Faces.Bottom);
            k.Box(-0.36f, 0.36f, 0.86f, 0.9f, -0.24f, 0.24f, green);
            // The scanner glass, the bag stand and the screen look at the customer.
            k.Box(-0.02f, 0.26f, 0.9f, 0.906f, -0.06f, 0.18f, RoomKit.Black);
            k.Glow(0.02f, 0.22f, 0.906f, 0.908f, 0.05f, 0.065f, new Look(226, 60, 48));
            k.Box(-0.31f, -0.08f, 0.9f, 0.92f, -0.14f, 0.16f, RoomKit.Steel);
            k.Box(-0.2f, -0.17f, 0.9f, 1.2f, -0.2f, -0.17f, RoomKit.Steel);
            k.Box(-0.02f, 0.02f, 0.9f, 1.08f, -0.18f, -0.14f, RoomKit.Black);
            k.Box(-0.19f, 0.19f, 1.06f, 1.34f, -0.18f, -0.14f, RoomKit.Black);
            k.Glow(-0.17f, 0.17f, 1.08f, 1.32f, -0.14f, -0.136f, new Look(214, 234, 228));
            Tag(k, "Scan here", new Vector3(0f, 1.25f, -0.133f), new Vector2(0.28f, 0.05f), SignTexts.Ink(TagInk));
            Tag(k, "Card only", new Vector3(0f, 1.15f, -0.133f), new Vector2(0.28f, 0.035f), SignTexts.Ink(TagInk));
            k.Box(0.27f, 0.34f, 0.9f, 1.02f, 0.02f, 0.06f, RoomKit.Black);
            Tag(k, "Self-checkout", new Vector3(0f, 0.6f, 0.205f), new Vector2(0.6f, 0.1f), SignTexts.Ink(TagInk));
            k.Round(0f, 1.34f, -0.16f, 0.018f, 0.018f, 0.08f, new Look(90, 200, 120), 8, true, true);
        }
    }
}
