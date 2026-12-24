using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Nature
{
    public sealed partial class TreeShape
    {
        /// <summary>Puts the parts of one tree together.</summary>
        private sealed class Maker
        {
            private static readonly int[] LooseLeaves = { 520, 80, 14 };
            private static readonly int[] TwigsPerBunch = { 9, 5, 2 };

            private readonly Look look;
            private readonly TreeKind kind;
            private readonly System.Random random;
            /// <summary>For the bunches only, so that all levels get the same ones.</summary>
            private readonly System.Random places;
            private readonly int level;
            private readonly LeafMesh m = new LeafMesh();
            private readonly List<Vector4> bunches = new List<Vector4>();
            private readonly List<Vector4> anchors = new List<Vector4>();
            private readonly List<int> wood = new List<int>();
            private readonly List<int> twigs = new List<int>();
            private readonly List<int> leaves = new List<int>();

            public Maker(Look look, TreeKind kind, int seed, int level)
            {
                this.look = look;
                this.kind = kind;
                this.level = level;
                random = new System.Random(seed * 3 + level);
                places = new System.Random(seed);
            }

            private float Rand(float from, float to)
            {
                return from + (float)random.NextDouble() * (to - from);
            }

            private float Same(float from, float to)
            {
                return from + (float)places.NextDouble() * (to - from);
            }

            /// <summary>Files the triangles made since the last time, and gives the new corners their place on the branch.</summary>
            private void Take(List<int> into, Vector3 anchor, float falls)
            {
                into.AddRange(m.triangles);
                m.triangles.Clear();
                bool leaf = into == leaves;
                for (int i = anchors.Count; i < m.positions.Count; i++)
                {
                    anchors.Add(leaf ? new Vector4(anchor.x, anchor.y, anchor.z, falls) : (Vector4)m.positions[i]);
                    Color32 c = m.colours[i];
                    c.a = leaf ? (byte)255 : (byte)0;
                    m.colours[i] = c;
                }
            }

            public TreeShape Make()
            {
                float height = look.top - look.bottom;
                Vector3 middle = new Vector3(Same(-0.12f, 0.12f), look.bottom + height * 0.5f, Same(-0.12f, 0.12f));
                Trunk(middle);
                if (look.form == Form.Cone)
                {
                    Tiers(height);
                }
                else
                {
                    PlaceBunches(height);
                    Branches(middle);
                    Crown(middle, height);
                    if (look.form == Form.Weeping)
                    {
                        Strands();
                    }
                }
                return new TreeShape(m, anchors, wood, twigs, leaves);
            }

            private void Trunk(Vector3 middle)
            {
                bool birch = kind == TreeKind.Birch;
                bool tall = kind == TreeKind.Pine || look.form == Form.Cone;
                int sides = level == 0 ? 8 : level == 1 ? 5 : 3;
                float end = Mathf.Lerp(look.bottom, look.top, tall ? 0.9f : 0.42f);
                int rings = level == 2 ? 2 : birch && level == 0 ? 9 : level == 0 ? 5 : 3;
                int last = -1;
                for (int i = 0; i < rings; i++)
                {
                    float t = (float)i / (rings - 1);
                    // Close by the second ring is low: the foot of the trunk is wider there.
                    float h = level == 0 && !birch && i == 1 ? 0.09f : t;
                    float wide = i == 0 ? (level == 0 ? 1.6f : 1.2f) : Mathf.Lerp(1f, tall ? 0.25f : 0.55f, h);
                    if (kind == TreeKind.PollardWillow && i == rings - 2 && level == 0)
                    {
                        wide = 1.3f;
                    }
                    Vector3 at = new Vector3(middle.x * h * h, Mathf.Lerp(-0.12f, end, h), middle.z * h * h);
                    Color c = Color.Lerp(look.bark * 0.72f, look.bark, Mathf.Clamp01(h * 5f));
                    int ring = m.Ring(at, look.trunk * wide, sides, c, random, birch ? 0.28f : 0f);
                    if (last >= 0)
                    {
                        m.Tube(last, ring, sides);
                    }
                    last = ring;
                }
                Take(wood, Vector3.zero, 0f);
            }

            /// <summary>Bunches of leaves on the outline of the crown, turning round on the way up so they are spread evenly.</summary>
            private void PlaceBunches(float height)
            {
                float turn = Same(0f, 6.28f);
                for (int i = 0; i < look.bunches; i++)
                {
                    float t = Mathf.Lerp(0.10f, 0.92f, (float)i / (look.bunches - 1)) + Same(-0.03f, 0.03f);
                    float side = t < look.belly ? 1f - t / look.belly : (t - look.belly) / (1f - look.belly);
                    float outline = look.radius * Mathf.Sqrt(Mathf.Max(0.02f, 1f - side * side));
                    float angle = turn + i * 2.4f + Same(-0.35f, 0.35f);
                    float r = look.radius * look.bunch * Same(0.78f, 1.2f);
                    float away = Mathf.Max(0f, outline - r * 0.62f) * Same(0.86f, 1.1f);
                    bunches.Add(new Vector4(Mathf.Cos(angle) * away, Mathf.Max(look.bottom + r * 0.55f, look.bottom + height * t), Mathf.Sin(angle) * away, r));
                }
            }

            /// <summary>A branch to every bunch and twigs that fork out of it: what is left in winter.</summary>
            private void Branches(Vector3 middle)
            {
                float end = Mathf.Lerp(look.bottom, look.top, 0.42f);
                for (int i = 0; i < bunches.Count; i++)
                {
                    Vector3 b = bunches[i];
                    float size = bunches[i].w;
                    float low = Mathf.Clamp(b.y - Rand(0.7f, 1.4f) - new Vector2(b.x, b.z).magnitude * 0.45f, look.bottom * 0.72f, end);
                    if (kind == TreeKind.PollardWillow)
                    {
                        low = look.bottom * 0.98f;
                    }
                    else if (kind == TreeKind.Pine)
                    {
                        low = b.y - 0.25f;
                    }
                    float h = low / end;
                    Vector3 from = new Vector3(middle.x * h * h, low, middle.z * h * h);
                    Vector3 to = Vector3.Lerp(from, b, 0.92f);
                    if (level < 2 || i % 2 == 0)
                    {
                        m.Branch(from, to, look.trunk * Rand(0.30f, 0.42f), look.bark, 0.8f);
                        Take(wood, Vector3.zero, 0f);
                    }
                    int count = TwigsPerBunch[level];
                    Vector3 out3 = (b - from).normalized;
                    for (int t = 0; t < count; t++)
                    {
                        Vector3 way = (out3 * 0.7f + Vector3.up * 0.35f + new Vector3(Rand(-1f, 1f), Rand(-0.6f, 0.9f), Rand(-1f, 1f))).normalized;
                        Vector3 start = Vector3.Lerp(from, b, Rand(0.55f, 0.95f));
                        Vector3 tip = b + Vector3.Scale(way, new Vector3(size, size * look.flat, size)) * Rand(0.8f, 1.12f);
                        Twig(start, tip, level == 2 ? 0.05f : 0.028f);
                        if (level == 0)
                        {
                            for (int f = 0; f < 3; f++)
                            {
                                Vector3 fork = Vector3.Lerp(start, tip, Rand(0.35f, 0.8f));
                                Twig(fork, fork + (tip - start).normalized * size * 0.4f + new Vector3(Rand(-0.4f, 0.4f), Rand(-0.1f, 0.4f), Rand(-0.4f, 0.4f)) * size, 0.014f);
                            }
                        }
                    }
                }
            }

            /// <summary>Three corners at the foot and one at the tip.</summary>
            private void Twig(Vector3 from, Vector3 to, float thick)
            {
                Vector3 along = (to - from).normalized;
                Vector3 side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
                Vector3 up = Vector3.Cross(side, along);
                int first = m.positions.Count;
                Color c = Color.Lerp(look.bark, new Color(0.30f, 0.23f, 0.18f), kind == TreeKind.Birch ? 0.85f : 0.3f);
                if (look.form == Form.Weeping || kind == TreeKind.PollardWillow)
                {
                    c = new Color(0.60f, 0.52f, 0.26f);
                }
                Color32 colour = c;
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 2f * Mathf.PI / 3f;
                    Vector3 way = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    m.positions.Add(from + way * thick);
                    m.normals.Add(way);
                    m.colours.Add(colour);
                }
                m.positions.Add(to);
                m.normals.Add(along);
                m.colours.Add(colour);
                for (int i = 0; i < 3; i++)
                {
                    m.Triangle(first + i, first + (i + 1) % 3, first + 3, m.normals[first + i] + m.normals[first + (i + 1) % 3]);
                }
                Take(twigs, Vector3.zero, 0f);
            }

            private void Crown(Vector3 middle, float height)
            {
                Color tone = new Color(LeafTone, LeafTone, LeafTone);
                int ball = level == 0 ? 1 : 0;
                // The inside of the crown: dark, so that gaps between the bunches look deep.
                Vector3 inside = new Vector3(look.radius * 0.72f, height * 0.40f, look.radius * 0.72f);
                if (kind != TreeKind.Pine)
                {
                    m.Lump(middle, inside, tone * 0.58f, middle, look.bottom, look.top, random, 0.16f, ball);
                    Take(leaves, middle, 0.96f);
                }
                for (int i = 0; i < bunches.Count; i++)
                {
                    // Far away every second bunch, a little bigger.
                    if (level == 2 && i % 2 == 1 && kind != TreeKind.Pine)
                    {
                        continue;
                    }
                    Vector4 b = bunches[i];
                    float r = level == 2 ? b.w * 1.28f : b.w;
                    m.Lump(b, new Vector3(r, r * look.flat, r), tone * Rand(0.90f, 1.10f), middle, look.bottom, look.top, random, level == 0 ? 0.24f : 0.16f, ball);
                    Take(leaves, Vector3.Lerp(middle, b, 0.9f), 0.5f + 0.45f * Rand(0f, 1f));
                }
                // Loose leaves that stick out, so the edge of the crown is not smooth.
                for (int i = 0; i < LooseLeaves[level]; i++)
                {
                    Vector4 b = bunches[random.Next(bunches.Count)];
                    Vector3 way = new Vector3(Rand(-1f, 1f), Rand(-0.7f, 1f), Rand(-1f, 1f)).normalized;
                    Vector3 at = (Vector3)b + Vector3.Scale(way, new Vector3(b.w, b.w * look.flat, b.w)) * Rand(0.95f, 1.16f);
                    float size = level == 0 ? Rand(0.07f, 0.16f) : level == 1 ? Rand(0.18f, 0.32f) : Rand(0.3f, 0.45f);
                    m.Leaf(at, way, size, tone * Rand(0.82f, 1.3f), middle, look.bottom, look.top, random);
                    Take(leaves, at, Rand(0f, 1f));
                }
            }

            /// <summary>Long hanging branches with leaves, all round a weeping willow; both sides are there.</summary>
            private void Strands()
            {
                int count = level == 0 ? 190 : level == 1 ? 70 : 20;
                for (int i = 0; i < count; i++)
                {
                    float angle = i * 2.4f + Rand(-0.2f, 0.2f);
                    float away = look.radius * Rand(0.72f, 1.12f);
                    Vector3 way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 top = way * away + Vector3.up * Mathf.Lerp(look.top - 1.0f, look.bottom + 1.0f, Mathf.InverseLerp(0.72f, 1.12f, away / look.radius));
                    float low = Rand(1.0f, 2.1f);
                    Vector3 side = new Vector3(-way.z, 0f, way.x) * (level == 0 ? 0.04f : level == 1 ? 0.08f : 0.2f);
                    Vector3 mid = Vector3.Lerp(top, new Vector3(top.x, low, top.z), 0.5f) + way * 0.16f;
                    Vector3 end = new Vector3(top.x, low, top.z) + way * 0.06f;
                    float tone = LeafTone * Rand(0.8f, 1.15f);
                    int first = m.positions.Count;
                    Hang(top - side * 0.5f, way, tone * 1.05f);
                    Hang(top + side * 0.5f, way, tone * 1.05f);
                    Hang(mid - side, way, tone * 0.92f);
                    Hang(mid + side, way, tone * 0.92f);
                    Hang(end, way, tone * 0.8f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        m.Triangle(first, first + 1, first + 3, way * s);
                        m.Triangle(first, first + 3, first + 2, way * s);
                        m.Triangle(first + 2, first + 3, first + 4, way * s);
                    }
                    Take(leaves, top, Rand(0f, 1f));
                    if (i % 4 == 0)
                    {
                        Twig(top, end + way * 0.02f, level == 0 ? 0.014f : 0.03f);
                    }
                }
            }

            private void Hang(Vector3 at, Vector3 way, float tone)
            {
                m.positions.Add(at);
                m.normals.Add((way + Vector3.up * 0.5f).normalized);
                byte t = (byte)(Mathf.Clamp01(tone) * 255f);
                m.colours.Add(new Color32(t, t, t, 255));
            }

            /// <summary>A spruce: skirts of needles above each other, with points that hang down a little.</summary>
            private void Tiers(float height)
            {
                int tiers = level == 0 ? look.bunches : level == 1 ? 6 : 4;
                int sides = level == 0 ? 18 : level == 1 ? 10 : 6;
                for (int t = 0; t < tiers; t++)
                {
                    float low = (float)t / tiers;
                    float y = look.bottom + height * low;
                    float top = Mathf.Min(look.top, y + height * (1.75f / tiers));
                    float wide = look.radius * Mathf.Pow(1f - low, 0.85f) * Rand(0.92f, 1.08f);
                    int first = m.positions.Count;
                    Hang(new Vector3(0f, top, 0f), Vector3.up, LeafTone * 0.8f);
                    for (int i = 0; i < sides; i++)
                    {
                        float a = (i + t * 0.5f) * 2f * Mathf.PI / sides;
                        bool point = i % 2 == 0;
                        float r = wide * (point ? Rand(0.95f, 1.12f) : Rand(0.66f, 0.78f));
                        Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        Hang(way * r + Vector3.up * (y - (point ? 0.12f : -0.1f)), way, LeafTone * (point ? 1.16f : 0.74f));
                    }
                    for (int i = 0; i < sides; i++)
                    {
                        int a = first + 1 + i;
                        int b = first + 1 + (i + 1) % sides;
                        m.Triangle(first, a, b, m.normals[a] + m.normals[b]);
                        if (level == 0)
                        {
                            // The dark underside.
                            int c = m.positions.Count;
                            Hang(new Vector3(0f, y + 0.25f, 0f), Vector3.down, LeafTone * 0.35f);
                            Hang(m.positions[a], Vector3.down, LeafTone * 0.45f);
                            Hang(m.positions[b], Vector3.down, LeafTone * 0.45f);
                            m.Triangle(c, c + 1, c + 2, Vector3.down);
                        }
                    }
                    Take(leaves, new Vector3(0f, y, 0f), 0f);
                }
            }
        }
    }
}
