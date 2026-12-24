using System;
using System.Collections.Generic;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Farms
{
    public enum CellState : byte
    {
        Rough = 0,
        Ploughed = 1,

        /// <summary>Something grows here. Also a tree with fruit on it, or that gets it.</summary>
        Sown = 2,

        /// <summary>Harvested: stubble, or a tree that was picked.</summary>
        Picked = 3
    }

    public enum FarmTool : byte
    {
        Up = 0,
        Plough = 1,
        Sow = 2,
        Harvest = 3
    }

    /// <summary>Where the fields of the western polder are: fifteen of 20 by 40 metres, in squares of 4 by 4.</summary>
    public static class PolderPlan
    {
        public const int Count = 15;
        public const int Wide = 5;
        public const int Long = 10;
        public const int Cells = Wide * Long;
        public const float Square = 4f;
        public const int Trees = 10;

        private static readonly float[] X = { -132f, -109f, -86f, -63f, -17f, 6f, 29f };

        /// <summary>The door of the windmill.</summary>
        public static readonly Vector3 Mill = new Vector3(-75f, 0f, -200f);

        /// <summary>The south-west corner.</summary>
        public static Vector3 Corner(int field)
        {
            return field >= 14 ? new Vector3(X[0], 0f, -218f) : new Vector3(X[field % 7], 0f, field < 7 ? -318f : -268f);
        }

        public static Rect Area(int field)
        {
            Vector3 c = Corner(field);
            return new Rect(c.x, c.z, Wide * Square, Long * Square);
        }

        /// <summary>The post with the name of the field, on the grass at the north end.</summary>
        public static Vector3 Sign(int field)
        {
            Vector3 c = Corner(field);
            return new Vector3(c.x + 2f, 0f, c.z + Long * Square + 1.4f);
        }

        /// <summary>The field and square under a place, or -1.</summary>
        public static int At(float x, float z, out int cell)
        {
            cell = -1;
            for (int i = 0; i < Count; i++)
            {
                Rect a = Area(i);
                if (x >= a.xMin && x < a.xMax && z >= a.yMin && z < a.yMax)
                {
                    cell = Mathf.Min(Long - 1, (int)((z - a.yMin) / Square)) * Wide + Mathf.Min(Wide - 1, (int)((x - a.xMin) / Square));
                    return i;
                }
            }
            return -1;
        }

        public static Vector3 Middle(int field, int cell)
        {
            Vector3 c = Corner(field);
            return new Vector3(c.x + (cell % Wide + 0.5f) * Square, 0f, c.z + (cell / Wide + 0.5f) * Square);
        }

        /// <summary>Two rows of five trees.</summary>
        public static Vector3 Tree(int field, int tree)
        {
            Vector3 c = Corner(field);
            return new Vector3(c.x + (tree % 2 == 0 ? 5.5f : 14.5f), 0f, c.z + 4f + tree / 2 * 8f);
        }

        public static string Name(int field)
        {
            return "Field " + (field + 1);
        }

        /// <summary>True for the fields that the world itself no longer draws, because they change.</summary>
        public static bool Covers(float x0, float x1, float z0, float z1)
        {
            return At((x0 + x1) * 0.5f, (z0 + z1) * 0.5f, out _) >= 0;
        }
    }

    public sealed class FarmPile
    {
        public int amount;
        public int mark;
    }

    /// <summary>One field in the memory of the server.</summary>
    public sealed class FarmField
    {
        public readonly int index;
        public long company;
        public string rentDay = string.Empty;
        public int unpaid;

        /// <summary>What was chosen for this field, from <see cref="FarmRules.crops"/>. Empty for nothing.</summary>
        public string crop = string.Empty;

        /// <summary>Squares that seed is paid for.</summary>
        public int seeds;
        public readonly CellState[] cells = new CellState[PolderPlan.Cells];

        /// <summary>0 to 1: ripe.</summary>
        public double grown;

        /// <summary>The growing hours, and the same times how good they were.</summary>
        public double hours;
        public double care;

        /// <summary>Everything is counted until here.</summary>
        public DateTime at;
        public DateTime? ripe;
        public int animals;
        public DateTime? fed;

        /// <summary>The part of the next product that animals have made.</summary>
        public double made;
        public readonly SortedDictionary<string, FarmPile> store = new SortedDictionary<string, FarmPile>(StringComparer.Ordinal);

        public FarmField(int index)
        {
            this.index = index;
        }

        public int Count(CellState state)
        {
            int n = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                n += cells[i] == state ? 1 : 0;
            }
            return n;
        }

        public int Stored
        {
            get
            {
                int n = 0;
                foreach (FarmPile p in store.Values)
                {
                    n += p.amount;
                }
                return n;
            }
        }

        public string CellText()
        {
            char[] text = new char[cells.Length];
            for (int i = 0; i < text.Length; i++)
            {
                text[i] = (char)('0' + (int)cells[i]);
            }
            return new string(text);
        }

        public void SetCells(string text)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                int n = text != null && i < text.Length ? text[i] - '0' : 0;
                cells[i] = n >= 0 && n <= 3 ? (CellState)n : CellState.Rough;
            }
        }

        public void SetAll(CellState state)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = state;
            }
        }
    }
}
