using System;

namespace CityGame.Pictures
{
    /// <summary>
    /// Turns dots into the blocks that a graphics card reads straight from memory (DXT1 without and DXT5 with see-through), and back. Every possible block is a
    /// valid picture, so what the server made with this can do no harm anywhere. Blocks are stored with the bottom row of the picture first, as Unity wants them.
    /// </summary>
    public static class BlockCodec
    {
        public static int BytesOf(int width, int height, bool solid)
        {
            return Math.Max(1, (width + 3) / 4) * Math.Max(1, (height + 3) / 4) * (solid ? 8 : 16);
        }

        // ---------------------------------------------------------------- to blocks

        public static void Pack(RawPicture p, bool solid, byte[] into, int at)
        {
            int[] r = new int[16];
            int[] g = new int[16];
            int[] b = new int[16];
            int[] a = new int[16];
            int down = Math.Max(1, (p.height + 3) / 4);
            int across = Math.Max(1, (p.width + 3) / 4);
            for (int by = 0; by < down; by++)
            {
                for (int bx = 0; bx < across; bx++)
                {
                    for (int i = 0; i < 16; i++)
                    {
                        int x = Math.Min(p.width - 1, bx * 4 + (i & 3));
                        int y = p.height - 1 - Math.Min(p.height - 1, by * 4 + (i >> 2));
                        int from = (y * p.width + x) * 4;
                        r[i] = p.rgba[from];
                        g[i] = p.rgba[from + 1];
                        b[i] = p.rgba[from + 2];
                        a[i] = p.rgba[from + 3];
                    }
                    if (!solid)
                    {
                        PackAlpha(a, into, at);
                        at += 8;
                    }
                    PackColour(r, g, b, a, solid, into, at);
                    at += 8;
                }
            }
        }

        private static void PackAlpha(int[] a, byte[] into, int at)
        {
            int high = 0;
            int low = 255;
            for (int i = 0; i < 16; i++)
            {
                high = Math.Max(high, a[i]);
                low = Math.Min(low, a[i]);
            }
            into[at] = (byte)high;
            into[at + 1] = (byte)low;
            ulong bits = 0;
            if (high > low)
            {
                for (int i = 0; i < 16; i++)
                {
                    // 7 steps down from the highest: step 0 is code 0, step 7 is code 1, the others are 2 to 7.
                    int step = ((high - a[i]) * 7 + (high - low) / 2) / (high - low);
                    bits |= (ulong)(step == 0 ? 0 : step == 7 ? 1 : step + 1) << (3 * i);
                }
            }
            for (int i = 0; i < 6; i++)
            {
                into[at + 2 + i] = (byte)(bits >> (8 * i));
            }
        }

        private static void PackColour(int[] r, int[] g, int[] b, int[] a, bool solid, byte[] into, int at)
        {
            // The way in which the colours differ most, from a few rounds over their spread.
            float mr = 0f;
            float mg = 0f;
            float mb = 0f;
            float sum = 0f;
            for (int i = 0; i < 16; i++)
            {
                float w = solid || a[i] > 0 ? 1f : 0.01f;
                mr += r[i] * w;
                mg += g[i] * w;
                mb += b[i] * w;
                sum += w;
            }
            mr /= sum;
            mg /= sum;
            mb /= sum;
            float rr = 0f, rg = 0f, rb = 0f, gg = 0f, gb = 0f, bb = 0f;
            for (int i = 0; i < 16; i++)
            {
                float w = solid || a[i] > 0 ? 1f : 0.01f;
                float x = r[i] - mr;
                float y = g[i] - mg;
                float z = b[i] - mb;
                rr += x * x * w;
                rg += x * y * w;
                rb += x * z * w;
                gg += y * y * w;
                gb += y * z * w;
                bb += z * z * w;
            }
            float vr = 1f;
            float vg = 1f;
            float vb = 1f;
            for (int round = 0; round < 4; round++)
            {
                float x = rr * vr + rg * vg + rb * vb;
                float y = rg * vr + gg * vg + gb * vb;
                float z = rb * vr + gb * vg + bb * vb;
                float longest = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
                if (longest < 0.0001f)
                {
                    break;
                }
                vr = x / longest;
                vg = y / longest;
                vb = z / longest;
            }
            int first = 0;
            int last = 0;
            float least = float.MaxValue;
            float most = float.MinValue;
            for (int i = 0; i < 16; i++)
            {
                if (!solid && a[i] == 0)
                {
                    continue;
                }
                float along = r[i] * vr + g[i] * vg + b[i] * vb;
                if (along < least)
                {
                    least = along;
                    first = i;
                }
                if (along > most)
                {
                    most = along;
                    last = i;
                }
            }
            int c0 = To565(r[last], g[last], b[last]);
            int c1 = To565(r[first], g[first], b[first]);
            uint picks = Picks(c0, c1, r, g, b, out int error);
            if (error > 0 && Better(picks, r, g, b, out int d0, out int d1))
            {
                uint other = Picks(d0, d1, r, g, b, out int less);
                if (less < error)
                {
                    c0 = d0;
                    c1 = d1;
                    picks = other;
                }
            }
            if (c0 < c1)
            {
                // The first colour has to be the larger number, or a card reads a DXT1 block in another way.
                int keep = c0;
                c0 = c1;
                c1 = keep;
                picks ^= 0x55555555;
            }
            else if (c0 == c1)
            {
                picks = 0;
            }
            into[at] = (byte)c0;
            into[at + 1] = (byte)(c0 >> 8);
            into[at + 2] = (byte)c1;
            into[at + 3] = (byte)(c1 >> 8);
            for (int i = 0; i < 4; i++)
            {
                into[at + 4 + i] = (byte)(picks >> (8 * i));
            }
        }

