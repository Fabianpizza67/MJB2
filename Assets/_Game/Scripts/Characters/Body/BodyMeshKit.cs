using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>
    /// Collects flat-shaded, vertex-coloured triangles for one character mesh. Every triangle gets its own three
    /// vertices so the low-poly faces stay crisp, like the rest of the city. Reused between builds (no garbage per build).
    /// </summary>
    public sealed class BodyMeshKit
    {
        private readonly List<Vector3> vertices = new List<Vector3>(4096);
        private readonly List<Vector3> normals = new List<Vector3>(4096);
        private readonly List<Color32> colors = new List<Color32>(4096);
        private readonly List<int> triangles = new List<int>(4096);
        private readonly List<byte> bones = new List<byte>(4096);
        private readonly List<byte> tags = new List<byte>(4096);
        private readonly List<Vector3> cloths = new List<Vector3>();
        private readonly List<int> copies = new List<int>();
        private byte bone;
        private byte lowerBone;
        private float splitY = float.NegativeInfinity;

        public int TriangleCount => triangles.Count / 3;

        /// <summary>What a design is drawn on, see <see cref="ClothUv"/>; 0 for skin.</summary>
        public byte Tag { get; set; }

        public void Clear()
        {
            vertices.Clear();
            normals.Clear();
            colors.Clear();
            triangles.Clear();
            bones.Clear();
            tags.Clear();
            Tag = 0;
            SetBone(0);
        }

        /// <summary>Every vertex added from now on moves with this bone (see <see cref="CharacterRig"/>).</summary>
        public void SetBone(int index)
        {
            bone = (byte)index;
            lowerBone = bone;
            splitY = float.NegativeInfinity;
        }

        /// <summary>Vertices below <paramref name="split"/> move with the lower bone, the rest with the upper one (a bending torso).</summary>
        public void SetBones(int upper, int lower, float split)
        {
            bone = (byte)upper;
            lowerBone = (byte)lower;
            splitY = split;
        }

        /// <summary>For designs: large faces are cut where two pieces of the flat pattern meet, so that the seam is straight. Set by <see cref="ClothUv"/> users.</summary>
        public CharacterMeshBuilder.Build Body { get; set; }

        private static Vector3 Cut(Vector3 a, Vector3 b, int axis, float at)
        {
            return Vector3.Lerp(a, b, Mathf.Clamp01((at - a[axis]) / (b[axis] - a[axis])));
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color32 color)
        {
            if (Tag == 0 || !ClothUv.Seam(Tag, (a.x + b.x + c.x) / 3f, Body, out int axis, out float at))
            {
                Whole(a, b, c, color);
                return;
            }
            // Turned until the first corner is alone on its side.
            for (int i = 0; i < 3; i++)
            {
                bool side = a[axis] > at;
                if (side != b[axis] > at && side != c[axis] > at)
                {
                    Vector3 ab = Cut(a, b, axis, at);
                    Vector3 ac = Cut(a, c, axis, at);
                    Whole(a, ab, ac, color);
                    Whole(ab, b, c, color);
                    Whole(ab, c, ac, color);
                    return;
                }
                Vector3 first = a;
                a = b;
                b = c;
                c = first;
            }
            Whole(a, b, c, color);
        }

        private void Whole(Vector3 a, Vector3 b, Vector3 c, Color32 color)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f)
            {
                return;
            }
            normal.Normalize();
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            colors.Add(color);
            colors.Add(color);
            colors.Add(color);
            bones.Add(a.y < splitY ? lowerBone : bone);
            bones.Add(b.y < splitY ? lowerBone : bone);
            bones.Add(c.y < splitY ? lowerBone : bone);
            tags.Add(Tag);
            tags.Add(Tag);
            tags.Add(Tag);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
        }

        /// <summary>A quad a-b-c-d in clockwise order seen from the front (Unity's front face).</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
        {
            Triangle(a, b, c, color);
            Triangle(a, c, d, color);
        }

        /// <summary>A box with its bottom and top rectangles given separately (tapered limbs, the torso).</summary>
        public void Tapered(Vector3 bottomCenter, Vector2 bottomHalf, Vector3 topCenter, Vector2 topHalf, Color32 color, bool capBottom = true)
        {
            Vector3 b0 = bottomCenter + new Vector3(-bottomHalf.x, 0f, -bottomHalf.y);
            Vector3 b1 = bottomCenter + new Vector3(bottomHalf.x, 0f, -bottomHalf.y);
            Vector3 b2 = bottomCenter + new Vector3(bottomHalf.x, 0f, bottomHalf.y);
            Vector3 b3 = bottomCenter + new Vector3(-bottomHalf.x, 0f, bottomHalf.y);
            Vector3 t0 = topCenter + new Vector3(-topHalf.x, 0f, -topHalf.y);
            Vector3 t1 = topCenter + new Vector3(topHalf.x, 0f, -topHalf.y);
            Vector3 t2 = topCenter + new Vector3(topHalf.x, 0f, topHalf.y);
            Vector3 t3 = topCenter + new Vector3(-topHalf.x, 0f, topHalf.y);
            Quad(b0, t0, t1, b1, color); // back (-z)
            Quad(b1, t1, t2, b2, color); // right (+x)
            Quad(b2, t2, t3, b3, color); // front (+z)
            Quad(b3, t3, t0, b0, color); // left (-x)
            Quad(t0, t3, t2, t1, color); // top
            if (capBottom)
            {
                Quad(b0, b1, b2, b3, color);
            }
        }

        public void Box(Vector3 center, Vector3 size, Color32 color)
        {
            Vector3 half = size * 0.5f;
            Tapered(center - new Vector3(0f, half.y, 0f), new Vector2(half.x, half.z), center + new Vector3(0f, half.y, 0f), new Vector2(half.x, half.z), color);
        }

        /// <summary>A box turned around its centre (nose, hair strands).</summary>
        public void Box(Vector3 center, Vector3 size, Quaternion rotation, Color32 color)
        {
            Vector3 h = size * 0.5f;
            Vector3 p000 = center + rotation * new Vector3(-h.x, -h.y, -h.z);
            Vector3 p100 = center + rotation * new Vector3(h.x, -h.y, -h.z);
            Vector3 p110 = center + rotation * new Vector3(h.x, h.y, -h.z);
            Vector3 p010 = center + rotation * new Vector3(-h.x, h.y, -h.z);
            Vector3 p001 = center + rotation * new Vector3(-h.x, -h.y, h.z);
            Vector3 p101 = center + rotation * new Vector3(h.x, -h.y, h.z);
            Vector3 p111 = center + rotation * new Vector3(h.x, h.y, h.z);
            Vector3 p011 = center + rotation * new Vector3(-h.x, h.y, h.z);
            Quad(p000, p010, p110, p100, color);
            Quad(p100, p110, p111, p101, color);
            Quad(p101, p111, p011, p001, color);
            Quad(p001, p011, p010, p000, color);
            Quad(p010, p011, p111, p110, color);
            Quad(p001, p000, p100, p101, color);
        }

        /// <summary>A low-poly ball (curls, the bun).</summary>
        public void Ball(Vector3 center, Vector3 radius, int around, int rings, Color32 color)
        {
            for (int r = 0; r < rings; r++)
            {
                float a0 = Mathf.PI * (r / (float)rings - 0.5f);
                float a1 = Mathf.PI * ((r + 1) / (float)rings - 0.5f);
                for (int s = 0; s < around; s++)
                {
                    float l0 = 2f * Mathf.PI * s / around;
                    float l1 = 2f * Mathf.PI * (s + 1) / around;
                    Vector3 p00 = center + Vector3.Scale(radius, Sphere(l0, a0));
                    Vector3 p10 = center + Vector3.Scale(radius, Sphere(l1, a0));
                    Vector3 p01 = center + Vector3.Scale(radius, Sphere(l0, a1));
                    Vector3 p11 = center + Vector3.Scale(radius, Sphere(l1, a1));
                    // Poles make one of the two triangles empty; Triangle skips it.
                    Quad(p00, p10, p11, p01, color);
                }
            }
        }

        private static Vector3 Sphere(float longitude, float latitude)
        {
            float c = Mathf.Cos(latitude);
            return new Vector3(Mathf.Sin(longitude) * c, Mathf.Sin(latitude), Mathf.Cos(longitude) * c);
        }

        public Mesh ToMesh(string name)
        {
            return ToMesh(name, null);
        }

        /// <summary>One that is put together with others later: it stays in the memory of the processor too.</summary>
        public Mesh ToReadableMesh(string name)
        {
            return ToMesh(name, null, default, true);
        }

        /// <summary>With bind poses the mesh is skinned: every vertex follows exactly one bone (no blending, cheap).</summary>
        public Mesh ToMesh(string name, Matrix4x4[] bindposes, CharacterMeshBuilder.Build body = default, bool readable = false)
        {
            Mesh mesh = new Mesh { name = name };
            bool designs = bindposes != null && ClothUv.Wanted;
            if (designs)
            {
                ClothUv.Make(vertices, normals, triangles, tags, body, cloths, copies);
                for (int i = 0; i < copies.Count; i++)
                {
                    colors.Add(colors[copies[i]]);
                    bones.Add(bones[copies[i]]);
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            if (designs)
            {
                mesh.SetUVs(1, cloths);
            }
            mesh.SetTriangles(triangles, 0, true);
            if (bindposes != null)
            {
                BoneWeight[] weights = new BoneWeight[bones.Count];
                for (int i = 0; i < weights.Length; i++)
                {
                    weights[i] = new BoneWeight { boneIndex0 = bones[i], weight0 = 1f };
                }
                mesh.boneWeights = weights;
                mesh.bindposes = bindposes;
            }
            // Skinned meshes stay readable, so skinning also works where it runs on the CPU.
            mesh.UploadMeshData(bindposes == null && !readable);
            return mesh;
        }

        public static Color32 Shade(Color32 color, float factor)
        {
            return new Color32((byte)Mathf.Clamp(color.r * factor, 0f, 255f), (byte)Mathf.Clamp(color.g * factor, 0f, 255f), (byte)Mathf.Clamp(color.b * factor, 0f, 255f), 255);
        }

        public static Color32 Mix(Color32 a, Color32 b, float t)
        {
            return Color32.Lerp(a, b, t);
        }
    }
}
