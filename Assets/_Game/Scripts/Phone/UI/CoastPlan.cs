using CityGame.World;
using CityGame.World.Coast;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The coast on the drawn maps: land, beaches and shallow water from the height map, the bending roads, the racetrack and the piers.</summary>
    public static class CoastPlan
    {
        public static void Land(Color32[] pixels, int width, int height, Rect covers, MapColours c)
        {
            CoastData d = CoastData.Current;
            Color32 shallow = Color32.Lerp(c.water, c.sand, 0.28f);
            for (int y = 0; y < height; y++)
            {
                float z = covers.yMin + (y + 0.5f) * covers.height / height;
                for (int x = 0; x < width; x++)
                {
                    float wx = covers.xMin + (x + 0.5f) * covers.width / width;
                    if (CoastData.IsOld(wx, z))
                    {
                        continue;
                    }
                    float h = d.HeightAt(wx, z);
                    if (h > MapLayout.WaterLevel)
                    {
                        pixels[y * width + x] = h < -0.02f || h > 0.35f ? c.sand : c.green;
                    }
                    else if (h > -1.6f)
                    {
                        pixels[y * width + x] = shallow;
                    }
                }
            }
        }

        /// <summary>A line of points as a band, in any direction.</summary>
        public static void Line(Color32[] pixels, int width, int height, Rect covers, float[] points, float wide, bool closed, Color32 colour)
        {
            float scale = width / covers.width;
            float half = wide * 0.5f * scale;
            int count = points.Length / 2;
            for (int i = 0; i < (closed ? count : count - 1); i++)
            {
                int n = (i + 1) % count;
                Vector2 a = (new Vector2(points[i * 2], points[i * 2 + 1]) - covers.min) * scale;
                Vector2 b = (new Vector2(points[n * 2], points[n * 2 + 1]) - covers.min) * scale;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - half));
                int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + half));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - half));
                int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + half));
                Vector2 ab = b - a;
                float length = Mathf.Max(0.001f, ab.sqrMagnitude);
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / length);
                        if ((a + ab * t - p).sqrMagnitude <= half * half)
                        {
                            pixels[y * width + x] = colour;
                        }
                    }
                }
            }
        }

        public static void Things(Color32[] pixels, int width, int height, Rect covers, MapColours c)
        {
            CoastData d = CoastData.Current;
            for (int i = 0; i + 5 <= d.pads.Length; i += 5)
            {
                float z = (d.pads[i + 3] + d.pads[i + 4]) * 0.5f;
                float deep = d.pads[i + 4] - d.pads[i + 3];
                float[] middle = { d.pads[i + 1] + deep * 0.5f, z, d.pads[i + 2] - deep * 0.5f, z };
                Line(pixels, width, height, covers, middle, deep, false, (GroundKind)(int)d.pads[i] == GroundKind.Road ? c.lot : c.paving);
            }
            float least = 2.2f * covers.width / width;
            Line(pixels, width, height, covers, new[] { d.stripX0, d.stripZ, d.stripX1, d.stripZ }, Mathf.Max(d.stripWidth, least), false, c.building);
            Line(pixels, width, height, covers, d.pit, Mathf.Max(5f, least), false, c.path);
            Line(pixels, width, height, covers, d.track, Mathf.Max(d.trackWidth, least), true, c.building);
            for (int i = 0; i + 3 <= d.piers.Length; i += 3)
            {
                Line(pixels, width, height, covers, new[] { d.piers[i], d.piers[i + 2], d.piers[i + 1], d.piers[i + 2] }, Mathf.Max(2.4f, least), false, c.building);
            }
        }
    }
}
