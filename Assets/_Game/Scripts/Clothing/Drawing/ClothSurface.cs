using System.Collections.Generic;
using CityGame.Characters.Body;
using UnityEngine;

namespace CityGame.Clothing.Drawing
{
    /// <summary>
    /// Where every dot of the flat pattern is on the body, and the other way round. Made once from the body that the editor shows, so that somebody can paint on
    /// the body itself: what is near the brush in the world is painted, wherever it lies on the pattern.
    /// </summary>
    public sealed class ClothSurface
    {
        public const int TileDots = 16;
        public const int TilesAcross = DesignTextures.Width / TileDots;
        private const int TilesUp = DesignTextures.Height / TileDots;

        public struct Tile
        {
            public bool used;
            public Vector3 middle;
            public float radius;
        }

        private const int W = DesignTextures.Width;
        private const int H = DesignTextures.Height;

        public readonly Vector3[] places = new Vector3[W * H];
        public readonly Vector3[] normals = new Vector3[W * H];

        /// <summary>1: on the thing; 2: just beside it, so that no plain edge is seen at a seam.</summary>
        public readonly byte[] covered = new byte[W * H];
        public readonly Tile[] tiles = new Tile[TilesAcross * TilesUp];

        /// <summary>Around everything that can be drawn on.</summary>
        public Bounds Room { get; private set; }

        private readonly List<Vector3> corners = new List<Vector3>();
        private readonly List<Vector3> flat = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();

        /// <summary>The triangles that the design is on, three corners each.</summary>
        private readonly List<int> drawn = new List<int>();

        public ClothSurface(Mesh mesh)
        {
            List<Vector3> directions = new List<Vector3>();
            mesh.GetVertices(corners);
            mesh.GetNormals(directions);
            mesh.GetUVs(1, flat);
            mesh.GetTriangles(triangles, 0);
            for (int t = 0; t < triangles.Count && flat.Count > 0; t += 3)
            {
                int a = triangles[t];
                int b = triangles[t + 1];
                int c = triangles[t + 2];
                if (flat[a].z < 199.5f)
                {
                    continue;
                }
                drawn.Add(a);
                drawn.Add(b);
                drawn.Add(c);
                Lay(a, b, c, directions);
            }
            Widen();
            Widen();
            for (int t = 0; t < tiles.Length; t++)
            {
                tiles[t] = Around(t);
            }
            for (int i = 0; i < drawn.Count; i++)
            {
                Bounds room = i == 0 ? new Bounds(corners[drawn[0]], Vector3.zero) : Room;
                room.Encapsulate(corners[drawn[i]]);
                Room = room;
            }
        }

        /// <summary>Around the parts of a body that have any design on them.</summary>
        public static Bounds RoomOf(Mesh mesh)
        {
            List<Vector3> places = new List<Vector3>();
            List<Vector3> cloth = new List<Vector3>();
            mesh.GetVertices(places);
            mesh.GetUVs(1, cloth);
            Bounds room = mesh.bounds;
            bool any = false;
            for (int i = 0; i < cloth.Count; i++)
            {
                if (cloth[i].z > 0.5f)
                {
                    room = any ? room : new Bounds(places[i], Vector3.zero);
                    any = true;
                    room.Encapsulate(places[i]);
                }
            }
            return room;
        }

