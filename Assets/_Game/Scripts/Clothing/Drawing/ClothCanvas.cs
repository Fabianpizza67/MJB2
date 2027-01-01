using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Body;
using CityGame.Pictures;
using UnityEngine;

namespace CityGame.Clothing.Drawing
{
    /// <summary>One layer of a design: dots that were painted, or a picture that was put on like a sticker.</summary>
    public sealed class ClothLayer
    {
        public string name = string.Empty;
        public bool visible = true;
        public float solid = 1f;

        /// <summary>Painted dots, the bottom row first. Null for a sticker. Never changed in place while an older step still uses them.</summary>
        public Color32[] dots;

        // A sticker.
        public long picture;

        /// <summary>The picture and its smaller sizes; null until it has come.</summary>
        public RawPicture[] sizes;

        /// <summary>Its middle, in dots of the cloth.</summary>
        public Vector2 at;

        /// <summary>How wide it is on the cloth, in metres.</summary>
        public float wide = 0.15f;
        public float turn;
        public bool mirrored;
        public bool repeat;

        /// <summary>Room between repeated ones, as a part of their size.</summary>
        public float gap = 0.25f;

        public bool Sticker => dots == null;

        public ClothLayer Copy()
        {
            return (ClothLayer)MemberwiseClone();
        }
    }

    /// <summary>
    /// A design on the flat pattern of one thing to wear: layers over each other, and a list of earlier steps to go back to. All of it is plain arithmetic, so the
    /// same design gives the same cloth on every computer. What is see-through shows the colour of the clothing itself.
    /// </summary>
    public sealed class ClothCanvas
    {
        public const int Width = DesignTextures.Width;
        public const int Height = DesignTextures.Height;
        public const int MostLayers = 12;

        /// <summary>How wide a sticker can be, in metres, and how far repeated ones can be apart.</summary>
        public const float LeastWide = 0.01f;
        public const float MostWide = 1.5f;
        public const float MostGap = 3f;
        private const int MostSteps = 24;

        private sealed class Step
        {
            public List<ClothLayer> layers;
            public int active;
        }

        public readonly ClothesSlot Slot;
        public readonly ClothChart[] Charts;

        /// <summary>Metres for one dot, across and up.</summary>
        public readonly Vector2 Size;
        public List<ClothLayer> layers = new List<ClothLayer>();
        public int active;

        /// <summary>All layers together, the bottom row first.</summary>
        public readonly Color32[] Result = new Color32[Width * Height];

        private readonly List<Step> back = new List<Step>();
        private readonly List<Step> forward = new List<Step>();
        private bool stroke;

        /// <summary>While a line is drawn: how it was before, and how much every dot has been painted. Going over the same place twice in one line changes nothing.</summary>
        private Color32[] before;
        private readonly byte[] mask = new byte[Width * Height];

        /// <summary>The part of <see cref="Result"/> that is not right any more.</summary>
        public RectInt Dirty { get; private set; } = new RectInt(0, 0, Width, Height);

        public ClothCanvas(ClothesSlot slot) : this(slot, ClothUv.MetresPerDot(slot, Width, Height))
        {
        }

        public ClothCanvas(ClothesSlot slot, Vector2 size)
        {
            Slot = slot;
            Charts = ClothUv.Charts(slot);
            Size = size;
            layers.Add(new ClothLayer { name = "Paint 1", dots = new Color32[Width * Height] });
        }

        public ClothLayer Active => active >= 0 && active < layers.Count ? layers[active] : null;
        public bool CanUndo => back.Count > 0;
        public bool CanRedo => forward.Count > 0;

        // ---------------------------------------------------------------- steps

        private Step Now()
        {
            Step step = new Step { layers = new List<ClothLayer>(layers.Count), active = active };
            for (int i = 0; i < layers.Count; i++)
            {
                step.layers.Add(layers[i].Copy());
            }
            return step;
        }

