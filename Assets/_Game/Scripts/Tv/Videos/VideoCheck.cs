using System;
using System.IO;
using System.Text;

namespace CityGame.Tv.Videos
{
    /// <summary>What is really in a file.</summary>
    public sealed class VideoFacts
    {
        /// <summary>Why it cannot be used, or null.</summary>
        public string problem;

        /// <summary>"mp4" or "webm".</summary>
        public string ending;
        public double seconds;
        public int width;
        public int height;
    }

    /// <summary>
    /// Looks inside a video file before anybody plays it: a name and a content type say nothing. Only MP4 with H.264 and WebM with VP8 pass, which every computer of a
    /// player can show, with one picture track that is not too large, and with everything inside the file itself: an MP4 can point to other addresses.
    /// </summary>
    public static partial class VideoCheck
    {
        public const int MostWide = 1920;
        public const int MostHigh = 1920;
        private const int MostBoxes = 20000;

        /// <summary>The first bytes say it can be a video of a kind that we take. Enough to stop a download of something else at once.</summary>
        public static bool Begins(byte[] data, int length)
        {
            return length >= 12 && (data[4] == 'f' && data[5] == 't' && data[6] == 'y' && data[7] == 'p' || IsMatroska(data, length));
        }

        private static bool IsMatroska(byte[] d, int length)
        {
            return length >= 4 && d[0] == 0x1A && d[1] == 0x45 && d[2] == 0xDF && d[3] == 0xA3;
        }

