using CityGame.Core.EditorTools;
using CityGame.World.Nature;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>Tree shapes stay light enough and the seasons go round.</summary>
    public static class SelfTestsTrees
    {
        private static readonly int[] MostTriangles = { 4500, 1150, 420 };

        public static void Run()
        {
            string bad = string.Empty;
            for (int k = 0; k < TreeShape.Kinds; k++)
            {
                for (int l = 0; l < TreeShape.Levels; l++)
                {
                    TreeShape s = TreeShape.Get((TreeKind)k, 1, l);
                    int count = (s.wood.Length + s.twigs.Length + s.leaves.Length) / 3;
                    bool fits = count > 10 && count <= MostTriangles[l] && s.positions.Length == s.anchors.Length && s.positions.Length < 65000;
                    for (int i = 0; i < s.positions.Length; i++)
                    {
                        fits &= s.positions[i].magnitude < 12f;
                    }
                    bad += fits ? string.Empty : " " + (TreeKind)k + " " + l + ": " + count;
                }
            }
            SelfTests.Check(bad.Length == 0, "trees: every shape has a fair number of triangles" + bad);

            bad = string.Empty;
            for (int k = 0; k < TreeShape.Kinds; k++)
            {
                TreeKind kind = (TreeKind)k;
                bool green = TreeSeasons.IsEvergreen(kind);
                bool good = TreeSeasons.Of(kind, 200).fullness == 1f && (green || TreeSeasons.Of(kind, 15).fullness < 0.5f) && (!green || TreeSeasons.Of(kind, 15).fullness == 1f);
                for (int day = 2; day <= 366; day++)
                {
                    LeafLook a = TreeSeasons.Of(kind, day - 1);
                    LeafLook b = TreeSeasons.Of(kind, day);
                    good &= Mathf.Abs(a.fullness - b.fullness) < 0.25f && b.fullness >= 0f && b.fullness <= 1f;
                }
                bad += good ? string.Empty : " " + kind;
            }
            SelfTests.Check(bad.Length == 0, "trees: full in summer, bare in winter except evergreens, and no jump from day to day" + bad);

            bool[] seen = new bool[TreeShape.Kinds];
            for (int i = 0; i < 4000; i++)
            {
                seen[(int)TreeChoice.InStreet(i * 13 % 1700 - 500, i * 29 % 900 - 700, i * 7919)] = true;
                seen[(int)TreeChoice.InTheOpen(i * 7919)] = true;
            }
            SelfTests.Check(System.Array.TrueForAll(seen, s => s), "trees: every kind grows somewhere");
            SelfTests.Check(TreeChoice.InStreet(100f, 40f, 77) == TreeChoice.InStreet(100f, 40f, 77), "trees: the same place always has the same kind");
        }
    }
}
