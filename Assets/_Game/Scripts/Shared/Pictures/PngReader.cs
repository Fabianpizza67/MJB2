using System;
using System.IO;
using System.IO.Compression;

namespace CityGame.Pictures
{
    /// <summary>
    /// Reads a PNG with nothing but this code, for the server: it gets files from strangers. Only the plain kind that the game itself makes (8 bits, colour with or
    /// without see-through, not interlaced). The size is checked before any memory is used, and every length against what is really there.
    /// </summary>
    public static class PngReader
    {
        private const uint Header = 0x49484452;
        private const uint Data = 0x49444154;
        private const uint End = 0x49454E44;
        private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

        /// <summary>Null when it is not a picture that can be used; then <paramref name="problem"/> says why.</summary>
        public static RawPicture Read(byte[] file, int mostWidth, int mostHeight, out string problem)
        {
            problem = "This is not a picture that the game can read.";
            if (file == null || file.Length < 45)
            {
                return null;
            }
            for (int i = 0; i < Signature.Length; i++)
            {
                if (file[i] != Signature[i])
                {
                    return null;
                }
            }
            int width = 0;
            int height = 0;
            int channels = 0;
            using (MemoryStream packed = new MemoryStream())
            {
                int at = Signature.Length;
                bool ended = false;
                while (!ended)
                {
                    if (at + 12 > file.Length)
                    {
                        return null;
                    }
                    uint length = Number(file, at);
                    uint kind = Number(file, at + 4);
                    if (length > (uint)(file.Length - at - 12))
                    {
                        return null;
                    }
                    int body = at + 8;
                    if (kind == Header)
                    {
                        if (width != 0 || length != 13)
                        {
                            return null;
                        }
                        uint w = Number(file, body);
                        uint h = Number(file, body + 4);
                        if (w == 0 || h == 0 || w > mostWidth || h > mostHeight)
                        {
                            problem = "The picture is too large.";
                            return null;
                        }
                        if (file[body + 8] != 8 || file[body + 9] != 2 && file[body + 9] != 6 || file[body + 10] != 0 || file[body + 11] != 0 || file[body + 12] != 0)
                        {
                            return null;
                        }
                        width = (int)w;
                        height = (int)h;
                        channels = file[body + 9] == 6 ? 4 : 3;
                    }
                    else if (width == 0)
                    {
                        return null;
                    }
                    else if (kind == Data)
                    {
                        packed.Write(file, body, (int)length);
                    }
                    ended = kind == End;
                    at = body + (int)length + 4;
                }
                byte[] rows = new byte[(width * channels + 1) * height];
                if (!Unpack(packed, rows) || !Unfilter(rows, width, height, channels))
                {
                    return null;
                }
                RawPicture picture = new RawPicture(width, height);
                for (int y = 0; y < height; y++)
                {
                    int from = y * (width * channels + 1) + 1;
                    int to = y * width * 4;
                    for (int x = 0; x < width; x++, from += channels, to += 4)
                    {
                        picture.rgba[to] = rows[from];
                        picture.rgba[to + 1] = rows[from + 1];
                        picture.rgba[to + 2] = rows[from + 2];
                        picture.rgba[to + 3] = channels == 4 ? rows[from + 3] : (byte)255;
                    }
                }
                problem = null;
                return picture;
            }
        }

        private static uint Number(byte[] b, int at)
        {
            return (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]);
        }

