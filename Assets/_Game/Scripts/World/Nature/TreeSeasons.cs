using System;
using UnityEngine;

namespace CityGame.World.Nature
{
    /// <summary>What the leaves of one kind look like on a day.</summary>
    public struct LeafLook
    {
        /// <summary>Two colours; every tree and every bunch lies somewhere between them.</summary>
        public Color a;
        public Color b;
        /// <summary>0 bare, 1 all leaves.</summary>
        public float fullness;
    }

    /// <summary>
    /// The seasons by the real calendar: blossom and fresh leaves in spring, dark green in summer, colours in autumn and bare branches in winter,
    /// for every kind on its own days. Only what you see; nothing in the game depends on it.
    /// </summary>
    public static class TreeSeasons
    {
        /// <summary>For tests and pictures: a day of the year (1 to 365) instead of today, or 0.</summary>
        public static int ForcedDay { get; set; }

        public static int Today => ForcedDay > 0 ? ForcedDay : DateTime.Now.DayOfYear;

        private struct Year
        {
            public Color summer;
            public Color autumn;
            public Color late;
            /// <summary>Days on which the leaves come out, turn and have fallen.</summary>
            public int leaf;
            public int turn;
            public int fall;
            /// <summary>Leaves that stay on in winter (dry ones), or 1 for a tree that is always green.</summary>
            public float winter;
            public Color blossom;
            /// <summary>First and last day of the blossom; 0 when there is none to see.</summary>
            public int bloom;
            public int bloomEnd;
            /// <summary>How much of the tree the blossom covers.</summary>
            public float bloomShare;
        }

        private static readonly Year[] Years =
        {
            Leafy(0.33f, 0.45f, 0.19f, 0.80f, 0.66f, 0.20f, 104, 274, 318),
            Leafy(0.27f, 0.41f, 0.17f, 0.76f, 0.62f, 0.22f, 108, 280, 322),
            Leafy(0.40f, 0.50f, 0.22f, 0.72f, 0.54f, 0.24f, 116, 282, 332),
            Leafy(0.45f, 0.55f, 0.25f, 0.88f, 0.74f, 0.24f, 100, 270, 314),
            Leafy(0.30f, 0.43f, 0.18f, 0.84f, 0.70f, 0.22f, 106, 272, 312),
            Leafy(0.47f, 0.54f, 0.33f, 0.74f, 0.70f, 0.32f, 94, 286, 330),
            Leafy(0.34f, 0.17f, 0.17f, 0.62f, 0.32f, 0.16f, 118, 288, 330, 0.10f),
            Leafy(0.29f, 0.40f, 0.16f, 0.66f, 0.44f, 0.20f, 122, 290, 340, 0.12f),
            Leafy(0.32f, 0.46f, 0.18f, 0.86f, 0.40f, 0.16f, 110, 272, 316),
            Leafy(0.28f, 0.43f, 0.16f, 0.74f, 0.44f, 0.18f, 100, 258, 306, 0f, new Color(0.93f, 0.90f, 0.82f), 124, 144, 0.20f),
            Leafy(0.24f, 0.37f, 0.18f, 0.34f, 0.40f, 0.18f, 102, 300, 334),
            Leafy(0.31f, 0.44f, 0.18f, 0.72f, 0.50f, 0.22f, 100, 286, 338, 0.42f),
            Leafy(0.30f, 0.42f, 0.18f, 0.86f, 0.38f, 0.20f, 112, 270, 310, 0f, new Color(0.95f, 0.76f, 0.82f), 90, 118, 1f),
            Leafy(0.34f, 0.47f, 0.22f, 0.74f, 0.60f, 0.28f, 114, 280, 318, 0f, new Color(0.94f, 0.82f, 0.86f), 80, 108, 0.75f),
            Leafy(0.30f, 0.43f, 0.18f, 0.76f, 0.46f, 0.18f, 96, 280, 322, 0f, new Color(0.94f, 0.93f, 0.90f), 126, 152, 0.75f),
            Leafy(0.46f, 0.56f, 0.26f, 0.80f, 0.74f, 0.28f, 90, 290, 336),
            Evergreen(0.24f, 0.36f, 0.22f),
            Evergreen(0.15f, 0.28f, 0.18f)
        };

        private static Year Leafy(float r, float g, float b, float ar, float ag, float ab, int leaf, int turn, int fall, float winter = 0f, Color blossom = default, int bloom = 0, int bloomEnd = 0, float bloomShare = 0f)
        {
            return new Year
            {
                summer = new Color(r, g, b), autumn = new Color(ar, ag, ab), late = new Color(0.46f, 0.32f, 0.18f), leaf = leaf, turn = turn, fall = fall,
                winter = winter, blossom = blossom, bloom = bloom, bloomEnd = bloomEnd, bloomShare = bloomShare
            };
        }

        private static Year Evergreen(float r, float g, float b)
        {
            Color c = new Color(r, g, b);
            return new Year { summer = c, autumn = c, late = c, leaf = 1, turn = 400, fall = 401, winter = 1f };
        }

        public static bool IsEvergreen(TreeKind kind)
        {
            return Years[(int)kind].winter >= 1f;
        }

        public static LeafLook Of(TreeKind kind, int day)
        {
            Year y = Years[(int)kind];
            if (y.winter >= 1f)
            {
                return new LeafLook { a = y.summer, b = y.summer * 1.16f, fullness = 1f };
            }
            Color fresh = Color.Lerp(y.summer, new Color(0.60f, 0.72f, 0.26f), 0.55f);
            LeafLook look;
            if (day < y.leaf || day >= y.fall)
            {
                look = new LeafLook { a = y.late, b = Color.Lerp(y.late, y.autumn, 0.4f), fullness = y.winter };
            }
            else if (day < y.turn)
            {
                float grown = Mathf.Clamp01((day - y.leaf) / 24f);
                float dark = Mathf.Clamp01((day - y.leaf - 18f) / 45f);
                look = new LeafLook { a = Color.Lerp(fresh, y.summer, dark), b = Color.Lerp(fresh * 1.08f, y.summer * 1.16f, dark), fullness = Mathf.Lerp(y.winter, 1f, grown) };
            }
            else
            {
                // First one bunch, then all of them; then they turn brown and fall.
                float t = Mathf.Clamp01((day - y.turn) / (float)(y.fall - y.turn));
                look = new LeafLook
                {
                    a = Color.Lerp(Color.Lerp(y.summer, y.autumn, Mathf.Clamp01(t * 2f - 0.35f)), y.late, Mathf.Clamp01(t * 2.5f - 1.5f)),
                    b = Color.Lerp(y.summer, y.autumn, Mathf.Clamp01(t * 3.5f)),
                    fullness = Mathf.Lerp(1f, y.winter, Mathf.Clamp01(t * 1.9f - 0.9f))
                };
            }
            if (y.bloom > 0 && day >= y.bloom && day <= y.bloomEnd)
            {
                float t = Mathf.Min(day - y.bloom, y.bloomEnd - day) / 6f;
                float open = Mathf.Clamp01(t);
                if (day < y.leaf + 6)
                {
                    look.a = y.blossom;
                    look.b = Color.Lerp(y.blossom, Color.white, 0.4f);
                    look.fullness = Mathf.Max(look.fullness, open * 0.95f);
                }
                else
                {
                    look.b = Color.Lerp(look.b, y.blossom, open);
                    look.a = Color.Lerp(look.a, y.blossom, open * (y.bloomShare - 0.2f));
                }
            }
            return look;
        }
    }
}