        /// <summary>Before a change: remembers how it is now. For painting, the layer gets dots of its own to paint on.</summary>
        public void Remember(bool painting = false)
        {
            back.Add(Now());
            if (back.Count > MostSteps)
            {
                back.RemoveAt(0);
            }
            forward.Clear();
            if (painting && Active != null && !Active.Sticker)
            {
                before = Active.dots;
                Active.dots = (Color32[])before.Clone();
                Array.Clear(mask, 0, mask.Length);
                stroke = true;
            }
        }

        /// <summary>The change came to nothing: no step for it.</summary>
        public void Forget()
        {
            if (back.Count > 0)
            {
                back.RemoveAt(back.Count - 1);
            }
        }

        public void EndStroke()
        {
            before = null;
            stroke = false;
        }

        public void Undo()
        {
            Go(back, forward);
        }

        public void Redo()
        {
            Go(forward, back);
        }

        private void Go(List<Step> from, List<Step> to)
        {
            if (from.Count == 0)
            {
                return;
            }
            to.Add(Now());
            Step step = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            // A picture that came in the meantime stays.
            for (int i = 0; i < step.layers.Count; i++)
            {
                ClothLayer l = step.layers[i];
                l.sizes = l.sizes ?? layers.Find(o => o.picture == l.picture && o.sizes != null)?.sizes;
            }
            layers = step.layers;
            active = step.active;
            stroke = false;
            before = null;
            Touch();
        }

        public void Touch()
        {
            Dirty = new RectInt(0, 0, Width, Height);
        }

        private void Touch(int x0, int y0, int x1, int y1)
        {
            x0 = Mathf.Clamp(x0, 0, Width);
            x1 = Mathf.Clamp(x1, 0, Width);
            y0 = Mathf.Clamp(y0, 0, Height);
            y1 = Mathf.Clamp(y1, 0, Height);
            if (x1 <= x0 || y1 <= y0)
            {
                return;
            }
            RectInt d = Dirty;
            if (d.width > 0 && d.height > 0)
            {
                x0 = Mathf.Min(x0, d.xMin);
                y0 = Mathf.Min(y0, d.yMin);
                x1 = Mathf.Max(x1, d.xMax);
                y1 = Mathf.Max(y1, d.yMax);
            }
            Dirty = new RectInt(x0, y0, x1 - x0, y1 - y0);
        }

        // ---------------------------------------------------------------- layers

        public string AddPaint()
        {
            if (layers.Count >= MostLayers)
            {
                return "There can be at most " + MostLayers + " layers.";
            }
            Remember();
            int number = 1;
            while (layers.Exists(l => l.name == "Paint " + number))
            {
                number++;
            }
            layers.Insert(active + 1, new ClothLayer { name = "Paint " + number, dots = new Color32[Width * Height] });
            active++;
            return null;
        }

        public string AddSticker(long picture, string name, RawPicture image)
        {
            if (layers.Count >= MostLayers)
            {
                return "There can be at most " + MostLayers + " layers.";
            }
            Remember();
            ClothLayer l = new ClothLayer { name = name, picture = picture, sizes = SizesOf(image), at = new Vector2((Charts[0].from + Charts[0].to) * 0.5f * Width, Height * 0.55f) };
            l.wide = Mathf.Clamp((Charts[0].to - Charts[0].from) * Width * Size.x * 0.35f, 0.01f, 0.5f);
            layers.Insert(Mathf.Min(layers.Count, active + 1), l);
            active = Mathf.Min(layers.Count - 1, active + 1);
            Touch();
            return null;
        }

        public void Remove()
        {
            if (Active == null)
            {
                return;
            }
            Remember();
            layers.RemoveAt(active);
            if (layers.Count == 0)
            {
                layers.Add(new ClothLayer { name = "Paint 1", dots = new Color32[Width * Height] });
            }
            active = Mathf.Clamp(active, 0, layers.Count - 1);
            Touch();
        }

