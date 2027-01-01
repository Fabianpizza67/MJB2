using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.Island
{
    /// <summary>What a surface is, for the shader CityGame/Island (uv.x). The numbers are used in the shader.</summary>
    public enum SurfaceKind : byte
    {
        Plain = 0,
        Brick = 1,
        RoofTile = 2,
        Window = 3,
        Lamp = 4,
        Wood = 5,
        Lit = 6,
        /// <summary>A painted door that is only there from far away.</summary>
        FarDoor = 7,
        /// <summary>Fields and meadows: blades and patches from Medium on.</summary>
        Grass = 8,
        /// <summary>Sand, soil, concrete and other rough ground.</summary>
        Rough = 9,
        Room = 10,
        TiredRoom = 11,
        InsideWindow = 12,
        /// <summary>The coast: uv.y says how much of it is sand, the rest is grass.</summary>
        Shore = 13,
        /// <summary>Hedges and bushes: leaves from Medium on, the plain colour on Low.</summary>
        Leaves = 14
    }

    /// <summary>A solid box of the scenery, in world metres, turned around the vertical axis.</summary>
    public struct SolidBox
    {
        public Vector3 centre;
        public Vector3 size;
        public float yaw;

        /// <summary>Tilt around the box's own X axis (stairs are one sloping box).</summary>
        public float pitch;
    }

    /// <summary>A text on a sign. All texts of a cell become one mesh.</summary>
    public struct SignText
    {
        public string text;
        public Vector3 position;
        public float yaw;
        public Vector2 size;
        public Color32 colour;
    }

    /// <summary>
    /// Collects flat-shaded boxes and faces with a colour and a kind, plus the solid boxes, lamp places and sign texts that belong to them.
    /// It uses no Unity objects, so a whole cell is worked out on another thread; only <see cref="ToMesh"/> needs the main thread.
    /// Everything is given in the space of <see cref="Place"/> (x to the right, y up, z towards the street) and stored in world metres.
    /// </summary>
    public sealed partial class CityMesh
    {
        public struct Vertex
        {
            public Vector3 position;
            // Two bytes per number are plenty for a direction, and leave room for the pane.
            private short nx;
            private short ny;
            private short nz;
            private short nw;
            public Color32 colour;
            public Vector2 uv;
            /// <summary>For windows: the place in the window and its size, see CityMesh.Panes.cs.</summary>
            public Color32 pane;

            public Vector3 normal
            {
                get => new Vector3(nx, ny, nz) / 32767f;
                set
                {
                    nx = (short)(Mathf.Clamp(value.x, -1f, 1f) * 32767f);
                    ny = (short)(Mathf.Clamp(value.y, -1f, 1f) * 32767f);
                    nz = (short)(Mathf.Clamp(value.z, -1f, 1f) * 32767f);
                }
            }
        }

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4)
        };

        public readonly List<Vertex> vertices = new List<Vertex>(4096);
        public readonly List<int> triangles = new List<int>(6144);
        public readonly List<SolidBox> solids = new List<SolidBox>();
        public readonly List<SignText> texts = new List<SignText>();

        /// <summary>The windows of rooms, where nothing may hang in front.</summary>
        public readonly List<SolidBox> roomWindows = new List<SolidBox>();

        /// <summary>Places of lamps that throw real light when the player is near.</summary>
        public readonly List<Vector3> lamps = new List<Vector3>();

        private Vector3 origin;
        private float yaw;
        private float sin;
        private float cos = 1f;

        /// <summary>The kind of what is added from now on, and its second number (a window's random number).</summary>
        public SurfaceKind Kind { get; set; }

        public float Value { get; set; }

        /// <summary>The texture of what is added from now on (a RoomSkin, 0 is none). Only surfaces in rooms have one.</summary>
        public int Skin { get; set; }

        /// <summary>Works out the light of a point in a room (place space); null outside.</summary>
        public System.Func<Vector3, Vector3, float> Light { get; set; }

        /// <summary>For the server and for colliders: keep the solid boxes and leave out everything that is only seen.</summary>
        public bool OnlySolids { get; set; }

        /// <summary>Faces of a room are cut into pieces of at most this size, so the lamp light shows a gradient.</summary>
        public float Cut { get; set; } = 1000f;

        /// <summary>Large faces of a room also get a cut this close to their edges, for the soft dark in the corners. 0 is off.</summary>
        public float EdgeCut { get; set; }

        private readonly float[] acrossAt = new float[32];
        private readonly float[] upAt = new float[32];

        /// <summary>Everything made from the next <see cref="Place"/> on stands this much higher: for the rooms of an upper floor.</summary>
        public float Raise { get; set; }

        public void Place(Vector3 at, float yawDegrees)
        {
            origin = at + Vector3.up * Raise;
            yaw = yawDegrees;
            sin = Mathf.Sin(yawDegrees * Mathf.Deg2Rad);
            cos = Mathf.Cos(yawDegrees * Mathf.Deg2Rad);
        }

        public Vector3 World(Vector3 p)
        {
            return origin + Turn(p);
        }

        private Vector3 Turn(Vector3 p)
        {
            return new Vector3(p.x * cos + p.z * sin, p.y, -p.x * sin + p.z * cos);
        }

        public void WindowAt(Vector3 min, Vector3 max)
        {
            roomWindows.Add(new SolidBox { centre = World((min + max) * 0.5f), size = max - min, yaw = yaw });
        }

        public void Solid(Vector3 min, Vector3 max)
        {
            solids.Add(new SolidBox { centre = World((min + max) * 0.5f), size = max - min, yaw = yaw });
        }

        public void SolidSlope(Vector3 centre, Vector3 size, float turn, float pitch)
        {
            solids.Add(new SolidBox { centre = World(centre), size = size, yaw = yaw + turn, pitch = pitch });
        }

        public void Text(string text, Vector3 at, float turn, Vector2 size, Color32 colour)
        {
            if (OnlySolids)
            {
                return;
            }
            texts.Add(new SignText { text = text, position = World(at), yaw = yaw + turn, size = size, colour = colour });
        }

        public void Lamp(Vector3 at)
        {
            lamps.Add(World(at));
        }

        /// <summary>A box that can also be solid. Faces nobody sees are left out with <paramref name="hide"/> (see <see cref="Faces"/>).</summary>
        public void Box(Vector3 min, Vector3 max, Color32 colour, bool solid = false, Faces hide = Faces.None)
        {
            if (solid)
            {
                Solid(min, max);
            }
            Vector3 a = min;
            Vector3 b = max;
            if ((hide & Faces.Front) == 0) Face(new Vector3(b.x, a.y, b.z), new Vector3(a.x, a.y, b.z), new Vector3(a.x, b.y, b.z), new Vector3(b.x, b.y, b.z), Vector3.forward, colour);
            if ((hide & Faces.Back) == 0) Face(new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(a.x, b.y, a.z), Vector3.back, colour);
            if ((hide & Faces.Left) == 0) Face(new Vector3(a.x, a.y, b.z), new Vector3(a.x, a.y, a.z), new Vector3(a.x, b.y, a.z), new Vector3(a.x, b.y, b.z), Vector3.left, colour);
            if ((hide & Faces.Right) == 0) Face(new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, a.z), Vector3.right, colour);
            if ((hide & Faces.Top) == 0) Face(new Vector3(a.x, b.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z), Vector3.up, colour);
            if ((hide & Faces.Bottom) == 0) Face(new Vector3(a.x, a.y, b.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, a.y, a.z), new Vector3(a.x, a.y, a.z), Vector3.down, colour);
        }

        /// <summary>A flat four-sided face that looks towards <paramref name="outward"/>, cut into pieces when it is in a lit room.</summary>
        public void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color32 colour)
        {
            if (OnlySolids)
            {
                return;
            }
            int across = Steps((b - a).magnitude, acrossAt);
            int up = Steps((d - a).magnitude, upAt);
            Vector3 normal = Vector3.Cross(b - a, d - a).normalized;
            bool turned = Vector3.Dot(normal, outward) < 0f;
            // Unity draws the side from which the corners run clockwise; the cross product of a clockwise face points at the viewer.
            Vector3 worldNormal = Turn(turned ? -normal : normal);
            int first = vertices.Count;
            int firstIndex = triangles.Count;
            for (int v = 0; v <= up; v++)
            {
                Vector3 left = Vector3.Lerp(a, d, upAt[v]);
                Vector3 right = Vector3.Lerp(b, c, upAt[v]);
                for (int u = 0; u <= across; u++)
                {
                    Vector3 p = Vector3.Lerp(left, right, acrossAt[u]);
                    float second = Light != null && Kind != SurfaceKind.InsideWindow && Kind != SurfaceKind.Lit ? Light(p, turned ? -normal : normal) : Value;
                    vertices.Add(new Vertex { position = World(p), normal = worldNormal, colour = colour, uv = new Vector2(Code, second), pane = PaneOf(p, outward) });
                }
            }
            for (int v = 0; v < up; v++)
            {
                for (int u = 0; u < across; u++)
                {
                    int i = first + v * (across + 1) + u;
                    int right = i + 1;
                    int above = i + across + 1;
                    if (turned)
                    {
                        Add(i, above, right);
                        Add(right, above, above + 1);
                    }
                    else
                    {
                        Add(i, right, above);
                        Add(right, above + 1, above);
                    }
                }
            }
            if (Open && (Kind == SurfaceKind.Window || Kind == SurfaceKind.InsideWindow) && Mathf.Abs(normal.y) < 0.1f)
            {
                AddHole(a, c, outward, firstIndex);
            }
        }

        /// <summary>A sloping side of a roof with boards under it, so the edge that sticks out is closed for somebody who stands below it.</summary>
        public void Slope(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color32 colour)
        {
            Face(a, b, c, d, outward, colour);
            SurfaceKind kind = Kind;
            Kind = SurfaceKind.Plain;
            Face(a, b, c, d, -outward, Boards);
            Kind = kind;
        }

        /// <summary>The boards under the edge of a roof.</summary>
        public static readonly Color32 Boards = new Color32(206, 202, 190, 0);

        /// <summary>The first number of a corner for the shader: the kind, and 32 times the texture (for glass: 1 when a real room is behind it).</summary>
        private float Code => (float)Kind + 32f * (Kind == SurfaceKind.Room || Kind == SurfaceKind.TiredRoom ? Skin : Open && (Kind == SurfaceKind.Window || Kind == SurfaceKind.InsideWindow) ? 1 : 0);

        /// <summary>Where a side is cut (0 to 1, in <paramref name="at"/>). Returns the number of pieces.</summary>
        private int Steps(float length, float[] at)
        {
            at[0] = 0f;
            if (Light == null)
            {
                at[1] = 1f;
                return 1;
            }
            if (EdgeCut <= 0f || length < EdgeCut * 4f)
            {
                int plain = Mathf.Clamp(Mathf.CeilToInt(length / Cut), 1, 24);
                for (int i = 1; i <= plain; i++)
                {
                    at[i] = (float)i / plain;
                }
                return plain;
            }
            float edge = EdgeCut / length;
            int middle = Mathf.Clamp(Mathf.CeilToInt((length - EdgeCut * 2f) / Cut), 1, 24);
            for (int i = 0; i <= middle; i++)
            {
                at[i + 1] = Mathf.Lerp(edge, 1f - edge, (float)i / middle);
            }
            at[middle + 2] = 1f;
            return middle + 2;
        }

        /// <summary>One loose corner with its own normal and light, for round shapes. Join them with <see cref="Join"/>.</summary>
        public int Corner(Vector3 p, Vector3 normal, Color32 colour, float light = -1f)
        {
            float second = light >= 0f ? light : Light != null && Kind != SurfaceKind.Lit ? Light(p, normal) : Value;
            vertices.Add(new Vertex { position = World(p), normal = Turn(normal), colour = colour, uv = new Vector2(Code, second) });
            return vertices.Count - 1;
        }

        /// <summary>Joins three loose corners; the side that is seen is the one of <paramref name="outward"/>.</summary>
        public void Join(int a, int b, int c, Vector3 outward)
        {
            Vector3 pa = vertices[a].position;
            Vector3 cross = Vector3.Cross(vertices[b].position - pa, vertices[c].position - pa);
            if (Vector3.Dot(cross, Turn(outward)) < 0f)
            {
                Add(a, c, b);
            }
            else
            {
                Add(a, b, c);
            }
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color32 colour)
        {
            if (OnlySolids)
            {
                return;
            }
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            bool turned = Vector3.Dot(normal, outward) < 0f;
            Vector3 worldNormal = Turn(turned ? -normal : normal);
            int first = vertices.Count;
            Vector2 uv = new Vector2(Code, Light != null ? Light((a + b + c) / 3f, outward) : Value);
            vertices.Add(new Vertex { position = World(a), normal = worldNormal, colour = colour, uv = uv });
            vertices.Add(new Vertex { position = World(b), normal = worldNormal, colour = colour, uv = uv });
            vertices.Add(new Vertex { position = World(c), normal = worldNormal, colour = colour, uv = uv });
            if (turned)
            {
                Add(first, first + 2, first + 1);
            }
            else
            {
                Add(first, first + 1, first + 2);
            }
        }

        /// <summary>A round-ish upright post or barrel with <paramref name="sides"/> sides.</summary>
        public void Post(Vector3 bottom, float radius, float height, Color32 colour, int sides = 6, bool top = true)
        {
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                float b = (i + 1) * 2f * Mathf.PI / sides;
                Vector3 pa = bottom + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                Vector3 pb = bottom + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * radius;
                Vector3 up = Vector3.up * height;
                Vector3 outward = new Vector3(Mathf.Cos((a + b) * 0.5f), 0f, Mathf.Sin((a + b) * 0.5f));
                Face(pa, pb, pb + up, pa + up, outward, colour);
                if (top)
                {
                    Triangle(pa + up, pb + up, bottom + up, Vector3.up, colour);
                }
            }
        }

        private void Add(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        public bool Empty => vertices.Count == 0;

        /// <summary>Main thread: the mesh, not readable afterwards (no copy stays in memory).</summary>
        public Mesh ToMesh(string name)
        {
            Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            const MeshUpdateFlags quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers;
            mesh.SetVertexBufferParams(vertices.Count, Layout);
            mesh.SetVertexBufferData(vertices, 0, 0, vertices.Count, 0, quiet);
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.subMeshCount = clear.Count > 0 ? 2 : 1;
            mesh.SetTriangles(triangles, 0, false);
            if (clear.Count > 0)
            {
                mesh.SetTriangles(clear, 1, false);
            }
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }

    [System.Flags]
    public enum Faces : byte
    {
        None = 0,
        Front = 1,
        Back = 2,
        Left = 4,
        Right = 8,
        Top = 16,
        Bottom = 32,
        Sides = 15
    }
}
