using CityGame.Housing;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Furniture
{
    /// <summary>
    /// What a design is drawn with: the building kit of the rooms, the measures of the piece, and the colours that go with it. The middle of the piece is 0, its
    /// back is at -<see cref="z"/> and it looks to +z. Any thread.
    /// </summary>
    internal sealed class PieceBrush
    {
        public static readonly Look Ceramic = new Look(240, 240, 236);
        public static readonly Look Glass = new Look(176, 202, 210, RoomSkin.Metal);
        public static readonly Look Leaf = new Look(74, 132, 66);
        public static readonly Look Soil = new Look(66, 48, 36);
        public static readonly Look Warm = new Look(255, 226, 170);

        public readonly RoomKit k;
        public readonly FurnitureDesign d;
        public readonly HomePiece p;
        public readonly int star;
        public readonly bool on;

        /// <summary>Half the width and half the depth, and the height.</summary>
        public readonly float w;
        public readonly float z;
        public readonly float h;

        /// <summary>The colour and material of the piece (what its owner chose, else its own), the same darker, a second cloth, and the metal of legs and grips.</summary>
        public readonly Look main;
        public readonly Look dark;
        public readonly Look second;
        public readonly Look metal;
        public readonly Look wood;

        public PieceBrush(RoomKit k, FurnitureDesign d, int star, HomePiece p, Look main)
        {
            this.k = k;
            this.d = d;
            this.p = p;
            this.star = star;
            on = p == null || p.on;
            w = d.width * 0.5f;
            z = d.depth * 0.5f;
            h = d.height;
            this.main = main;
            dark = main.Shade(0.74f);
            second = star == 3 ? new Look(206, 170, 96, RoomSkin.Fabric) : star == 2 ? new Look(212, 196, 164, RoomSkin.Fabric) : new Look(main.Shade(1.22f).colour, RoomSkin.Fabric);
            metal = star == 3 ? RoomKit.Brass : star == 2 ? RoomKit.Chrome : RoomKit.Black;
            wood = star == 3 ? RoomKit.DarkWood : star == 2 ? RoomKit.Oak : RoomKit.Pine;
        }

        public void Box(float x0, float x1, float y0, float y1, float z0, float z1, Look look, Faces hide = Faces.None)
        {
            k.Box(x0, x1, y0, y1, z0, z1, look, false, hide);
        }

        public void Soft(float x0, float x1, float y0, float y1, float z0, float z1, float r, Look look)
        {
            k.Soft(x0, x1, y0, y1, z0, z1, r, look);
        }

        public void Round(float x, float y, float zz, float r0, float r1, float high, Look look, int sides = 10, bool top = true, bool lit = false, bool inside = false)
        {
            k.Round(x, y, zz, r0, r1, high, look, sides, top, lit, inside);
        }

        public void Glow(float x0, float x1, float y0, float y1, float z0, float z1, Look look)
        {
            k.Glow(x0, x1, y0, y1, z0, z1, look);
        }

        /// <summary>Four round legs, so far from the edge.</summary>
        public void Legs(float from, float high, Look look, float thick = 0.022f, float y = 0f)
        {
            for (int i = 0; i < 4; i++)
            {
                k.Round(i % 2 == 0 ? -w + from : w - from, y, i < 2 ? -z + from : z - from, thick * 0.7f, thick, high, look, 6, false);
            }
        }

        /// <summary>A ball out of rings.</summary>
        public void Ball(float x, float y, float zz, float r, Look look, int sides = 10, bool lit = false)
        {
            const int rings = 5;
            for (int i = 0; i < rings; i++)
            {
                float a = Mathf.PI * (i / (float)rings - 0.5f);
                float b = Mathf.PI * ((i + 1) / (float)rings - 0.5f);
                k.Round(x, y + Mathf.Sin(a) * r, zz, Mathf.Max(0.002f, Mathf.Cos(a) * r), Mathf.Max(0.002f, Mathf.Cos(b) * r), (Mathf.Sin(b) - Mathf.Sin(a)) * r, look, sides, false, lit);
            }
        }

        /// <summary>A thin round bar between two points.</summary>
        public void Bar(Vector3 a, Vector3 b, float thick, Look look)
        {
            Vector3 along = (b - a).normalized;
            Vector3 side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up).normalized * thick;
            Vector3 up = Vector3.Cross(side, along).normalized * thick;
            k.Use(look);
            for (int i = 0; i < 4; i++)
            {
                Vector3 p0 = i == 0 ? side + up : i == 1 ? up - side : i == 2 ? -side - up : side - up;
                Vector3 p1 = i == 0 ? up - side : i == 1 ? -side - up : i == 2 ? side - up : side + up;
                k.mesh.Face(a + p0, a + p1, b + p1, b + p0, p0 + p1, look.colour);
            }
        }

        /// <summary>The fronts of drawers or doors with a grip, at the front of a cupboard.</summary>
        public void Fronts(float x0, float x1, float y0, float y1, float at, int across, int rows, Look look, bool doors = false)
        {
            float wide = (x1 - x0) / across;
            float high = (y1 - y0) / rows;
            for (int i = 0; i < across; i++)
            {
                for (int r = 0; r < rows; r++)
                {
                    float a = x0 + wide * i + 0.008f;
                    float b = x0 + wide * (i + 1) - 0.008f;
                    float c = y0 + high * r + 0.008f;
                    float e = y0 + high * (r + 1) - 0.008f;
                    Box(a, b, c, e, at, at + 0.014f, look, Faces.Back);
                    if (doors)
                    {
                        float grip = i % 2 == 0 && across > 1 ? b - 0.05f : a + 0.04f;
                        Box(grip, grip + 0.012f, (c + e) * 0.5f - 0.07f, (c + e) * 0.5f + 0.07f, at + 0.014f, at + 0.034f, metal, Faces.Back);
                    }
                    else
                    {
                        float middle = (a + b) * 0.5f;
                        Box(middle - 0.07f, middle + 0.07f, e - 0.05f, e - 0.037f, at + 0.014f, at + 0.034f, metal, Faces.Back);
                    }
                }
            }
        }

        /// <summary>A mirror, or the glass of a door: bright at the top, darker below.</summary>
        public void Mirror(float x0, float x1, float y0, float y1, float at)
        {
            k.Use(new Look(196, 212, 218));
            Color32 low = new Color32(150, 172, 182, 0);
            Color32 high = new Color32(208, 222, 228, 0);
            float mid = Mathf.Lerp(y0, y1, 0.55f);
            k.mesh.Face(new Vector3(x1, y0, at), new Vector3(x0, y0, at), new Vector3(x0, mid, at), new Vector3(x1, mid + 0.1f * (y1 - y0), at), Vector3.forward, low);
            k.mesh.Face(new Vector3(x1, mid + 0.1f * (y1 - y0), at), new Vector3(x0, mid, at), new Vector3(x0, y1, at), new Vector3(x1, y1, at), Vector3.forward, high);
        }

        /// <summary>One long leaf that bends down, seen from both sides.</summary>
        public void Blade(Vector3 root, float around, float length, float wide, float rise, float droop, Look look)
        {
            Vector3 way = new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around));
            Vector3 side = new Vector3(-way.z, 0f, way.x) * wide;
            Vector3 mid = root + way * length * 0.55f + Vector3.up * rise;
            Vector3 tip = root + way * length + Vector3.up * (rise - droop);
            k.Use(look);
            CityMesh m = k.mesh;
            m.Triangle(root, mid - side, mid + side, Vector3.up - way * 0.3f, look.colour);
            m.Triangle(root, mid - side, mid + side, way * 0.3f - Vector3.up, look.Shade(0.72f).colour);
            m.Triangle(mid - side, mid + side, tip, Vector3.up + way * 0.3f, look.Shade(1.06f).colour);
            m.Triangle(mid - side, mid + side, tip, -Vector3.up - way * 0.3f, look.Shade(0.72f).colour);
        }

        /// <summary>A pot with earth in it. Gives back how high the earth is.</summary>
        public float Pot(float r, float high, Look look, int sides = 12)
        {
            k.Shadow(-r * 0.6f, r * 0.6f, -r * 0.6f, r * 0.6f, r * 0.8f);
            Round(0f, 0f, 0f, r * 0.76f, r, high, look, sides, false, false, true);
            Round(0f, high * 0.88f, 0f, r * 0.9f, r * 0.9f, 0.006f, Soil, sides);
            return high * 0.88f;
        }

        /// <summary>A tuft of leaves for trees and bushes: small flat leaves around a point.</summary>
        public void Tuft(Vector3 at, float r, int leaves, float size, Look look, int seed)
        {
            for (int i = 0; i < leaves; i++)
            {
                float around = (i + seed) * 2.3999f;
                float up = 1f - 2f * (i + 0.5f) / leaves;
                float flat = Mathf.Sqrt(1f - up * up);
                Vector3 way = new Vector3(Mathf.Cos(around) * flat, up, Mathf.Sin(around) * flat);
                Blade(at + way * r * (0.12f + 0.2f * (i % 3)), around, r * (0.45f + 0.16f * (i % 4)), size, r * (0.25f + 0.55f * up), size * 0.8f, look.Shade(0.82f + 0.09f * (i % 5)));
            }
        }
    }
}
