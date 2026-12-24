using UnityEngine;

namespace CityGame.World.Nature
{
    /// <summary>The kinds of trees you see in and around a Dutch town.</summary>
    public enum TreeKind
    {
        Linden = 0,
        Elm = 1,
        Plane = 2,
        Birch = 3,
        Poplar = 4,
        PollardWillow = 5,
        CopperBeech = 6,
        Oak = 7,
        Maple = 8,
        Chestnut = 9,
        Alder = 10,
        Hornbeam = 11,
        Cherry = 12,
        Magnolia = 13,
        Hawthorn = 14,
        WeepingWillow = 15,
        Pine = 16,
        Spruce = 17
    }

    /// <summary>Which kind stands where, always the same for the same place.</summary>
    public static class TreeChoice
    {
        /// <summary>Kinds that stand together in one part of a street; the first ones are the most common there.</summary>
        private static readonly TreeKind[][] Streets =
        {
            new[] { TreeKind.Linden, TreeKind.Linden, TreeKind.Maple },
            new[] { TreeKind.Elm, TreeKind.Elm, TreeKind.Linden },
            new[] { TreeKind.Plane, TreeKind.Plane, TreeKind.Oak },
            new[] { TreeKind.Birch, TreeKind.Birch, TreeKind.Cherry },
            new[] { TreeKind.Maple, TreeKind.Maple, TreeKind.Hornbeam },
            new[] { TreeKind.Cherry, TreeKind.Cherry, TreeKind.Magnolia },
            new[] { TreeKind.Hornbeam, TreeKind.Hornbeam, TreeKind.Poplar },
            new[] { TreeKind.Chestnut, TreeKind.Linden, TreeKind.Chestnut },
            new[] { TreeKind.Alder, TreeKind.Alder, TreeKind.Birch },
            new[] { TreeKind.Oak, TreeKind.Elm, TreeKind.Oak }
        };

        /// <summary>Kinds with room around them: some have low branches, which would be in the way in a street.</summary>
        private static readonly TreeKind[] Open =
        {
            TreeKind.Oak, TreeKind.Birch, TreeKind.Pine, TreeKind.PollardWillow, TreeKind.CopperBeech, TreeKind.Spruce, TreeKind.WeepingWillow,
            TreeKind.Linden, TreeKind.Hawthorn, TreeKind.Chestnut, TreeKind.Pine, TreeKind.Alder, TreeKind.Birch, TreeKind.Poplar, TreeKind.Magnolia,
            TreeKind.Oak, TreeKind.Spruce, TreeKind.Maple, TreeKind.Cherry
        };

        public static TreeKind InStreet(float x, float z, int seed)
        {
            seed &= 0x7fffffff;
            int block = Mathf.FloorToInt(x / 90f) * 7349 + Mathf.FloorToInt(z / 90f) * 9151;
            int pick = seed % 7 == 0 ? seed / 7 : block;
            TreeKind[] group = Streets[(pick & 0x7fffffff) % Streets.Length];
            return group[seed / 11 % group.Length];
        }

        public static TreeKind InTheOpen(int seed)
        {
            return Open[(seed & 0x7fffffff) % Open.Length];
        }

        /// <summary>How big one tree is compared to others of its kind: many of the usual size, some young, a few old ones.</summary>
        public static float Size(int seed, bool open)
        {
            float t = (seed / 13 & 0xff) / 255f;
            return open ? Mathf.Lerp(0.72f, 1.42f, t * t * 0.6f + t * 0.4f) : Mathf.Lerp(0.84f, 1.14f, t);
        }
    }
}
