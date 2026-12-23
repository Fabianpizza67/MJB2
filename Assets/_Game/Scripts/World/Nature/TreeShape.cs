using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Nature
{
    /// <summary>The kinds of trees you see in a Dutch town.</summary>
    public enum TreeKind
    {
        Linden = 0,
        Elm = 1,
        Plane = 2,
        Birch = 3,
        Poplar = 4,
        PollardWillow = 5,
        CopperBeech = 6
    }

    /// <summary>
    /// The corners of one tree at size 1 (about 7 m high): a trunk that gets thinner, branches and a crown of lumpy
    /// bunches of leaves, coloured per corner (dark inside and below, light on top). There are a few shapes per kind,
    /// made once and shared; "near" ones for the old city and "far" ones with few corners for the island.
    /// Safe to use from any thread.
    /// </summary>
    public sealed class TreeShape
    {
        public const int Kinds = 7;
        public const int Variants = 3;

        public readonly Vector3[] positions;
        public readonly Vector3[] normals;
        public readonly Color32[] colours;
        public readonly int[] triangles;

        private static readonly TreeShape[] near = new TreeShape[Kinds * Variants];
        private static readonly TreeShape[] far = new TreeShape[Kinds * Variants];

        private struct Look
        {
            /// <summary>Where the crown starts and ends.</summary>
            public float bottom;
            public float top;
            /// <summary>Half the width of the crown, and how high (0 to 1) it is widest.</summary>
            public float radius;
            public float belly;
            public float trunk;
            public int bunches;
            /// <summary>Size of a bunch compared to the width of the crown.</summary>
            public float bunch;
            public Color leaf;
            public Color bark;
        }

        private static readonly Look[] Looks =
        {
            new Look { bottom = 2.35f, top = 6.6f, radius = 1.75f, belly = 0.40f, trunk = 0.17f, bunches = 11, bunch = 0.52f, leaf = new Color(0.33f, 0.45f, 0.19f), bark = new Color(0.33f, 0.27f, 0.21f) },
            new Look { bottom = 2.60f, top = 7.2f, radius = 1.80f, belly = 0.66f, trunk = 0.18f, bunches = 11, bunch = 0.48f, leaf = new Color(0.27f, 0.41f, 0.17f), bark = new Color(0.30f, 0.25f, 0.20f) },
            new Look { bottom = 2.55f, top = 6.5f, radius = 2.15f, belly = 0.48f, trunk = 0.20f, bunches = 12, bunch = 0.46f, leaf = new Color(0.40f, 0.50f, 0.22f), bark = new Color(0.52f, 0.49f, 0.39f) },
            new Look { bottom = 2.30f, top = 7.3f, radius = 1.15f, belly = 0.36f, trunk = 0.11f, bunches = 12, bunch = 0.52f, leaf = new Color(0.45f, 0.55f, 0.25f), bark = new Color(0.84f, 0.83f, 0.78f) },
            new Look { bottom = 1.70f, top = 8.4f, radius = 0.90f, belly = 0.42f, trunk = 0.15f, bunches = 13, bunch = 0.62f, leaf = new Color(0.30f, 0.43f, 0.18f), bark = new Color(0.34f, 0.30f, 0.24f) },
            new Look { bottom = 1.90f, top = 4.4f, radius = 1.55f, belly = 0.50f, trunk = 0.26f, bunches = 10, bunch = 0.42f, leaf = new Color(0.47f, 0.54f, 0.33f), bark = new Color(0.35f, 0.29f, 0.22f) },
            new Look { bottom = 2.20f, top = 7.0f, radius = 2.05f, belly = 0.44f, trunk = 0.21f, bunches = 12, bunch = 0.50f, leaf = new Color(0.34f, 0.17f, 0.17f), bark = new Color(0.38f, 0.36f, 0.33f) }
        };

        static TreeShape()
        {
            for (int kind = 0; kind < Kinds; kind++)
            {
                for (int variant = 0; variant < Variants; variant++)
                {
                    near[kind * Variants + variant] = new Maker(Looks[kind], (TreeKind)kind, 1000 + kind * 31 + variant * 7, true).Make();
                    far[kind * Variants + variant] = new Maker(Looks[kind], (TreeKind)kind, 5000 + kind * 31 + variant * 7, false).Make();
                }
            }
        }

        private TreeShape(List<Vector3> positions, List<Vector3> normals, List<Color32> colours, List<int> triangles)
        {
            this.positions = positions.ToArray();
            this.normals = normals.ToArray();
            this.colours = colours.ToArray();
            this.triangles = triangles.ToArray();
        }

        /// <summary>One of the shapes of a kind; any number is good as <paramref name="variant"/>.</summary>
        public static TreeShape Get(TreeKind kind, int variant, bool close)
        {
            return (close ? near : far)[(int)kind * Variants + (variant & 0x7fffffff) % Variants];
        }

        /// <summary>The kind of the trees in a street: mostly the same ones next to each other, now and then another.</summary>
        public static TreeKind StreetKind(float x, float z, int seed)
        {
            int block = Mathf.FloorToInt(x / 90f) * 7349 + Mathf.FloorToInt(z / 90f) * 9151;
            int pick = (seed & 0x7fffffff) % 6 == 0 ? seed / 6 : block;
            switch ((pick & 0x7fffffff) % 9)
            {
                case 0:
                case 1:
                case 2: return TreeKind.Linden;
                case 3:
                case 4: return TreeKind.Elm;
                case 5:
                case 6: return TreeKind.Plane;
                case 7: return TreeKind.Birch;
                default: return TreeKind.Poplar;
            }
        }

        /// <summary>Puts the parts of one tree together.</summary>
        private sealed class Maker
        {
            private readonly Look look;
            private readonly TreeKind kind;
            private readonly System.Random random;
            private readonly bool close;
            private readonly LeafMesh m = new LeafMesh();
            private readonly List<Vector4> bunches = new List<Vector4>();

            public Maker(Look look, TreeKind kind, int seed, bool close)
            {
                this.look = look;
                this.kind = kind;
                this.close = close;
                random = new System.Random(seed);
            }

            private float Rand(float from, float to)
            {
                return from + (float)random.NextDouble() * (to - from);
            }

            public TreeShape Make()
            {
                float height = look.top - look.bottom;
                Vector3 middle = new Vector3(Rand(-0.12f, 0.12f), look.bottom + height * 0.5f, Rand(-0.12f, 0.12f));
                Trunk(middle);
                PlaceBunches(height);
                for (int i = 0; i < (close ? 5 : 2); i++)
                {
                    Vector4 b = bunches[i * 2 % bunches.Count];
                    Vector3 from = new Vector3(0f, look.bottom * Rand(0.78f, 0.98f), 0f);
                    m.Branch(from, Vector3.Lerp(from, b, 0.85f), look.trunk * 0.42f, look.bark, 0.75f);
                }

                // The inside of the crown: dark, so that gaps between the bunches look deep.
                Vector3 inside = new Vector3(look.radius * 0.74f, height * 0.42f, look.radius * 0.74f);
                m.Lump(middle, inside, Color.Lerp(look.leaf, Color.black, 0.42f), middle, look.bottom, look.top, random, 0.16f, close ? 1 : 0);
                for (int i = 0; i < bunches.Count; i++)
                {
                    Vector4 b = bunches[i];
                    float tone = Rand(0.90f, 1.12f);
                    Color c = new Color(look.leaf.r * tone * Rand(0.94f, 1.08f), look.leaf.g * tone, look.leaf.b * tone * Rand(0.9f, 1.1f));
                    m.Lump(b, new Vector3(b.w, b.w * 0.86f, b.w), c, middle, look.bottom, look.top, random, close ? 0.2f : 0.15f, close ? 1 : 0);
                }
                Leaves(middle);
                return new TreeShape(m.positions, m.normals, m.colours, m.triangles);
            }

            private void Trunk(Vector3 middle)
            {
                bool birch = kind == TreeKind.Birch;
                int sides = close ? 7 : 5;
                float end = Mathf.Lerp(look.bottom, look.top, 0.4f);
                float r = look.trunk;
                int rings = !close ? 2 : birch ? 9 : 4;
                int last = -1;
                for (int i = 0; i < rings; i++)
                {
                    float t = (float)i / (rings - 1);
                    // Close by the second ring is low: the foot of the trunk is wider there.
                    float h = close && !birch && i == 1 ? 0.1f : t;
                    float wide = i == 0 ? (close ? 1.55f : 1.2f) : Mathf.Lerp(1f, 0.6f, h);
                    if (kind == TreeKind.PollardWillow && i == rings - 2 && close)
                    {
                        wide = 1.25f;
                    }
                    Vector3 at = new Vector3(middle.x * h * h, Mathf.Lerp(-0.08f, end, h), middle.z * h * h);
                    Color c = Color.Lerp(look.bark * 0.72f, look.bark, Mathf.Clamp01(h * 5f));
                    int ring = m.Ring(at, r * wide, sides, c, random, birch ? 0.28f : 0f);
                    if (last >= 0)
                    {
                        m.Tube(last, ring, sides);
                    }
                    last = ring;
                }
            }

            /// <summary>Bunches of leaves on the outline of the crown, turning round on the way up so they are spread evenly.</summary>
            private void PlaceBunches(float height)
            {
                int count = close ? look.bunches : 7;
                float size = close ? look.bunch : look.bunch * 1.2f;
                float turn = Rand(0f, 6.28f);
                for (int i = 0; i < count; i++)
                {
                    float t = Mathf.Lerp(0.12f, 0.90f, (float)i / (count - 1));
                    float side = t < look.belly ? 1f - t / look.belly : (t - look.belly) / (1f - look.belly);
                    float outline = look.radius * Mathf.Sqrt(Mathf.Max(0.02f, 1f - side * side));
                    float angle = turn + i * 2.4f + Rand(-0.3f, 0.3f);
                    float r = look.radius * size * Rand(0.86f, 1.12f);
                    float away = Mathf.Max(0f, outline - r * 0.62f) * Rand(0.9f, 1.08f);
                    bunches.Add(new Vector4(Mathf.Cos(angle) * away, Mathf.Max(look.bottom + r * 0.55f, look.bottom + height * t), Mathf.Sin(angle) * away, r));
                }
            }

            /// <summary>Loose leaves that stick out, so the edge of the crown is not smooth.</summary>
            private void Leaves(Vector3 middle)
            {
                for (int i = 0; i < (close ? 170 : 45); i++)
                {
                    Vector4 b = bunches[random.Next(bunches.Count)];
                    Vector3 way = new Vector3(Rand(-1f, 1f), Rand(-0.7f, 1f), Rand(-1f, 1f)).normalized;
                    Vector3 at = (Vector3)b + Vector3.Scale(way, new Vector3(b.w, b.w * 0.86f, b.w)) * Rand(0.94f, 1.08f);
                    float tone = Rand(0.85f, 1.32f);
                    m.Leaf(at, way, close ? Rand(0.13f, 0.24f) : Rand(0.2f, 0.34f), look.leaf * tone, middle, look.bottom, look.top, random);
                }
            }
        }
    }
}
