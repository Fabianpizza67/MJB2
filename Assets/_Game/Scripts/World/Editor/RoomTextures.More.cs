using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>The second set of textures: marble, herringbone, hexagon tiles, leather, linoleum, boards, ceiling tiles and damask wallpaper.</summary>
    public static partial class RoomTextures
    {
        private static Dot More(RoomSkin skin, float u, float v)
        {
            switch (skin)
            {
                case RoomSkin.Marble: return Marble(u, v);
                case RoomSkin.Herringbone: return Herringbone(u, v);
                case RoomSkin.HexTiles: return Hexagons(u, v);
                case RoomSkin.Leather:
                {
                    // Cells with soft creases between them.
                    float crease = Cells(u, v, 26, 201);
                    float c = Cloud(u, v, 5, 202);
                    float fold = Mathf.SmoothStep(0f, 1f, crease * 4f);
                    return new Dot(0.8f + 0.18f * fold + 0.14f * c, 0.2f + 0.7f * fold);
                }
                case RoomSkin.Linoleum:
                {
                    float c = Cloud(u, v, 4, 211);
                    float fleck = Noise(u, v, 110, 110, 212);
                    float drag = Noise(u, v, 8, 70, 213);
                    float tone = 0.93f + 0.1f * c + 0.05f * drag + (fleck > 0.86f ? 0.1f : fleck < 0.12f ? -0.12f : 0f);
                    return new Dot(tone, 0.6f + 0.3f * c);
                }
                case RoomSkin.Boards:
                {
                    // Upright tongue and groove boards, ten to a metre.
                    float x = u * 10f;
                    int board = Mathf.FloorToInt(x);
                    float at = x - board;
                    float edge = Mathf.Min(at, 1f - at);
                    float grain = Grain(v, u, 221 + board % 3);
                    float tone = 0.93f + 0.08f * Hash(board, 0, 222) + 0.1f * (grain - 0.5f);
                    return new Dot(edge < 0.07f ? tone * 0.62f : edge < 0.14f ? tone * 1.06f : tone, edge < 0.07f ? 0.05f : edge < 0.14f ? 0.6f : 0.85f);
                }
                case RoomSkin.CeilingTiles:
                {
                    // Four tiles in a metal grid, full of small holes.
                    float x = u * 2f;
                    float y = v * 2f;
                    float ex = Mathf.Min(Mathf.Repeat(x, 1f), 1f - Mathf.Repeat(x, 1f));
                    float ey = Mathf.Min(Mathf.Repeat(y, 1f), 1f - Mathf.Repeat(y, 1f));
                    float edge = Mathf.Min(ex, ey);
                    if (edge < 0.022f)
                    {
                        return new Dot(1.06f, 0.9f);
                    }
                    float hole = Noise(u, v, 100, 100, 231) > 0.8f ? 0.16f : 0f;
                    return new Dot((edge < 0.036f ? 0.7f : 0.98f) - hole + 0.04f * Cloud(u, v, 6, 232), edge < 0.036f ? 0.2f : 0.6f - hole);
                }
                default: return Damask(u, v);
            }
        }

        /// <summary>Distance to the border between the two nearest of the scattered points: 0 on the border.</summary>
        private static float Cells(float u, float v, int count, int seed)
        {
            float x = u * count;
            float y = v * count;
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float first = 9f;
            float second = 9f;
            for (int i = -1; i <= 1; i++)
            {
                for (int j = -1; j <= 1; j++)
                {
                    int cx = ((xi + i) % count + count) % count;
                    int cy = ((yi + j) % count + count) % count;
                    float dx = xi + i + 0.15f + 0.7f * Hash(cx, cy, seed) - x;
                    float dy = yi + j + 0.15f + 0.7f * Hash(cx, cy, seed + 7) - y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < first)
                    {
                        second = first;
                        first = d;
                    }
                    else if (d < second)
                    {
                        second = d;
                    }
                }
            }
            return second - first;
        }

        /// <summary>Large slabs in two tints with veins that run on over a slab, each slab its own way.</summary>
        private static Dot Marble(float u, float v)
        {
            float x = u * 2f;
            float y = v * 2f;
            int i = Mathf.FloorToInt(x);
            int j = Mathf.FloorToInt(y);
            float edge = Mathf.Min(Mathf.Min(x - i, i + 1 - x), Mathf.Min(y - j, j + 1 - y));
            if (edge < 0.008f)
            {
                return new Dot(0.7f, 0.15f);
            }
            bool turned = (i + j) % 2 == 0;
            float a = turned ? u : v;
            float b = turned ? v : u;
            float warp = Cloud(a, b, 3, 241 + i + 2 * j);
            float vein = Mathf.Abs(Noise(Mathf.Repeat(a + warp * 0.35f, 1f), b, 5, 9, 243) - 0.5f);
            float thin = Mathf.Abs(Noise(a, Mathf.Repeat(b + warp * 0.25f, 1f), 11, 7, 244) - 0.5f);
            float tone = (turned ? 1.04f : 0.86f) + 0.1f * (warp - 0.5f) - 0.26f * Mathf.Clamp01(1f - vein / 0.035f) - 0.12f * Mathf.Clamp01(1f - thin / 0.02f);
            Dot d = new Dot(tone, 0.92f);
            d.b *= 0.98f;
            return d;
        }

        private static Dot Herringbone(float u, float v)
        {
            // Blocks of one by four that meet at right angles, turned by an eighth: the pattern repeats after eight blocks.
            const int cells = 8;
            float x = (u + v) * cells;
            float y = (v - u) * cells + 64f;
            int i = Mathf.FloorToInt(x);
            int j = Mathf.FloorToInt(y);
            int k = ((i - j) % 8 + 8) % 8;
            bool flat = k < 4;
            float along = flat ? k + (x - i) : 7 - k + (y - j);
            float across = flat ? y - j : x - i;
            int bi = flat ? i - k : i;
            int bj = flat ? j : j - (7 - k);
            // The same block must have the same number on the other side of the edge of the picture.
            int id = (((bi - bj) % 16 + 16) % 16) * 64 + ((bi + bj) % 16 + 16) % 16;
            bool gap = across < 0.04f || along < 0.04f;
            float grain = Noise(Mathf.Repeat(u, 1f), v, 32, 32, 251) * 0.4f + Hash(Mathf.FloorToInt(across * 9f), id, 252) * 0.6f;
            float tone = 0.82f + 0.3f * Hash(id, flat ? 1 : 2, 253) + 0.12f * (grain - 0.5f);
            return new Dot(gap ? tone * 0.5f : tone, gap ? 0.1f : 0.85f);
        }

        private static Dot Hexagons(float u, float v)
        {
            // Rows of seven; the height of a hexagon is chosen so that eight rows fit.
            const int across = 7;
            const int rows = 8;
            float best = 9f;
            float second = 9f;
            int id = 0;
            float x = u * across;
            float y = v * rows;
            int yi = Mathf.FloorToInt(y);
            for (int j = yi - 1; j <= yi + 1; j++)
            {
                float shift = ((j % 2) + 2) % 2 * 0.5f;
                int xi = Mathf.FloorToInt(x - shift);
                for (int i = xi - 1; i <= xi + 1; i++)
                {
                    float dx = i + 0.5f + shift - x;
                    float dy = (j + 0.5f - y) * 0.875f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < best)
                    {
                        second = best;
                        best = d;
                        id = ((i % across) + across) % across * 31 + ((j % rows) + rows) % rows;
                    }
                    else if (d < second)
                    {
                        second = d;
                    }
                }
            }
            float edge = second - best;
            bool dark = Hash(id, 3, 261) > 0.86f;
            return edge < 0.09f ? new Dot(0.72f, 0.1f) : new Dot((dark ? 0.5f : 0.98f) + 0.08f * Hash(id, 4, 262), edge < 0.16f ? 0.6f : 0.95f);
        }

        private static Dot Damask(float u, float v)
        {
            // Two columns of pointed ovals, every second one half a step lower, with a leaf in the middle.
            float x = u * 2f;
            int column = Mathf.FloorToInt(x);
            float y = v * 2f + (column % 2) * 0.5f;
            float cx = Mathf.Abs(x - column - 0.5f) * 2f;
            float cy = Mathf.Abs(Mathf.Repeat(y, 1f) - 0.5f) * 2f;
            float oval = cx - 0.86f * Mathf.Cos(cy * Mathf.PI * 0.5f);
            float inner = cx - 0.5f * Mathf.Cos(Mathf.Min(1f, cy * 1.35f) * Mathf.PI * 0.5f) * (0.8f + 0.2f * Mathf.Cos(cy * 22f));
            bool raised = Mathf.Abs(oval) < 0.06f || inner < 0f && inner > -0.12f || cx < 0.07f && cy < 0.62f || inner < -0.2f && Mathf.Cos(cy * 30f + cx * 12f) > 0.5f;
            return raised ? new Dot(0.86f, 0.75f) : new Dot(1.02f + 0.03f * Noise(u, v, 120, 120, 271), 0.4f);
        }
    }
}
