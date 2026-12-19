using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The material numbers the interior shader knows.</summary>
    public enum InteriorSurface : byte
    {
        Plastic = 0,
        Fabric = 1,
        Leather = 2,
        Vinyl = 3,
        Suede = 4,
        Wood = 5,
        Metal = 6,
        /// <summary>A strip of the ambient light itself.</summary>
        Strip = 7,
        Carpet = 8,
        Lining = 9,
        Glass = 10
    }

    /// <summary>A material with its colour; alpha of the colour is the gloss.</summary>
    public struct InteriorPaint
    {
        public InteriorSurface surface;
        public Color32 colour;
        /// <summary>0..1: lit at night.</summary>
        public float glow;

        public InteriorPaint(InteriorSurface surface, int r, int g, int b, int gloss, float glow = 0f)
        {
            this.surface = surface;
            colour = new Color32((byte)r, (byte)g, (byte)b, (byte)gloss);
            this.glow = glow;
        }

        public InteriorPaint Shade(float factor)
        {
            InteriorPaint p = this;
            p.colour = CarMeshBuilder.Shade(colour, factor, colour.a);
            return p;
        }
    }

    /// <summary>
    /// Builds smooth shapes for car interiors: rounded boxes, swept profiles and tubes, with material numbers and texture coordinates in
    /// metres. Only used when an interior is made (once per model and choice of materials), never per frame.
    /// </summary>
    public sealed class InteriorBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>(8192);
        private readonly List<Vector3> normals = new List<Vector3>(8192);
        private readonly List<Color32> colours = new List<Color32>(8192);
        private readonly List<Vector4> uvs = new List<Vector4>(8192);
        private readonly List<byte> parts = new List<byte>(8192);
        private readonly List<int> triangles = new List<int>(16384);
        private readonly List<Vector3> strips = new List<Vector3>(64);

        private byte part;

        /// <summary>Everything added is put through this first (for things built in their own space, like the steering wheel's pods).</summary>
        public Matrix4x4 Space { get; set; } = Matrix4x4.identity;

        public int VertexCount => vertices.Count;
        public int TriangleCount => triangles.Count / 3;
        public IReadOnlyList<Vector3> Vertices => vertices;

        /// <summary>What is added from now on belongs to this loose part (a door), -1 for none.</summary>
        public void SetPart(int index)
        {
            part = (byte)(index + 1);
        }

        private int Add(Vector3 position, Vector3 normal, float u, float v, in InteriorPaint paint)
        {
            vertices.Add(Space.MultiplyPoint3x4(position));
            normals.Add(Space.MultiplyVector(normal).normalized);
            colours.Add(paint.colour);
            uvs.Add(new Vector4(u, v, (float)paint.surface, paint.glow));
            parts.Add(part);
            return vertices.Count - 1;
        }

        /// <summary>A flat quad, clockwise seen from the front.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, in InteriorPaint paint)
        {
            Vector3 n = Vector3.Cross(b - a, d - a);
            if (n.sqrMagnitude < 1e-12f)
            {
                n = Vector3.Cross(c - b, a - b);
            }
            n.Normalize();
            float w = (d - a).magnitude;
            float h = (b - a).magnitude;
            int i = Add(a, n, 0f, 0f, paint);
            Add(b, n, 0f, h, paint);
            Add(c, n, w, h, paint);
            Add(d, n, w, 0f, paint);
            Two(i, i + 1, i + 2, i + 3);
        }

        private void Two(int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(d);
        }

        /// <summary>
        /// A box with rounded edges. <paramref name="steps"/> is the number of steps in each rounding (0 = flat bevel, few triangles).
        /// </summary>
        public void RoundBox(Vector3 centre, Vector3 size, float radius, Quaternion rotation, int steps, in InteriorPaint paint)
        {
            Vector3 half = size * 0.5f;
            radius = Mathf.Min(radius, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.98f);
            int k = Mathf.Max(1, steps);
            int side = 2 * k + 2;
            Vector3 inner = half - Vector3.one * radius;
            for (int face = 0; face < 6; face++)
            {
                int axis = face >> 1;
                float sign = (face & 1) == 0 ? 1f : -1f;
                int first = vertices.Count;
                for (int j = 0; j < side; j++)
                {
                    for (int i = 0; i < side; i++)
                    {
                        Vector3 p = Vector3.zero;
                        p[axis] = sign * half[axis];
                        p[(axis + 1) % 3] = Along(i, k, half[(axis + 1) % 3], radius);
                        p[(axis + 2) % 3] = Along(j, k, half[(axis + 2) % 3], radius);
                        Vector3 core = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                        Vector3 n = (p - core).normalized;
                        Vector3 at = core + n * radius;
                        Add(centre + rotation * at, rotation * n, at[(axis + 1) % 3], at[(axis + 2) % 3], paint);
                    }
                }
                for (int j = 0; j < side - 1; j++)
                {
                    for (int i = 0; i < side - 1; i++)
                    {
                        int a = first + j * side + i;
                        if (sign > 0f)
                        {
                            Two(a, a + 1, a + side + 1, a + side);
                        }
                        else
                        {
                            Two(a, a + side, a + side + 1, a + 1);
                        }
                    }
                }
            }
        }

        /// <summary>The steps along one side of a rounded box: close together in the corners (in angle), one long step between them.</summary>
        private static float Along(int index, int steps, float half, float radius)
        {
            bool low = index <= steps;
            int within = low ? steps - index : index - steps - 1;
            float offset = Mathf.Tan(within / (float)steps * 45f * Mathf.Deg2Rad) * radius;
            float value = half - radius + offset;
            return low ? -value : value;
        }

        /// <summary>
        /// A smooth skin over rows of points. It faces <paramref name="to"/>, or away from it when <paramref name="away"/> is set.
        /// <paramref name="closed"/> joins the last point of each row with the first.
        /// </summary>
        public void Skin(Vector3[][] rows, Vector3 to, bool away, bool closed, in InteriorPaint paint)
        {
            int r = rows.Length;
            int c = rows[0].Length;
            int first = vertices.Count;
            Vector3[] n = new Vector3[r * c];
            float facing = 0f;
            for (int j = 0; j < r; j++)
            {
                for (int i = 0; i < c; i++)
                {
                    Vector3 left = closed ? rows[j][(i + c - 1) % c] : rows[j][Mathf.Max(0, i - 1)];
                    Vector3 right = closed ? rows[j][(i + 1) % c] : rows[j][Mathf.Min(c - 1, i + 1)];
                    Vector3 down = rows[Mathf.Max(0, j - 1)][i];
                    Vector3 up = rows[Mathf.Min(r - 1, j + 1)][i];
                    Vector3 normal = Vector3.Cross(up - down, right - left).normalized;
                    n[j * c + i] = normal;
                    facing += Vector3.Dot(normal, (to - rows[j][i]).normalized);
                }
            }
            bool flip = away ? facing > 0f : facing < 0f;
            float v = 0f;
            for (int j = 0; j < r; j++)
            {
                float u = 0f;
                v += j > 0 ? (rows[j][0] - rows[j - 1][0]).magnitude : 0f;
                for (int i = 0; i < c; i++)
                {
                    u += i > 0 ? (rows[j][i] - rows[j][i - 1]).magnitude : 0f;
                    Add(rows[j][i], flip ? -n[j * c + i] : n[j * c + i], u, v, paint);
                }
            }
            int across = closed ? c : c - 1;
            for (int j = 0; j < r - 1; j++)
            {
                for (int i = 0; i < across; i++)
                {
                    int a = first + j * c + i;
                    int b = first + j * c + (i + 1) % c;
                    int d = a + c;
                    int e = b + c;
                    if (flip)
                    {
                        Two(a, b, e, d);
                    }
                    else
                    {
                        Two(a, d, e, b);
                    }
                }
            }
        }

        /// <summary>A round bar along a path.</summary>
        public void Tube(Vector3[] path, float radius, int sides, bool closed, in InteriorPaint paint)
        {
            int n = path.Length;
            Vector3[][] rows = new Vector3[closed ? n + 1 : n][];
            Vector3 reference = Vector3.zero;
            for (int j = 0; j < rows.Length; j++)
            {
                int at = j % n;
                Vector3 before = closed ? path[(at + n - 1) % n] : path[Mathf.Max(0, at - 1)];
                Vector3 after = closed ? path[(at + 1) % n] : path[Mathf.Min(n - 1, at + 1)];
                Vector3 way = (after - before).normalized;
                if (j == 0)
                {
                    reference = Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right;
                    reference = closed ? Vector3.forward : reference;
                }
                Vector3 side = Vector3.Cross(way, reference).normalized;
                Vector3 up = Vector3.Cross(side, way).normalized;
                rows[j] = new Vector3[sides];
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    rows[j][i] = path[at] + side * (Mathf.Cos(a) * radius) + up * (Mathf.Sin(a) * radius);
                }
            }
            // Which way is outside is the same everywhere along the tube: decide it at the first ring.
            Vector3 normal = Vector3.Cross(rows[1][0] - rows[0][0], rows[0][1] - rows[0][sides - 1]);
            bool outward = Vector3.Dot(normal, rows[0][0] - path[0]) > 0f;
            int first = vertices.Count;
            float v = 0f;
            for (int j = 0; j < rows.Length; j++)
            {
                v += j > 0 ? (path[j % n] - path[j - 1]).magnitude : 0f;
                for (int i = 0; i < sides; i++)
                {
                    Add(rows[j][i], (rows[j][i] - path[j % n]).normalized, i * radius * 6.28f / sides, v, paint);
                }
            }
            for (int j = 0; j < rows.Length - 1; j++)
            {
                for (int i = 0; i < sides; i++)
                {
                    int a = first + j * sides + i;
                    int b = first + j * sides + (i + 1) % sides;
                    if (outward)
                    {
                        Two(a, a + sides, b + sides, b);
                    }
                    else
                    {
                        Two(a, b, b + sides, a + sides);
                    }
                }
            }
        }

        /// <summary>A round button or knob standing on a surface, its front towards <paramref name="rotation"/> * back.</summary>
        public void Knob(Vector3 centre, Quaternion rotation, float radius, float height, int sides, in InteriorPaint rim, in InteriorPaint face)
        {
            int first = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Add(centre + rotation * (way * radius), rotation * way, i * 0.01f, 0f, rim);
                Add(centre + rotation * (way * (radius * 0.94f) + Vector3.back * height), rotation * way, i * 0.01f, height, rim);
            }
            for (int i = 0; i < sides; i++)
            {
                int a = first + i * 2;
                int b = first + (i + 1) % sides * 2;
                Two(a, a + 1, b + 1, b);
            }
            int middle = Add(centre + rotation * (Vector3.back * height), rotation * Vector3.back, 0f, 0f, face);
            int ring = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (radius * 0.94f);
                Add(centre + rotation * (way + Vector3.back * height), rotation * Vector3.back, way.x, way.y, face);
            }
            for (int i = 0; i < sides; i++)
            {
                triangles.Add(middle);
                triangles.Add(ring + (i + 1) % sides);
                triangles.Add(ring + i);
            }
        }

        /// <summary>A thin light strip between points; what is near it glows softly in the dark.</summary>
        public void LightStrip(Vector3[] path, float radius, int sides)
        {
            InteriorPaint strip = new InteriorPaint(InteriorSurface.Strip, 200, 200, 200, 60);
            Tube(path, radius, sides, false, strip);
            for (int i = 0; i < path.Length; i++)
            {
                strips.Add(Space.MultiplyPoint3x4(path[i]));
                if (i > 0)
                {
                    strips.Add(Space.MultiplyPoint3x4((path[i] + path[i - 1]) * 0.5f));
                }
            }
        }

        /// <summary>Darkens what is low and hidden, works out how much ambient light arrives, and makes the mesh.</summary>
        public InteriorMesh Finish(string name, float floorY, float beltY)
        {
            List<Vector2> extra = new List<Vector2>(vertices.Count);
            for (int i = 0; i < vertices.Count; i++)
            {
                float open = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01((vertices[i].y - floorY) / Mathf.Max(0.1f, beltY - floorY)));
                Color32 c = colours[i];
                colours[i] = CarMeshBuilder.Shade(c, open, c.a);
                float light = 0f;
                for (int s = 0; s < strips.Count; s++)
                {
                    Vector3 to = strips[s] - vertices[i];
                    float d = to.magnitude;
                    if (d < 0.7f)
                    {
                        float towards = 0.35f + 0.65f * Mathf.Max(0f, Vector3.Dot(normals[i], to / Mathf.Max(d, 0.01f)));
                        float near = 1f - d / 0.7f;
                        light += near * near * towards;
                    }
                }
                extra.Add(new Vector2(Mathf.Min(1.2f, light * 0.35f), 0f));
            }
            Mesh mesh = new Mesh { name = name };
            if (vertices.Count > 65000)
            {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, extra);
            mesh.SetTriangles(triangles, 0, true);
            return new InteriorMesh(mesh, triangles.ToArray(), parts.ToArray());
        }

        /// <summary>A plain mesh of what was added, without the cabin's shading (the steering wheel).</summary>
        public Mesh FinishPlain(string name)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, new List<Vector2>(new Vector2[vertices.Count]));
            mesh.SetTriangles(triangles, 0, true);
            return mesh;
        }
    }

    /// <summary>A finished interior: the mesh, and which triangles belong to which door.</summary>
    public sealed class InteriorMesh
    {
        public readonly Mesh mesh;
        private readonly int[] triangles;
        private readonly byte[] parts;
        private readonly Mesh[] doors = new Mesh[VehicleLooseParts.Count];

        public InteriorMesh(Mesh mesh, int[] triangles, byte[] parts)
        {
            this.mesh = mesh;
            this.triangles = triangles;
            this.parts = parts;
        }

        public int Triangles => triangles.Length / 3;

        /// <summary>The triangles without the doors in <paramref name="hidden"/> (one bit per loose part).</summary>
        public List<int> Without(ushort hidden)
        {
            List<int> kept = new List<int>(triangles.Length);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int part = parts[triangles[i]] - 1;
                if (part < 0 || !VehicleLooseParts.Has(hidden, part))
                {
                    kept.Add(triangles[i]);
                    kept.Add(triangles[i + 1]);
                    kept.Add(triangles[i + 2]);
                }
            }
            return kept;
        }

        /// <summary>Only the inside of one door, for while it swings open. Made when first needed.</summary>
        public Mesh Door(int part)
        {
            if (doors[part] == null)
            {
                List<int> own = new List<int>();
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    if (parts[triangles[i]] - 1 == part)
                    {
                        own.Add(triangles[i]);
                        own.Add(triangles[i + 1]);
                        own.Add(triangles[i + 2]);
                    }
                }
                Mesh door = Object.Instantiate(mesh);
                door.name = mesh.name + " " + VehicleLooseParts.Ids[part];
                door.SetTriangles(own, 0, true);
                doors[part] = door;
            }
            return doors[part];
        }
    }
}
