using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies.Scene
{
    /// <summary>
    /// The mesh of one stall: a wooden table, a striped awning in the colours of the company, its name and logo on the front, and trays with what is for sale
    /// and a card with the price. A free stall has a grey awning and says so.
    /// </summary>
    public static class StallMesh
    {
        public const float PoleX = 1.17f;
        public const float BackZ = -1.45f;
        public const float BackTop = 2.2f;

        private const float FrontTop = 2.62f;
        private const float RoofFront = 1f;
        private const float RoofBack = -1.58f;
        private const float RoofHalf = 1.36f;
        private const int Stripes = 8;
        private const int Columns = MarketPlan.Places / 2;
        private const float ColumnWidth = 0.58f;
        private const float Step = 0.14f;
        private const int MostSeen = 8;

        private static readonly Color32 Wood = new Color32(150, 112, 74, 0);
        private static readonly Color32 DarkWood = new Color32(104, 76, 50, 0);
        private static readonly Color32 Cream = new Color32(238, 232, 214, 0);
        private static readonly Color32 Grey = new Color32(148, 152, 150, 0);
        private static readonly Color32 Ink = new Color32(36, 38, 46, 255);
        private static readonly Color32 PriceInk = new Color32(150, 40, 34, 255);

        public static GameObject Make(Transform parent, int stall, StallLook look)
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(MarketPlan.At(stall), MarketPlan.Yaw(stall));
            Frame(m, stall, look.rented);
            Roof(m, look);
            for (int p = 0; look.rented && look.items != null && p < look.items.Length; p++)
            {
                Tray(m, p, Items.At(look.items[p] - 1), look.amounts[p], look.prices[p]);
            }
            GameObject go = new GameObject("Stall " + (stall + 1));
            go.transform.SetParent(parent, false);
            Renderer seen = IslandWorld.MeshObject(go.transform, "Stall", m.ToMesh("Stall"), IslandWorld.Material, true).GetComponent<Renderer>();
            SignTexts texts = new SignTexts(m.texts);
            texts.Step(m.texts.Count);
            Renderer letters = texts.ToObject(go.transform).GetComponent<Renderer>();
            LODGroup far = go.AddComponent<LODGroup>();
            far.SetLODs(new[] { new LOD(0.012f, new[] { seen, letters }) });
            far.RecalculateBounds();
            return go;
        }

        private static void Frame(CityMesh m, int stall, bool rented)
        {
            const float w = MarketPlan.HalfWidth;
            const float d = MarketPlan.HalfDeep;
            m.Box(new Vector3(-w, 0f, -d), new Vector3(w, MarketPlan.TableTop - 0.05f, d), DarkWood, false, Faces.Bottom | Faces.Top);
            // Upright boards on the front.
            for (int i = 0; i < 6; i++)
            {
                float x = -w + 0.04f + i * 0.4f;
                m.Box(new Vector3(x, 0.06f, d), new Vector3(x + 0.32f, MarketPlan.TableTop - 0.1f, d + 0.012f), Wood, false, Faces.Back);
            }
            m.Box(new Vector3(-w - 0.04f, MarketPlan.TableTop - 0.05f, -d - 0.03f), new Vector3(w + 0.04f, MarketPlan.TableTop, d + 0.03f), Wood);
            if (rented)
            {
                m.Box(new Vector3(-w, MarketPlan.TableTop, -d), new Vector3(w, MarketPlan.TableTop + Step, -0.02f), Wood, false, Faces.Bottom);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                m.Box(new Vector3(s * PoleX - 0.03f, MarketPlan.TableTop, d - 0.08f), new Vector3(s * PoleX + 0.03f, RoofAt(d - 0.05f), d - 0.02f), Wood, false, Faces.Bottom);
                m.Box(new Vector3(s * PoleX - 0.03f, 0f, BackZ - 0.03f), new Vector3(s * PoleX + 0.03f, RoofAt(BackZ), BackZ + 0.03f), Wood, false, Faces.Bottom);
            }
            m.Text((stall + 1).ToString(), new Vector3(-0.98f, 0.34f, d + 0.016f), 0f, new Vector2(0.3f, 0.2f), new Color32(238, 232, 214, 255));
        }

        /// <summary>The height of the cloth: it goes up towards the customers.</summary>
        private static float RoofAt(float z)
        {
            return Mathf.Lerp(BackTop, FrontTop, (z - RoofBack) / (RoofFront - RoofBack));
        }

        private static void Roof(CityMesh m, StallLook look)
        {
            Color32 main = look.rented ? ShopFronts.Matt(CompanyLogos.Colour(look.colour)) : Grey;
            // A white company gets stripes in the colour of its letters, or nothing would be seen of them.
            Color32 other = look.rented && Light(main) ? ShopFronts.Matt(CompanyLogos.Colour(look.colourB)) : Cream;
            float each = 2f * RoofHalf / Stripes;
            for (int i = 0; i < Stripes; i++)
            {
                float x0 = -RoofHalf + i * each;
                float x1 = x0 + each;
                Vector3 a = new Vector3(x0, BackTop, RoofBack);
                Vector3 b = new Vector3(x1, BackTop, RoofBack);
                Vector3 c = new Vector3(x1, FrontTop, RoofFront);
                Vector3 d = new Vector3(x0, FrontTop, RoofFront);
                Color32 colour = i % 2 == 0 ? main : other;
                m.Face(a, b, c, d, Vector3.up, colour);
                m.Face(a, b, c, d, Vector3.down, colour);
                // The edge that hangs down at the back.
                Vector3 low = Vector3.down * 0.16f;
                m.Face(a, b, b + low, a + low, Vector3.back, colour);
                m.Face(a, b, b + low, a + low, Vector3.forward, colour);
            }
            m.Box(new Vector3(-RoofHalf, FrontTop - 0.36f, RoofFront - 0.02f), new Vector3(RoofHalf, FrontTop + 0.02f, RoofFront + 0.02f), main);
            float middle = FrontTop - 0.17f;
            if (!look.rented)
            {
                m.Text("For rent", new Vector3(0f, middle, RoofFront + 0.026f), 0f, new Vector2(2.2f, 0.22f), Color.white);
                return;
            }
            Color32 ink = CompanyLogos.Colour(look.colourB);
            m.Text(look.name, new Vector3(-0.17f, middle, RoofFront + 0.026f), 0f, new Vector2(2f * RoofHalf - 0.6f, 0.22f), SignTexts.Ink(ink));
            ShopFronts.Logo(m, new Vector3(RoofHalf - 0.24f, middle, RoofFront + 0.026f), 0.14f, look.icon, ShopFronts.Matt(ink));
        }

        private static bool Light(Color32 c)
        {
            return c.r + c.g + c.b > 660;
        }

        /// <summary>One of the eight places: four in front and four behind them, a step higher. The first is at the left of who stands before the stall.</summary>
        private static void Tray(CityMesh m, int place, ItemDef def, int amount, int price)
        {
            if (def == null)
            {
                return;
            }
            bool back = place >= Columns;
            float x = (Columns * 0.5f - 0.5f - place % Columns) * ColumnWidth;
            float y = MarketPlan.TableTop + (back ? Step : 0f);
            float z = back ? -0.26f : 0.24f;
            const float hw = 0.26f;
            const float hd = 0.2f;
            m.Box(new Vector3(x - hw, y, z - hd), new Vector3(x + hw, y + 0.012f, z + hd), DarkWood, false, Faces.Bottom);
            m.Box(new Vector3(x - hw, y, z + hd - 0.014f), new Vector3(x + hw, y + 0.045f, z + hd), Wood, false, Faces.Bottom);
            m.Box(new Vector3(x - hw, y, z - hd), new Vector3(x + hw, y + 0.045f, z - hd + 0.014f), Wood, false, Faces.Bottom);
            m.Box(new Vector3(x - hw, y, z - hd), new Vector3(x - hw + 0.014f, y + 0.045f, z + hd), Wood, false, Faces.Bottom);
            m.Box(new Vector3(x + hw - 0.014f, y, z - hd), new Vector3(x + hw, y + 0.045f, z + hd), Wood, false, Faces.Bottom);
            for (int n = 0; n < Mathf.Min(amount, MostSeen); n++)
            {
                Thing(m, def, new Vector3(x + 0.18f - n % 4 * 0.12f, y + 0.012f, z + (n < 4 ? 0.09f : -0.09f)));
            }
            // The card: on the edge of the table for the front row, on the step for the other.
            float front = back ? -0.02f : MarketPlan.HalfDeep + 0.03f;
            float low = back ? MarketPlan.TableTop + 0.02f : MarketPlan.TableTop - 0.13f;
            m.Box(new Vector3(x - 0.25f, low, front), new Vector3(x + 0.25f, low + 0.115f, front + 0.008f), Cream, false, Faces.Back);
            m.Text(def.name, new Vector3(x, low + 0.082f, front + 0.011f), 0f, new Vector2(0.46f, 0.042f), SignTexts.Ink(Ink));
            m.Text(Money.Format(price), new Vector3(x, low + 0.032f, front + 0.011f), 0f, new Vector2(0.46f, 0.052f), SignTexts.Ink(amount > 0 ? PriceInk : Ink));
        }

        /// <summary>One thing in a tray, in the colour of the item.</summary>
        private static void Thing(CityMesh m, ItemDef def, Vector3 at)
        {
            Color32 colour = ColorUtility.TryParseHtmlString(def.colour, out Color parsed) ? (Color32)parsed : new Color32(150, 150, 150, 0);
            colour = ShopFronts.Matt(colour);
            Color32 dark = new Color32((byte)(colour.r * 3 / 4), (byte)(colour.g * 3 / 4), (byte)(colour.b * 3 / 4), 0);
            switch (def.icon)
            {
                case "bottle":
                    m.Post(at, 0.035f, 0.15f, colour, 7);
                    m.Post(at + Vector3.up * 0.15f, 0.014f, 0.055f, dark, 6);
                    break;
                case "can":
                    m.Post(at, 0.036f, 0.12f, colour, 8);
                    break;
                case "cup":
                    m.Post(at, 0.036f, 0.1f, colour, 8);
                    break;
                case "egg":
                    m.Post(at, 0.024f, 0.035f, colour, 7);
                    m.Post(at + Vector3.up * 0.035f, 0.016f, 0.018f, colour, 7);
                    break;
                case "apple":
                    m.Post(at, 0.034f, 0.025f, dark, 7);
                    m.Post(at + Vector3.up * 0.025f, 0.043f, 0.045f, colour, 7);
                    break;
                case "pie":
                    m.Post(at, 0.056f, 0.035f, new Color32(196, 146, 84, 0), 9);
                    m.Post(at + Vector3.up * 0.035f, 0.045f, 0.012f, colour, 9);
                    break;
                case "cheese":
                    m.Post(at, 0.054f, 0.055f, colour, 9);
                    break;
                case "bread":
                    m.Box(at + new Vector3(-0.045f, 0f, -0.075f), at + new Vector3(0.045f, 0.05f, 0.075f), colour, false, Faces.Bottom);
                    m.Box(at + new Vector3(-0.034f, 0.05f, -0.062f), at + new Vector3(0.034f, 0.07f, 0.062f), colour, false, Faces.Bottom);
                    break;
                case "root":
                    m.Box(at + new Vector3(-0.022f, 0f, -0.07f), at + new Vector3(0.022f, 0.042f, 0.06f), colour, false, Faces.Bottom);
                    m.Box(at + new Vector3(-0.01f, 0.012f, -0.095f), at + new Vector3(0.01f, 0.032f, -0.07f), new Color32(84, 132, 62, 0), false, Faces.Bottom);
                    break;
                case "sandwich":
                    m.Box(at + new Vector3(-0.045f, 0f, -0.06f), at + new Vector3(0.045f, 0.022f, 0.06f), new Color32(214, 176, 118, 0), false, Faces.Bottom);
                    m.Box(at + new Vector3(-0.047f, 0.022f, -0.062f), at + new Vector3(0.047f, 0.034f, 0.062f), colour);
                    m.Box(at + new Vector3(-0.045f, 0.034f, -0.06f), at + new Vector3(0.045f, 0.056f, 0.06f), new Color32(214, 176, 118, 0), false, Faces.Bottom);
                    break;
                case "sack":
                    m.Box(at + new Vector3(-0.045f, 0f, -0.04f), at + new Vector3(0.045f, 0.13f, 0.04f), colour, false, Faces.Bottom);
                    m.Box(at + new Vector3(-0.02f, 0.13f, -0.02f), at + new Vector3(0.02f, 0.155f, 0.02f), dark, false, Faces.Bottom);
                    break;
                case "carton":
                    m.Box(at + new Vector3(-0.036f, 0f, -0.036f), at + new Vector3(0.036f, 0.16f, 0.036f), colour, false, Faces.Bottom);
                    m.Box(at + new Vector3(-0.036f, 0.16f, -0.008f), at + new Vector3(0.036f, 0.19f, 0.008f), dark, false, Faces.Bottom);
                    break;
                default:
                    m.Box(at + new Vector3(-0.045f, 0f, -0.055f), at + new Vector3(0.045f, 0.08f, 0.055f), colour, false, Faces.Bottom);
                    break;
            }
        }
    }
}
