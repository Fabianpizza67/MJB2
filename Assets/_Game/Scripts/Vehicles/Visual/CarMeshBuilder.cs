using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Collects flat-shaded quads and boxes with vertex colours (alpha = gloss) and turns them into a mesh. Only used when a car
    /// model is built (once per model and colour), never per frame.
    /// </summary>
    public sealed class CarMeshBuilder
    {
        public readonly List<Vector3> vertices = new List<Vector3>(2048);
        public readonly List<Vector3> normals = new List<Vector3>(2048);
        public readonly List<Color32> colors = new List<Color32>(2048);
        public readonly List<int> triangles = new List<int>(4096);

        /// <summary>Which body region every vertex belongs to (for dents): 0 none, 1 front, 2 rear, 3 left, 4 right.</summary>
        public readonly List<byte> regions = new List<byte>(2048);

        public byte Region { get; set; }

        /// <summary>Which loose part every vertex belongs to: 0 none, otherwise the number in <see cref="VehicleLooseParts"/> + 1.</summary>
        public readonly List<byte> parts = new List<byte>(2048);

        private byte part;

        /// <summary>What is added from now on belongs to this part (-1 for none).</summary>
        public void SetPart(int index)
        {
            part = (byte)(index + 1);
        }

        /// <summary>Gives vertices that were already added to a part.</summary>
        public void TagFrom(int first, int count, int index)
        {
            for (int i = first; i < first + count; i++)
            {
                parts[i] = (byte)(index + 1);
            }
        }

        public int VertexCount => vertices.Count;

        public void Clear()
        {
            vertices.Clear();
            normals.Clear();
            colors.Clear();
            triangles.Clear();
            regions.Clear();
            parts.Clear();
            part = 0;
            Region = 0;
        }

        /// <summary>A quad a-b-c-d (clockwise seen from the front) with one flat normal.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
        {
            Vector3 n = Vector3.Cross(b - a, d - a);
            if (n.sqrMagnitude < 1e-10f)
            {
                n = Vector3.Cross(c - b, a - b);
            }
            n.Normalize();
            int i = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int k = 0; k < 4; k++)
            {
                normals.Add(n);
                colors.Add(color);
                regions.Add(Region);
                parts.Add(part);
            }
            triangles.Add(i);
            triangles.Add(i + 1);
            triangles.Add(i + 2);
            triangles.Add(i);
            triangles.Add(i + 2);
            triangles.Add(i + 3);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color32 color)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int i = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            for (int k = 0; k < 3; k++)
            {
                normals.Add(n);
                colors.Add(color);
                regions.Add(Region);
                parts.Add(part);
            }
            triangles.Add(i);
            triangles.Add(i + 1);
            triangles.Add(i + 2);
        }

        /// <summary>A quad in any winding that shows the side pointing along <paramref name="outward"/>; a corner that falls together with the next leaves a triangle.</summary>
        public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color32 color)
        {
            const float same = 1e-7f;
            if ((a - b).sqrMagnitude < same)
            {
                Tri(a, c, d, outward, color);
            }
            else if ((c - d).sqrMagnitude < same)
            {
                Tri(a, b, c, outward, color);
            }
            else if ((b - c).sqrMagnitude < same)
            {
                Tri(a, b, d, outward, color);
            }
            else if ((a - d).sqrMagnitude < same)
            {
                Tri(a, b, c, outward, color);
            }
            else if (Vector3.Dot(Vector3.Cross(c - a, d - b), outward) >= 0f)
            {
                Quad(a, b, c, d, color);
            }
            else
            {
                Quad(a, d, c, b, color);
            }
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color32 color)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f)
            {
                return;
            }
            if (Vector3.Dot(n, outward) >= 0f)
            {
                Triangle(a, b, c, color);
            }
            else
            {
                Triangle(a, c, b, color);
            }
        }

        private readonly Dictionary<long, int> first = new Dictionary<long, int>(2048);
        private int[] next = new int[0];
        private readonly List<Vector3> smooth = new List<Vector3>(2048);

        /// <summary>Rounds the light over edges flatter than an angle: corners in the same place share their normal. Sharper edges stay sharp.</summary>
        public void Smooth(int from, float degrees)
        {
            float limit = Mathf.Cos(degrees * Mathf.Deg2Rad);
            first.Clear();
            smooth.Clear();
            if (next.Length < vertices.Count)
            {
                next = new int[vertices.Count * 2];
            }
            for (int i = from; i < vertices.Count; i++)
            {
                long key = Key(vertices[i]);
                next[i] = first.TryGetValue(key, out int other) ? other : -1;
                first[key] = i;
            }
            for (int i = from; i < vertices.Count; i++)
            {
                Vector3 own = normals[i];
                Vector3 sum = Vector3.zero;
                for (int j = first[Key(vertices[i])]; j >= 0; j = next[j])
                {
                    if (Vector3.Dot(own, normals[j]) >= limit)
                    {
                        sum += normals[j];
                    }
                }
                smooth.Add(sum.normalized);
            }
            for (int i = 0; i < smooth.Count; i++)
            {
                normals[from + i] = smooth[i];
            }
        }

        /// <summary>The place in half millimetres.</summary>
        private static long Key(Vector3 p)
        {
            return ((long)Mathf.RoundToInt(p.x * 2000f) & 0xFFFFF) << 40 | ((long)Mathf.RoundToInt(p.y * 2000f) & 0xFFFFF) << 20 | (long)Mathf.RoundToInt(p.z * 2000f) & 0xFFFFF;
        }

        /// <summary>An axis-aligned box between two corners.</summary>
        public void Box(Vector3 min, Vector3 max, Color32 color, bool bottom = true)
        {
            Hexahedron(
                new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z), new Vector3(max.x, min.y, max.z), new Vector3(min.x, min.y, max.z),
                new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z), new Vector3(max.x, max.y, max.z), new Vector3(min.x, max.y, max.z),
                color, bottom);
        }

        /// <summary>
        /// Any six-sided solid from its 8 corners: bottom 0..3 and top 4..7, each ring going -x-z, +x-z, +x+z, -x+z.
        /// Used for tapered cabins, sloped hoods and bevelled bumpers.
        /// </summary>
        public void Hexahedron(Vector3 b0, Vector3 b1, Vector3 b2, Vector3 b3, Vector3 t0, Vector3 t1, Vector3 t2, Vector3 t3, Color32 color, bool bottom = true)
        {
            Quad(t0, t3, t2, t1, color);
            if (bottom)
            {
                Quad(b0, b1, b2, b3, color);
            }
            Quad(b0, t0, t1, b1, color);
            Quad(b2, t2, t3, b3, color);
            Quad(b3, t3, t0, b0, color);
            Quad(b1, t1, t2, b2, color);
        }

        /// <summary>A ring (torus) in the local XY plane around the origin, for steering wheels.</summary>
        public void Ring(Vector3 centre, Quaternion rotation, float radius, float thickness, int segments, int sides, Color32 color)
        {
            for (int s = 0; s < segments; s++)
            {
                float a0 = s * Mathf.PI * 2f / segments;
                float a1 = (s + 1) * Mathf.PI * 2f / segments;
                for (int k = 0; k < sides; k++)
                {
                    float b0 = k * Mathf.PI * 2f / sides;
                    float b1 = (k + 1) * Mathf.PI * 2f / sides;
                    Quad(centre + rotation * TorusPoint(a0, b0, radius, thickness), centre + rotation * TorusPoint(a1, b0, radius, thickness),
                        centre + rotation * TorusPoint(a1, b1, radius, thickness), centre + rotation * TorusPoint(a0, b1, radius, thickness), color);
                }
            }
        }

        private static Vector3 TorusPoint(float a, float b, float radius, float thickness)
        {
            float r = radius + Mathf.Cos(b) * thickness;
            return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Mathf.Sin(b) * thickness);
        }

        /// <summary>A cylinder along the local X axis (wheels), with closed ends of a second colour.</summary>
        public void Cylinder(Vector3 centre, float radius, float width, int sides, Color32 tread, Color32 face, Color32 hub)
        {
            float h = width * 0.5f;
            for (int s = 0; s < sides; s++)
            {
                float a0 = s * Mathf.PI * 2f / sides;
                float a1 = (s + 1) * Mathf.PI * 2f / sides;
                Vector3 p0 = new Vector3(0f, Mathf.Cos(a0) * radius, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(0f, Mathf.Cos(a1) * radius, Mathf.Sin(a1) * radius);
                Vector3 l = new Vector3(-h, 0f, 0f);
                Vector3 r = new Vector3(h, 0f, 0f);
                Quad(centre + p0 + l, centre + p1 + l, centre + p1 + r, centre + p0 + r, tread);
                // Rims: an outer tyre band and an inner rim disc on both faces.
                Vector3 q0 = p0 * 0.62f;
                Vector3 q1 = p1 * 0.62f;
                Quad(centre + p0 + r, centre + p1 + r, centre + q1 + r, centre + q0 + r, tread);
                Quad(centre + q0 + l, centre + q1 + l, centre + p1 + l, centre + p0 + l, tread);
                Color32 spoke = (s & 1) == 0 ? face : hub;
                Triangle(centre + r * 1.02f, centre + q0 + r * 1.02f, centre + q1 + r * 1.02f, spoke);
                Triangle(centre + l * 1.02f, centre + q1 + l * 1.02f, centre + q0 + l * 1.02f, spoke);
            }
        }

        public Mesh ToMesh(string name)
        {
            Mesh mesh = new Mesh { name = name };
            if (vertices.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, true);
            mesh.UploadMeshData(false);
            return mesh;
        }

        public static Color32 Shade(Color32 c, float factor, byte gloss)
        {
            return new Color32((byte)Mathf.Clamp(c.r * factor, 0f, 255f), (byte)Mathf.Clamp(c.g * factor, 0f, 255f), (byte)Mathf.Clamp(c.b * factor, 0f, 255f), gloss);
        }
    }
}
