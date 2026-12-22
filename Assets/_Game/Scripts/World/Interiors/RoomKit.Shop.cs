using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>What shops, offices and warehouses need: counters, shelves with goods, coolers, registers, racks, machines.</summary>
    public sealed partial class RoomKit
    {
        /// <summary>A counter along x with panels, a foot and a round top edge.</summary>
        public void Counter(float x0, float x1, float y, float z0, float z1, float height, Look body, Look top)
        {
            Begin(x0, y, z0, 0f);
            float w = x1 - x0;
            float d = z1 - z0;
            Shadow(0f, w, 0f, d, 0.14f);
            Box(0.03f, w - 0.03f, 0f, 0.1f, 0.05f, d - 0.05f, Black, false, Faces.Bottom | Faces.Top);
            Box(0f, w, 0.1f, height - 0.05f, 0f, d, body, false, Faces.Bottom | Faces.Top);
            Soft(-0.05f, w + 0.05f, height - 0.05f, height, -0.05f, d + 0.05f, 0.02f, top);
            int panels = Mathf.Max(1, Mathf.RoundToInt(w / 0.85f));
            float step = w / panels;
            for (int i = 0; i < panels; i++)
            {
                Box(step * i + 0.07f, step * (i + 1) - 0.07f, 0.2f, height - 0.17f, d, d + 0.018f, body.Shade(0.88f), false, Faces.Back);
                Box(step * i + 0.07f, step * (i + 1) - 0.07f, 0.2f, height - 0.17f, -0.018f, 0f, body.Shade(0.88f), false, Faces.Front);
            }
            Block(0f, w, 0f, height, 0f, d);
            End();
        }

        /// <summary>Shelves against a wall along x, filled with goods. <paramref name="front"/>: the way they are open.</summary>
        public void Shelf(float x0, float x1, float y, float z, float depth, float height, int levels, float front, int seed, Look wood)
        {
            Begin((x0 + x1) * 0.5f, y, z, front > 0f ? 0f : 180f);
            ShelfHere(x1 - x0, depth, height, levels, seed, wood, 0);
            End();
        }

        /// <summary>Shelves that look any way. <paramref name="goods"/>: 0 mixed, 1 food, 2 drinks, 3 books, 4 boxes, 5 bread and fruit.</summary>
        public void ShelfAt(float x, float y, float z, float turn, float width, float depth, float height, int levels, int seed, Look wood, int goods)
        {
            Begin(x, y, z, turn);
            ShelfHere(width, depth, height, levels, seed, wood, goods);
            End();
        }

        private void ShelfHere(float width, float depth, float height, int levels, int seed, Look wood, int goods)
        {
            float w = width * 0.5f;
            if (hasRoom && spot.at.y - roomMin.y < 0.05f)
            {
                Shadow(-w, w, 0f, depth, 0.13f);
            }
            Box(-w, w, 0f, height, 0f, 0.012f, wood.Shade(0.78f), false, Faces.Back);
            Box(-w, -w + 0.03f, 0f, height, 0f, depth, wood, false, Faces.Back | Faces.Bottom);
            Box(w - 0.03f, w, 0f, height, 0f, depth, wood, false, Faces.Back | Faces.Bottom);
            System.Random random = new System.Random(seed);
            float step = (height - 0.1f) / levels;
            for (int i = 0; i <= levels; i++)
            {
                float at = 0.08f + step * i;
                Box(-w + 0.02f, w - 0.02f, at - 0.03f, at, 0.01f, depth, wood, false, Faces.Back);
                if (i == levels)
                {
                    break;
                }
                // A price strip on the edge of shop shelves.
                if (goods > 0 && goods < 4)
                {
                    Box(-w + 0.03f, w - 0.03f, at - 0.032f, at + 0.004f, depth, depth + 0.006f, new Look(240, 214, 90), false, Faces.Back);
                }
                Goods(-w + 0.06f, w - 0.06f, at, 0.05f, depth - 0.02f, step - 0.08f, goods, random);
            }
            Block(-w, w, 0f, height, 0f, depth);
        }

        private void Goods(float x0, float x1, float y, float z0, float z1, float room, int goods, System.Random random)
        {
            if (goods == 3)
            {
                ShelfThings(x0, x1, y, z0, z1, room, random);
                return;
            }
            float x = x0;
            float z = z1 - 0.07f;
            while (x < x1 - 0.1f)
            {
                Look c = new Look((byte)random.Next(90, 236), (byte)random.Next(80, 214), (byte)random.Next(60, 196));
                int kind = goods == 1 ? random.Next(4) : goods == 2 ? 4 : goods == 4 ? 5 : goods == 5 ? 6 + random.Next(2) : random.Next(6);
                int count = random.Next(2, 6);
                float used = 0.1f;
                for (int i = 0; i < count && x < x1 - 0.1f; i++)
                {
                    switch (kind)
                    {
                        case 0: // tins
                            Round(x + 0.045f, y, z, 0.04f, 0.04f, Mathf.Min(0.11f, room), c, Sides);
                            Round(x + 0.045f, y + 0.02f, z, 0.041f, 0.041f, 0.06f, White, Sides, false);
                            used = 0.095f;
                            break;
                        case 1: // packets
                        case 2:
                        {
                            float high = Mathf.Min(0.24f, room) * (kind == 1 ? 1f : 0.75f);
                            Box(x, x + 0.13f, y, y + high, z0 + 0.04f, z1 - 0.03f, c, false, Faces.Bottom | Faces.Back);
                            Box(x + 0.02f, x + 0.11f, y + high * 0.45f, y + high * 0.75f, z1 - 0.03f, z1 - 0.026f, White, false, Faces.Back);
                            used = 0.137f;
                            break;
                        }
                        case 3: // jars
                            Round(x + 0.045f, y, z, 0.04f, 0.04f, Mathf.Min(0.1f, room - 0.02f), c, Sides);
                            Round(x + 0.045f, y + Mathf.Min(0.1f, room - 0.02f), z, 0.035f, 0.035f, 0.02f, new Look(196, 60, 50), Sides);
                            used = 0.1f;
                            break;
                        case 4: // bottles
                            Round(x + 0.04f, y, z, 0.035f, 0.035f, Mathf.Min(0.17f, room * 0.65f), c, Sides, false);
                            Round(x + 0.04f, y + Mathf.Min(0.17f, room * 0.65f), z, 0.035f, 0.013f, Mathf.Min(0.08f, room * 0.25f), c, Sides);
                            used = 0.085f;
                            break;
                        case 5: // boxes
                        {
                            float wide = 0.14f + (float)random.NextDouble() * 0.16f;
                            if (x + wide < x1)
                            {
                                Carton(x + wide * 0.5f, y, (z0 + z1) * 0.5f, wide, Mathf.Min(room, 0.12f + (float)random.NextDouble() * 0.16f), Mathf.Max(0.12f, z1 - z0 - 0.08f));
                            }
                            used = wide + 0.03f;
                            break;
                        }
                        case 6: // bread
                            Soft(x, x + 0.2f, y, y + 0.1f, z0 + 0.06f, z1 - 0.03f, 0.05f, new Look(204, 148, 84));
                            used = 0.22f;
                            break;
                        default: // fruit in rows
                        {
                            Look fruit = random.Next(2) == 0 ? new Look(196, 60, 46) : new Look(226, 150, 40);
                            for (float f = z0 + 0.05f; f < z1; f += 0.085f)
                            {
                                Round(x + 0.04f, y, f, 0.02f, 0.04f, 0.035f, fruit, 7, false);
                                Round(x + 0.04f, y + 0.035f, f, 0.04f, 0.018f, 0.035f, fruit, 7);
                            }
                            used = 0.085f;
                            break;
                        }
                    }
                    x += used;
                }
                x += 0.03f;
            }
        }

        /// <summary>A tall cooler with glass doors and cold light, full of bottles.</summary>
        public void Cooler(float x, float y, float z, float turn, float width, int seed)
        {
            float w = width * 0.5f;
            Begin(x, y, z, turn);
            Shadow(-w, w, 0f, 0.66f, 0.14f);
            Box(-w, w, 0f, 0.14f, 0f, 0.68f, Black, false, Faces.Bottom | Faces.Back);
            Box(-w, w, 0.14f, 2.05f, 0f, 0.05f, new Look(228, 238, 242), false, Faces.Back);
            Box(-w, -w + 0.05f, 0.14f, 2.05f, 0f, 0.68f, White, false, Faces.Back);
            Box(w - 0.05f, w, 0.14f, 2.05f, 0f, 0.68f, White, false, Faces.Back);
            Box(-w, w, 1.95f, 2.12f, 0f, 0.7f, new Look(46, 110, 160), false, Faces.Back);
            Glow(-w + 0.05f, w - 0.05f, 1.93f, 1.95f, 0.5f, 0.56f, new Look(226, 244, 255));
            System.Random random = new System.Random(seed);
            for (int i = 0; i < 4; i++)
            {
                float at = 0.2f + i * 0.43f;
                Box(-w + 0.05f, w - 0.05f, at - 0.02f, at, 0.05f, 0.56f, Chrome, false, Faces.Back);
                Goods(-w + 0.08f, w - 0.08f, at, 0.1f, 0.52f, 0.34f, 2, random);
            }
            int doors = Mathf.Max(1, Mathf.RoundToInt(width / 0.7f));
            for (int i = 0; i <= doors; i++)
            {
                float a = Mathf.Lerp(-w + 0.02f, w - 0.02f, (float)i / doors);
                Box(a - 0.02f, a + 0.02f, 0.14f, 1.95f, 0.64f, 0.68f, Black, false, Faces.Bottom);
                if (i < doors)
                {
                    Box(a + 0.05f, a + 0.075f, 0.8f, 1.3f, 0.68f, 0.71f, Chrome);
                }
            }
            Block(-w, w, 0f, 2.1f, 0f, 0.7f);
            End();
        }

        /// <summary>A checkout: belt, till and a small rack. The person at the till stands on the -z side.</summary>
        public void Checkout(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Shadow(-1f, 1f, -0.3f, 0.3f, 0.14f);
            Box(-1f, 1f, 0f, 0.84f, -0.32f, 0.32f, new Look(222, 224, 222), false, Faces.Bottom);
            Soft(-1.04f, 1.04f, 0.84f, 0.89f, -0.35f, 0.35f, 0.02f, Steel);
            Box(-0.95f, 0.1f, 0.89f, 0.9f, -0.22f, 0.24f, Black, false, Faces.Bottom);
            Register(0.45f, 0.89f, -0.06f, 180f);
            Box(0.82f, 0.96f, 0.89f, 1.12f, -0.2f, 0.2f, new Look(206, 70, 50));
            Bottles(-0.7f, 0.9f, 0f, 2, 3);
            Block(-1f, 1f, 0f, 0.9f, -0.32f, 0.32f);
            End();
        }

        /// <summary>A till; its screen and keys look where the turn says.</summary>
        public void Register(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Soft(-0.2f, 0.2f, 0f, 0.1f, -0.2f, 0.2f, 0.015f, Black);
            Box(-0.17f, 0.17f, 0.1f, 0.13f, -0.02f, 0.18f, new Look(196, 196, 190));
            Box(-0.03f, 0.03f, 0.1f, 0.26f, -0.12f, -0.08f, Black);
            Box(-0.17f, 0.17f, 0.22f, 0.44f, -0.12f, -0.09f, Black);
            Glow(-0.15f, 0.15f, 0.24f, 0.42f, -0.09f, -0.085f, new Look(136, 196, 170));
            Glow(-0.08f, 0.08f, 0.3f, 0.36f, -0.125f, -0.12f, new Look(120, 220, 140));
            End();
        }

        /// <summary>A tall rack with pallets and boxes for warehouses.</summary>
        public void PalletRack(float x, float y, float z, float turn, float width, int levels, int seed)
        {
            float w = width * 0.5f;
            Begin(x, y, z, turn);
            Shadow(-w, w, 0f, 1.0f, 0.2f, 0.3f);
            Look blue = new Look(48, 86, 140, RoomSkin.Metal);
            Look orange = new Look(220, 116, 40, RoomSkin.Metal);
            float high = levels * 1.35f;
            int bays = Mathf.Max(1, Mathf.RoundToInt(width / 2.4f));
            for (int i = 0; i <= bays; i++)
            {
                float a = Mathf.Lerp(-w, w, (float)i / bays);
                Box(a - 0.04f, a + 0.04f, 0f, high, 0f, 0.08f, blue, false, Faces.Bottom);
                Box(a - 0.04f, a + 0.04f, 0f, high, 0.92f, 1.0f, blue, false, Faces.Bottom);
                for (int c = 0; c < levels; c++)
                {
                    Box(a - 0.015f, a + 0.015f, c * 1.35f + 0.6f, c * 1.35f + 0.64f, 0.08f, 0.92f, blue);
                }
            }
            System.Random random = new System.Random(seed);
            for (int l = 0; l < levels; l++)
            {
                float at = l * 1.35f;
                if (l > 0)
                {
                    Box(-w, w, at - 0.1f, at, 0.0f, 0.06f, orange);
                    Box(-w, w, at - 0.1f, at, 0.94f, 1.0f, orange);
                    Box(-w, w, at - 0.02f, at, 0.06f, 0.94f, Pine);
                }
                for (int i = 0; i < bays * 2; i++)
                {
                    float px = -w + (i + 0.5f) * width / (bays * 2);
                    if (random.NextDouble() < 0.78)
                    {
                        Pallet(px, at, 0.5f, random.Next(1, 4), random.Next());
                    }
                }
            }
            Block(-w, w, 0f, high, 0f, 1f);
            End();
        }

        /// <summary>A pallet with boxes. Not solid by itself.</summary>
        public void Pallet(float x, float y, float z, int layers, int seed)
        {
            for (int i = 0; i < 3; i++)
            {
                Box(x - 0.5f, x + 0.5f, y, y + 0.09f, z - 0.4f + i * 0.35f, z - 0.3f + i * 0.35f, Pine.Shade(0.8f), false, Faces.Bottom);
            }
            Box(x - 0.5f, x + 0.5f, y + 0.09f, y + 0.12f, z - 0.42f, z + 0.42f, Pine);
            System.Random random = new System.Random(seed);
            bool crates = random.Next(3) == 0;
            for (int l = 0; l < layers; l++)
            {
                for (int i = 0; i < 4; i++)
                {
                    float px = x + (i % 2 == 0 ? -0.25f : 0.25f);
                    float pz = z + (i < 2 ? -0.2f : 0.2f);
                    if (l == layers - 1 && random.Next(4) == 0)
                    {
                        continue;
                    }
                    if (crates) Crate(px, y + 0.12f + l * 0.3f, pz, 0.47f, 0.29f, 0.38f);
                    else Carton(px, y + 0.12f + l * 0.3f, pz, 0.47f, 0.29f, 0.38f);
                }
            }
        }

        /// <summary>A cash machine against a wall; <paramref name="inward"/> is the way its screen looks (z).</summary>
        public void Atm(float x, float y, float z, float inward)
        {
            Begin(x, y, z, inward > 0f ? 0f : 180f);
            Look blue = new Look(34, 80, 142, RoomSkin.Metal);
            Shadow(-0.42f, 0.42f, 0f, 0.5f, 0.14f);
            Soft(-0.42f, 0.42f, 0f, 1.95f, 0f, 0.5f, 0.04f, blue);
            Box(-0.34f, 0.34f, 1.1f, 1.62f, 0.5f, 0.52f, Black, false, Faces.Back);
            Glow(-0.24f, 0.24f, 1.18f, 1.52f, 0.52f, 0.527f, new Look(120, 205, 235));
            Glow(-0.2f, 0.1f, 1.42f, 1.46f, 0.527f, 0.529f, new Look(240, 250, 255));
            Glow(-0.2f, 0.02f, 1.34f, 1.37f, 0.527f, 0.529f, new Look(240, 250, 255));
            Box(-0.24f, 0.08f, 0.96f, 1.04f, 0.5f, 0.66f, Steel);
            for (int i = 0; i < 12; i++)
            {
                float kx = -0.2f + i % 4 * 0.065f;
                float kz = 0.53f + i / 4 * 0.04f;
                Box(kx, kx + 0.045f, 1.04f, 1.05f, kz, kz + 0.028f, White, false, Faces.Bottom);
            }
            Box(0.13f, 0.26f, 0.98f, 1.02f, 0.5f, 0.53f, Black);
            Glow(0.14f, 0.25f, 0.995f, 1.005f, 0.53f, 0.533f, new Look(120, 220, 130));
            Box(-0.22f, 0.22f, 0.78f, 0.84f, 0.5f, 0.52f, Black);
            Glow(-0.42f, 0.42f, 1.72f, 1.92f, 0.5f, 0.52f, new Look(240, 190, 60));
            Block(-0.42f, 0.42f, 0f, 1.95f, 0f, 0.5f);
            mesh.Text("ATM", new Vector3(0f, 1.82f, 0.53f), 0f, new Vector2(0.7f, 0.17f), new Color32(20, 40, 80, 255));
            End();
        }

        /// <summary>A coffee machine, its working side to where the turn says.</summary>
        public void CoffeeMachine(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Soft(-0.4f, 0.4f, 0.04f, 0.46f, -0.24f, 0.1f, 0.03f, Chrome);
            Box(-0.4f, 0.4f, 0f, 0.06f, -0.24f, 0.24f, Steel);
            Box(-0.38f, 0.38f, 0.32f, 0.46f, 0.1f, 0.22f, new Look(168, 58, 44, RoomSkin.Metal));
            for (int s = -1; s <= 1; s += 2)
            {
                Round(s * 0.18f, 0.25f, 0.16f, 0.035f, 0.035f, 0.07f, Chrome, 8);
                Box(s * 0.18f - 0.012f, s * 0.18f + 0.012f, 0.27f, 0.295f, 0.18f, 0.32f, Black);
                Mug(s * 0.18f, 0.06f, 0.16f, White);
            }
            for (int i = 0; i < 5; i++)
            {
                Mug(-0.3f + i * 0.15f, 0.46f, -0.06f, White);
            }
            End();
        }

        /// <summary>A glass case with cakes, for on a counter. Open to the person behind it.</summary>
        public void CakeCase(float x, float y, float z, float turn, float width)
        {
            float w = width * 0.5f;
            Begin(x, y, z, turn);
            Box(-w, w, 0f, 0.03f, -0.2f, 0.2f, Steel);
            Box(-w, w, 0.19f, 0.2f, -0.18f, 0.16f, new Look(206, 226, 230));
            Box(-w, w, 0.38f, 0.4f, -0.2f, 0.18f, Steel);
            Glow(-w + 0.03f, w - 0.03f, 0.37f, 0.38f, 0.12f, 0.15f, new Look(255, 236, 190));
            for (int s = -1; s <= 1; s += 2)
            {
                Box(s * w - 0.012f, s * w + 0.012f, 0.03f, 0.39f, -0.2f, 0.2f, Chrome);
            }
            int count = Mathf.Max(2, Mathf.RoundToInt(width / 0.24f));
            for (int i = 0; i < count; i++)
            {
                float cx = Mathf.Lerp(-w + 0.13f, w - 0.13f, (float)i / (count - 1));
                Look cake = i % 3 == 0 ? new Look(214, 156, 84) : i % 3 == 1 ? new Look(120, 72, 50) : new Look(238, 206, 200);
                Round(cx, 0.03f, 0f, 0.1f, 0.095f, 0.07f, cake, 12);
                Round(cx, 0.1f, 0f, 0.09f, 0.07f, 0.015f, White, 12);
                Soft(cx - 0.07f, cx + 0.07f, 0.2f, 0.26f, -0.06f, 0.06f, 0.03f, new Look(210, 158, 92));
            }
            End();
        }

        /// <summary>A board with the prices on the wall.</summary>
        public void MenuBoard(float x, float y, float z, float turn, float width, float height, string title, string[] lines)
        {
            Begin(x, y, z, turn);
            float w = width * 0.5f;
            Box(-w, w, 0f, height, 0f, 0.03f, Oak, false, Faces.Back);
            Box(-w + 0.05f, w - 0.05f, 0.05f, height - 0.05f, 0.03f, 0.034f, new Look(44, 54, 50), false, Faces.Back);
            Color32 chalk = new Color32(244, 240, 226, 255);
            mesh.Text(title, new Vector3(0f, height - 0.16f, 0.042f), 0f, new Vector2(width * 0.7f, 0.14f), new Color32(250, 214, 130, 255));
            for (int i = 0; i < lines.Length; i++)
            {
                mesh.Text(lines[i], new Vector3(0f, height - 0.34f - i * 0.13f, 0.042f), 0f, new Vector2(width * 0.82f, 0.085f), chalk);
            }
            End();
        }
    }
}