        /// <summary>Up (1) is over the others.</summary>
        public void Move(int way)
        {
            int to = active + way;
            if (Active == null || to < 0 || to >= layers.Count)
            {
                return;
            }
            Remember();
            ClothLayer l = layers[active];
            layers.RemoveAt(active);
            layers.Insert(to, l);
            active = to;
            Touch();
        }

        /// <summary>Before and after a sticker changes: only what is under it has to be made again.</summary>
        public void TouchActive()
        {
            ClothLayer l = Active;
            if (l == null || !l.Sticker || l.repeat || l.sizes == null)
            {
                Touch();
                return;
            }
            float high = l.wide * l.sizes[0].height / l.sizes[0].width;
            float reach = 0.5f * Mathf.Sqrt(l.wide * l.wide + high * high);
            Touch(Mathf.FloorToInt(l.at.x - reach / Size.x) - 1, Mathf.FloorToInt(l.at.y - reach / Size.y) - 1, Mathf.CeilToInt(l.at.x + reach / Size.x) + 2, Mathf.CeilToInt(l.at.y + reach / Size.y) + 2);
        }

        /// <summary>A picture came: every layer that waited for it shows it.</summary>
        public void Came(long picture, RawPicture image)
        {
            for (int i = 0; i < layers.Count; i++)
            {
                if (layers[i].Sticker && layers[i].picture == picture && layers[i].sizes == null)
                {
                    layers[i].sizes = SizesOf(image);
                    Touch();
                }
            }
        }

        public static RawPicture[] SizesOf(RawPicture image)
        {
            if (image == null)
            {
                return null;
            }
            List<RawPicture> sizes = new List<RawPicture> { image };
            while (sizes[sizes.Count - 1].width > 4 && sizes[sizes.Count - 1].height > 4)
            {
                sizes.Add(sizes[sizes.Count - 1].Half());
            }
            return sizes.ToArray();
        }

        // ---------------------------------------------------------------- painting

        /// <summary>The piece of the pattern at a place from left to right.</summary>
        public int ChartAt(float x)
        {
            for (int i = 0; i < Charts.Length - 1; i++)
            {
                if (x < Charts[i].to * Width)
                {
                    return i;
                }
            }
            return Charts.Length - 1;
        }

        private static void Paint(Color32[] dots, int i, Color32 colour, float much, bool erase)
        {
            if (much <= 0f)
            {
                return;
            }
            Color32 was = dots[i];
            if (erase)
            {
                was.a = (byte)(was.a * (1f - much));
                dots[i] = was;
                return;
            }
            float a = much;
            float under = was.a / 255f * (1f - a);
            float all = a + under;
            dots[i] = new Color32((byte)((colour.r * a + was.r * under) / all + 0.5f), (byte)((colour.g * a + was.g * under) / all + 0.5f), (byte)((colour.b * a + was.b * under) / all + 0.5f), (byte)(all * 255f + 0.5f));
        }

        /// <summary>One dot of a line: only the strongest dab counts.</summary>
        private void Touch(Color32[] dots, int i, Color32 colour, float part, float much, bool erase)
        {
            byte strong = (byte)(part * 255f + 0.5f);
            if (strong > mask[i])
            {
                mask[i] = strong;
                dots[i] = before[i];
                Paint(dots, i, colour, part * much, erase);
            }
        }

        private static float Edge(float part, float soft)
        {
            return soft <= 0.01f ? (part <= 1f ? 1f : 0f) : Mathf.Clamp01((1f - part) / soft);
        }

