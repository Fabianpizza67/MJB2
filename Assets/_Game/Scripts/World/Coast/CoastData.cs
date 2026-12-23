using System;
using UnityEngine;

namespace CityGame.World.Coast
{
    /// <summary>
    /// The land and sea bed around the old rectangles of the island, from Resources/World/Coast.bytes (heights) and Coast.json (racetrack, docks, car parks),
    /// both made by tools/make_island.py. Read once, by the server and every client alike, so everybody has exactly the same coast.
    /// </summary>
    [Serializable]
    public class CoastData
    {
        /// <summary>The sea bed is never deeper than this.</summary>
        public const float Deep = -6f;

        /// <summary>The invisible end of the world, far out at sea.</summary>
        public static readonly Rect Limits = Rect.MinMaxRect(-600f, -800f, 1290f, 300f);

        /// <summary>The places that keep the ground they had: x0, z0, x1, z1. The same list is in tools/island_coast.py.</summary>
        public static readonly Rect[] Old =
        {
            Rect.MinMaxRect(-161.8f, -104.6f, 373f, 104.6f), Rect.MinMaxRect(-162f, -365f, 1020f, -104.6f), Rect.MinMaxRect(373f, -104.6f, 1020f, 105f),
            Rect.MinMaxRect(1080f, -170f, 1160f, -90f)
        };

        public float trackWidth;
        public float startX;
        public float startZ;
        public float stripX0;
        public float stripX1;
        public float stripZ;
        public float stripWidth;
        public float stripStart;
        public float stripFinish;

        /// <summary>x, z of the middle line of the circuit (closed) and of the pit lane.</summary>
        public float[] track = new float[0];
        public float[] pit = new float[0];

        /// <summary>x, z of every pit box.</summary>
        public float[] boxes = new float[0];

        /// <summary>Kind (a GroundKind), x0, x1, z0, z1.</summary>
        public float[] pads = new float[0];

        /// <summary>Places for boats: x, z, the way the bow looks, length that fits, 1 for the marina and 0 for a public dock.</summary>
        public float[] docks = new float[0];

        /// <summary>x0, x1, z of the wooden piers of the marina.</summary>
        public float[] piers = new float[0];

        /// <summary>x0, x1, z of the front, yaw.</summary>
        public float[] stands = new float[0];

        [NonSerialized] public float[] xs;
        [NonSerialized] public float[] zs;
        [NonSerialized] private short[] heights;
        [NonSerialized] private byte[] sand;

        private static CoastData current;

        public static CoastData Current
        {
            get
            {
                if (current == null)
                {
                    TextAsset file = Resources.Load<TextAsset>("World/Coast");
                    TextAsset map = Resources.Load<TextAsset>("World/CoastHeights");
                    if (file == null || map == null)
                    {
                        throw new InvalidOperationException("Resources/World/Coast.json or CoastHeights.bytes is missing (run tools/make_island.py).");
                    }
                    CoastData data = JsonUtility.FromJson<CoastData>(file.text);
                    data.Read(map.bytes);
                    current = data;
                }
                return current;
            }
        }

        private void Read(byte[] b)
        {
            int columns = BitConverter.ToInt32(b, 4);
            int rows = BitConverter.ToInt32(b, 8);
            xs = new float[columns];
            zs = new float[rows];
            heights = new short[columns * rows];
            sand = new byte[columns * rows];
            int at = 12;
            Buffer.BlockCopy(b, at, xs, 0, columns * 4);
            at += columns * 4;
            Buffer.BlockCopy(b, at, zs, 0, rows * 4);
            at += rows * 4;
            Buffer.BlockCopy(b, at, heights, 0, heights.Length * 2);
            at += heights.Length * 2;
            Buffer.BlockCopy(b, at, sand, 0, sand.Length);
        }

        public int Columns => xs.Length;
        public int Rows => zs.Length;

        public float Height(int column, int row)
        {
            return heights[row * xs.Length + column] * 0.01f;
        }

        public float Sand(int column, int row)
        {
            return sand[row * xs.Length + column] / 255f;
        }

        /// <summary>True on the ground that was there before: its own parts know its height.</summary>
        public static bool IsOld(float x, float z)
        {
            for (int i = 0; i < Old.Length; i++)
            {
                if (x > Old[i].xMin && x < Old[i].xMax && z > Old[i].yMin && z < Old[i].yMax)
                {
                    return true;
                }
            }
            return false;
        }

        private static int Below(float[] line, float v)
        {
            int i = Array.BinarySearch(line, v);
            i = i >= 0 ? i : ~i - 1;
            return i < 0 ? 0 : i > line.Length - 2 ? line.Length - 2 : i;
        }

        /// <summary>The ground or sea bed of the coast at a place, exactly like its triangles. The deep far away.</summary>
        public float HeightAt(float x, float z)
        {
            if (x <= xs[0] || z <= zs[0] || x >= xs[xs.Length - 1] || z >= zs[zs.Length - 1])
            {
                return Deep;
            }
            int i = Below(xs, x);
            int k = Below(zs, z);
            float u = (x - xs[i]) / (xs[i + 1] - xs[i]);
            float v = (z - zs[k]) / (zs[k + 1] - zs[k]);
            float a = Height(i, k);
            float d = Height(i + 1, k + 1);
            // Every square is cut from its low corner to its high corner.
            return u > v ? a + (Height(i + 1, k) - a) * u + (d - Height(i + 1, k)) * v : a + (Height(i, k + 1) - a) * v + (d - Height(i, k + 1)) * u;
        }

        /// <summary>Dry new land: beaches, dunes, the roads on them and the racetrack.</summary>
        public static bool OnLand(float x, float z)
        {
            return !IsOld(x, z) && Current.HeightAt(x, z) > MapLayout.WaterLevel + 0.03f;
        }

        /// <summary>How deep the open sea is at a place, 0 on land and on the old ground.</summary>
        public static float SeaDepth(float x, float z)
        {
            return IsOld(x, z) ? 0f : Mathf.Max(0f, MapLayout.WaterLevel - Current.HeightAt(x, z));
        }
    }
}
