using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// The building kit for rooms: floors, walls with door holes, ceilings, windows, stairs, lamps and simple furniture. Everything goes into one
    /// mesh; the light of the lamps is worked out per corner, so a bright room needs no real lights. Runs on any thread.
    /// </summary>
    public sealed class RoomKit
    {
        public static readonly Color32 White = new Color32(238, 234, 224, 0);
        public static readonly Color32 Oak = new Color32(176, 128, 82, 0);
        public static readonly Color32 DarkWood = new Color32(98, 64, 42, 0);
        public static readonly Color32 Steel = new Color32(150, 156, 160, 0);
        public static readonly Color32 Black = new Color32(40, 40, 44, 0);

        public readonly CityMesh mesh;

        private struct RoomLamp
        {
            public Vector3 at;
            public float power;
        }

        private readonly List<RoomLamp> lamps = new List<RoomLamp>();
        private readonly float ambient;

        /// <summary>The kind of plain surfaces: a normal room, or one with a tired lamp.</summary>
        public SurfaceKind Surface { get; set; } = SurfaceKind.Room;

        public RoomKit(CityMesh mesh, IslandBuilding b, float ambient)
        {
            this.mesh = mesh;
            this.ambient = ambient;
            mesh.Place(b.Origin, b.yaw);
            mesh.Cut = 1.6f;
            mesh.Light = LightAt;
            mesh.Kind = SurfaceKind.Room;
        }

        /// <summary>Says where light comes from; do this before the walls are made.</summary>
        public void LightFrom(Vector3 at, float power, bool real = true)
        {
            lamps.Add(new RoomLamp { at = at, power = power });
            if (real)
            {
                mesh.Lamp(at);
            }
        }

        private float LightAt(Vector3 p, Vector3 n)
        {
            float sum = ambient + 0.06f * n.y;
            for (int i = 0; i < lamps.Count; i++)
            {
                Vector3 to = lamps[i].at - p;
                float d2 = to.sqrMagnitude;
                if (d2 > 90f)
                {
                    continue;
                }
                float d = Mathf.Sqrt(d2) + 0.01f;
                float facing = Vector3.Dot(n, to) / d * 0.6f + 0.4f;
                if (facing > 0f)
                {
                    sum += lamps[i].power * facing / (1f + d2 * 0.16f);
                }
            }
            return Mathf.Min(sum, 1.35f);
        }

        public void Box(float x0, float x1, float y0, float y1, float z0, float z1, Color32 colour, bool solid = false, Faces hide = Faces.None)
        {
            mesh.Kind = Surface;
            mesh.Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), colour, solid, hide);
        }

        public void Glow(float x0, float x1, float y0, float y1, float z0, float z1, Color32 colour)
        {
            mesh.Kind = SurfaceKind.Lit;
            mesh.Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), colour);
            mesh.Kind = Surface;
        }

        /// <summary>Floor, ceiling and the inner faces of the four outer walls of one storey. A part is one storey or a piece of one.</summary>
        public void Room(float x0, float x1, float z0, float z1, float y0, float y1, Color32 floor, Color32 wall, Color32 ceiling, bool solidFloor, bool left = true, bool right = true, bool back = true, bool front = true)
        {
            mesh.Kind = Surface;
            mesh.Face(new Vector3(x0, y0 + 0.012f, z0), new Vector3(x1, y0 + 0.012f, z0), new Vector3(x1, y0 + 0.012f, z1), new Vector3(x0, y0 + 0.012f, z1), Vector3.up, floor);
            mesh.Face(new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.down, ceiling);
            if (back) mesh.Face(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), Vector3.forward, wall);
            if (front) mesh.Face(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.back, wall);
            if (left) mesh.Face(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), Vector3.right, wall);
            if (right) mesh.Face(new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.left, wall);
            if (solidFloor)
            {
                mesh.Solid(new Vector3(x0, y0 - 0.25f, z0), new Vector3(x1, y0, z1));
            }
        }

        /// <summary>The front wall of a room seen from inside, with the hole of the entrance.</summary>
        public void FrontInside(float x0, float x1, float y0, float y1, float z, float door, float doorWidth, float doorHeight, Color32 wall)
        {
            float a = door - doorWidth * 0.5f;
            float b = door + doorWidth * 0.5f;
            mesh.Kind = Surface;
            Flat(x0, a, y0, y1, z, wall);
            Flat(b, x1, y0, y1, z, wall);
            Flat(a, b, y0 + doorHeight, y1, z, wall);
            // The sides of the hole.
            mesh.Face(new Vector3(a, y0, z), new Vector3(a, y0, z + 0.3f), new Vector3(a, y0 + doorHeight, z + 0.3f), new Vector3(a, y0 + doorHeight, z), Vector3.right, White);
            mesh.Face(new Vector3(b, y0, z), new Vector3(b, y0, z + 0.3f), new Vector3(b, y0 + doorHeight, z + 0.3f), new Vector3(b, y0 + doorHeight, z), Vector3.left, White);
            mesh.Face(new Vector3(a, y0 + doorHeight, z), new Vector3(b, y0 + doorHeight, z), new Vector3(b, y0 + doorHeight, z + 0.3f), new Vector3(a, y0 + doorHeight, z + 0.3f), Vector3.down, White);
            mesh.Face(new Vector3(a, y0 + 0.012f, z), new Vector3(b, y0 + 0.012f, z), new Vector3(b, y0 + 0.012f, z + 0.3f), new Vector3(a, y0 + 0.012f, z + 0.3f), Vector3.up, DarkWood);
        }

        private void Flat(float x0, float x1, float y0, float y1, float z, Color32 wall)
        {
            if (x1 - x0 > 0.02f)
            {
                mesh.Face(new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), Vector3.back, wall);
            }
        }

        /// <summary>A wall inside the building along x with holes for doors (middle x of each hole).</summary>
        public void WallAlongX(float x0, float x1, float y0, float y1, float z, float thick, Color32 colour, float hole, float holeHeight, params float[] doors)
        {
            float from = x0;
            for (int i = 0; i <= doors.Length; i++)
            {
                float to = i < doors.Length ? doors[i] - hole * 0.5f : x1;
                if (to - from > 0.01f)
                {
                    Box(from, to, y0, y1, z - thick * 0.5f, z + thick * 0.5f, colour, true, Faces.Top | Faces.Bottom);
                }
                if (i < doors.Length)
                {
                    from = doors[i] + hole * 0.5f;
                    Box(to, from, y0 + holeHeight, y1, z - thick * 0.5f, z + thick * 0.5f, colour, true, Faces.Top);
                    Frame(doors[i], y0, z, hole, holeHeight, thick, false);
                }
            }
        }

        public void WallAlongZ(float z0, float z1, float y0, float y1, float x, float thick, Color32 colour, float hole, float holeHeight, params float[] doors)
        {
            float from = z0;
            for (int i = 0; i <= doors.Length; i++)
            {
                float to = i < doors.Length ? doors[i] - hole * 0.5f : z1;
                if (to - from > 0.01f)
                {
                    Box(x - thick * 0.5f, x + thick * 0.5f, y0, y1, from, to, colour, true, Faces.Top | Faces.Bottom);
                }
                if (i < doors.Length)
                {
                    from = doors[i] + hole * 0.5f;
                    Box(x - thick * 0.5f, x + thick * 0.5f, y0 + holeHeight, y1, to, from, colour, true, Faces.Top);
                    Frame(doors[i], y0, x, hole, holeHeight, thick, true);
                }
            }
        }

        private void Frame(float at, float y, float wall, float hole, float height, float thick, bool alongZ)
        {
            float h = hole * 0.5f;
            float t = thick * 0.5f + 0.02f;
            for (int s = -1; s <= 1; s += 2)
            {
                float a = at + s * h - 0.04f;
                float b = at + s * h + 0.04f;
                if (alongZ) Box(wall - t, wall + t, y, y + height + 0.05f, a, b, White, false, Faces.Bottom);
                else Box(a, b, y, y + height + 0.05f, wall - t, wall + t, White, false, Faces.Bottom);
            }
        }

        /// <summary>A window seen from inside: the sky behind frosted glass, bright by day. <paramref name="inward"/> is the way into the room.</summary>
        public void Window(float x, float y, float z, float width, float height, bool alongZ, float inward, bool curtains = true)
        {
            float w = width * 0.5f;
            Vector3 a, b;
            if (alongZ)
            {
                a = new Vector3(Mathf.Min(x, x + inward * 0.03f), y, z - w);
                b = new Vector3(Mathf.Max(x, x + inward * 0.03f), y + height, z + w);
            }
            else
            {
                a = new Vector3(x - w, y, Mathf.Min(z, z + inward * 0.03f));
                b = new Vector3(x + w, y + height, Mathf.Max(z, z + inward * 0.03f));
            }
            mesh.Kind = SurfaceKind.InsideWindow;
            mesh.Box(a, b, new Color32(255, 255, 255, 0));
            mesh.Kind = Surface;
            Vector3 along = alongZ ? Vector3.forward : Vector3.right;
            Vector3 depth = (alongZ ? Vector3.right : Vector3.forward) * inward;
            Vector3 middle = new Vector3(x, y, z) + depth * 0.04f;
            Slab(middle - along * w - along * 0.05f, along * 0.08f, Vector3.up * height, depth * 0.05f, White);
            Slab(middle + along * w - along * 0.03f, along * 0.08f, Vector3.up * height, depth * 0.05f, White);
            Slab(middle - along * 0.03f, along * 0.06f, Vector3.up * height, depth * 0.04f, White);
            Slab(middle - along * (w + 0.05f) + Vector3.up * height, along * (width + 0.1f), Vector3.up * 0.07f, depth * 0.05f, White);
            Slab(middle - along * (w + 0.1f) - Vector3.up * 0.06f, along * (width + 0.2f), Vector3.up * 0.06f, depth * 0.18f, White);
            if (curtains)
            {
                Color32 cloth = new Color32(196, 86, 60, 0);
                Slab(middle - along * (w + 0.32f) - Vector3.up * 0.15f, along * 0.3f, Vector3.up * (height + 0.3f), depth * 0.09f, cloth);
                Slab(middle + along * (w + 0.02f) - Vector3.up * 0.15f, along * 0.3f, Vector3.up * (height + 0.3f), depth * 0.09f, cloth);
            }
        }

        private void Slab(Vector3 corner, Vector3 a, Vector3 b, Vector3 c, Color32 colour)
        {
            Vector3 end = corner + a + b + c;
            mesh.Box(Vector3.Min(corner, end), Vector3.Max(corner, end), colour);
        }

        // ---------------------------------------------------------------- lamps

        public void Pendant(float x, float ceiling, float z, float drop, Color32 shade)
        {
            float y = ceiling - drop;
            Box(x - 0.01f, x + 0.01f, y, ceiling, z - 0.01f, z + 0.01f, Black, false, Faces.Top | Faces.Bottom);
            mesh.Kind = Surface;
            mesh.Post(new Vector3(x, y - 0.16f, z), 0.2f, 0.18f, shade, 8);
            mesh.Kind = SurfaceKind.Lit;
            mesh.Post(new Vector3(x, y - 0.19f, z), 0.13f, 0.06f, new Color32(255, 240, 200, 0), 6);
            mesh.Triangle(new Vector3(x - 0.13f, y - 0.19f, z - 0.1f), new Vector3(x + 0.13f, y - 0.19f, z - 0.1f), new Vector3(x, y - 0.19f, z + 0.14f), Vector3.down, new Color32(255, 240, 200, 0));
            mesh.Kind = Surface;
        }

        public void Panel(float x, float ceiling, float z, float width, float length)
        {
            Glow(x - width * 0.5f, x + width * 0.5f, ceiling - 0.05f, ceiling - 0.005f, z - length * 0.5f, z + length * 0.5f, new Color32(255, 250, 235, 0));
        }

        // ---------------------------------------------------------------- furniture

        public void Table(float x, float y, float z, float width, float length, float height, Color32 top)
        {
            float w = width * 0.5f;
            float l = length * 0.5f;
            Box(x - w, x + w, y + height - 0.05f, y + height, z - l, z + l, top);
            for (int s = 0; s < 4; s++)
            {
                float lx = x + (s % 2 == 0 ? -w + 0.06f : w - 0.06f);
                float lz = z + (s < 2 ? -l + 0.06f : l - 0.06f);
                Box(lx - 0.03f, lx + 0.03f, y, y + height - 0.05f, lz - 0.03f, lz + 0.03f, DarkWood, false, Faces.Top | Faces.Bottom);
            }
            mesh.Solid(new Vector3(x - w, y, z - l), new Vector3(x + w, y + height, z + l));
        }

        public void RoundTable(float x, float y, float z, float radius, Color32 top)
        {
            mesh.Kind = Surface;
            mesh.Post(new Vector3(x, y + 0.71f, z), radius, 0.04f, top, 10);
            mesh.Post(new Vector3(x, y, z), 0.05f, 0.71f, Black, 5, false);
            mesh.Post(new Vector3(x, y, z), 0.24f, 0.04f, Black, 6);
            mesh.Solid(new Vector3(x - radius * 0.8f, y, z - radius * 0.8f), new Vector3(x + radius * 0.8f, y + 0.75f, z + radius * 0.8f));
        }

        /// <summary>A chair. (dx, dz) is the way somebody on it looks.</summary>
        public void Chair(float x, float y, float z, int dx, int dz, Color32 colour, bool solid = true)
        {
            Box(x - 0.21f, x + 0.21f, y + 0.42f, y + 0.47f, z - 0.21f, z + 0.21f, colour);
            for (int s = 0; s < 4; s++)
            {
                float lx = x + (s % 2 == 0 ? -0.18f : 0.18f);
                float lz = z + (s < 2 ? -0.18f : 0.18f);
                Box(lx - 0.02f, lx + 0.02f, y, y + 0.42f, lz - 0.02f, lz + 0.02f, DarkWood, false, Faces.Top | Faces.Bottom);
            }
            float bx = x - dx * 0.19f;
            float bz = z - dz * 0.19f;
            float hx = dx != 0 ? 0.025f : 0.2f;
            float hz = dz != 0 ? 0.025f : 0.2f;
            Box(bx - hx, bx + hx, y + 0.47f, y + 0.95f, bz - hz, bz + hz, colour);
            if (solid)
            {
                mesh.Solid(new Vector3(x - 0.2f, y, z - 0.2f), new Vector3(x + 0.2f, y + 0.5f, z + 0.2f));
            }
        }

        public void Counter(float x0, float x1, float y, float z0, float z1, float height, Color32 body, Color32 top)
        {
            Box(x0, x1, y, y + height - 0.06f, z0, z1, body, false, Faces.Bottom | Faces.Top);
            Box(x0 - 0.04f, x1 + 0.04f, y + height - 0.06f, y + height, z0 - 0.04f, z1 + 0.04f, top);
            mesh.Solid(new Vector3(x0, y, z0), new Vector3(x1, y + height, z1));
        }

        /// <summary>Shelves against a wall along x, filled with small coloured boxes. <paramref name="front"/>: the way they are open.</summary>
        public void Shelf(float x0, float x1, float y, float z, float depth, float height, int levels, float front, int seed, Color32 wood)
        {
            float z0 = Mathf.Min(z, z + front * depth);
            float z1 = Mathf.Max(z, z + front * depth);
            Box(x0, x0 + 0.03f, y, y + height, z0, z1, wood);
            Box(x1 - 0.03f, x1, y, y + height, z0, z1, wood);
            System.Random random = new System.Random(seed);
            for (int i = 0; i <= levels; i++)
            {
                float at = y + 0.08f + (height - 0.1f) * i / levels;
                Box(x0, x1, at - 0.03f, at, z0, z1, wood);
                if (i == levels)
                {
                    break;
                }
                float x = x0 + 0.08f;
                float room = (height - 0.1f) / levels - 0.1f;
                while (x < x1 - 0.2f)
                {
                    float w = 0.08f + (float)random.NextDouble() * 0.16f;
                    float h = room * (0.45f + (float)random.NextDouble() * 0.5f);
                    Color32 c = new Color32((byte)random.Next(70, 230), (byte)random.Next(70, 210), (byte)random.Next(60, 190), 0);
                    Box(x, x + w, at, at + h, z0 + 0.05f, z1 - 0.05f, c, false, Faces.Bottom);
                    x += w + 0.03f + (float)random.NextDouble() * 0.12f;
                }
            }
            mesh.Solid(new Vector3(x0, y, z0), new Vector3(x1, y + height, z1));
        }

        public void Bed(float x, float y, float z, float width, float length, Color32 blanket, float pillowSide)
        {
            float w = width * 0.5f;
            float l = length * 0.5f;
            Box(x - w, x + w, y + 0.12f, y + 0.26f, z - l, z + l, Steel);
            Box(x - w + 0.02f, x + w - 0.02f, y + 0.26f, y + 0.42f, z - l + 0.02f, z + l - 0.02f, new Color32(206, 200, 184, 0), false, Faces.Bottom);
            Box(x - w, x + w, y + 0.30f, y + 0.45f, z - l * (pillowSide > 0f ? 1f : 0.35f), z + l * (pillowSide > 0f ? 0.35f : 1f), blanket, false, Faces.Bottom);
            float pz = z + pillowSide * (l - 0.24f);
            Box(x - w + 0.1f, x + w - 0.1f, y + 0.42f, y + 0.52f, pz - 0.17f, pz + 0.17f, White, false, Faces.Bottom);
            Box(x - w, x + w, y, y + 0.8f, z + pillowSide * l - 0.02f, z + pillowSide * l + 0.02f, Steel);
            mesh.Solid(new Vector3(x - w, y, z - l), new Vector3(x + w, y + 0.45f, z + l));
        }

        public void Plant(float x, float y, float z, float size)
        {
            mesh.Kind = Surface;
            mesh.Post(new Vector3(x, y, z), 0.16f * size, 0.32f * size, new Color32(178, 92, 62, 0), 7);
            Color32 leaf = new Color32(82, 138, 70, 0);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f;
                Vector3 root = new Vector3(x, y + 0.3f * size, z);
                Vector3 tip = root + new Vector3(Mathf.Cos(a) * 0.32f, 0.65f + 0.12f * (i % 3), Mathf.Sin(a) * 0.32f) * size;
                Vector3 side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.09f * size;
                Vector3 mid = Vector3.Lerp(root, tip, 0.55f) + Vector3.up * 0.08f * size;
                mesh.Triangle(mid - side, mid + side, tip, Vector3.up, leaf);
                mesh.Triangle(mid - side, mid + side, tip, Vector3.down, leaf);
                mesh.Triangle(mid - side, mid + side, root, Vector3.up, leaf);
                mesh.Triangle(mid - side, mid + side, root, Vector3.down, leaf);
            }
        }

        /// <summary>A picture on a wall along x; <paramref name="inward"/> is the way into the room.</summary>
        public void Picture(float x, float y, float z, float width, float height, float inward, Color32 a, Color32 b)
        {
            float w = width * 0.5f;
            float h = height * 0.5f;
            Box(x - w, x + w, y - h, y + h, Mathf.Min(z, z + inward * 0.03f), Mathf.Max(z, z + inward * 0.03f), DarkWood);
            Box(x - w + 0.05f, x + w - 0.05f, y - h + 0.05f, y, Mathf.Min(z, z + inward * 0.04f), Mathf.Max(z, z + inward * 0.04f), a);
            Box(x - w + 0.05f, x + w - 0.05f, y, y + h - 0.05f, Mathf.Min(z, z + inward * 0.04f), Mathf.Max(z, z + inward * 0.04f), b);
        }

        /// <summary>A cash machine against a wall; <paramref name="inward"/> is the way its screen looks (z).</summary>
        public void Atm(float x, float y, float z, float inward)
        {
            Color32 blue = new Color32(28, 72, 130, 0);
            Box(x - 0.42f, x + 0.42f, y, y + 1.95f, Mathf.Min(z, z + inward * 0.5f), Mathf.Max(z, z + inward * 0.5f), blue, true, Faces.Bottom);
            float f = z + inward * 0.5f;
            Glow(x - 0.24f, x + 0.24f, y + 1.18f, y + 1.52f, Mathf.Min(f, f + inward * 0.015f), Mathf.Max(f, f + inward * 0.015f), new Color32(120, 205, 235, 0));
            Box(x - 0.24f, x + 0.08f, y + 0.96f, y + 1.04f, Mathf.Min(f, f + inward * 0.16f), Mathf.Max(f, f + inward * 0.16f), Steel);
            Box(x - 0.22f, x + 0.22f, y + 0.78f, y + 0.84f, Mathf.Min(f, f + inward * 0.02f), Mathf.Max(f, f + inward * 0.02f), Black);
            Glow(x - 0.42f, x + 0.42f, y + 1.72f, y + 1.92f, Mathf.Min(f, f + inward * 0.02f), Mathf.Max(f, f + inward * 0.02f), new Color32(240, 190, 60, 0));
            mesh.Text("ATM", new Vector3(x, y + 1.82f, f + inward * 0.03f), inward > 0f ? 0f : 180f, new Vector2(0.7f, 0.17f), new Color32(20, 40, 80, 255));
        }

        /// <summary>A flight of stairs up along z, one sloping box to walk on. Goes from (z0, y0) to (z1, y1).</summary>
        public void Stairs(float x0, float x1, float z0, float y0, float z1, float y1, Color32 colour)
        {
            const int steps = 14;
            float run = (z1 - z0) / steps;
            float rise = (y1 - y0) / steps;
            for (int i = 0; i < steps; i++)
            {
                float a = z0 + run * i;
                float b = a + run;
                Box(x0, x1, y0 + rise * i - 0.02f, y0 + rise * (i + 1), Mathf.Min(a, b), Mathf.Max(a, b), colour, false, Faces.Bottom);
            }
            float length = Mathf.Sqrt((z1 - z0) * (z1 - z0) + (y1 - y0) * (y1 - y0));
            float angle = Mathf.Atan2(y1 - y0, Mathf.Abs(z1 - z0)) * Mathf.Rad2Deg;
            Vector3 middle = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            // The top of the slope is on the front edges of the steps.
            float turn = z1 > z0 ? 0f : 180f;
            Vector3 normal = Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(-angle, 0f, 0f) * Vector3.up;
            mesh.SolidSlope(middle - normal * 0.1f + Vector3.up * rise * 0.5f, new Vector3(x1 - x0, 0.2f, length + 0.3f), turn, -angle);
        }
    }
}