        /// <summary>A round dab on the flat pattern; it does not run over onto another piece. Radius in metres.</summary>
        public void Dab(Vector2 at, float radius, Color32 colour, float much, float soft, bool erase)
        {
            ClothLayer l = Active;
            if (l == null || l.Sticker || !stroke)
            {
                return;
            }
            ClothChart chart = Charts[ChartAt(at.x)];
            float rx = radius / Size.x;
            float ry = radius / Size.y;
            int x0 = Mathf.Max(Mathf.CeilToInt(chart.from * Width), Mathf.FloorToInt(at.x - rx));
            int x1 = Mathf.Min(Mathf.FloorToInt(chart.to * Width), Mathf.CeilToInt(at.x + rx) + 1);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(at.y - ry));
            int y1 = Mathf.Min(Height, Mathf.CeilToInt(at.y + ry) + 1);
            for (int y = y0; y < y1; y++)
            {
                float dy = (y + 0.5f - at.y) / ry;
                for (int x = x0; x < x1; x++)
                {
                    float dx = (x + 0.5f - at.x) / rx;
                    Touch(l.dots, y * Width + x, colour, Edge(Mathf.Sqrt(dx * dx + dy * dy), soft), much, erase);
                }
            }
            Touch(x0, y0, x1, y1);
        }

        /// <summary>A round dab on the body: everything of the cloth that is that near is painted, also over a seam.</summary>
        public void DabOn(ClothSurface surface, Vector3 place, Vector3 normal, float radius, Color32 colour, float much, float soft, bool erase)
        {
            ClothLayer l = Active;
            if (l == null || l.Sticker || !stroke)
            {
                return;
            }
            float far = radius * radius;
            for (int t = 0; t < surface.tiles.Length; t++)
            {
                ClothSurface.Tile tile = surface.tiles[t];
                float reach = tile.radius + radius;
                if (!tile.used || (tile.middle - place).sqrMagnitude > reach * reach)
                {
                    continue;
                }
                int x0 = t % ClothSurface.TilesAcross * ClothSurface.TileDots;
                int y0 = t / ClothSurface.TilesAcross * ClothSurface.TileDots;
                bool any = false;
                for (int y = y0; y < y0 + ClothSurface.TileDots; y++)
                {
                    for (int i = y * Width + x0; i < y * Width + x0 + ClothSurface.TileDots; i++)
                    {
                        if (surface.covered[i] == 0)
                        {
                            continue;
                        }
                        float d = (surface.places[i] - place).sqrMagnitude;
                        // Not the other side of a sleeve, or the chest behind an arm.
                        if (d <= far && Vector3.Dot(surface.normals[i], normal) > 0.05f)
                        {
                            Touch(l.dots, i, colour, Edge(Mathf.Sqrt(d) / radius, soft), much, erase);
                            any = true;
                        }
                    }
                }
                if (any)
                {
                    Touch(x0, y0, x0 + ClothSurface.TileDots, y0 + ClothSurface.TileDots);
                }
            }
        }

        /// <summary>One piece of the pattern in one colour, or all of it with a chart below 0.</summary>
        public void Fill(int chart, Color32 colour)
        {
            if (Active == null || Active.Sticker)
            {
                return;
            }
            Remember(true);
            int x0 = chart < 0 ? 0 : Mathf.CeilToInt(Charts[chart].from * Width);
            int x1 = chart < 0 ? Width : Mathf.Min(Width, Mathf.CeilToInt(Charts[chart].to * Width));
            for (int y = 0; y < Height; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    Active.dots[y * Width + x] = colour;
                }
            }
            EndStroke();
            Touch(x0, 0, x1, Height);
        }

        /// <summary>The colour that is seen at a place; nothing there gives false.</summary>
        public bool ColourAt(Vector2 at, out Color32 colour)
        {
            int x = Mathf.Clamp((int)at.x, 0, Width - 1);
            int y = Mathf.Clamp((int)at.y, 0, Height - 1);
            colour = Result[y * Width + x];
            bool any = colour.a > 127;
            colour.a = 255;
            return any;
        }

        // ---------------------------------------------------------------- all layers together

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
                Compose();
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
            Compose();
            return ClothDraft.Raw(Result);
        }
    }
}
