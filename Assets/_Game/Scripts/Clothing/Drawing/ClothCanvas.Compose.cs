using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Body;
using CityGame.Pictures;
using UnityEngine;

namespace CityGame.Clothing.Drawing
{
    /// <summary>All layers together: the cloth as it is seen, and as it goes to the server.</summary>
    public sealed partial class ClothCanvas
    {
        /// <summary>Makes the changed part of <see cref="Result"/> right again and says which part that was.</summary>
        public RectInt Compose()
        {
            RectInt d = Dirty;
            Dirty = new RectInt(0, 0, 0, 0);
            if (d.width <= 0 || d.height <= 0)
            {
                return d;
            }
            for (int y = d.yMin; y < d.yMax; y++)
            {
                Array.Clear(Result, y * Width + d.xMin, d.width);
            }
            for (int i = 0; i < layers.Count; i++)
            {
                ClothLayer l = layers[i];
                if (!l.visible || l.solid <= 0f)
                {
                    continue;
                }
                if (l.Sticker)
                {
                    Stick(l, d);
                }
                else
                {
                    for (int y = d.yMin; y < d.yMax; y++)
                    {
                        for (int p = y * Width + d.xMin; p < y * Width + d.xMax; p++)
                        {
                            if (l.dots[p].a != 0)
                            {
                                Over(p, l.dots[p], l.solid);
                            }
                        }
                    }
                }
            }
            return d;
        }

        private void Over(int p, Color32 top, float solid)
        {
            float a = top.a / 255f * solid;
            if (a >= 0.999f)
            {
                Result[p] = top;
                return;
            }
            Paint(Result, p, top, a, false);
        }

        private void Stick(ClothLayer l, RectInt d)
        {
            if (l.sizes == null)
            {
                return;
            }
            float wide = Mathf.Max(0.002f, l.wide);
            float high = wide * l.sizes[0].height / l.sizes[0].width;
            float cos = Mathf.Cos(l.turn * Mathf.Deg2Rad);
            float sin = Mathf.Sin(l.turn * Mathf.Deg2Rad);
            int x0 = d.xMin;
            int x1 = d.xMax;
            int y0 = d.yMin;
            int y1 = d.yMax;
            if (!l.repeat)
            {
                ClothChart chart = Charts[ChartAt(l.at.x)];
                float reach = 0.5f * Mathf.Sqrt(wide * wide + high * high);
                x0 = Mathf.Max(x0, Mathf.CeilToInt(Mathf.Max(chart.from * Width, l.at.x - reach / Size.x)));
                x1 = Mathf.Min(x1, Mathf.FloorToInt(Mathf.Min(chart.to * Width, l.at.x + reach / Size.x + 1f)));
                y0 = Mathf.Max(y0, Mathf.FloorToInt(l.at.y - reach / Size.y));
                y1 = Mathf.Min(y1, Mathf.CeilToInt(l.at.y + reach / Size.y) + 1);
            }
            // The size of the picture that has about one dot for each dot of the cloth.
            int level = 0;
            float dots = l.sizes[0].width * Mathf.Min(Size.x, Size.y) / wide;
            while (level < l.sizes.Length - 1 && dots > 1.6f)
            {
                dots *= 0.5f;
                level++;
            }
            RawPicture image = l.sizes[level];
            float cellX = wide * (1f + Mathf.Max(0f, l.gap));
            float cellY = high + wide * Mathf.Max(0f, l.gap);
            for (int y = y0; y < y1; y++)
            {
                float my = (y + 0.5f - l.at.y) * Size.y;
                for (int x = x0; x < x1; x++)
                {
                    float mx = (x + 0.5f - l.at.x) * Size.x;
                    float px = mx * cos + my * sin;
                    float py = my * cos - mx * sin;
                    if (l.repeat)
                    {
                        px -= Mathf.Floor(px / cellX + 0.5f) * cellX;
                        py -= Mathf.Floor(py / cellY + 0.5f) * cellY;
                    }
                    float u = px / wide + 0.5f;
                    float v = 0.5f - py / high;
                    if (u >= 0f && u < 1f && v >= 0f && v < 1f)
                    {
                        Color32 colour = Sample(image, l.mirrored ? 1f - u : u, v);
                        if (colour.a != 0)
                        {
                            Over(y * Width + x, colour, l.solid);
                        }
                    }
                }
            }
        }

        /// <summary>Between four dots, and a see-through dot has no say in the colour.</summary>
        private static Color32 Sample(RawPicture p, float u, float v)
        {
            float x = Mathf.Clamp(u * p.width - 0.5f, 0f, p.width - 1f);
            float y = Mathf.Clamp(v * p.height - 0.5f, 0f, p.height - 1f);
            int x0 = (int)x;
            int y0 = (int)y;
            float fx = x - x0;
            float fy = y - y0;
            float r = 0f;
            float g = 0f;
            float b = 0f;
            float a = 0f;
            for (int k = 0; k < 4; k++)
            {
                float w = ((k & 1) == 0 ? 1f - fx : fx) * (k < 2 ? 1f - fy : fy);
                int i = (Mathf.Min(p.height - 1, y0 + (k >> 1)) * p.width + Mathf.Min(p.width - 1, x0 + (k & 1))) * 4;
                float solid = p.rgba[i + 3] * w;
                r += p.rgba[i] * solid;
                g += p.rgba[i + 1] * solid;
                b += p.rgba[i + 2] * solid;
                a += solid;
            }
            return a < 0.5f ? default : new Color32((byte)(r / a + 0.5f), (byte)(g / a + 0.5f), (byte)(b / a + 0.5f), (byte)(a + 0.5f));
        }

        /// <summary>True when nothing is drawn on it at all.</summary>
        public bool Empty
        {
            get
            {
                ComposeUnseen();
                for (int i = 0; i < Result.Length; i++)
                {
                    if (Result[i].a > 8)
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        /// <summary>The finished cloth, the top row first.</summary>
        public RawPicture Cloth()
        {
            ComposeUnseen();
            return ClothDraft.Raw(Result);
        }

        /// <summary>Makes it right without taking away from the window that it still has to show the change.</summary>
        private void ComposeUnseen()
        {
            RectInt d = Dirty;
            Compose();
            Dirty = d;
        }
    }
}