        /// <summary>Never more than fits: a small file that unpacks to something huge stops there.</summary>
        private static bool Unpack(MemoryStream packed, byte[] into)
        {
            if (packed.Length < 6)
            {
                return false;
            }
            packed.Position = 2;
            try
            {
                using (DeflateStream unpack = new DeflateStream(packed, CompressionMode.Decompress, true))
                {
                    int got = 0;
                    while (got < into.Length)
                    {
                        int n = unpack.Read(into, got, into.Length - got);
                        if (n <= 0)
                        {
                            return false;
                        }
                        got += n;
                    }
                }
                return true;
            }
            catch (InvalidDataException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        private static bool Unfilter(byte[] rows, int width, int height, int channels)
        {
            int wide = width * channels;
            for (int y = 0; y < height; y++)
            {
                int start = y * (wide + 1) + 1;
                int above = start - wide - 1;
                int filter = rows[start - 1];
                if (filter > 4)
                {
                    return false;
                }
                for (int i = 0; filter > 0 && i < wide; i++)
                {
                    int left = i >= channels ? rows[start + i - channels] : 0;
                    int up = y > 0 ? rows[above + i] : 0;
                    int corner = y > 0 && i >= channels ? rows[above + i - channels] : 0;
                    int add = filter == 1 ? left : filter == 2 ? up : filter == 3 ? (left + up) / 2 : Paeth(left, up, corner);
                    rows[start + i] = (byte)(rows[start + i] + add);
                }
            }
            return true;
        }

        private static int Paeth(int a, int b, int c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a);
            int pb = Math.Abs(p - b);
            int pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }
    }

    /// <summary>Makes a PNG, for the admin app.</summary>
    public static class PngWriter
    {
        private static readonly uint[] Table = MakeTable();

        public static byte[] Write(RawPicture picture)
        {
            using (MemoryStream file = new MemoryStream())
            {
                file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
                byte[] head = new byte[13];
                Put(head, 0, (uint)picture.width);
                Put(head, 4, (uint)picture.height);
                head[8] = 8;
                head[9] = 6;
                Chunk(file, "IHDR", head, head.Length);
                int wide = picture.width * 4;
                byte[] rows = new byte[(wide + 1) * picture.height];
                for (int y = 0; y < picture.height; y++)
                {
                    Buffer.BlockCopy(picture.rgba, y * wide, rows, y * (wide + 1) + 1, wide);
                }
                using (MemoryStream packed = new MemoryStream())
                {
                    packed.WriteByte(0x78);
                    packed.WriteByte(0x9C);
                    using (DeflateStream pack = new DeflateStream(packed, CompressionLevel.Optimal, true))
                    {
                        pack.Write(rows, 0, rows.Length);
                    }
                    uint a = 1;
                    uint b = 0;
                    for (int i = 0; i < rows.Length; i++)
                    {
                        a = (a + rows[i]) % 65521;
                        b = (b + a) % 65521;
                    }
                    byte[] sum = new byte[4];
                    Put(sum, 0, b << 16 | a);
                    packed.Write(sum, 0, 4);
                    Chunk(file, "IDAT", packed.GetBuffer(), (int)packed.Length);
                }
                Chunk(file, "IEND", new byte[0], 0);
                return file.ToArray();
            }
        }

        private static void Put(byte[] into, int at, uint value)
        {
            into[at] = (byte)(value >> 24);
            into[at + 1] = (byte)(value >> 16);
            into[at + 2] = (byte)(value >> 8);
            into[at + 3] = (byte)value;
        }

        private static void Chunk(Stream file, string kind, byte[] body, int length)
        {
            byte[] start = new byte[8];
            Put(start, 0, (uint)length);
            uint crc = 0xFFFFFFFF;
            for (int i = 0; i < 4; i++)
            {
                start[4 + i] = (byte)kind[i];
                crc = Table[(crc ^ start[4 + i]) & 255] ^ crc >> 8;
            }
            for (int i = 0; i < length; i++)
            {
                crc = Table[(crc ^ body[i]) & 255] ^ crc >> 8;
            }
            byte[] end = new byte[4];
            Put(end, 0, crc ^ 0xFFFFFFFF);
            file.Write(start, 0, 8);
            file.Write(body, 0, length);
            file.Write(end, 0, 4);
        }

        private static uint[] MakeTable()
        {
            uint[] table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xEDB88320 ^ c >> 1 : c >> 1;
                }
                table[n] = c;
            }
            return table;
        }
    }
}
