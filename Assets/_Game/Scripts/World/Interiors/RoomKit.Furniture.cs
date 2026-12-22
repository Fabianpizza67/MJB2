using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// Furniture for living rooms, bedrooms and offices. What stands against a wall has its back at the given place and looks where its turn says
    /// (0 to the street, 90 to +x, 180 to the back, 270 to -x). Whatever a person cannot walk through is solid.
    /// </summary>
    public sealed partial class RoomKit
    {
        private void Legs(float w, float l, float inset, float height, float top, float bottom, Look look)
        {
            for (int s = 0; s < 4; s++)
            {
                float lx = s % 2 == 0 ? -w + inset : w - inset;
                float lz = s < 2 ? -l + inset : l - inset;
                Round(lx, 0f, lz, bottom, top, height, look, 6, false);
            }
        }

        public void Table(float x, float y, float z, float width, float length, float height, Look top)
        {
            float w = width * 0.5f;
            float l = length * 0.5f;
            Begin(x, y, z, 0f);
            Shadow(-w + 0.1f, w - 0.1f, -l + 0.1f, l - 0.1f, 0.22f, 0.3f);
            Soft(-w, w, height - 0.04f, height, -l, l, 0.015f, top);
            Use(top);
            mesh.Face(new Vector3(-w, height - 0.04f, -l), new Vector3(w, height - 0.04f, -l), new Vector3(w, height - 0.04f, l), new Vector3(-w, height - 0.04f, l), Vector3.down, top.colour);
            Look dark = top.Shade(0.72f);
            Box(-w + 0.06f, w - 0.06f, height - 0.12f, height - 0.04f, -l + 0.06f, l - 0.06f, dark, false, Faces.Top);
            Legs(w, l, 0.07f, height - 0.04f, 0.035f, 0.022f, dark);
            Block(-w, w, 0f, height, -l, l);
            End();
        }

        public void RoundTable(float x, float y, float z, float radius, Look top)
        {
            Begin(x, y, z, 0f);
            Shadow(-radius * 0.5f, radius * 0.5f, -radius * 0.5f, radius * 0.5f, radius * 0.6f, 0.34f);
            Round(0f, 0.705f, 0f, radius - 0.02f, radius, 0.02f, top.Shade(0.8f), 16, false);
            Round(0f, 0.725f, 0f, radius, radius - 0.01f, 0.025f, top, 16);
            Round(0f, 0.04f, 0f, 0.05f, 0.035f, 0.67f, Black, 8, false);
            Round(0f, 0.01f, 0f, 0.25f, 0.06f, 0.05f, Black, 10);
            Block(-radius * 0.8f, radius * 0.8f, 0f, 0.75f, -radius * 0.8f, radius * 0.8f);
            End();
        }

        /// <summary>A chair. (dx, dz) is the way somebody on it looks.</summary>
        public void Chair(float x, float y, float z, int dx, int dz, Look look, bool solid = true)
        {
            ChairAt(x, y, z, dx > 0 ? 90f : dx < 0 ? 270f : dz > 0 ? 0f : 180f, look, solid);
        }

        public void ChairAt(float x, float y, float z, float turn, Look seat, bool solid = true, Look? wood = null)
        {
            Look frame = wood ?? DarkWood;
            Begin(x, y, z, turn);
            Shadow(-0.14f, 0.14f, -0.14f, 0.14f, 0.14f, 0.3f);
            Legs(0.2f, 0.2f, 0.025f, 0.43f, 0.02f, 0.014f, frame);
            Box(-0.19f, 0.19f, 0.39f, 0.43f, -0.19f, 0.19f, frame, false, Faces.Top);
            Soft(-0.21f, 0.21f, 0.43f, 0.485f, -0.2f, 0.21f, 0.03f, seat);
            // The back: two posts, a wide board and two thin ones.
            Box(-0.2f, -0.165f, 0.42f, 0.93f, -0.205f, -0.17f, frame, false, Faces.Bottom);
            Box(0.165f, 0.2f, 0.42f, 0.93f, -0.205f, -0.17f, frame, false, Faces.Bottom);
            Soft(-0.205f, 0.205f, 0.74f, 0.95f, -0.215f, -0.165f, 0.018f, seat);
            Box(-0.17f, 0.17f, 0.6f, 0.64f, -0.198f, -0.178f, frame);
            Box(-0.17f, 0.17f, 0.52f, 0.55f, -0.198f, -0.178f, frame);
            if (solid)
            {
                Block(-0.2f, 0.2f, 0f, 0.5f, -0.2f, 0.2f);
            }
            End();
        }

        public void OfficeChair(float x, float y, float z, float turn, Look cloth)
        {
            Begin(x, y, z, turn);
            Shadow(-0.12f, 0.12f, -0.12f, 0.12f, 0.2f, 0.3f);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                Round(Mathf.Sin(a) * 0.24f, 0f, Mathf.Cos(a) * 0.24f, 0.03f, 0.03f, 0.05f, Black, 5);
                Vector3 side = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * 0.02f;
                Vector3 end = new Vector3(Mathf.Sin(a) * 0.25f, 0.055f, Mathf.Cos(a) * 0.25f);
                Use(Black);
                mesh.Face(-side + Vector3.up * 0.09f, side + Vector3.up * 0.09f, end + side, end - side, Vector3.up, Black.colour);
            }
            Round(0f, 0.08f, 0f, 0.03f, 0.03f, 0.36f, Chrome, 6, false);
            Soft(-0.24f, 0.24f, 0.44f, 0.53f, -0.22f, 0.24f, 0.05f, cloth);
            Box(-0.03f, 0.03f, 0.48f, 0.7f, -0.27f, -0.24f, Black);
            Soft(-0.22f, 0.22f, 0.62f, 1.08f, -0.26f, -0.19f, 0.035f, cloth);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(s * 0.27f - 0.02f, s * 0.27f + 0.02f, 0.48f, 0.66f, -0.05f, 0f, Black);
                Soft(s * 0.27f - 0.03f, s * 0.27f + 0.03f, 0.66f, 0.7f, -0.12f, 0.14f, 0.015f, Black);
            }
            Block(-0.22f, 0.22f, 0f, 0.55f, -0.22f, 0.22f);
            End();
        }

        public void Stool(float x, float y, float z, float height, Look seat)
        {
            Begin(x, y, z, 0f);
            Shadow(-0.1f, 0.1f, -0.1f, 0.1f, 0.14f, 0.3f);
            Round(0f, 0.005f, 0f, 0.19f, 0.05f, 0.04f, Chrome, 10);
            Round(0f, 0.04f, 0f, 0.025f, 0.025f, height - 0.09f, Chrome, 6, false);
            Round(0f, height * 0.36f, 0f, 0.13f, 0.13f, 0.02f, Chrome, 10);
            Round(0f, height - 0.07f, 0f, 0.15f, 0.18f, 0.03f, Black, 10, false);
            Round(0f, height - 0.04f, 0f, 0.18f, 0.16f, 0.05f, seat, 12);
            Block(-0.16f, 0.16f, 0f, height, -0.16f, 0.16f);
            End();
        }

        /// <summary>A sofa with its back at the given place.</summary>
        public void Sofa(float x, float y, float z, float turn, float width, Look cloth, Look pillow)
        {
            float w = width * 0.5f;
            Begin(x, y, z, turn);
            Shadow(-w + 0.05f, w - 0.05f, 0.05f, 0.8f, 0.18f);
            for (int s = 0; s < 4; s++)
            {
                Round(s % 2 == 0 ? -w + 0.1f : w - 0.1f, 0f, s < 2 ? 0.1f : 0.78f, 0.02f, 0.03f, 0.1f, DarkWood, 6, false);
            }
            Box(-w + 0.02f, w - 0.02f, 0.1f, 0.26f, 0.04f, 0.84f, cloth.Shade(0.8f), false, Faces.Top);
            Soft(-w + 0.02f, w - 0.02f, 0.2f, 0.82f, 0.02f, 0.24f, 0.07f, cloth);
            int seats = Mathf.Max(1, Mathf.RoundToInt((width - 0.36f) / 0.65f));
            float step = (width - 0.36f) / seats;
            for (int i = 0; i < seats; i++)
            {
                float a = -w + 0.18f + step * i;
                Soft(a + 0.008f, a + step - 0.008f, 0.26f, 0.45f, 0.2f, 0.88f, 0.05f, cloth.Shade(1.04f));
                Soft(a + 0.015f, a + step - 0.015f, 0.44f, 0.86f, 0.18f, 0.36f, 0.07f, cloth.Shade(1.02f));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Soft(s * (w - 0.09f) - 0.09f, s * (w - 0.09f) + 0.09f, 0.1f, 0.62f, 0.04f, 0.88f, 0.06f, cloth.Shade(0.95f));
            }
            Soft(-w + 0.24f, -w + 0.6f, 0.45f, 0.78f, 0.34f, 0.46f, 0.06f, pillow);
            if (seats > 1)
            {
                Soft(w - 0.56f, w - 0.22f, 0.45f, 0.76f, 0.33f, 0.45f, 0.06f, pillow.Shade(0.8f));
            }
            Block(-w, w, 0f, 0.46f, 0f, 0.88f);
            Block(-w, w, 0.46f, 0.85f, 0f, 0.24f);
            End();
        }

        public void Armchair(float x, float y, float z, float turn, Look cloth, Look pillow)
        {
            Sofa(x, y, z, turn, 0.95f, cloth, pillow);
        }

        public void CoffeeTable(float x, float y, float z, float width, float length, Look top)
        {
            float w = width * 0.5f;
            float l = length * 0.5f;
            Begin(x, y, z, 0f);
            Shadow(-w + 0.06f, w - 0.06f, -l + 0.06f, l - 0.06f, 0.16f, 0.36f);
            Soft(-w, w, 0.38f, 0.42f, -l, l, 0.02f, top);
            Box(-w + 0.05f, w - 0.05f, 0.14f, 0.16f, -l + 0.05f, l - 0.05f, top.Shade(0.8f));
            Legs(w, l, 0.05f, 0.38f, 0.026f, 0.016f, top.Shade(0.7f));
            Books(-w + 0.18f, 0.42f, 0f, 20f, 3, 5);
            Mug(w - 0.16f, 0.42f, l - 0.16f, new Look(204, 92, 70));
            Block(-w, w, 0f, 0.42f, -l, l);
            End();
        }

        /// <summary>A rug with a border. It lies on the floor and nobody trips over it.</summary>
        public void Rug(float x, float y, float z, float width, float length, Look middle, Look edge)
        {
            float w = width * 0.5f;
            float l = length * 0.5f;
            Look a = new Look(edge.colour, RoomSkin.Carpet);
            Look b = new Look(middle.colour, RoomSkin.Carpet);
            Box(x - w, x + w, y + FloorLift, y + 0.026f, z - l, z + l, a, false, Faces.Bottom);
            Box(x - w + 0.12f, x + w - 0.12f, y + 0.02f, y + 0.029f, z - l + 0.12f, z + l - 0.12f, b, false, Faces.Bottom | Faces.Sides);
            Box(x - w + 0.3f, x + w - 0.3f, y + 0.02f, y + 0.032f, z - l + 0.3f, z + l - 0.3f, a.Shade(1.15f), false, Faces.Bottom | Faces.Sides);
            Box(x - w + 0.36f, x + w - 0.36f, y + 0.02f, y + 0.035f, z - l + 0.36f, z + l - 0.36f, b, false, Faces.Bottom | Faces.Sides);
        }

        /// <summary>A bed along z (the old way to place one; the head is on the pillow side).</summary>
        public void Bed(float x, float y, float z, float width, float length, Look blanket, float pillowSide)
        {
            Begin(x, y, z + pillowSide * length * 0.5f, pillowSide > 0f ? 180f : 0f);
            BedHere(width, length, blanket, Steel);
            End();
        }

        /// <summary>A bed with its head at the given place; the feet point where the turn says.</summary>
        public void BedAt(float x, float y, float z, float turn, float width, float length, Look blanket, Look frame)
        {
            Begin(x, y, z, turn);
            BedHere(width, length, blanket, frame);
            End();
        }

        private void BedHere(float width, float length, Look blanket, Look frame)
        {
            float w = width * 0.5f;
            Look sheet = new Look(232, 228, 216, RoomSkin.Fabric);
            Shadow(-w + 0.04f, w - 0.04f, 0.04f, length - 0.04f, 0.2f, 0.45f);
            Soft(-w, w, 0f, 0.86f, 0f, 0.05f, 0.02f, frame);
            Box(-w, w, 0.14f, 0.27f, 0.03f, length, frame, false, Faces.Top);
            Box(-w, w, 0f, 0.4f, length - 0.04f, length, frame, false, Faces.Bottom);
            Round(-w + 0.04f, 0f, 0.05f, 0.025f, 0.025f, 0.15f, frame, 5, false);
            Round(w - 0.04f, 0f, 0.05f, 0.025f, 0.025f, 0.15f, frame, 5, false);
            Soft(-w + 0.02f, w - 0.02f, 0.26f, 0.43f, 0.05f, length - 0.05f, 0.05f, sheet);
            Soft(-w - 0.01f, w + 0.01f, 0.24f, 0.475f, 0.62f, length - 0.03f, 0.06f, blanket);
            Soft(-w, w, 0.4f, 0.5f, 0.56f, 0.76f, 0.04f, sheet);
            int pillows = width > 1.2f ? 2 : 1;
            for (int i = 0; i < pillows; i++)
            {
                float mid = pillows == 1 ? 0f : i == 0 ? -w * 0.5f : w * 0.5f;
                float half = pillows == 1 ? w - 0.12f : w * 0.5f - 0.05f;
                Soft(mid - half, mid + half, 0.42f, 0.55f, 0.1f, 0.46f, 0.06f, White);
            }
            Block(-w, w, 0f, 0.45f, 0f, length);
        }

        /// <summary>Fronts with a handle: drawers above each other or doors next to each other, on the +z side of a cabinet.</summary>
        private void Fronts(float x0, float x1, float y0, float y1, float z, int across, int up, bool knobs, Look look)
        {
            float w = (x1 - x0) / across;
            float h = (y1 - y0) / up;
            for (int i = 0; i < across; i++)
            {
                for (int j = 0; j < up; j++)
                {
                    float a = x0 + w * i + 0.012f;
                    float b = x0 + w * (i + 1) - 0.012f;
                    float c = y0 + h * j + 0.012f;
                    float d = y0 + h * (j + 1) - 0.012f;
                    Box(a, b, c, d, z, z + 0.018f, look, false, Faces.Back);
                    if (d - c > 0.4f)
                    {
                        Box(a + 0.07f, b - 0.07f, c + 0.07f, d - 0.07f, z + 0.018f, z + 0.024f, look.Shade(0.93f), false, Faces.Back);
                    }
                    if (knobs)
                    {
                        // A door has its knob at the side, a drawer in the middle.
                        bool door = d - c > b - a;
                        float kx = !door ? (a + b) * 0.5f : i % 2 == 0 ? b - 0.045f : a + 0.045f;
                        float ky = !door ? (c + d) * 0.5f : c + (d - c) * (c > 1.2f ? 0.12f : 0.55f);
                        if (door) Box(kx - 0.009f, kx + 0.009f, ky - 0.06f, ky + 0.06f, z + 0.02f, z + 0.045f, Brass);
                        else Box(kx - 0.05f, kx + 0.05f, ky - 0.009f, ky + 0.009f, z + 0.018f, z + 0.043f, Brass);
                    }
                }
            }
        }

        public void Wardrobe(float x, float y, float z, float turn, float width, Look wood)
        {
            float w = width * 0.5f;
            Begin(x, y, z, turn);
            Shadow(-w, w, 0f, 0.58f, 0.14f);
            Box(-w + 0.03f, w - 0.03f, 0f, 0.08f, 0.02f, 0.54f, wood.Shade(0.6f), false, Faces.Bottom | Faces.Back);
            Box(-w, w, 0.08f, 2.02f, 0f, 0.56f, wood, false, Faces.Back);
            Soft(-w - 0.03f, w + 0.03f, 2.0f, 2.07f, 0f, 0.61f, 0.02f, wood.Shade(0.9f));
            Fronts(-w, w, 0.42f, 2.0f, 0.56f, Mathf.Max(2, Mathf.RoundToInt(width / 0.5f)), 1, true, wood);
            Fronts(-w, w, 0.09f, 0.42f, 0.56f, 2, 1, true, wood);
            Block(-w, w, 0f, 2.05f, 0f, 0.58f);
            End();
        }

        /// <summary>A low chest of drawers.</summary>
        public void Dresser(float x, float y, float z, float turn, float width, float height, int rows, Look wood)
        {
            float w = width * 0.5f;
            Begin(x, y, z, turn);
            Shadow(-w, w, 0f, 0.42f, 0.12f);
            for (int s = 0; s < 4; s++)
            {
                Round(s % 2 == 0 ? -w + 0.05f : w - 0.05f, 0f, s < 2 ? 0.05f : 0.37f, 0.016f, 0.024f, 0.12f, wood.Shade(0.7f), 6, false);
            }
            Box(-w, w, 0.12f, height - 0.03f, 0f, 0.4f, wood, false, Faces.Back);
            Soft(-w - 0.015f, w + 0.015f, height - 0.03f, height, 0f, 0.43f, 0.015f, wood.Shade(0.92f));
            Fronts(-w + 0.01f, w - 0.01f, 0.13f, height - 0.04f, 0.4f, width > 0.9f ? 2 : 1, rows, true, wood);
            Block(-w, w, 0f, height, 0f, 0.42f);
            End();
        }

        /// <summary>An open bookcase with books and small things, looking where the turn says.</summary>
        public void Bookcase(float x, float y, float z, float turn, float width, float height, int levels, int seed, Look wood)
        {
            float w = width * 0.5f;
            Begin(x, y, z, turn);
            Shadow(-w, w, 0f, 0.3f, 0.12f);
            Box(-w, w, 0f, height, 0f, 0.012f, wood.Shade(0.8f), false, Faces.Back);
            Box(-w, -w + 0.025f, 0f, height, 0f, 0.3f, wood, false, Faces.Back);
            Box(w - 0.025f, w, 0f, height, 0f, 0.3f, wood, false, Faces.Back);
            System.Random random = new System.Random(seed);
            float step = (height - 0.08f) / levels;
            for (int i = 0; i <= levels; i++)
            {
                float at = 0.06f + step * i;
                Box(-w + 0.02f, w - 0.02f, at - 0.025f, at, 0.01f, 0.295f, wood, false, Faces.Back);
                if (i < levels)
                {
                    ShelfThings(-w + 0.05f, w - 0.05f, at, 0.05f, 0.24f, step - 0.08f, random);
                }
            }
            Box(-w, w, 0f, 0.035f, 0.26f, 0.28f, wood.Shade(0.7f), false, Faces.Bottom);
            Block(-w, w, 0f, height, 0f, 0.3f);
            End();
        }

        /// <summary>Books in rows, some lying down, now and then a vase or a box.</summary>
        private void ShelfThings(float x0, float x1, float y, float z0, float z1, float room, System.Random random)
        {
            float x = x0;
            while (x < x1 - 0.06f)
            {
                double pick = random.NextDouble();
                if (pick < 0.68)
                {
                    int count = random.Next(3, 9);
                    for (int i = 0; i < count && x < x1 - 0.05f; i++)
                    {
                        float thick = 0.018f + (float)random.NextDouble() * 0.026f;
                        float high = room * (0.62f + (float)random.NextDouble() * 0.33f);
                        Box(x, x + thick, y, y + high, z0, z1 - (float)random.NextDouble() * 0.05f, BookColour(random), false, Faces.Bottom | Faces.Back);
                        x += thick + 0.002f;
                    }
                    x += 0.03f;
                }
                else if (pick < 0.8)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Box(x, x + 0.17f, y + i * 0.03f, y + i * 0.03f + 0.027f, z0 + 0.01f, z1 - 0.02f, BookColour(random), false, Faces.Bottom | Faces.Back);
                    }
                    x += 0.2f;
                }
                else if (pick < 0.92 && x < x1 - 0.14f)
                {
                    Round(x + 0.06f, y, (z0 + z1) * 0.5f, 0.045f, 0.03f, Mathf.Min(0.16f, room), BookColour(random), 8);
                    x += 0.14f;
                }
                else
                {
                    x += 0.1f;
                }
            }
        }

        private static Look BookColour(System.Random random)
        {
            switch (random.Next(8))
            {
                case 0: return new Look(150, 58, 48);
                case 1: return new Look(48, 86, 118);
                case 2: return new Look(214, 176, 92);
                case 3: return new Look(64, 104, 78);
                case 4: return new Look(226, 214, 190);
                case 5: return new Look(96, 66, 90);
                case 6: return new Look(204, 118, 66);
                default: return new Look(58, 60, 70);
            }
        }

        public void Desk(float x, float y, float z, float turn, float width, Look top)
        {
            float w = width * 0.5f;
            Begin(x, y, z, turn);
            Shadow(-w + 0.05f, w - 0.05f, 0.05f, 0.65f, 0.16f, 0.34f);
            Soft(-w, w, 0.71f, 0.75f, 0f, 0.72f, 0.015f, top);
            Look body = new Look(224, 220, 210);
            Box(w - 0.44f, w - 0.03f, 0.04f, 0.71f, 0.03f, 0.66f, body, false, Faces.Top | Faces.Bottom);
            // The drawers look at the person who sits there, on the wall side of a free desk or the room side of one at a wall.
            Fronts(w - 0.44f, w - 0.03f, 0.05f, 0.7f, 0.66f, 1, 3, true, body);
            Box(-w + 0.03f, -w + 0.07f, 0f, 0.71f, 0.05f, 0.09f, Steel, false, Faces.Top | Faces.Bottom);
            Box(-w + 0.03f, -w + 0.07f, 0f, 0.71f, 0.62f, 0.66f, Steel, false, Faces.Top | Faces.Bottom);
            Block(-w, w, 0f, 0.75f, 0f, 0.7f);
            Computer(-0.1f, 0.75f, 0.2f, 0f);
            Papers(w - 0.3f, 0.75f, 0.42f, 12f);
            Mug(-w + 0.16f, 0.75f, 0.3f, new Look(70, 116, 150));
            End();
        }

        public void Filing(float x, float y, float z, float turn, Look look)
        {
            Begin(x, y, z, turn);
            Shadow(-0.22f, 0.22f, 0f, 0.55f, 0.1f);
            Box(-0.23f, 0.23f, 0f, 1.32f, 0f, 0.56f, look, false, Faces.Bottom | Faces.Back);
            Fronts(-0.23f, 0.23f, 0.04f, 1.31f, 0.56f, 1, 4, true, look);
            Block(-0.23f, 0.23f, 0f, 1.32f, 0f, 0.58f);
            End();
        }

        /// <summary>A row of steel lockers.</summary>
        public void Lockers(float x, float y, float z, float turn, int count, Look look)
        {
            float w = count * 0.4f * 0.5f;
            Begin(x, y, z, turn);
            Shadow(-w, w, 0f, 0.48f, 0.12f);
            Box(-w, w, 0f, 1.9f, 0f, 0.48f, look, false, Faces.Bottom | Faces.Back);
            for (int i = 0; i < count; i++)
            {
                float a = -w + i * 0.4f;
                Box(a + 0.012f, a + 0.388f, 0.1f, 1.88f, 0.48f, 0.494f, look.Shade(1.08f), false, Faces.Back);
                for (int g = 0; g < 4; g++)
                {
                    Box(a + 0.1f, a + 0.3f, 1.62f + g * 0.045f, 1.635f + g * 0.045f, 0.494f, 0.498f, Black, false, Faces.Back);
                }
                Box(a + 0.33f, a + 0.355f, 0.95f, 1.08f, 0.494f, 0.52f, Chrome, false, Faces.Back);
                Box(a + 0.15f, a + 0.25f, 1.45f, 1.5f, 0.494f, 0.499f, White, false, Faces.Back);
            }
            Block(-w, w, 0f, 1.9f, 0f, 0.5f);
            End();
        }

        public void Bench(float x, float y, float z, float turn, float width, Look wood)
        {
            float w = width * 0.5f;
            Begin(x, y, z, turn);
            Shadow(-w, w, 0.02f, 0.36f, 0.12f, 0.32f);
            for (int i = 0; i < 3; i++)
            {
                Soft(-w, w, 0.41f, 0.45f, 0.02f + i * 0.125f, 0.13f + i * 0.125f, 0.01f, wood);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Box(s * (w - 0.2f) - 0.025f, s * (w - 0.2f) + 0.025f, 0f, 0.41f, 0.04f, 0.36f, Black, false, Faces.Bottom | Faces.Top);
            }
            Block(-w, w, 0f, 0.45f, 0f, 0.4f);
            End();
        }

        /// <summary>A television on a low cabinet.</summary>
        public void Television(float x, float y, float z, float turn, float width, Look wood)
        {
            Dresser(x, y, z, turn, Mathf.Max(width, 1.2f), 0.5f, 1, wood);
            Begin(x, y, z, turn);
            Box(-0.16f, 0.16f, 0.5f, 0.515f, 0.12f, 0.3f, Black);
            Box(-0.02f, 0.02f, 0.5f, 0.6f, 0.19f, 0.22f, Black);
            Soft(-0.52f, 0.52f, 0.58f, 1.18f, 0.18f, 0.22f, 0.012f, Black);
            Box(-0.49f, 0.49f, 0.61f, 1.15f, 0.22f, 0.223f, new Look(26, 32, 44, RoomSkin.Metal), false, Faces.Back);
            End();
        }
    }
}