        private void Lay(int a, int b, int c, List<Vector3> directions)
        {
            Vector2 p = new Vector2(flat[a].x * W, flat[a].y * H);
            Vector2 q = new Vector2(flat[b].x * W, flat[b].y * H);
            Vector2 r = new Vector2(flat[c].x * W, flat[c].y * H);
            float all = (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
            if (Mathf.Abs(all) < 1e-6f)
            {
                return;
            }
            int x0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p.x, Mathf.Min(q.x, r.x))), 0, W - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p.x, Mathf.Max(q.x, r.x))), 0, W - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(p.y, Mathf.Min(q.y, r.y))), 0, H - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(p.y, Mathf.Max(q.y, r.y))), 0, H - 1);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float w1 = ((px - p.x) * (r.y - p.y) - (py - p.y) * (r.x - p.x)) / all;
                    float w2 = ((q.x - p.x) * (py - p.y) - (q.y - p.y) * (px - p.x)) / all;
                    float w0 = 1f - w1 - w2;
                    if (w0 < -0.001f || w1 < -0.001f || w2 < -0.001f)
                    {
                        continue;
                    }
                    int i = y * W + x;
                    places[i] = corners[a] * w0 + corners[b] * w1 + corners[c] * w2;
                    normals[i] = (directions[a] * w0 + directions[b] * w1 + directions[c] * w2).normalized;
                    covered[i] = 1;
                }
            }
        }

        private void Widen()
        {
            List<int> added = new List<int>();
            List<int> from = new List<int>();
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (covered[i] != 0)
                    {
                        continue;
                    }
                    int near = x > 0 && covered[i - 1] != 0 ? i - 1 : x < W - 1 && covered[i + 1] != 0 ? i + 1 : y > 0 && covered[i - W] != 0 ? i - W : y < H - 1 && covered[i + W] != 0 ? i + W : -1;
                    if (near >= 0)
                    {
                        added.Add(i);
                        from.Add(near);
                    }
                }
            }
            for (int k = 0; k < added.Count; k++)
            {
                places[added[k]] = places[from[k]];
                normals[added[k]] = normals[from[k]];
                covered[added[k]] = 2;
            }
        }

        private Tile Around(int t)
        {
            int x0 = t % TilesAcross * TileDots;
            int y0 = t / TilesAcross * TileDots;
            Tile tile = default;
            Vector3 low = Vector3.zero;
            Vector3 high = Vector3.zero;
            for (int y = y0; y < y0 + TileDots; y++)
            {
                for (int i = y * W + x0; i < y * W + x0 + TileDots; i++)
                {
                    if (covered[i] == 0)
                    {
                        continue;
                    }
                    low = tile.used ? Vector3.Min(low, places[i]) : places[i];
                    high = tile.used ? Vector3.Max(high, places[i]) : places[i];
                    tile.used = true;
                }
            }
            tile.middle = (low + high) * 0.5f;
            tile.radius = (high - low).magnitude * 0.5f;
            return tile;
        }

        public struct Hit
        {
            public Vector3 place;
            public Vector3 normal;

            /// <summary>In dots on the flat pattern.</summary>
            public Vector2 flat;
            public float away;
        }

        /// <summary>The first thing on the body that a line meets, when that is the clothing. Front sides only, like the picture.</summary>
        public bool Ray(Vector3 from, Vector3 way, out Hit hit)
        {
            hit = new Hit { away = float.MaxValue };
            int first = -1;
            bool cloth = false;
            for (int pass = 0; pass < 2; pass++)
            {
                List<int> list = pass == 0 ? drawn : triangles;
                for (int t = 0; t < list.Count; t += 3)
                {
                    Vector3 a = corners[list[t]];
                    Vector3 e1 = corners[list[t + 1]] - a;
                    Vector3 e2 = corners[list[t + 2]] - a;
                    Vector3 h = Vector3.Cross(way, e2);
                    float det = Vector3.Dot(e1, h);
                    if (det < 1e-12f)
                    {
                        continue;
                    }
                    Vector3 s = from - a;
                    float u = Vector3.Dot(s, h);
                    if (u < 0f || u > det)
                    {
                        continue;
                    }
                    Vector3 q = Vector3.Cross(s, e1);
                    float v = Vector3.Dot(way, q);
                    if (v < 0f || u + v > det)
                    {
                        continue;
                    }
                    float away = Vector3.Dot(e2, q) / det;
                    if (away <= 0f || away >= hit.away - 1e-5f)
                    {
                        continue;
                    }
                    hit.away = away;
                    cloth = pass == 0;
                    first = t;
                    if (cloth)
                    {
                        Vector3 f = flat[list[t]] * (1f - (u + v) / det) + flat[list[t + 1]] * (u / det) + flat[list[t + 2]] * (v / det);
                        hit.flat = new Vector2(f.x * W, f.y * H);
                        hit.normal = Vector3.Cross(e1, e2).normalized;
                        hit.place = from + way * away;
                    }
                }
            }
            return first >= 0 && cloth;
        }
    }
}
