using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>Small things that make a room look used. None of them is solid, except plants and boxes on the floor.</summary>
    public sealed partial class RoomKit
    {
        public void Plant(float x, float y, float z, float size)
        {
            Begin(x, y, z, x * 77f + z * 31f);
            Shadow(-0.09f * size, 0.09f * size, -0.09f * size, 0.09f * size, 0.12f * size);
            Round(0f, 0f, 0f, 0.12f * size, 0.17f * size, 0.3f * size, new Look(188, 100, 70), 10, false);
            Round(0f, 0.27f * size, 0f, 0.19f * size, 0.19f * size, 0.04f * size, new Look(170, 86, 58), 10, false);
            Round(0f, 0.27f * size, 0f, 0.16f * size, 0.16f * size, 0.01f, new Look(70, 52, 40), 8);
            Look leaf = new Look(78, 138, 72);
            for (int i = 0; i < 13; i++)
            {
                float a = i * 2.4f;
                float reach = (0.18f + 0.03f * i % 0.16f) * size;
                float high = (0.95f - 0.045f * i) * size;
                Look c = leaf.Shade(0.85f + 0.05f * (i % 5));
                Use(c);
                Vector3 root = new Vector3(0f, 0.28f * size, 0f);
                Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 side = new Vector3(-way.z, 0f, way.x) * 0.075f * size;
                Vector3 mid = root + way * reach * 0.75f + Vector3.up * (high - 0.28f * size) * 0.75f;
                Vector3 tip = root + way * reach * 1.9f + Vector3.up * (high - 0.28f * size) * 0.92f;
                Vector3 fold = Vector3.up * 0.02f * size;
                mesh.Triangle(mid - side, mid + fold, tip, Vector3.up, c.colour);
                mesh.Triangle(mid + fold, mid + side, tip, Vector3.up, c.colour);
                mesh.Triangle(mid - side, mid + side, tip, Vector3.down, c.Shade(0.75f).colour);
                mesh.Triangle(mid - side, mid + side, root, Vector3.up - way, c.colour);
                mesh.Triangle(mid - side, mid + side, root, way - Vector3.up, c.Shade(0.75f).colour);
            }
            if (size > 0.7f)
            {
                Block(-0.14f * size, 0.14f * size, 0f, 0.6f * size, -0.14f * size, 0.14f * size);
            }
            End();
        }

        /// <summary>A picture on a wall along x; <paramref name="inward"/> is the way into the room.</summary>
        public void Picture(float x, float y, float z, float width, float height, float inward, Look low, Look high)
        {
            PictureAt(x, y, z, inward > 0f ? 0f : 180f, width, height, low, high);
        }

        /// <summary>A painting of a flat land with a sky, a sun and some trees, or a portrait when it is taller than wide.</summary>
        public void PictureAt(float x, float y, float z, float turn, float width, float height, Look low, Look high)
        {
            Begin(x, y, z, turn);
            float w = width * 0.5f;
            float h = height * 0.5f;
            Box(-w, w, -h, h, 0f, 0.03f, DarkWood, false, Faces.Back);
            Box(-w + 0.03f, w - 0.03f, -h + 0.03f, h - 0.03f, 0.03f, 0.032f, new Look(236, 230, 214), false, Faces.Back);
            float a = w - 0.07f;
            float b = h - 0.07f;
            float line = -b + b * 0.75f;
            Box(-a, a, -b, line, 0.032f, 0.034f, low, false, Faces.Back);
            Box(-a, a, line, b, 0.032f, 0.034f, high, false, Faces.Back);
            if (width >= height)
            {
                Box(-a * 0.5f, a * 0.1f, line - b * 0.12f, line, 0.034f, 0.036f, low.Shade(1.3f), false, Faces.Back);
                Box(a * 0.35f, a * 0.62f, b * 0.35f, b * 0.35f + a * 0.27f > b ? b * 0.9f : b * 0.35f + a * 0.27f, 0.034f, 0.036f, high.Shade(1.25f), false, Faces.Back);
                for (int i = 0; i < 4; i++)
                {
                    float tx = -a + a * 2f * (0.12f + 0.22f * i);
                    Box(tx - a * 0.05f, tx + a * 0.05f, line, line + b * (0.25f + 0.1f * (i % 2)), 0.034f, 0.036f, low.Shade(0.65f), false, Faces.Back);
                }
            }
            else
            {
                Box(-a * 0.55f, a * 0.55f, -b, line + b * 0.1f, 0.034f, 0.036f, low.Shade(0.6f), false, Faces.Back);
                Box(-a * 0.26f, a * 0.26f, line + b * 0.1f, line + b * 0.72f, 0.034f, 0.037f, new Look(222, 178, 146), false, Faces.Back);
                Box(-a * 0.3f, a * 0.3f, line + b * 0.62f, line + b * 0.86f, 0.036f, 0.039f, low.Shade(0.45f), false, Faces.Back);
            }
            End();
        }

        public void Clock(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                float b = a + Mathf.PI / 6f;
                Vector3 pa = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 pb = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f);
                Use(Black);
                mesh.Face(pa * 0.15f + Vector3.forward * 0.035f, pb * 0.15f + Vector3.forward * 0.035f, pb * 0.17f, pa * 0.17f, Vector3.forward, Black.colour);
                Use(White);
                mesh.Triangle(Vector3.forward * 0.03f, pa * 0.15f + Vector3.forward * 0.03f, pb * 0.15f + Vector3.forward * 0.03f, Vector3.forward, White.colour);
            }
            Box(-0.005f, 0.005f, 0f, 0.11f, 0.031f, 0.034f, Black);
            Box(0f, 0.075f, -0.006f, 0.006f, 0.031f, 0.034f, Black);
            End();
        }

        public void Mug(float x, float y, float z, Look look)
        {
            Round(x, y, z, 0.032f, 0.036f, 0.08f, look, 8, false);
            Round(x, y + 0.066f, z, 0.034f, 0.034f, 0.001f, new Look(74, 46, 32), 8);
            Box(x + 0.034f, x + 0.052f, y + 0.02f, y + 0.06f, z - 0.005f, z + 0.005f, look);
        }

        public void Plate(float x, float y, float z, Look food)
        {
            Round(x, y, z, 0.07f, 0.115f, 0.015f, White, 12);
            Soft(x - 0.05f, x + 0.05f, y + 0.015f, y + 0.05f, z - 0.04f, z + 0.04f, 0.02f, food);
        }

        public void Bottles(float x, float y, float z, int count, int seed)
        {
            System.Random random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                Look c = i % 3 == 0 ? new Look(70, 112, 70) : i % 3 == 1 ? new Look(150, 86, 46) : new Look(206, 214, 210);
                float high = 0.14f + (float)random.NextDouble() * 0.08f;
                Round(x + i * 0.09f, y, z, 0.032f, 0.032f, high, c, 8, false);
                Round(x + i * 0.09f, y + high, z, 0.032f, 0.012f, 0.05f, c, 8, false);
                Round(x + i * 0.09f, y + high + 0.05f, z, 0.012f, 0.012f, 0.04f, c.Shade(0.7f), 6);
            }
        }

        /// <summary>A small pile of books.</summary>
        public void Books(float x, float y, float z, float turn, int count, int seed)
        {
            System.Random random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                Begin(x, y + i * 0.028f, z, turn + (float)random.NextDouble() * 24f - 12f);
                Box(-0.08f, 0.08f, 0f, 0.026f, -0.11f, 0.11f, BookColour(random), false, Faces.Bottom);
                Box(-0.076f, 0.081f, 0.005f, 0.021f, -0.111f, 0.111f, White, false, Faces.Bottom | Faces.Top | Faces.Left);
                End();
            }
        }

        public void Papers(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Box(-0.105f, 0.105f, 0f, 0.012f, -0.148f, 0.148f, White, false, Faces.Bottom);
            Box(-0.08f, 0.05f, 0.012f, 0.013f, 0.08f, 0.1f, new Look(120, 120, 126), false, Faces.Bottom | Faces.Sides);
            for (int i = 0; i < 4; i++)
            {
                Box(-0.08f, 0.08f, 0.012f, 0.013f, 0.04f - i * 0.035f, 0.05f - i * 0.035f, new Look(176, 176, 178), false, Faces.Bottom | Faces.Sides);
            }
            Box(0.13f, 0.14f, 0f, 0.01f, -0.07f, 0.07f, new Look(40, 70, 140));
            End();
        }

        /// <summary>A screen with a keyboard; the screen looks where the turn says.</summary>
        public void Computer(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Round(0f, 0f, 0f, 0.1f, 0.09f, 0.012f, Black, 10);
            Box(-0.02f, 0.02f, 0.01f, 0.2f, -0.02f, 0.005f, Black);
            Soft(-0.27f, 0.27f, 0.14f, 0.48f, -0.015f, 0.02f, 0.008f, Black);
            Glow(-0.255f, 0.255f, 0.16f, 0.465f, 0.02f, 0.023f, new Look(112, 160, 192));
            Glow(-0.23f, 0.1f, 0.4f, 0.43f, 0.023f, 0.025f, new Look(230, 240, 246));
            Glow(-0.23f, 0.2f, 0.24f, 0.36f, 0.023f, 0.025f, new Look(176, 206, 222));
            Soft(-0.2f, 0.2f, 0f, 0.018f, 0.16f, 0.29f, 0.006f, new Look(64, 64, 70));
            Soft(0.25f, 0.31f, 0f, 0.025f, 0.18f, 0.28f, 0.012f, Black);
            End();
        }

        public void Vase(float x, float y, float z, Look pot, Look flower)
        {
            Round(x, y, z, 0.03f, 0.05f, 0.09f, pot, 8, false);
            Round(x, y + 0.09f, z, 0.05f, 0.025f, 0.06f, pot, 8, false);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.26f;
                float dx = Mathf.Cos(a) * 0.06f;
                float dz = Mathf.Sin(a) * 0.06f;
                float top = y + 0.26f + 0.03f * (i % 2);
                Use(new Look(84, 130, 70));
                mesh.Triangle(new Vector3(x - 0.004f, y + 0.14f, z), new Vector3(x + 0.004f, y + 0.14f, z), new Vector3(x + dx, top, z + dz), Vector3.forward, new Color32(84, 130, 70, 0));
                mesh.Triangle(new Vector3(x - 0.004f, y + 0.14f, z), new Vector3(x + 0.004f, y + 0.14f, z), new Vector3(x + dx, top, z + dz), Vector3.back, new Color32(84, 130, 70, 0));
                Round(x + dx, top - 0.01f, z + dz, 0.012f, 0.032f, 0.03f, flower, 6);
            }
        }

        public void FruitBowl(float x, float y, float z)
        {
            Round(x, y, z, 0.06f, 0.14f, 0.07f, Oak, 12, false);
            Round(x, y + 0.045f, z, 0.12f, 0.12f, 0.005f, DarkWood, 10);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.26f;
                Look fruit = i % 2 == 0 ? new Look(196, 58, 44) : new Look(230, 158, 46);
                Round(x + Mathf.Cos(a) * 0.065f, y + 0.045f, z + Mathf.Sin(a) * 0.065f, 0.025f, 0.042f, 0.035f, fruit, 8, false);
                Round(x + Mathf.Cos(a) * 0.065f, y + 0.08f, z + Mathf.Sin(a) * 0.065f, 0.042f, 0.018f, 0.032f, fruit, 8);
            }
        }

        public void Carton(float x, float y, float z, float width, float height, float depth)
        {
            float w = width * 0.5f;
            float d = depth * 0.5f;
            Look card = new Look(190, 148, 100);
            Box(x - w, x + w, y, y + height, z - d, z + d, card, false, Faces.Bottom);
            Box(x - w * 0.12f, x + w * 0.12f, y + height, y + height + 0.002f, z - d, z + d, card.Shade(1.18f), false, Faces.Bottom);
            Box(x - w * 0.12f, x + w * 0.12f, y + height * 0.72f, y + height, z + d, z + d + 0.002f, card.Shade(1.18f), false, Faces.Back);
            Box(x + w * 0.3f, x + w * 0.8f, y + height * 0.2f, y + height * 0.5f, z + d, z + d + 0.002f, White, false, Faces.Back);
        }

        public void Crate(float x, float y, float z, float width, float height, float depth)
        {
            float w = width * 0.5f;
            float d = depth * 0.5f;
            Box(x - w + 0.02f, x + w - 0.02f, y, y + height - 0.02f, z - d + 0.02f, z + d - 0.02f, DarkWood, false, Faces.Bottom);
            for (int i = 0; i < 3; i++)
            {
                float a = y + height * i / 3f + 0.01f;
                Box(x - w, x + w, a, a + height / 3f - 0.025f, z - d, z + d, Pine, false, Faces.Bottom);
            }
            Box(x - w - 0.008f, x - w + 0.05f, y, y + height, z - d - 0.008f, z + d + 0.008f, Pine.Shade(0.86f), false, Faces.Bottom);
            Box(x + w - 0.05f, x + w + 0.008f, y, y + height, z - d - 0.008f, z + d + 0.008f, Pine.Shade(0.86f), false, Faces.Bottom);
        }

        /// <summary>A radiator under a window, its back at the wall.</summary>
        public void Radiator(float x, float y, float z, float turn, float width)
        {
            Begin(x, y, z, turn);
            float w = width * 0.5f;
            int ribs = Mathf.Max(3, Mathf.RoundToInt(width / 0.09f));
            for (int i = 0; i < ribs; i++)
            {
                float a = -w + (i + 0.5f) * width / ribs;
                Soft(a - 0.036f, a + 0.036f, 0.14f, 0.68f, 0.04f, 0.13f, 0.02f, White);
            }
            Box(-w, w, 0.18f, 0.22f, 0.06f, 0.1f, White.Shade(0.9f));
            Box(-w, w, 0.6f, 0.64f, 0.06f, 0.1f, White.Shade(0.9f));
            Round(w + 0.04f, 0f, 0.08f, 0.012f, 0.012f, 0.2f, Chrome, 5);
            End();
        }

        /// <summary>Hooks with coats on a wall.</summary>
        public void Coats(float x, float y, float z, float turn, int count, int seed)
        {
            Begin(x, y, z, turn);
            float w = count * 0.12f;
            Box(-w, w, 1.62f, 1.72f, 0f, 0.025f, DarkWood, false, Faces.Back);
            System.Random random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float a = -w + 0.12f + i * 0.24f;
                Box(a - 0.01f, a + 0.01f, 1.64f, 1.66f, 0.025f, 0.09f, Brass);
                if (random.Next(4) > 0)
                {
                    Look c = new Look(BookColour(random).colour, RoomSkin.Fabric);
                    Soft(a - 0.12f, a + 0.12f, 0.95f, 1.64f, 0.02f, 0.13f, 0.05f, c);
                    Soft(a - 0.16f, a - 0.09f, 1.02f, 1.56f, 0.03f, 0.11f, 0.03f, c.Shade(0.88f));
                    Soft(a + 0.09f, a + 0.16f, 1.02f, 1.56f, 0.03f, 0.11f, 0.03f, c.Shade(0.88f));
                }
            }
            End();
        }

        public void Shoes(float x, float y, float z, float turn, Look look)
        {
            Begin(x, y, z, turn);
            for (int s = -1; s <= 1; s += 2)
            {
                Soft(s * 0.06f - 0.04f, s * 0.06f + 0.04f, FloorLift, 0.06f, -0.12f, 0.14f, 0.025f, look);
                Soft(s * 0.06f - 0.035f, s * 0.06f + 0.035f, 0.05f, 0.11f, -0.12f, 0f, 0.02f, look);
            }
            End();
        }

        public void Mirror(float x, float y, float z, float turn, float width, float height)
        {
            Begin(x, y, z, turn);
            float w = width * 0.5f;
            Soft(-w, w, 0f, height, 0f, 0.03f, 0.01f, Brass);
            Box(-w + 0.04f, w - 0.04f, 0.04f, height - 0.04f, 0.03f, 0.033f, new Look(182, 200, 208, RoomSkin.Metal), false, Faces.Back);
            End();
        }

        /// <summary>A pin board with notes.</summary>
        public void PinBoard(float x, float y, float z, float turn, float width, float height, int seed)
        {
            Begin(x, y, z, turn);
            float w = width * 0.5f;
            Box(-w, w, 0f, height, 0f, 0.025f, Oak, false, Faces.Back);
            Box(-w + 0.04f, w - 0.04f, 0.04f, height - 0.04f, 0.025f, 0.028f, new Look(196, 154, 104, RoomSkin.Carpet), false, Faces.Back);
            System.Random random = new System.Random(seed);
            int count = Mathf.RoundToInt(width * height * 9f);
            for (int i = 0; i < count; i++)
            {
                float px = Mathf.Lerp(-w + 0.14f, w - 0.14f, (float)random.NextDouble());
                float py = Mathf.Lerp(0.14f, height - 0.14f, (float)random.NextDouble());
                Look paper = i % 4 == 0 ? new Look(250, 224, 110) : i % 4 == 1 ? new Look(196, 220, 236) : White;
                float d = 0.028f + i * 0.0006f;
                Box(px - 0.07f, px + 0.07f, py - 0.09f, py + 0.09f, d, d + 0.001f, paper, false, Faces.Back);
                Box(px - 0.008f, px + 0.008f, py + 0.065f, py + 0.081f, d, d + 0.012f, new Look(204, 54, 46), false, Faces.Back);
            }
            End();
        }

        public void Bin(float x, float y, float z, Look look)
        {
            Round(x, y + 0.01f, z, 0.11f, 0.14f, 0.32f, look, 10, false, false, true);
            Round(x, y + 0.26f, z, 0.125f, 0.125f, 0.005f, White, 8);
        }

        public void Speaker(float x, float y, float z)
        {
            Soft(x - 0.12f, x + 0.12f, y - 0.2f, y + 0.2f, z - 0.12f, z + 0.12f, 0.02f, Black);
        }
    }
}
