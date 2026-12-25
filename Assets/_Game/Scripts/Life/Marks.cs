using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// The number that stays with things wherever they go. For a paper it says which contract it is; for food it is the minute at which it goes off.
    /// Things that are put on one pile share a number.
    /// </summary>
    public static class Marks
    {
        private static readonly DateTime Start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>Minutes since the start of 2026.</summary>
        public static int Minute(DateTime utc)
        {
            return Math.Max(1, (int)(utc - Start).TotalMinutes);
        }

        /// <summary>For something that is made or bought now. 0 for things that never go off.</summary>
        public static int Fresh(ItemDef def, DateTime now)
        {
            return def != null && def.keeps > 0f ? Minute(now) + Mathf.CeilToInt(def.keeps * 60f) : 0;
        }

        /// <summary>Food that is past its minute and is not called spoiled yet. The number of a paper means something else.</summary>
        public static bool Off(string item, int mark, int nowMinute)
        {
            return mark != 0 && mark <= nowMinute && item != Items.Spoiled && Items.Find(item)?.keeps > 0f;
        }

        /// <summary>The number of two piles together: the average, rounded down. Mixing old with new never makes anything fresher than it was.</summary>
        public static int Join(int a, int markA, int b, int markB)
        {
            if (a <= 0 || b <= 0 || markA == markB)
            {
                return a <= 0 ? markB : markA;
            }
            return (int)(((long)a * markA + (long)b * markB) / (a + b));
        }
    }
}