        public static VideoFacts Look(string file)
        {
            VideoFacts facts = new VideoFacts();
            try
            {
                using (FileStream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024))
                {
                    byte[] first = new byte[12];
                    int got = Fill(stream, first, first.Length);
                    stream.Position = 0;
                    if (!Begins(first, got))
                    {
                        facts.problem = "It is not a video file.";
                    }
                    else if (IsMatroska(first, got))
                    {
                        facts.ending = "webm";
                        new WebmReader(stream, facts).Read();
                    }
                    else
                    {
                        facts.ending = "mp4";
                        new Mp4Reader(stream, facts).Read();
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is OverflowException || e is ArgumentException || e is IndexOutOfRangeException || e is UnauthorizedAccessException)
            {
                facts.problem = "The file is damaged.";
            }
            if (facts.problem == null)
            {
                facts.problem = facts.width <= 0 || facts.height <= 0 ? "There is no picture in it." : facts.width > MostWide || facts.height > MostHigh ? "The picture is " + facts.width + " x " + facts.height + ". At most " + MostWide + " wide."
                    : !(facts.seconds >= 1d) || double.IsInfinity(facts.seconds) ? "The file does not say how long it is." : null;
            }
            return facts;
        }

        private static int Fill(Stream stream, byte[] into, int count)
        {
            int at = 0;
            while (at < count)
            {
                int n = stream.Read(into, at, count - at);
                if (n <= 0)
                {
                    break;
                }
                at += n;
            }
            return at;
        }

        /// <summary>MP4: boxes in boxes, each with its length and four letters.</summary>
        private sealed class Mp4Reader
        {
            private readonly Stream stream;
            private readonly VideoFacts facts;
            private readonly byte[] b = new byte[16];
            private int boxes;
            private bool movie;
            private bool data;
            private int pictures;
            private string handler;

            public Mp4Reader(Stream stream, VideoFacts facts)
            {
                this.stream = stream;
                this.facts = facts;
            }

            public void Read()
            {
                Inside(0, stream.Length, 0);
                if (facts.problem == null)
                {
                    facts.problem = !movie || !data ? "The file is not complete." : pictures != 1 ? "It has " + pictures + " pictures in it instead of one." : null;
                }
            }

            private void Need(int count)
            {
                if (Fill(stream, b, count) < count)
                {
                    throw new IOException();
                }
            }

            private uint U32(int at = 0)
            {
                return (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3]);
            }

            private ulong U64(int at = 0)
            {
                return (ulong)U32(at) << 32 | U32(at + 4);
            }

            private static string Letters(uint v)
            {
                return new string(new[] { (char)(v >> 24), (char)(v >> 16 & 255), (char)(v >> 8 & 255), (char)(v & 255) });
            }

            private void Inside(long from, long to, int depth)
            {
                long at = from;
                while (at < to && facts.problem == null)
                {
                    if (++boxes > MostBoxes || to - at < 8)
                    {
                        throw new IOException();
                    }
                    stream.Position = at;
                    Need(8);
                    long size = U32();
                    string name = Letters(U32(4));
                    int head = 8;
                    if (size == 1)
                    {
                        Need(8);
                        size = checked((long)U64());
                        head = 16;
                    }
                    else if (size == 0 && depth == 0)
                    {
                        size = to - at;
                    }
                    if (size < head || size > to - at)
                    {
                        throw new IOException();
                    }
                    Box(name, at + head, at + size, depth);
                    at += size;
                }
            }

            private void Box(string name, long from, long to, int depth)
            {
                switch (name)
                {
                    case "moov":
                        movie = true;
                        Inside(from, to, depth + 1);
                        break;
                    case "mdat":
                        data = true;
                        break;
                    case "trak":
                        handler = string.Empty;
                        Inside(from, to, depth + 1);
                        break;
                    case "mdia":
                    case "minf":
                    case "dinf":
                    case "stbl":
                        if (depth < 8)
                        {
                            Inside(from, to, depth + 1);
                        }
                        break;
                    case "moof":
                    case "cmov":
                    case "rmra":
                        facts.problem = "This kind of MP4 cannot be used. Save it again as a normal MP4 with H.264.";
                        break;
                    case "mvhd": Length(); break;
                    case "hdlr":
                        Need(12);
                        handler = Letters(U32(8));
                        break;
                    case "dref": References(from, to); break;
                    case "stsd": Kind(from, to); break;
                }
            }

            private void Length()
            {
                Need(4);
                bool wide = b[0] == 1;
                stream.Position += wide ? 16 : 8;
                Need(wide ? 12 : 8);
                double scale = U32();
                double length = wide ? U64(4) : U32(4);
                facts.seconds = scale > 0d ? length / scale : 0d;
            }

            /// <summary>Where the picture and sound are. Anything else than "in this file" is refused.</summary>
            private void References(long from, long to)
            {
                Need(8);
                long at = from + 8;
                uint count = U32(4);
                for (uint i = 0; i < count && facts.problem == null; i++)
                {
                    if (++boxes > MostBoxes || to - at < 12)
                    {
                        throw new IOException();
                    }
                    stream.Position = at;
                    Need(12);
                    long size = U32();
                    string name = Letters(U32(4));
                    if (name != "url " || (b[11] & 1) == 0 || size != 12)
                    {
                        facts.problem = "It points to another file. Everything has to be in one file.";
                    }
                    at += Math.Max(12, size);
                }
            }

            /// <summary>How picture and sound are packed.</summary>
            private void Kind(long from, long to)
            {
                Need(8);
                uint count = U32(4);
                if (handler != "vide" && handler != "soun")
                {
                    return;
                }
                if (count != 1)
                {
                    facts.problem = "This kind of MP4 cannot be used. Save it again as a normal MP4 with H.264.";
                    return;
                }
                Need(8);
                string kind = Letters(U32(4));
                if (handler == "soun")
                {
                    facts.problem = kind == "mp4a" || kind == ".mp3" ? null : "The sound is of the kind " + Plain(kind) + ". Use AAC.";
                    return;
                }
                pictures++;
                if (kind != "avc1" && kind != "avc3")
                {
                    facts.problem = "The picture is of the kind " + Plain(kind) + ". Use H.264.";
                    return;
                }
                stream.Position += 24;
                Need(4);
                facts.width = b[0] << 8 | b[1];
                facts.height = b[2] << 8 | b[3];
            }

            private static string Plain(string kind)
            {
                StringBuilder text = new StringBuilder();
                foreach (char c in kind)
                {
                    text.Append(c >= '0' && c <= '9' || c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' ? c : '?');
                }
                return text.ToString();
            }
        }
    }
}
