using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace CityGame.Pictures
{
    /// <summary>
    /// A picture as the server keeps it and as players get it: a few bytes that say what it is, then the packed blocks of the picture and of all its smaller sizes.
    /// Only made by the server from dots that it read itself.
    /// </summary>
    public sealed class PictureFile
    {
        private const byte Version = 1;
        private const int HeadBytes = 8;

        public int width;
        public int height;

        /// <summary>Nothing of it can be seen through: DXT1, half the size.</summary>
        public bool solid;
        public int levels;

        /// <summary>The blocks of every size, the largest first.</summary>
        public byte[] blocks;

        public static int LevelsOf(int width, int height)
        {
            int n = 1;
            for (int side = Math.Max(width, height); side > 1; side >>= 1)
            {
                n++;
            }
            return n;
        }

        /// <summary>Where a size starts in <see cref="blocks"/>; for the number of sizes: how long all of them are.</summary>
        public static int StartOf(int width, int height, bool solid, int level)
        {
            int at = 0;
            for (int i = 0; i < level; i++)
            {
                at += BlockCodec.BytesOf(Math.Max(1, width >> i), Math.Max(1, height >> i), solid);
            }
            return at;
        }

        /// <param name="clear">Always keep how solid every dot is, also when nothing can be seen through (designs on clothes all have the same kind of blocks).</param>
        public static PictureFile Make(RawPicture picture, bool clear = false)
        {
            if (picture.width % 4 != 0 || picture.height % 4 != 0)
            {
                throw new ArgumentException("The sides of a picture must be a multiple of 4.");
            }
            PictureFile f = new PictureFile { width = picture.width, height = picture.height, solid = !clear && !picture.SeeThrough, levels = LevelsOf(picture.width, picture.height) };
            RawPicture[] sizes = new RawPicture[f.levels];
            sizes[0] = new RawPicture(picture.width, picture.height, (byte[])picture.rgba.Clone());
            for (int i = 1; i < f.levels; i++)
            {
                sizes[i] = sizes[i - 1].Half();
            }
            f.blocks = new byte[StartOf(f.width, f.height, f.solid, f.levels)];
            for (int i = f.levels - 1; i >= 0; i--)
            {
                if (!f.solid && i < f.levels - 1)
                {
                    sizes[i].FillHidden(sizes[i + 1]);
                }
                BlockCodec.Pack(sizes[i], f.solid, f.blocks, StartOf(f.width, f.height, f.solid, i));
            }
            return f;
        }

        public byte[] Save()
        {
            using (MemoryStream file = new MemoryStream())
            {
                file.WriteByte(Version);
                file.WriteByte((byte)(solid ? 1 : 0));
                file.WriteByte((byte)width);
                file.WriteByte((byte)(width >> 8));
                file.WriteByte((byte)height);
                file.WriteByte((byte)(height >> 8));
                file.WriteByte((byte)levels);
                file.WriteByte(0);
                using (DeflateStream pack = new DeflateStream(file, CompressionLevel.Optimal, true))
                {
                    pack.Write(blocks, 0, blocks.Length);
                }
                return file.ToArray();
            }
        }

        /// <summary>Null when it is damaged (a file on the disk of a player).</summary>
        public static PictureFile Load(byte[] file, int mostSide)
        {
            if (file == null || file.Length < HeadBytes + 2 || file[0] != Version || file[1] > 1)
            {
                return null;
            }
            PictureFile f = new PictureFile { solid = file[1] == 1, width = file[2] | file[3] << 8, height = file[4] | file[5] << 8, levels = file[6] };
            if (f.width < 4 || f.height < 4 || f.width > mostSide || f.height > mostSide || f.width % 4 != 0 || f.height % 4 != 0 || f.levels != LevelsOf(f.width, f.height))
            {
                return null;
            }
            f.blocks = new byte[StartOf(f.width, f.height, f.solid, f.levels)];
            try
            {
                using (MemoryStream rest = new MemoryStream(file, HeadBytes, file.Length - HeadBytes))
                using (DeflateStream unpack = new DeflateStream(rest, CompressionMode.Decompress))
                {
                    int got = 0;
                    while (got < f.blocks.Length)
                    {
                        int n = unpack.Read(f.blocks, got, f.blocks.Length - got);
                        if (n <= 0)
                        {
                            return null;
                        }
                        got += n;
                    }
                }
            }
            catch (InvalidDataException)
            {
                return null;
            }
            catch (IOException)
            {
                return null;
            }
            return f;
        }

        /// <summary>The same picture has the same text, whatever file it came from.</summary>
        public string Hash()
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] sum = sha.ComputeHash(blocks);
                char[] text = new char[32];
                const string digits = "0123456789abcdef";
                for (int i = 0; i < 16; i++)
                {
                    text[i * 2] = digits[sum[i] >> 4];
                    text[i * 2 + 1] = digits[sum[i] & 15];
                }
                return new string(text);
            }
        }

        /// <summary>The first 32 bits of a hash, to ask whether a kept copy is still the right one.</summary>
        public static uint Short(string hash)
        {
            return hash != null && hash.Length >= 8 ? Convert.ToUInt32(hash.Substring(0, 8), 16) : 0;
        }

        /// <summary>As dots, the largest size of which no side is longer than <paramref name="side"/>.</summary>
        public RawPicture Dots(int side)
        {
            int level = 0;
            while (level < levels - 1 && Math.Max(width >> level, height >> level) > side)
            {
                level++;
            }
            return BlockCodec.Unpack(blocks, StartOf(width, height, solid, level), Math.Max(1, width >> level), Math.Max(1, height >> level), solid);
        }
    }
}
