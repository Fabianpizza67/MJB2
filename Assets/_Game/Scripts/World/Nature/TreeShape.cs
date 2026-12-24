using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Nature
{
    /// <summary>
    /// One tree at size 1 (about 7 m high): a trunk that gets thinner, branches with twigs, and a crown of lumpy bunches of leaves. The three levels of
    /// detail share the same bunches, so a tree keeps its outline when you come closer. The colours hold only light and dark for the leaves (alpha 255) and
    /// the real colour for wood (alpha 0); the season gives the leaves their colour. Every leaf knows the place on its branch where it goes when it
    /// has fallen. Uses no Unity objects, so it works on any thread.
    /// </summary>
    public sealed partial class TreeShape
    {
        public const int Kinds = 18;
        public const int Variants = 2;
        public const int Levels = 3;
        /// <summary>How light a leaf is in the mesh when it has exactly the colour of the season.</summary>
        public const float LeafTone = 0.6f;

        public readonly Vector3[] positions;
        public readonly Vector3[] normals;
        public readonly Color32[] colours;
        /// <summary>xyz: where the leaf is attached; w: when it falls (1 first, 0 last).</summary>
        public readonly Vector4[] anchors;
        public readonly int[] wood;
        public readonly int[] twigs;
        public readonly int[] leaves;

        private enum Form
        {
            Round = 0,
            Cone = 1,
            Weeping = 2
        }

        private struct Look
        {
            public Form form;
            /// <summary>Where the crown starts and ends.</summary>
            public float bottom;
            public float top;
            /// <summary>Half the width of the crown, and how high (0 to 1) it is widest.</summary>
            public float radius;
            public float belly;
            public float trunk;
            public int bunches;
            /// <summary>Size of a bunch compared to the width of the crown, and its height compared to its own width.</summary>
            public float bunch;
            public float flat;
            public Color bark;
        }

        private static Look Crown(float bottom, float top, float radius, float belly, float trunk, int bunches, float bunch, float r, float g, float b, float flat = 0.86f, Form form = Form.Round)
        {
            return new Look { bottom = bottom, top = top, radius = radius, belly = belly, trunk = trunk, bunches = bunches, bunch = bunch, flat = flat, form = form, bark = new Color(r, g, b) };
        }

        /// <summary>In the order of <see cref="TreeKind"/>.</summary>
        private static readonly Look[] Looks =
        {
            Crown(2.35f, 6.6f, 1.75f, 0.40f, 0.17f, 13, 0.46f, 0.33f, 0.27f, 0.21f),
            Crown(2.60f, 7.2f, 1.80f, 0.66f, 0.18f, 13, 0.44f, 0.30f, 0.25f, 0.20f),
            Crown(2.55f, 6.5f, 2.10f, 0.48f, 0.20f, 14, 0.42f, 0.52f, 0.49f, 0.39f),
            Crown(2.30f, 7.3f, 1.15f, 0.36f, 0.10f, 13, 0.46f, 0.84f, 0.83f, 0.78f),
            Crown(2.10f, 8.8f, 0.92f, 0.42f, 0.15f, 14, 0.58f, 0.34f, 0.30f, 0.24f, 1.10f),
            Crown(1.90f, 4.4f, 1.55f, 0.50f, 0.26f, 11, 0.40f, 0.35f, 0.29f, 0.22f),
            Crown(2.20f, 7.0f, 2.05f, 0.44f, 0.21f, 14, 0.44f, 0.38f, 0.36f, 0.33f),
            Crown(2.40f, 6.7f, 2.15f, 0.52f, 0.25f, 15, 0.40f, 0.31f, 0.27f, 0.22f, 0.76f),
            Crown(2.35f, 6.2f, 1.70f, 0.50f, 0.15f, 13, 0.46f, 0.37f, 0.33f, 0.28f),
            Crown(2.40f, 7.3f, 1.95f, 0.38f, 0.22f, 14, 0.44f, 0.34f, 0.27f, 0.22f, 0.92f),
            Crown(2.10f, 6.9f, 1.25f, 0.32f, 0.14f, 13, 0.46f, 0.27f, 0.24f, 0.21f),
            Crown(1.95f, 6.6f, 1.10f, 0.40f, 0.14f, 13, 0.54f, 0.42f, 0.40f, 0.36f, 1.05f),
            Crown(2.05f, 4.9f, 1.55f, 0.60f, 0.12f, 12, 0.46f, 0.36f, 0.22f, 0.19f, 0.80f),
            Crown(1.95f, 4.5f, 1.35f, 0.50f, 0.11f, 11, 0.46f, 0.46f, 0.43f, 0.40f),
            Crown(1.55f, 4.0f, 1.35f, 0.48f, 0.12f, 11, 0.46f, 0.32f, 0.27f, 0.23f, 0.80f),
            Crown(2.70f, 6.4f, 2.05f, 0.62f, 0.26f, 12, 0.42f, 0.36f, 0.31f, 0.24f, 0.72f, Form.Weeping),
            Crown(4.10f, 7.9f, 1.55f, 0.55f, 0.15f, 10, 0.44f, 0.55f, 0.34f, 0.23f, 0.58f),
            Crown(1.35f, 7.9f, 1.45f, 0.10f, 0.14f, 9, 0.50f, 0.33f, 0.25f, 0.20f, 1f, Form.Cone)
        };

        private static readonly TreeShape[] made = new TreeShape[Kinds * Variants * Levels];

        static TreeShape()
        {
            for (int i = 0; i < made.Length; i++)
            {
                int kind = i / (Variants * Levels);
                int variant = i / Levels % Variants;
                made[i] = new Maker(Looks[kind], (TreeKind)kind, 1000 + kind * 31 + variant * 7, i % Levels).Make();
            }
        }

        private TreeShape(LeafMesh m, List<Vector4> anchors, List<int> wood, List<int> twigs, List<int> leaves)
        {
            positions = m.positions.ToArray();
            normals = m.normals.ToArray();
            colours = m.colours.ToArray();
            this.anchors = anchors.ToArray();
            this.wood = wood.ToArray();
            this.twigs = twigs.ToArray();
            this.leaves = leaves.ToArray();
        }

        /// <summary>One of the shapes of a kind; any number is good as <paramref name="variant"/>. Level 0 is close by, 2 far away.</summary>
        public static TreeShape Get(TreeKind kind, int variant, int level)
        {
            return made[((int)kind * Variants + (variant & 0x7fffffff) % Variants) * Levels + level];
        }

        /// <summary>The highest point and the widest place, for the frustum test.</summary>
        public static Vector2 Bounds(TreeKind kind)
        {
            return new Vector2(Looks[(int)kind].radius * 1.35f, Looks[(int)kind].top + 0.4f);
        }
    }
}
