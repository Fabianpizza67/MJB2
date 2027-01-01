namespace CityGame.Pictures
{
    /// <summary>Reads how large a PNG or JPG is from its first bytes, before anything else is done with it: a small file can be an enormous picture.</summary>
    public static class PictureSize
    {
        public static bool Of(byte[] b, out int width, out int height)
        {
            width = height = 0;
            if (b.Length > 24 && b[0] == 137 && b[1] == 80 && b[2] == 78 && b[3] == 71)
            {
                width = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19];
                height = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23];
                return width > 0 && height > 0;
            }
            if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8)
            {
                return false;
            }
            int at = 2;
            while (at + 9 < b.Length)
            {
                if (b[at] != 0xFF)
                {
                    return false;
                }
                int mark = b[at + 1];
                if (mark == 0xFF)
                {
                    at++;
                    continue;
                }
                // The start of a frame has the size; 0xC4, 0xC8 and 0xCC are something else.
                if (mark >= 0xC0 && mark <= 0xCF && mark != 0xC4 && mark != 0xC8 && mark != 0xCC)
                {
                    height = b[at + 5] << 8 | b[at + 6];
                    width = b[at + 7] << 8 | b[at + 8];
                    return width > 0 && height > 0;
                }
                at += mark >= 0xD0 && mark <= 0xD9 || mark == 1 ? 2 : 2 + (b[at + 2] << 8 | b[at + 3]);
            }
            return false;
        }
    }
}
