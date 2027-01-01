using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>What a part of a person is made of, for the light in CityCharacter.shader. Everything below 2 is drawn as it always was.</summary>
    public enum BodyStuff
    {
        Cloth = 2,
        Skin = 3,
        Hair = 4,
        Eye = 5,
        Leather = 6,
        Lips = 7
    }

    /// <summary>
    /// Collects the rounded parts of a person: grids of points with shared corners, so that the light runs smoothly over them, and with up to two bones
    /// per corner, so that elbows, knees and the waist bend instead of break. Reused between builds.
    /// </summary>
    public sealed class SmoothBodyKit
    {
        private readonly List<Vector3> places = new List<Vector3>(8192);
        private readonly List<Vector3> normals = new List<Vector3>(8192);
        private readonly List<Color32> colours = new List<Color32>(8192);
        private readonly List<Vector4> stuffs = new List<Vector4>(8192);
        private readonly List<BoneWeight> weights = new List<BoneWeight>(8192);
        private readonly List<int> triangles = new List<int>(32768);
        private readonly List<byte> tags = new List<byte>(8192);
        private readonly List<Vector3> cloths = new List<Vector3>();
        private readonly List<int> copies = new List<int>();
        private int from;
        private int columns;
        private int rows;
        private bool round;

        public BodyStuff Stuff { get; set; } = BodyStuff.Cloth;

        /// <summary>What a design is drawn on, see <see cref="ClothUv"/>. Skin never has one.</summary>
        public byte Tag { get; set; }

        /// <summary>How many folds the cloth has here, 0 to 0.95.</summary>
        public float Folds { get; set; }

        private int boneA;
        private int boneB;
        private float bendFrom;
        private float bendTo;

        public void Clear()
        {
            places.Clear();
            normals.Clear();
            colours.Clear();
            stuffs.Clear();
            weights.Clear();
            triangles.Clear();
            tags.Clear();
            Tag = 0;
            Folds = 0f;
            Bone(0);
        }

        public void Bone(int bone)
        {
            boneA = boneB = bone;
            bendFrom = float.NegativeInfinity;
            bendTo = float.NegativeInfinity;
        }

        /// <summary>Below <paramref name="low"/> everything follows the lower bone, above <paramref name="high"/> the upper one, and in between both.</summary>
        public void Bend(int lower, int upper, float low, float high)
        {
            boneA = lower;
            boneB = upper;
            bendFrom = low;
            bendTo = high;
        }

        private BoneWeight WeightAt(float y)
        {
            float up = boneA == boneB || bendTo <= bendFrom ? 1f : Mathf.SmoothStep(0f, 1f, (y - bendFrom) / (bendTo - bendFrom));
            return up >= 0.5f ? new BoneWeight { boneIndex0 = boneB, weight0 = up, boneIndex1 = boneA, weight1 = 1f - up } : new BoneWeight { boneIndex0 = boneA, weight0 = 1f - up, boneIndex1 = boneB, weight1 = up };
        }

        /// <summary>A sheet of points, row by row. With <paramref name="closed"/> the last column joins the first.</summary>
        public void Begin(int across, int along, bool closed)
        {
            from = places.Count;
            columns = across;
            rows = along;
            round = closed;
        }

        public void Point(Vector3 at, Color32 colour)
        {
            Point(at, colour, new Vector4(at.x, at.y, at.z, (int)Stuff + Mathf.Clamp(Folds, 0f, 0.95f)));
        }

        /// <summary>The same, but moving with the bones that are given (a skirt, that follows both legs).</summary>
        public void Point(Vector3 at, Color32 colour, BoneWeight weight)
        {
            Point(at, colour);
            weights[weights.Count - 1] = weight;
        }

        public void Point(Vector3 at, Color32 colour, Vector4 stuff)
        {
            places.Add(at);
            normals.Add(Vector3.zero);
            colours.Add(colour);
            stuffs.Add(stuff);
            weights.Add(WeightAt(at.y));
            tags.Add(Stuff == BodyStuff.Skin ? (byte)0 : Tag);
        }

        /// <summary>Joins the points. The front is where columns run to the left when rows run up (seen from outside), or the other way round when turned.</summary>
        public void End(bool turned = false)
        {
            int cells = round ? columns : columns - 1;
            int first = triangles.Count;
            for (int r = 0; r + 1 < rows; r++)
            {
                for (int c = 0; c < cells; c++)
                {
                    int next = (c + 1) % columns;
                    int a = from + r * columns + c;
                    int b = from + r * columns + next;
                    int d = a + columns;
                    int e = b + columns;
                    if (turned)
                    {
                        Triangle(a, d, e);
                        Triangle(a, e, b);
                    }
                    else
                    {
                        Triangle(a, e, d);
                        Triangle(a, b, e);
                    }
                }
            }
            for (int i = first; i < triangles.Count; i += 3)
            {
                int a = triangles[i];
                int b = triangles[i + 1];
                int c = triangles[i + 2];
                Vector3 n = Vector3.Cross(places[b] - places[a], places[c] - places[a]);
                normals[a] += n;
                normals[b] += n;
                normals[c] += n;
            }
            // The points of a tip lie on top of each other: they share one direction.
            Tip(0);
            Tip(rows - 1);
            for (int i = from; i < places.Count; i++)
            {
                normals[i] = normals[i].sqrMagnitude > 1e-20f ? normals[i].normalized : Vector3.up;
            }
        }

        private void Tip(int row)
        {
            int start = from + row * columns;
            if ((places[start] - places[start + columns / 2]).sqrMagnitude > 1e-9f || (places[start] - places[start + columns / 3]).sqrMagnitude > 1e-9f)
            {
                return;
            }
            Vector3 sum = Vector3.zero;
            for (int c = 0; c < columns; c++)
            {
                sum += normals[start + c];
            }
            for (int c = 0; c < columns; c++)
            {
                normals[start + c] = sum;
            }
        }

        private void Triangle(int a, int b, int c)
        {
            if ((places[a] - places[b]).sqrMagnitude < 1e-12f || (places[b] - places[c]).sqrMagnitude < 1e-12f || (places[a] - places[c]).sqrMagnitude < 1e-12f)
            {
                return;
            }
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>One ring of a tube: its middle, half its width and depth.</summary>
        public struct Ring
        {
            public Vector3 middle;
            public float wide;
            public float deep;
            public Color32 colour;
            public float folds;

            public Ring(float x, float y, float z, float wide, float deep, Color32 colour, float folds = 0f)
            {
                middle = new Vector3(x, y, z);
                this.wide = wide;
                this.deep = deep;
                this.colour = colour;
                this.folds = folds;
            }
        }

        /// <summary>Half the side of a rounded square at an angle: 2 is a circle, higher is more like a box.</summary>
        public static Vector2 Round(float angle, float square)
        {
            float s = Mathf.Sin(angle);
            float c = Mathf.Cos(angle);
            float p = 2f / square;
            return new Vector2(Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), p), Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), p));
        }

        /// <summary>A tube through rings from low to high, made finer with smooth curves in between.</summary>
        public void Tube(Ring[] rings, int around, int between, float square, bool closeLow, bool closeHigh)
        {
            int count = (rings.Length - 1) * between + 1;
            Begin(around, count + (closeLow ? 1 : 0) + (closeHigh ? 1 : 0), true);
            if (closeLow)
            {
                Cap(rings[0], around);
            }
            for (int i = 0; i < count; i++)
            {
                int k = Mathf.Min(i / between, rings.Length - 2);
                float t = (i - k * between) / (float)between;
                Ring a = rings[Mathf.Max(0, k - 1)];
                Ring b = rings[k];
                Ring c = rings[k + 1];
                Ring d = rings[Mathf.Min(rings.Length - 1, k + 2)];
                Vector3 middle = new Vector3(Curve(a.middle.x, b.middle.x, c.middle.x, d.middle.x, t), Mathf.Lerp(b.middle.y, c.middle.y, t), Curve(a.middle.z, b.middle.z, c.middle.z, d.middle.z, t));
                float wide = Curve(a.wide, b.wide, c.wide, d.wide, t);
                float deep = Curve(a.deep, b.deep, c.deep, d.deep, t);
                Color32 colour = Color32.Lerp(b.colour, c.colour, t);
                Folds = Mathf.Lerp(b.folds, c.folds, t);
                for (int s = 0; s < around; s++)
                {
                    Vector2 p = Round(2f * Mathf.PI * s / around, square);
                    Point(middle + new Vector3(p.x * wide, 0f, p.y * deep), colour);
                }
            }
            if (closeHigh)
            {
                Cap(rings[rings.Length - 1], around);
            }
            Folds = 0f;
            End();
        }

        private void Cap(Ring ring, int around)
        {
            for (int s = 0; s < around; s++)
            {
                Point(ring.middle, ring.colour);
            }
        }

        public static float Curve(float a, float b, float c, float d, float t)
        {
            float t2 = t * t;
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t2 * t);
        }

        /// <summary>A tube along any line, each point with its own thickness (fingers, a pony tail, a scarf).</summary>
        public void Line(Vector3[] line, float[] thick, int around, Color32 colour, float flat = 1f)
        {
            Begin(around, line.Length + 2, true);
            for (int i = -1; i <= line.Length; i++)
            {
                int at = Mathf.Clamp(i, 0, line.Length - 1);
                Vector3 way = (line[Mathf.Min(line.Length - 1, at + 1)] - line[Mathf.Max(0, at - 1)]).normalized;
                Vector3 side = Vector3.Cross(Mathf.Abs(way.z) > 0.9f ? Vector3.up : Vector3.forward, way).normalized;
                Vector3 up = Vector3.Cross(way, side);
                float r = i == at ? thick[at] : 0f;
                Vector3 middle = line[at] + (i < 0 ? -way : i > at ? way : Vector3.zero) * (thick[at] * 0.6f);
                for (int s = 0; s < around; s++)
                {
                    float a = -2f * Mathf.PI * s / around;
                    Point(middle + side * (Mathf.Sin(a) * r) + up * (Mathf.Cos(a) * r * flat), colour);
                }
            }
            End(true);
        }

        /// <summary>A ball, turned when it needs to be (ears, a bun, a badge).</summary>
        public void Ball(Vector3 middle, Vector3 radius, Quaternion turn, int around, int rings, Color32 colour)
        {
            Begin(around, rings + 1, true);
            for (int r = 0; r <= rings; r++)
            {
                float up = Mathf.PI * (r / (float)rings - 0.5f);
                float flat = r == 0 || r == rings ? 0f : Mathf.Cos(up);
                for (int s = 0; s < around; s++)
                {
                    float a = 2f * Mathf.PI * s / around;
                    Point(middle + turn * Vector3.Scale(radius, new Vector3(Mathf.Sin(a) * flat, Mathf.Sin(up), Mathf.Cos(a) * flat)), colour);
                }
            }
            End();
        }

        public Mesh ToMesh(string name, Matrix4x4[] bindposes, CharacterMeshBuilder.Build body)
        {
            Mesh mesh = new Mesh { name = name };
            bool designs = ClothUv.Wanted;
            if (designs)
            {
                ClothUv.Make(places, normals, triangles, tags, body, cloths, copies);
                for (int i = 0; i < copies.Count; i++)
                {
                    colours.Add(colours[copies[i]]);
                    stuffs.Add(stuffs[copies[i]]);
                    weights.Add(weights[copies[i]]);
                }
            }
            mesh.SetVertices(places);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetUVs(0, stuffs);
            if (designs)
            {
                mesh.SetUVs(1, cloths);
            }
            mesh.SetTriangles(triangles, 0, true);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bindposes;
            mesh.UploadMeshData(false);
            return mesh;
        }

        public int TriangleCount => triangles.Count / 3;
    }
}
