using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>Loose things that make a room look used: machines, racks, baskets, dummies, extinguishers, plants that hang.</summary>
    public sealed partial class RoomKit
    {
        public void WaterCooler(float x, float z, float turn)
        {
            Begin(x, 0f, z, turn);
            Shadow(-0.16f, 0.16f, 0.04f, 0.32f);
            Soft(-0.17f, 0.17f, 0f, 0.98f, 0.02f, 0.34f, 0.03f, White);
            Box(-0.12f, 0.12f, 0.62f, 0.86f, 0.34f, 0.345f, Steel.Shade(0.7f), false, Faces.Back);
            Box(-0.07f, -0.04f, 0.76f, 0.8f, 0.345f, 0.38f, new Look(70, 120, 200));
            Box(0.04f, 0.07f, 0.76f, 0.8f, 0.345f, 0.38f, new Look(200, 70, 60));
            Round(0f, 0.98f, 0.18f, 0.06f, 0.14f, 0.07f, new Look(150, 196, 222), 12, false);
            Round(0f, 1.05f, 0.18f, 0.14f, 0.14f, 0.26f, new Look(160, 204, 228), 12);
            Block(-0.17f, 0.17f, 0f, 1.3f, 0f, 0.34f);
            End();
        }

        /// <summary>A machine with drinks and sweets behind glass, lit from inside.</summary>
        public void Vending(float x, float z, float turn, Look body, int seed)
        {
            Begin(x, 0f, z, turn);
            Shadow(-0.42f, 0.42f, 0.05f, 0.7f);
            Soft(-0.45f, 0.45f, 0.05f, 1.86f, 0.02f, 0.72f, 0.03f, body);
            Glow(-0.4f, 0.18f, 0.5f, 1.72f, 0.72f, 0.724f, new Look(236, 240, 232));
            Look[] cans = { new Look(196, 58, 48), new Look(60, 120, 180), new Look(232, 176, 60), new Look(74, 148, 96), new Look(238, 130, 60) };
            for (int r = 0; r < 5; r++)
            {
                Box(-0.4f, 0.18f, 0.55f + r * 0.23f, 0.565f + r * 0.23f, 0.724f, 0.75f, Steel, false, Faces.Back);
                for (int i = 0; i < 6; i++)
                {
                    float at = -0.355f + i * 0.095f;
                    Box(at - 0.032f, at + 0.032f, 0.565f + r * 0.23f, 0.69f + r * 0.23f + 0.02f * ((i + seed) % 2), 0.726f, 0.744f, cans[(i * 3 + r * 2 + seed) % cans.Length], false, Faces.Back);
                }
            }
            Box(0.23f, 0.4f, 0.9f, 1.5f, 0.72f, 0.735f, Black, false, Faces.Back);
            Glow(0.26f, 0.37f, 1.38f, 1.45f, 0.735f, 0.738f, new Look(120, 220, 170));
            for (int i = 0; i < 9; i++)
            {
                Box(0.262f + i % 3 * 0.038f, 0.288f + i % 3 * 0.038f, 1.12f + i / 3 * 0.05f, 1.15f + i / 3 * 0.05f, 0.735f, 0.742f, Steel, false, Faces.Back);
            }
            Box(-0.38f, 0.16f, 0.18f, 0.38f, 0.72f, 0.73f, Black, false, Faces.Back);
            Block(-0.45f, 0.45f, 0f, 1.86f, 0f, 0.74f);
            End();
        }

        /// <summary>Folders and leaflets in a wire stand.</summary>
        public void LeafletRack(float x, float z, float turn, int seed)
        {
            Begin(x, 0f, z, turn);
            Shadow(-0.26f, 0.26f, 0.04f, 0.32f);
            Box(-0.3f, -0.275f, 0f, 1.6f, 0.02f, 0.05f, Steel, false, Faces.Bottom);
            Box(0.275f, 0.3f, 0f, 1.6f, 0.02f, 0.05f, Steel, false, Faces.Bottom);
            Look[] papers = { new Look(226, 120, 70), new Look(80, 140, 190), new Look(240, 226, 190), new Look(110, 164, 110), new Look(200, 80, 90), new Look(240, 196, 90) };
            for (int r = 0; r < 4; r++)
            {
                float y = 0.42f + r * 0.3f;
                Box(-0.3f, 0.3f, y - 0.02f, y, 0.03f, 0.17f, Steel);
                for (int i = 0; i < 4; i++)
                {
                    float at = -0.21f + i * 0.14f;
                    Look p = papers[(i + r * 3 + seed) % papers.Length];
                    Box(at - 0.055f, at + 0.055f, y, y + 0.2f, 0.06f, 0.1f + 0.012f * ((i + seed) % 3), p, false, Faces.Bottom);
                    Box(at - 0.04f, at + 0.04f, y + 0.12f, y + 0.17f, 0.1f + 0.012f * ((i + seed) % 3), 0.103f + 0.012f * ((i + seed) % 3), White, false, Faces.Back);
                }
                Box(-0.3f, 0.3f, y + 0.05f, y + 0.06f, 0.16f, 0.17f, Steel);
            }
            Block(-0.3f, 0.3f, 0f, 1.6f, 0f, 0.2f);
            End();
        }

        public void Extinguisher(float x, float z, float turn)
        {
            Begin(x, 0.55f, z, turn);
            Look red = new Look(196, 38, 34, RoomSkin.Metal);
            Round(0f, 0f, 0.1f, 0.075f, 0.075f, 0.4f, red, 10);
            Round(0f, 0.4f, 0.1f, 0.075f, 0.025f, 0.06f, red, 10);
            Box(-0.03f, 0.05f, 0.46f, 0.5f, 0.07f, 0.13f, Black);
            Box(0.05f, 0.075f, 0.18f, 0.48f, 0.1f, 0.12f, Black);
            Box(-0.1f, 0.1f, 0.72f, 0.92f, 0f, 0.008f, red, false, Faces.Back);
            Box(-0.03f, 0.03f, 0.76f, 0.88f, 0.008f, 0.01f, White, false, Faces.Back);
            End();
        }

        /// <summary>A pot on cords from the ceiling, leaves hanging over the edge.</summary>
        public void HangingPlant(float x, float ceiling, float z, float drop, int seed)
        {
            float y = ceiling - drop;
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.0944f;
                Box(x + Mathf.Cos(a) * 0.07f - 0.004f, x + Mathf.Cos(a) * 0.07f + 0.004f, y, ceiling, z + Mathf.Sin(a) * 0.07f - 0.004f, z + Mathf.Sin(a) * 0.07f + 0.004f, Pine, false, Faces.Top | Faces.Bottom);
            }
            Round(x, y - 0.14f, z, 0.08f, 0.13f, 0.16f, new Look(206, 150, 110), 10);
            for (int i = 0; i < 11; i++)
            {
                float a = i * 0.571f + seed;
                float r = 0.12f + 0.05f * (i % 3);
                float low = 0.1f + 0.09f * ((i * 7 + seed) % 5);
                Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 side = new Vector3(-way.z, 0f, way.x) * 0.045f;
                Vector3 at = new Vector3(x, y + 0.02f, z);
                Vector3 bend = at + way * r + Vector3.up * 0.06f;
                Vector3 tip = at + way * (r + 0.05f) - Vector3.up * low;
                Color32 green = new Look(74, 128, 62).Shade(0.8f + 0.07f * (i % 5)).colour;
                Use(new Look(green, RoomSkin.None));
                for (int s = -1; s <= 1; s += 2)
                {
                    mesh.Face(at - side, at + side, bend + side, bend - side, Vector3.up * s, green);
                    mesh.Triangle(bend - side, bend + side, tip, way * s, green);
                }
            }
        }

        /// <summary>A basket with loaves, apples or whatever is round.</summary>
        public void Basket(float x, float y, float z, float width, float depth, Look goods, int seed)
        {
            Begin(x, y, z, 0f);
            Look cane = new Look(178, 132, 80, RoomSkin.Fabric);
            float w = width * 0.5f;
            float d = depth * 0.5f;
            Box(-w, w, 0f, 0.13f, d - 0.02f, d, cane, false, Faces.Bottom);
            Box(-w, w, 0f, 0.13f, -d, -d + 0.02f, cane, false, Faces.Bottom);
            Box(-w, -w + 0.02f, 0f, 0.13f, -d, d, cane, false, Faces.Bottom);
            Box(w - 0.02f, w, 0f, 0.13f, -d, d, cane, false, Faces.Bottom);
            int across = Mathf.Max(2, Mathf.FloorToInt(width / 0.13f));
            int deep = Mathf.Max(2, Mathf.FloorToInt(depth / 0.13f));
            for (int i = 0; i < across; i++)
            {
                for (int j = 0; j < deep; j++)
                {
                    float px = Mathf.Lerp(-w + 0.07f, w - 0.07f, (float)i / (across - 1));
                    float pz = Mathf.Lerp(-d + 0.07f, d - 0.07f, (float)j / (deep - 1));
                    float py = 0.06f + 0.03f * ((i * 5 + j * 3 + seed) % 3);
                    Look one = goods.Shade(0.88f + 0.06f * ((i + j * 2 + seed) % 4));
                    Round(px, py, pz, 0.035f, 0.062f, 0.04f, one, 7, false);
                    Round(px, py + 0.04f, pz, 0.062f, 0.024f, 0.05f, one, 7);
                }
            }
            End();
        }

        /// <summary>A dummy with a coat or a dress on a round foot.</summary>
        public void Dummy(float x, float z, float turn, Look cloth, bool dress)
        {
            Begin(x, 0f, z, turn);
            Look skin = new Look(232, 220, 204);
            Shadow3(0f, 0f, 0f, 0.2f);
            Round(0f, 0.012f, 0f, 0.2f, 0.18f, 0.03f, Black, 14);
            Round(0f, 0.04f, 0f, 0.016f, 0.016f, 0.8f, Chrome, 6, false);
            if (dress)
            {
                Round(0f, 0.55f, 0f, 0.27f, 0.13f, 0.45f, cloth, 14, false, false, true);
            }
            else
            {
                Soft(-0.17f, 0.17f, 0.62f, 1.0f, -0.1f, 0.1f, 0.05f, cloth.Shade(0.7f));
            }
            Round(0f, 0.98f, 0f, 0.13f, 0.19f, 0.32f, cloth, 14, false);
            Round(0f, 1.3f, 0f, 0.19f, 0.06f, 0.12f, cloth, 14);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(s * 0.22f - 0.045f, s * 0.22f + 0.045f, 0.84f, 1.34f, -0.05f, 0.05f, cloth.Shade(0.93f));
            }
            Round(0f, 1.42f, 0f, 0.045f, 0.045f, 0.09f, skin, 8, false);
            Round(0f, 1.5f, 0f, 0.05f, 0.09f, 0.09f, skin, 10, false);
            Round(0f, 1.59f, 0f, 0.09f, 0.05f, 0.13f, skin, 10);
            Block(-0.2f, 0.2f, 0f, 1.7f, -0.2f, 0.2f);
            End();
        }

        /// <summary>A folding board on the floor with something written on it in chalk.</summary>
        public void ChalkStand(float x, float z, float turn, string title, string line)
        {
            Begin(x, 0f, z, turn);
            Shadow(-0.26f, 0.26f, -0.14f, 0.14f);
            Box(-0.3f, 0.3f, 0.02f, 0.95f, 0.0f, 0.035f, DarkWood);
            Box(-0.25f, 0.25f, 0.14f, 0.9f, 0.035f, 0.038f, new Look(38, 44, 42), false, Faces.Back);
            Box(-0.28f, -0.24f, 0.02f, 0.85f, -0.2f, -0.17f, DarkWood);
            Box(0.24f, 0.28f, 0.02f, 0.85f, -0.2f, -0.17f, DarkWood);
            mesh.Text(title, new Vector3(0f, 0.72f, 0.043f), 0f, new Vector2(0.44f, 0.13f), SignWhite);
            mesh.Text(line, new Vector3(0f, 0.45f, 0.043f), 0f, new Vector2(0.44f, 0.1f), new Color32(246, 206, 120, 255));
            Block(-0.3f, 0.3f, 0f, 0.95f, -0.2f, 0.04f);
            End();
        }

        /// <summary>A camera on the wall that looks down into the room.</summary>
        public void Watcher(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Box(-0.04f, 0.04f, -0.05f, 0.05f, 0f, 0.02f, White, false, Faces.Back);
            Box(-0.015f, 0.015f, -0.015f, 0.015f, 0.02f, 0.12f, White);
            Box(-0.05f, 0.05f, -0.09f, 0.0f, 0.1f, 0.32f, White);
            Box(-0.03f, 0.03f, -0.07f, -0.02f, 0.32f, 0.33f, Black);
            Glow(0.035f, 0.045f, -0.03f, -0.02f, 0.32f, 0.324f, new Look(230, 60, 50));
            End();
        }

        /// <summary>Rows of small numbered steel doors.</summary>
        public void DepositBoxes(float x, float z, float turn, float width, float height, Look steel)
        {
            Begin(x, 0f, z, turn);
            float w = width * 0.5f;
            Box(-w, w, 0f, height, 0f, 0.1f, steel.Shade(0.6f), false, Faces.Back | Faces.Bottom);
            int across = Mathf.RoundToInt(width / 0.3f);
            int rows = Mathf.RoundToInt((height - 0.1f) / 0.19f);
            for (int i = 0; i < across; i++)
            {
                for (int r = 0; r < rows; r++)
                {
                    float x0 = -w + i * width / across + 0.012f;
                    float x1 = -w + (i + 1) * width / across - 0.012f;
                    float y0 = 0.07f + r * (height - 0.1f) / rows;
                    float y1 = y0 + (height - 0.1f) / rows - 0.02f;
                    Box(x0, x1, y0, y1, 0.1f, 0.115f, steel.Shade(0.94f + 0.03f * ((i * 3 + r) % 4)), false, Faces.Back);
                    Box(x1 - 0.05f, x1 - 0.03f, (y0 + y1) * 0.5f - 0.012f, (y0 + y1) * 0.5f + 0.012f, 0.115f, 0.125f, Brass, false, Faces.Back);
                }
            }
            Block(-w, w, 0f, height, 0f, 0.13f);
            End();
        }

        /// <summary>The round door of a vault, closed, with its wheel and hinges.</summary>
        public void VaultDoor(float x, float z, float turn, float radius)
        {
            Begin(x, 0f, z, turn);
            Look steel = new Look(150, 158, 164, RoomSkin.Metal);
            float y = radius + 0.12f;
            Disc(y, radius * 1.14f, 0f, 0.1f, steel.Shade(0.62f), 28);
            Disc(y, radius, 0.1f, 0.26f, steel, 28);
            Disc(y, radius * 0.8f, 0.26f, 0.3f, steel.Shade(1.12f), 28);
            Disc(y, radius * 0.22f, 0.3f, 0.36f, Brass, 16);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                float bx = Mathf.Cos(a) * radius * 0.9f;
                float by = y + Mathf.Sin(a) * radius * 0.9f;
                Box(bx - 0.035f, bx + 0.035f, by - 0.035f, by + 0.035f, 0.26f, 0.285f, Brass, false, Faces.Back);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI / 3f + 0.3f;
                Vector3 way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (radius * 0.5f);
                Vector3 side = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f) * 0.022f;
                Vector3 c = new Vector3(0f, y, 0.4f);
                Use(Chrome);
                mesh.Face(c - way - side, c + way - side, c + way + side, c - way + side, Vector3.forward, Chrome.colour);
                Box(way.x - 0.03f, way.x + 0.03f, y + way.y - 0.03f, y + way.y + 0.03f, 0.36f, 0.44f, Chrome);
                Box(-way.x - 0.03f, -way.x + 0.03f, y - way.y - 0.03f, y - way.y + 0.03f, 0.36f, 0.44f, Chrome);
            }
            Box(radius * 0.98f, radius * 1.2f, y - 0.6f, y - 0.35f, 0f, 0.24f, steel.Shade(0.8f));
            Box(radius * 0.98f, radius * 1.2f, y + 0.35f, y + 0.6f, 0f, 0.24f, steel.Shade(0.8f));
            Block(-radius, radius, 0f, radius * 2f, 0f, 0.44f);
            End();
        }

        /// <summary>A round plate that stands upright on the wall of the current place.</summary>
        private void Disc(float y, float radius, float z0, float z1, Look look, int sides)
        {
            if (mesh.OnlySolids)
            {
                return;
            }
            Use(look);
            Vector3 middle = new Vector3(0f, y, z1);
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                float b = (i + 1) * 2f * Mathf.PI / sides;
                Vector3 p = new Vector3(Mathf.Cos(a) * radius, y + Mathf.Sin(a) * radius, z1);
                Vector3 q = new Vector3(Mathf.Cos(b) * radius, y + Mathf.Sin(b) * radius, z1);
                Vector3 deep = Vector3.back * (z1 - z0);
                mesh.Triangle(middle, p, q, Vector3.forward, look.colour);
                mesh.Face(p, q, q + deep, p + deep, new Vector3(p.x + q.x, p.y + q.y - 2f * y, 0f), look.colour);
            }
        }

        /// <summary>A wall telephone in a small hood.</summary>
        public void WallPhone(float x, float y, float z, float turn)
        {
            Begin(x, y, z, turn);
            Box(-0.24f, -0.22f, -0.25f, 0.4f, 0f, 0.3f, Steel, false, Faces.Back);
            Box(0.22f, 0.24f, -0.25f, 0.4f, 0f, 0.3f, Steel, false, Faces.Back);
            Box(-0.24f, 0.24f, 0.4f, 0.42f, 0f, 0.3f, Steel, false, Faces.Back);
            Box(-0.12f, 0.14f, -0.15f, 0.25f, 0f, 0.09f, Black, false, Faces.Back);
            Soft(-0.11f, -0.05f, -0.1f, 0.18f, 0.09f, 0.14f, 0.02f, new Look(60, 60, 66));
            for (int i = 0; i < 12; i++)
            {
                Box(0f + i % 3 * 0.038f, 0.026f + i % 3 * 0.038f, -0.08f + i / 3 * 0.045f, -0.05f + i / 3 * 0.045f, 0.09f, 0.095f, Chrome, false, Faces.Back);
            }
            End();
        }
    }
}
