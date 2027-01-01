using System;

namespace CityGame.Pictures
{
    /// <summary>A picture as plain dots: four bytes each (red, green, blue, how solid), the top row first.</summary>
    public sealed class RawPicture
    {
        public readonly int width;
        public readonly int height;
        public readonly byte[] rgba;

        public RawPicture(int width, int height, byte[] rgba = null)
        {
            this.width = width;
            this.height = height;
            this.rgba = rgba ?? new byte[width * height * 4];
            if (this.rgba.Length != width * height * 4)
            {
                throw new ArgumentException("The dots do not fit the size.");
            }
        }

        /// <summary>True when any dot can be seen through.</summary>
        public bool SeeThrough
        {
            get
            {
                for (int i = 3; i < rgba.Length; i += 4)
                {
                    if (rgba[i] < 250)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// Half as wide and high. Dots that cannot be seen do not count for the colour, so there is no dark edge around something that was cut out.
        /// </summary>
        public RawPicture Half()
        {
            RawPicture small = new RawPicture(Math.Max(1, width / 2), Math.Max(1, height / 2));
            for (int y = 0; y < small.height; y++)
            {
                for (int x = 0; x < small.width; x++)
                {
                    int r = 0;
                    int g = 0;
                    int b = 0;
                    int a = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int from = (Math.Min(height - 1, y * 2 + (k >> 1)) * width + Math.Min(width - 1, x * 2 + (k & 1))) * 4;
                        int solid = rgba[from + 3];
                        r += rgba[from] * solid;
                        g += rgba[from + 1] * solid;
                        b += rgba[from + 2] * solid;
                        a += solid;
                    }
                    int to = (y * small.width + x) * 4;
                    if (a > 0)
                    {
                        small.rgba[to] = (byte)(r / a);
                        small.rgba[to + 1] = (byte)(g / a);
                        small.rgba[to + 2] = (byte)(b / a);
                        small.rgba[to + 3] = (byte)((a + 2) / 4);
                    }
                }
            }
            return small;
        }

        /// <summary>Dots that cannot be seen get the colour of what is around them (from the next smaller size, which was filled before).</summary>
        public void FillHidden(RawPicture smaller)
        {
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int to = (y * width + x) * 4;
                    if (rgba[to + 3] == 0)
                    {
                        int from = (Math.Min(smaller.height - 1, y / 2) * smaller.width + Math.Min(smaller.width - 1, x / 2)) * 4;
                        rgba[to] = smaller.rgba[from];
                        rgba[to + 1] = smaller.rgba[from + 1];
                        rgba[to + 2] = smaller.rgba[from + 2];
                    }
                }
            }
        }
    }
}
