using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Player.Deck
{
    /// <summary>
    /// The inside of a vehicle as plain blocks in the vehicle's own space. People on board walk against these numbers and never against the moving
    /// colliders of the world, so the speed of the vehicle makes no difference: nobody slides, falls through or shakes. The server and every client
    /// have the same blocks.
    /// </summary>
    public sealed class DeckShape
    {
        public struct Block
        {
            public Vector3 min;
            public Vector3 max;

            /// <summary>0 is always there; others can be switched off (a door that is open).</summary>
            public int group;
        }

        private readonly List<Block> blocks = new List<Block>();
        private int off;

        /// <summary>Half the width of somebody, and their height.</summary>
        public float radius = 0.2f;
        public float height = 1.75f;

        /// <summary>Where the eyes are above the feet.</summary>
        public float eye = 1.62f;

        /// <summary>1 = as fast as on the street.</summary>
        public float pace = 1f;

        /// <summary>Whoever gets outside this is not on board any more.</summary>
        public Bounds inside = new Bounds(Vector3.zero, Vector3.one * 100f);

        public int Count => blocks.Count;
        public Block this[int index] => blocks[index];

        public DeckShape Add(float x0, float x1, float y0, float y1, float z0, float z1, int group = 0)
        {
            blocks.Add(new Block { min = new Vector3(x0, y0, z0), max = new Vector3(x1, y1, z1), group = group });
            return this;
        }

        /// <summary>Takes away the blocks of a group.</summary>
        public void Clear(int group)
        {
            blocks.RemoveAll(b => b.group == group);
        }

        /// <summary>Switches the blocks of a group (1 to 30) on or off.</summary>
        public void Show(int group, bool on)
        {
            off = on ? off & ~(1 << group) : off | 1 << group;
        }

        public bool Shows(int group)
        {
            return group == 0 || (off & 1 << group) == 0;
        }

        private bool Over(in Block b, Vector3 p)
        {
            return p.x + radius > b.min.x && p.x - radius < b.max.x && p.z + radius > b.min.z && p.z - radius < b.max.z;
        }

        /// <summary>A block somebody with their feet there cannot walk into: higher than a step and lower than their head.</summary>
        private bool Wall(in Block b, float feet, float step)
        {
            return Shows(b.group) && b.max.y > feet + step && b.min.y < feet + height;
        }

        /// <summary>One move along x (axis 0) or z (axis 2), up to the first wall.</summary>
        public Vector3 Slide(Vector3 from, float by, int axis, float step)
        {
            Vector3 to = from;
            to[axis] += by;
            for (int i = 0; i < blocks.Count; i++)
            {
                Block b = blocks[i];
                if (!Wall(b, from.y, step) || !Over(b, to) || Over(b, from))
                {
                    continue;
                }
                to[axis] = by > 0f ? Mathf.Min(to[axis], b.min[axis] - radius - 0.001f) : Mathf.Max(to[axis], b.max[axis] + radius + 0.001f);
            }
            return to;
        }

        /// <summary>Out of a wall somebody is in (a door that closed, a crate that was loaded), the shortest way.</summary>
        public Vector3 PushOut(Vector3 p, float step)
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                Block b = blocks[i];
                // What hangs over somebody is a ceiling, not something to be pushed aside by.
                if (!Wall(b, p.y, step) || b.min.y > p.y + 0.9f || !Over(b, p))
                {
                    continue;
                }
                float left = p.x + radius - b.min.x;
                float right = b.max.x - p.x + radius;
                float back = p.z + radius - b.min.z;
                float front = b.max.z - p.z + radius;
                float least = Mathf.Min(Mathf.Min(left, right), Mathf.Min(back, front));
                if (least == left)
                {
                    p.x -= left + 0.001f;
                }
                else if (least == right)
                {
                    p.x += right + 0.001f;
                }
                else if (least == back)
                {
                    p.z -= back + 0.001f;
                }
                else
                {
                    p.z += front + 0.001f;
                }
            }
            return p;
        }

        /// <summary>Somebody with their feet there would have something in their body or against their head.</summary>
        public bool Tight(Vector3 p, float step)
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                Block b = blocks[i];
                if (Wall(b, p.y, step) && Over(b, p))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The highest thing under somebody they can stand on, or far below when there is nothing.</summary>
        public float Floor(Vector3 p, float step)
        {
            float best = -1000f;
            for (int i = 0; i < blocks.Count; i++)
            {
                Block b = blocks[i];
                if (b.max.y > best && b.max.y <= p.y + step + 0.001f && Shows(b.group) && Over(b, p))
                {
                    best = b.max.y;
                }
            }
            return best;
        }

        /// <summary>The lowest thing over the head.</summary>
        public float Ceiling(Vector3 p)
        {
            float best = 1000f;
            for (int i = 0; i < blocks.Count; i++)
            {
                Block b = blocks[i];
                if (b.min.y < best && b.min.y >= p.y + height - 0.05f && Shows(b.group) && Over(b, p))
                {
                    best = b.min.y;
                }
            }
            return best;
        }

        /// <summary>Somebody can stand there without touching a wall, and with a floor under them.</summary>
        public bool Free(Vector3 p, float step)
        {
            return !Tight(p, step) && Floor(p, step) > p.y - 0.4f;
        }

        /// <summary>The distance along a line of sight to the first block, or infinity.</summary>
        public float Ray(Vector3 from, Vector3 way)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < blocks.Count; i++)
            {
                Block b = blocks[i];
                if (Shows(b.group) && Hit(b.min, b.max, from, way, out float at) && at < best)
                {
                    best = at;
                }
            }
            return best;
        }

        public static bool Hit(Vector3 min, Vector3 max, Vector3 from, Vector3 way, out float at)
        {
            float near = 0f;
            float far = float.PositiveInfinity;
            for (int k = 0; k < 3; k++)
            {
                if (Mathf.Abs(way[k]) < 0.00001f)
                {
                    if (from[k] < min[k] || from[k] > max[k])
                    {
                        at = 0f;
                        return false;
                    }
                    continue;
                }
                float a = (min[k] - from[k]) / way[k];
                float b = (max[k] - from[k]) / way[k];
                near = Mathf.Max(near, Mathf.Min(a, b));
                far = Mathf.Min(far, Mathf.Max(a, b));
            }
            at = near;
            return near <= far;
        }
    }
}
