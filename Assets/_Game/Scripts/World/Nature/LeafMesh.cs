using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Nature
{
    /// <summary>
    /// Collects the corners of plants: lumpy balls of leaves, loose leaves, trunks and branches, all with a colour per
    /// corner. Uses no Unity objects, so it works on any thread.
    /// </summary>
    public sealed class LeafMesh
    {
        public readonly List<Vector3> positions = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Color32> colours = new List<Color32>();
        public readonly List<int> triangles = new List<int>();

        private static readonly Vector3[][] BallPoints = new Vector3[2][];
        private static readonly int[][] BallTriangles = new int[2][];

        static LeafMesh()
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            List<Vector3> p = new List<Vector3>
            {
                new Vector3(-1f, t, 0f), new Vector3(1f, t, 0f), new Vector3(-1f, -t, 0f), new Vector3(1f, -t, 0f),
                new Vector3(0f, -1f, t), new Vector3(0f, 1f, t), new Vector3(0f, -1f, -t), new Vector3(0f, 1f, -t),
                new Vector3(t, 0f, -1f), new Vector3(t, 0f, 1f), new Vector3(-t, 0f, -1f), new Vector3(-t, 0f, 1f)
            };
            for (int i = 0; i < p.Count; i++)
            {
                p[i] = p[i].normalized;
            }
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            BallPoints[0] = p.ToArray();
            BallTriangles[0] = Outward(p, new List<int>(faces));

            Dictionary<long, int> middles = new Dictionary<long, int>();
            List<int> finer = new List<int>();
            for (int i = 0; i < faces.Length; i += 3)
            {
                int a = faces[i];
                int b = faces[i + 1];
                int c = faces[i + 2];
                int ab = Middle(p, middles, a, b);
                int bc = Middle(p, middles, b, c);
                int ca = Middle(p, middles, c, a);
                finer.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            BallPoints[1] = p.ToArray();
            BallTriangles[1] = Outward(p, finer);
        }

        private static int Middle(List<Vector3> p, Dictionary<long, int> known, int a, int b)
        {
            long key = Mathf.Min(a, b) * 1000L + Mathf.Max(a, b);
            if (!known.TryGetValue(key, out int index))
            {
                index = p.Count;
                p.Add(((p[a] + p[b]) * 0.5f).normalized);
                known.Add(key, index);
            }
            return index;
        }

        /// <summary>Turns every triangle of a ball so that its outside is drawn.</summary>
        private static int[] Outward(List<Vector3> p, List<int> t)
        {
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = p[t[i]];
                if (Vector3.Dot(Vector3.Cross(p[t[i + 1]] - a, p[t[i + 2]] - a), a) < 0f)
                {
                    int keep = t[i + 1];
                    t[i + 1] = t[i + 2];
                    t[i + 2] = keep;
                }
            }
            return t.ToArray();
        }

        /// <summary>
        /// A bunch of leaves: a ball with dents. The light falls on it partly as on the whole crown (around
        /// <paramref name="crown"/>) and partly as on the bunch itself; low corners are darker.
        /// </summary>
        public void Lump(Vector3 centre, Vector3 size, Color colour, Vector3 crown, float low, float high, System.Random random, float rough, int detail)
        {
            Vector3[] ball = BallPoints[detail];
            int first = positions.Count;
            for (int i = 0; i < ball.Length; i++)
            {
                float dent = 1f + ((float)random.NextDouble() * 2f - 1f) * rough;
                Vector3 at = centre + Vector3.Scale(ball[i], size) * dent;
                Add(at, ball[i], crown, Shade(colour, at.y, low, high, ball[i].y, 0.94f + (float)random.NextDouble() * 0.12f));
            }
            int[] t = BallTriangles[detail];
            for (int i = 0; i < t.Length; i++)
            {
                triangles.Add(first + t[i]);
            }
        }

        public void Leaf(Vector3 at, Vector3 way, float size, Color colour, Vector3 crown, float low, float high, System.Random random)
        {
            Vector3 random3 = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f);
            Vector3 face = (way + random3 * 1.3f).normalized;
            Vector3 side = Vector3.Cross(face, Mathf.Abs(face.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, face);
            float turn = (float)random.NextDouble() * 6.28f;
            Vector3 u = side * Mathf.Cos(turn) + up * Mathf.Sin(turn);
            Vector3 v = up * Mathf.Cos(turn) - side * Mathf.Sin(turn);
            Color c = Shade(colour, at.y, low, high, way.y, 1f);
            int first = positions.Count;
            Add(at + u * size, way, crown, c);
            Add(at - u * size * 0.6f + v * size * 0.75f, way, crown, c);
            Add(at - u * size * 0.6f - v * size * 0.75f, way, crown, c);
            Triangle(first, first + 1, first + 2, face);
        }

        private void Add(Vector3 at, Vector3 way, Vector3 crown, Color c)
        {
            positions.Add(at);
            normals.Add((way + (at - crown).normalized * 0.9f + Vector3.up * 0.15f).normalized);
            colours.Add(Opaque(c));
        }

        private static Color Shade(Color c, float y, float low, float high, float facing, float tone)
        {
            float t = Mathf.Clamp01((y - low) / Mathf.Max(0.01f, high - low));
            float light = Mathf.Lerp(0.66f, 1.10f, t) * (0.90f + 0.12f * facing) * tone;
            // Leaves in the sun are a little yellower than those in the shade.
            return new Color(c.r * light * (0.96f + 0.08f * t), c.g * light, c.b * light * (1.06f - 0.1f * t));
        }

        /// <summary>Alpha 0: the shader darkens corners with alpha when it rains, which is for roads.</summary>
        private static Color32 Opaque(Color c)
        {
            return new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), 0);
        }

        /// <summary>A ring of corners round an upright trunk; <paramref name="marks"/> is the chance of a dark spot (birch).</summary>
        public int Ring(Vector3 centre, float radius, int sides, Color colour, System.Random random, float marks)
        {
            int first = positions.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                positions.Add(centre + way * radius * (0.94f + (float)random.NextDouble() * 0.12f));
                normals.Add(way);
                float tone = random.NextDouble() < marks ? 0.3f : 0.92f + (float)random.NextDouble() * 0.16f;
                colours.Add(Opaque(colour * tone));
            }
            return first;
        }

        public void Tube(int low, int high, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Vector3 outward = normals[low + i] + normals[low + j];
                Triangle(low + i, low + j, high + j, outward);
                Triangle(low + i, high + j, high + i, outward);
            }
        }

        public void Branch(Vector3 from, Vector3 to, float radius, Color colour, float tone)
        {
            Vector3 along = (to - from).normalized;
            Vector3 side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, along);
            int first = positions.Count;
            for (int end = 0; end < 2; end++)
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 2f * Mathf.PI / 3f;
                    Vector3 way = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    positions.Add((end == 0 ? from : to) + way * radius * (end == 0 ? 1f : 0.45f));
                    normals.Add(way);
                    colours.Add(Opaque(colour * tone));
                }
            }
            Tube(first, first + 3, 3);
        }

        public void Triangle(int a, int b, int c, Vector3 outward)
        {
            Vector3 pa = positions[a];
            bool turned = Vector3.Dot(Vector3.Cross(positions[b] - pa, positions[c] - pa), outward) < 0f;
            triangles.Add(a);
            triangles.Add(turned ? c : b);
            triangles.Add(turned ? b : c);
        }

        /// <summary>Main thread: a shared mesh that can still be merged.</summary>
        public static Mesh ToMesh(string name, IList<Vector3> positions, IList<Vector3> normals, IList<Color32> colours, IList<int> triangles)
        {
            Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(new List<Vector3>(positions));
            mesh.SetNormals(new List<Vector3>(normals));
            mesh.SetColors(new List<Color32>(colours));
            mesh.SetTriangles(new List<int>(triangles), 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public Mesh ToMesh(string name)
        {
            return ToMesh(name, positions, normals, colours, triangles);
        }
    }
}