        private static int To565(int r, int g, int b)
        {
            return (r * 31 + 127) / 255 << 11 | (g * 63 + 127) / 255 << 5 | (b * 31 + 127) / 255;
        }

        private static void From565(int c, out int r, out int g, out int b)
        {
            r = (c >> 11 & 31) * 255 / 31;
            g = (c >> 5 & 63) * 255 / 63;
            b = (c & 31) * 255 / 31;
        }

        /// <summary>For every dot the nearest of the four colours: 0 and 1 are the two ends, 2 and 3 what is between.</summary>
        private static uint Picks(int c0, int c1, int[] r, int[] g, int[] b, out int error)
        {
            From565(c0, out int r0, out int g0, out int b0);
            From565(c1, out int r1, out int g1, out int b1);
            uint picks = 0;
            error = 0;
            for (int i = 0; i < 16; i++)
            {
                int best = int.MaxValue;
                uint pick = 0;
                for (uint k = 0; k < 4; k++)
                {
                    int w = k == 0 ? 3 : k == 1 ? 0 : k == 2 ? 2 : 1;
                    int x = (r0 * w + r1 * (3 - w)) / 3 - r[i];
                    int y = (g0 * w + g1 * (3 - w)) / 3 - g[i];
                    int z = (b0 * w + b1 * (3 - w)) / 3 - b[i];
                    int far = x * x * 3 + y * y * 6 + z * z;
                    if (far < best)
                    {
                        best = far;
                        pick = k;
                    }
                }
                picks |= pick << (2 * i);
                error += best;
            }
            return picks;
        }

        /// <summary>The two ends that fit best when every dot keeps what it picked (least squares).</summary>
        private static bool Better(uint picks, int[] r, int[] g, int[] b, out int c0, out int c1)
        {
            float aa = 0f, ab = 0f, bb = 0f;
            float r0 = 0f, g0 = 0f, b0 = 0f, r1 = 0f, g1 = 0f, b1 = 0f;
            for (int i = 0; i < 16; i++)
            {
                uint k = picks >> (2 * i) & 3;
                float w = k == 0 ? 1f : k == 1 ? 0f : k == 2 ? 2f / 3f : 1f / 3f;
                float v = 1f - w;
                aa += w * w;
                ab += w * v;
                bb += v * v;
                r0 += r[i] * w;
                g0 += g[i] * w;
                b0 += b[i] * w;
                r1 += r[i] * v;
                g1 += g[i] * v;
                b1 += b[i] * v;
            }
            float d = aa * bb - ab * ab;
            c0 = c1 = 0;
            if (Math.Abs(d) < 0.0001f)
            {
                return false;
            }
            c0 = To565(Whole((r0 * bb - r1 * ab) / d), Whole((g0 * bb - g1 * ab) / d), Whole((b0 * bb - b1 * ab) / d));
            c1 = To565(Whole((r1 * aa - r0 * ab) / d), Whole((g1 * aa - g0 * ab) / d), Whole((b1 * aa - b0 * ab) / d));
            return true;
        }

        private static int Whole(float v)
        {
            return Math.Max(0, Math.Min(255, (int)(v + 0.5f)));
        }

        // ---------------------------------------------------------------- back to dots

        public static RawPicture Unpack(byte[] from, int at, int width, int height, bool solid)
        {
            RawPicture p = new RawPicture(width, height);
            int down = Math.Max(1, (height + 3) / 4);
            int across = Math.Max(1, (width + 3) / 4);
            int[] r = new int[4];
            int[] g = new int[4];
            int[] b = new int[4];
            for (int by = 0; by < down; by++)
            {
                for (int bx = 0; bx < across; bx++)
                {
                    int alpha = at;
                    at += solid ? 0 : 8;
                    From565(from[at] | from[at + 1] << 8, out r[0], out g[0], out b[0]);
                    From565(from[at + 2] | from[at + 3] << 8, out r[1], out g[1], out b[1]);
                    for (int k = 2; k < 4; k++)
                    {
                        int w = k == 2 ? 2 : 1;
                        r[k] = (r[0] * w + r[1] * (3 - w)) / 3;
                        g[k] = (g[0] * w + g[1] * (3 - w)) / 3;
                        b[k] = (b[0] * w + b[1] * (3 - w)) / 3;
                    }
                    uint picks = (uint)(from[at + 4] | from[at + 5] << 8 | from[at + 6] << 16 | from[at + 7] << 24);
                    at += 8;
                    for (int i = 0; i < 16; i++)
                    {
                        int x = bx * 4 + (i & 3);
                        int y = by * 4 + (i >> 2);
                        if (x >= width || y >= height)
                        {
                            continue;
                        }
                        int to = ((height - 1 - y) * width + x) * 4;
                        uint k = picks >> (2 * i) & 3;
                        p.rgba[to] = (byte)r[k];
                        p.rgba[to + 1] = (byte)g[k];
                        p.rgba[to + 2] = (byte)b[k];
                        p.rgba[to + 3] = solid ? (byte)255 : Alpha(from, alpha, i);
                    }
                }
            }
            return p;
        }

        private static byte Alpha(byte[] from, int at, int i)
        {
            int high = from[at];
            int low = from[at + 1];
            ulong bits = 0;
            for (int k = 0; k < 6; k++)
            {
                bits |= (ulong)from[at + 2 + k] << (8 * k);
            }
            int code = (int)(bits >> (3 * i) & 7);
            if (code < 2)
            {
                return (byte)(code == 0 ? high : low);
            }
            if (high > low)
            {
                return (byte)((high * (8 - code) + low * (code - 1)) / 7);
            }
            return code == 6 ? (byte)0 : code == 7 ? (byte)255 : (byte)((high * (6 - code) + low * (code - 1)) / 5);
        }
    }
}
