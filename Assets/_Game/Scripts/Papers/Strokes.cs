using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Papers
{
    /// <summary>
    /// A drawn signature as a short text: lines of points, each 0 to 1 across the pad and 0 to 1 up. The pad is four times as wide as it is high.
    /// The client makes it from what the pen did, the server only looks whether it can be one, and everybody draws the same picture from it.
    /// </summary>
    public static class Strokes
    {
        public const float Shape = 4f;
        public const int LongestText = 1200;
        private const int MostPoints = 250;
        private const int MostLines = 24;
        private const byte Version = 1;

        /// <summary>Two for how far along the pad, one for how high.</summary>
        private const int PointBytes = 3;

        /// <summary>Leaves out the points that make no difference. Null when there is nothing to keep.</summary>
        public static string Pack(List<List<Vector2>> lines)
        {
            List<List<Vector2>> kept = new List<List<Vector2>>();
            for (float close = 0.006f; close < 1f; close *= 1.5f)
            {
                kept.Clear();
                int points = 0;
                for (int i = 0; i < lines.Count; i++)
                {
                    if (lines[i].Count >= 2)
                    {
                        kept.Add(Simple(lines[i], close));
                        points += kept[kept.Count - 1].Count;
                    }
                }
                if (points <= MostPoints)
                {
                    break;
                }
            }
            // Only somebody who dots around has more lines than this: the longest ones stay, in the order they were drawn.
            while (kept.Count > MostLines)
            {
                int shortest = 0;
                for (int i = 1; i < kept.Count; i++)
                {
                    shortest = Length(kept[i]) < Length(kept[shortest]) ? i : shortest;
                }
                kept.RemoveAt(shortest);
            }
            if (kept.Count == 0)
            {
                return null;
            }
            List<byte> bytes = new List<byte> { Version };
            for (int i = 0; i < kept.Count; i++)
            {
                bytes.Add((byte)kept[i].Count);
                for (int j = 0; j < kept[i].Count; j++)
                {
                    int x = Mathf.RoundToInt(Mathf.Clamp01(kept[i][j].x) * 65535f);
                    bytes.Add((byte)(x >> 8));
                    bytes.Add((byte)x);
                    bytes.Add((byte)Mathf.RoundToInt(Mathf.Clamp01(kept[i][j].y) * 255f));
                }
            }
            return Convert.ToBase64String(bytes.ToArray());
        }

        public static bool TryRead(string text, out List<Vector2[]> lines)
        {
            lines = null;
            if (string.IsNullOrEmpty(text) || text.Length > LongestText)
            {
                return false;
            }
            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(text);
            }
            catch (FormatException)
            {
                return false;
            }
            if (bytes.Length < 2 + 2 * PointBytes || bytes[0] != Version)
            {
                return false;
            }
            List<Vector2[]> read = new List<Vector2[]>();
            int points = 0;
            for (int at = 1; at < bytes.Length;)
            {
                int n = bytes[at++];
                points += n;
                if (n < 2 || at + n * PointBytes > bytes.Length || points > MostPoints || read.Count >= MostLines)
                {
                    return false;
                }
                Vector2[] line = new Vector2[n];
                for (int i = 0; i < n; i++, at += PointBytes)
                {
                    line[i] = new Vector2((bytes[at] << 8 | bytes[at + 1]) / 65535f, bytes[at + 2] / 255f);
                }
                read.Add(line);
            }
            lines = read;
            return true;
        }

        /// <summary>Null when this can be a signature, else what to say.</summary>
        public static string Problem(string text)
        {
            if (!TryRead(text, out List<Vector2[]> lines))
            {
                return "Draw your signature first.";
            }
            float length = 0f;
            Vector2 low = Vector2.one;
            Vector2 high = Vector2.zero;
            for (int i = 0; i < lines.Count; i++)
            {
                length += Length(lines[i]);
                for (int j = 0; j < lines[i].Length; j++)
                {
                    low = Vector2.Min(low, lines[i][j]);
                    high = Vector2.Max(high, lines[i][j]);
                }
            }
            return length < 0.8f || (high.x - low.x) * Shape < 0.4f ? "That is only a dot. Draw a bit more: your name, or a mark of your own." : null;
        }

        /// <summary>In heights of the pad.</summary>
        private static float Length(IReadOnlyList<Vector2> line)
        {
            float length = 0f;
            for (int i = 1; i < line.Count; i++)
            {
                length += Real(line[i] - line[i - 1]).magnitude;
            }
            return length;
        }

        private static Vector2 Real(Vector2 v)
        {
            return new Vector2(v.x * Shape, v.y);
        }

        /// <summary>Keeps the ends and every point that is further than <paramref name="close"/> from the straight line between the points that stay.</summary>
        private static List<Vector2> Simple(List<Vector2> line, float close)
        {
            bool[] keep = new bool[line.Count];
            keep[0] = keep[line.Count - 1] = true;
            Stack<Vector2Int> parts = new Stack<Vector2Int>();
            parts.Push(new Vector2Int(0, line.Count - 1));
            while (parts.Count > 0)
            {
                Vector2Int part = parts.Pop();
                int far = -1;
                float most = close;
                for (int i = part.x + 1; i < part.y; i++)
                {
                    float d = Distance(Real(line[i]), Real(line[part.x]), Real(line[part.y]));
                    if (d > most)
                    {
                        most = d;
                        far = i;
                    }
                }
                if (far > 0)
                {
                    keep[far] = true;
                    parts.Push(new Vector2Int(part.x, far));
                    parts.Push(new Vector2Int(far, part.y));
                }
            }
            List<Vector2> simple = new List<Vector2>();
            for (int i = 0; i < line.Count && simple.Count < byte.MaxValue; i++)
            {
                if (keep[i])
                {
                    simple.Add(line[i]);
                }
            }
            return simple;
        }

        private static float Distance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 along = b - a;
            float t = along.sqrMagnitude > 1e-9f ? Mathf.Clamp01(Vector2.Dot(p - a, along) / along.sqrMagnitude) : 0f;
            return (p - a - along * t).magnitude;
        }
    }
}
