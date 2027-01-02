using UnityEngine;

namespace CityGame.Housing
{
    public partial struct FloorBox
    {
        /// <summary>Two boxes that stand square to each other, and how far the sides of the other one are from its middle in the ways of this one.</summary>
        public bool Square(FloorBox o, out Vector2 half)
        {
            float off = Mathf.Repeat(o.turn - turn, 90f);
            bool square = off < 0.5f || off > 89.5f;
            bool across = Mathf.RoundToInt(Mathf.Repeat(o.turn - turn, 180f) / 90f) % 2 == 1;
            half = across ? new Vector2(o.half.y, o.half.x) : o.half;
            return square;
        }

        /// <summary>The shortest way to get this box out of another one.</summary>
        public Vector2 Out(FloorBox o)
        {
            Vector2 a = Across;
            Vector2 b = o.Across;
            Vector2 best = Vector2.zero;
            float least = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                Vector2 way = i == 0 ? a : i == 1 ? new Vector2(-a.y, a.x) : i == 2 ? b : new Vector2(-b.y, b.x);
                float apart = Vector2.Dot(at - o.at, way);
                float deep = Reach(way) + o.Reach(way) - Mathf.Abs(apart);
                if (deep < least)
                {
                    least = deep;
                    best = way * (apart < 0f ? -deep : deep);
                }
            }
            return best;
        }

        /// <summary>Along its own width (0) or depth (1).</summary>
        public Vector2 Way(int axis)
        {
            Vector2 a = Across;
            return axis == 0 ? a : new Vector2(-a.y, a.x);
        }
    }
}
