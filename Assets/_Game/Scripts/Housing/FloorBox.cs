using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>A rectangle on the floor that can be turned, in the space of a building.</summary>
    public partial struct FloorBox
    {
        public Vector2 at;
        public Vector2 half;
        public float turn;

        public FloorBox(float x, float z, float width, float depth, float turn)
        {
            at = new Vector2(x, z);
            half = new Vector2(width * 0.5f, depth * 0.5f);
            this.turn = turn;
        }

        /// <summary>The way of its width; the depth is square to it. Like Quaternion.Euler(0, turn, 0).</summary>
        private Vector2 Across
        {
            get
            {
                float a = turn * Mathf.Deg2Rad;
                return new Vector2(Mathf.Cos(a), -Mathf.Sin(a));
            }
        }

        private float Reach(Vector2 way)
        {
            Vector2 x = Across;
            Vector2 z = new Vector2(-x.y, x.x);
            return half.x * Mathf.Abs(Vector2.Dot(x, way)) + half.y * Mathf.Abs(Vector2.Dot(z, way));
        }

        /// <summary>How far it reaches from its middle along the two ways of the building.</summary>
        public float ReachX => Reach(Vector2.right);
        public float ReachZ => Reach(Vector2.up);

        private bool Apart(FloorBox o, Vector2 way)
        {
            return Mathf.Abs(Vector2.Dot(o.at - at, way)) >= Reach(way) + o.Reach(way) - 0.015f;
        }

        public bool Cuts(FloorBox o)
        {
            Vector2 a = Across;
            Vector2 b = o.Across;
            return !Apart(o, a) && !Apart(o, new Vector2(-a.y, a.x)) && !Apart(o, b) && !Apart(o, new Vector2(-b.y, b.x));
        }

        /// <summary>It is on top of another one and sticks out at most this far.</summary>
        public bool On(FloorBox o, float slack)
        {
            Vector2 x = o.Across;
            Vector2 z = new Vector2(-x.y, x.x);
            return Mathf.Abs(Vector2.Dot(at - o.at, x)) + Reach(x) <= o.half.x + slack && Mathf.Abs(Vector2.Dot(at - o.at, z)) + Reach(z) <= o.half.y + slack;
        }

        public bool Holds(Vector2 point)
        {
            Vector2 x = Across;
            return Mathf.Abs(Vector2.Dot(point - at, x)) <= half.x && Mathf.Abs(Vector2.Dot(point - at, new Vector2(-x.y, x.x))) <= half.y;
        }

        /// <summary>A point as steps along its width and its depth from its middle, and back.</summary>
        public Vector2 To(Vector2 point)
        {
            Vector2 x = Across;
            return new Vector2(Vector2.Dot(point - at, x), Vector2.Dot(point - at, new Vector2(-x.y, x.x)));
        }

        public Vector2 From(Vector2 own)
        {
            Vector2 x = Across;
            return at + x * own.x + new Vector2(-x.y, x.x) * own.y;
        }

        /// <summary>A line that comes from outside: how far along it meets a side, and the way that side looks. False when it misses or starts inside.</summary>
        public bool Hit(Vector2 from, Vector2 along, out float far, out Vector2 side)
        {
            Vector2 p = To(from);
            Vector2 w = To(at + along);
            float near = float.MinValue;
            float end = float.MaxValue;
            int axis = 0;
            for (int i = 0; i < 2; i++)
            {
                float a = i == 0 ? p.x : p.y;
                float b = i == 0 ? w.x : w.y;
                float h = i == 0 ? half.x : half.y;
                if (Mathf.Abs(b) < 0.0001f)
                {
                    if (Mathf.Abs(a) > h)
                    {
                        near = float.MaxValue;
                    }
                    continue;
                }
                float t0 = (-h * Mathf.Sign(b) - a) / b;
                float t1 = (h * Mathf.Sign(b) - a) / b;
                if (t0 > near)
                {
                    near = t0;
                    axis = i;
                }
                end = Mathf.Min(end, t1);
            }
            far = near;
            float sign = -Mathf.Sign(axis == 0 ? w.x : w.y);
            side = From(axis == 0 ? new Vector2(sign, 0f) : new Vector2(0f, sign)) - at;
            return near > 0f && near <= end;
        }

        public bool Within(Bounds room)
        {
            float x = Reach(Vector2.right);
            float z = Reach(Vector2.up);
            return at.x - x >= room.min.x - 0.005f && at.x + x <= room.max.x + 0.005f && at.y - z >= room.min.z - 0.005f && at.y + z <= room.max.z + 0.005f;
        }
    }
}
