using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>
    /// The windows of a mesh. A pane knows its place and size, so that the shader can show a room behind it; a pane with a real room behind it
    /// (<see cref="Open"/>) also gets a hole in the wall. On Low the panes stay closed and nobody sees the hole.
    /// </summary>
    public sealed partial class CityMesh
    {
        /// <summary>One metre is this many steps in the size of a pane (one byte).</summary>
        private const float PaneSteps = 50f;

        /// <summary>How deep behind the glass a wall may lie to get a hole: both sides of an outer wall.</summary>
        private const float Deep = 0.45f;

        private struct Hole
        {
            public Vector3 middle;
            public Vector3 outward;
            public Vector3 right;
            public float half;
            public float high;
        }

        private readonly List<Hole> holes = new List<Hole>();

        /// <summary>The corners of the glass with a real room behind it: drawn once more, as something you look through.</summary>
        private readonly List<int> clear = new List<int>();

        /// <summary>The whole window that is made now, in the space of <see cref="Place"/> on its wall (x, y, width, height); empty for none.</summary>
        public Rect Pane { get; set; }

        /// <summary>A real room is behind the panes that are made now.</summary>
        public bool Open { get; set; }

        /// <summary>Up to this height there are real rooms behind the walls that are made now; 0 for none.</summary>
        public float RoomTop { get; set; }

        /// <summary>The windows with a real room behind them (HomeBuilder.Window), in the space of their building.</summary>
        public readonly List<WindowPlan.Spot> windows = new List<WindowPlan.Spot>();

        /// <summary>Every window, also the ones without a room behind them: what can break.</summary>
        public readonly List<WindowPlan.Spot> panes = new List<WindowPlan.Spot>();

        public bool HasClearGlass => clear.Count > 0;

        /// <summary>Where a corner lies in its window (0 to 1, seen from the side of the glass), and the size of the window.</summary>
        private Color32 PaneOf(Vector3 p, Vector3 outward)
        {
            if (Pane.width <= 0f || Kind != SurfaceKind.Window)
            {
                return new Color32(0, 0, 0, 0);
            }
            float u = Mathf.Clamp01((p.x - Pane.x) / Pane.width);
            float v = Mathf.Clamp01((p.y - Pane.y) / Pane.height);
            return new Color32((byte)Mathf.RoundToInt((outward.z > 0f ? 1f - u : u) * 255f), (byte)Mathf.RoundToInt(v * 255f),
                (byte)Mathf.Clamp(Mathf.RoundToInt(Pane.width * PaneSteps), 1, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(Pane.height * PaneSteps), 1, 255));
        }

        /// <summary>A hole in the wall behind the face from <paramref name="a"/> to <paramref name="c"/> (opposite corners, upright, in place space).</summary>
        private void AddHole(Vector3 a, Vector3 c, Vector3 outward, int firstIndex)
        {
            Vector3 normal = Turn(outward);
            float half = new Vector2(c.x - a.x, c.z - a.z).magnitude * 0.5f;
            holes.Add(new Hole { middle = World((a + c) * 0.5f), outward = normal, right = Vector3.Cross(Vector3.up, normal), half = half, high = Mathf.Abs(c.y - a.y) * 0.5f });
            if (Kind == SurfaceKind.Window)
            {
                for (int i = firstIndex; i < triangles.Count; i++)
                {
                    clear.Add(triangles[i]);
                }
            }
        }

        /// <summary>The four sides of a hole in an outer wall, seen from both sides through the opening.</summary>
        public void Jamb(float x0, float x1, float y0, float y1, float from, float to, Color32 colour)
        {
            SurfaceKind kind = Kind;
            Kind = SurfaceKind.Plain;
            Face(new Vector3(x0, y0, from), new Vector3(x0, y0, to), new Vector3(x0, y1, to), new Vector3(x0, y1, from), Vector3.right, colour);
            Face(new Vector3(x1, y0, from), new Vector3(x1, y0, to), new Vector3(x1, y1, to), new Vector3(x1, y1, from), Vector3.left, colour);
            Face(new Vector3(x0, y0, from), new Vector3(x1, y0, from), new Vector3(x1, y0, to), new Vector3(x0, y0, to), Vector3.up, colour);
            Face(new Vector3(x0, y1, from), new Vector3(x1, y1, from), new Vector3(x1, y1, to), new Vector3(x0, y1, to), Vector3.down, colour);
            Kind = kind;
        }

        /// <summary>Cuts the holes behind all open windows. Once, when everything else is there. Any thread.</summary>
        public void CutHoles()
        {
            List<Vertex> shape = new List<Vertex>(8);
            List<Vertex> piece = new List<Vertex>(8);
            List<Vertex> rest = new List<Vertex>(8);
            for (int h = 0; h < holes.Count; h++)
            {
                Hole hole = holes[h];
                int count = triangles.Count;
                int kept = 0;
                List<int> added = null;
                for (int t = 0; t < count; t += 3)
                {
                    if (!Behind(hole, triangles[t], triangles[t + 1], triangles[t + 2]))
                    {
                        triangles[kept] = triangles[t];
                        triangles[kept + 1] = triangles[t + 1];
                        triangles[kept + 2] = triangles[t + 2];
                        kept += 3;
                        continue;
                    }
                    added = added ?? new List<int>();
                    shape.Clear();
                    shape.Add(vertices[triangles[t]]);
                    shape.Add(vertices[triangles[t + 1]]);
                    shape.Add(vertices[triangles[t + 2]]);
                    // What is left, right, under and above of the hole stays; the rest is the hole.
                    for (int side = 0; side < 4 && shape.Count > 2; side++)
                    {
                        Vector3 way = side == 0 ? -hole.right : side == 1 ? hole.right : side == 2 ? Vector3.down : Vector3.up;
                        float edge = Vector3.Dot(hole.middle, way) + (side < 2 ? hole.half : hole.high);
                        Split(shape, way, edge, piece, rest);
                        Fan(piece, added);
                        List<Vertex> swap = shape;
                        shape = rest;
                        rest = swap;
                    }
                }
                if (added != null)
                {
                    triangles.RemoveRange(kept, triangles.Count - kept);
                    triangles.AddRange(added);
                }
            }
            holes.Clear();
        }

        private bool Behind(in Hole hole, int a, int b, int c)
        {
            Vector3 pa = vertices[a].position - hole.middle;
            float da = Vector3.Dot(pa, hole.outward);
            if (da > -0.002f || da < -Deep)
            {
                return false;
            }
            Vector3 pb = vertices[b].position - hole.middle;
            Vector3 pc = vertices[c].position - hole.middle;
            if (Mathf.Abs(Vector3.Dot(pb, hole.outward) - da) > 0.002f || Mathf.Abs(Vector3.Dot(pc, hole.outward) - da) > 0.002f)
            {
                return false;
            }
            float xa = Vector3.Dot(pa, hole.right);
            float xb = Vector3.Dot(pb, hole.right);
            float xc = Vector3.Dot(pc, hole.right);
            return Mathf.Min(xa, Mathf.Min(xb, xc)) < hole.half && Mathf.Max(xa, Mathf.Max(xb, xc)) > -hole.half
                && Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y)) < hole.high && Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y)) > -hole.high;
        }

        /// <summary>Divides a flat shape by a line: what is past the edge goes to <paramref name="past"/>, the other part to <paramref name="before"/>.</summary>
        private static void Split(List<Vertex> shape, Vector3 way, float edge, List<Vertex> past, List<Vertex> before)
        {
            past.Clear();
            before.Clear();
            for (int i = 0; i < shape.Count; i++)
            {
                Vertex a = shape[i];
                Vertex b = shape[(i + 1) % shape.Count];
                float da = Vector3.Dot(a.position, way) - edge;
                float db = Vector3.Dot(b.position, way) - edge;
                (da >= 0f ? past : before).Add(a);
                if (da >= 0f != db >= 0f)
                {
                    float t = da / (da - db);
                    Vertex m = a;
                    m.position = Vector3.Lerp(a.position, b.position, t);
                    m.colour = Color32.Lerp(a.colour, b.colour, t);
                    m.uv = new Vector2(a.uv.x, Mathf.Lerp(a.uv.y, b.uv.y, t));
                    past.Add(m);
                    before.Add(m);
                }
            }
        }

        private void Fan(List<Vertex> shape, List<int> into)
        {
            if (shape.Count < 3)
            {
                return;
            }
            int first = vertices.Count;
            vertices.AddRange(shape);
            for (int i = 2; i < shape.Count; i++)
            {
                into.Add(first);
                into.Add(first + i - 1);
                into.Add(first + i);
            }
        }
    
        /// <summary>Only the meadows of this mesh, for the blades of <see cref="Nature.GrassField"/>. Null when there are none.</summary>
        public Mesh Lawn()
        {
            List<Vector3> places = null;
            for (int i = 0; i < triangles.Count; i++)
            {
                Vertex v = vertices[triangles[i]];
                if (v.uv.x == (float)SurfaceKind.Grass)
                {
                    places = places ?? new List<Vector3>();
                    places.Add(v.position);
                }
            }
            if (places == null)
            {
                return null;
            }
            int[] order = new int[places.Count];
            Vector3[] up = new Vector3[places.Count];
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = i;
                up[i] = Vector3.up;
            }
            Mesh mesh = new Mesh { name = "Lawn", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(places);
            mesh.SetNormals(up);
            mesh.SetTriangles(order, 0);
            return mesh;
        }
    }
}
