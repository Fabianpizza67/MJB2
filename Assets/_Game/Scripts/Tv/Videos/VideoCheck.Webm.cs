using System;
using System.IO;
using System.Text;

namespace CityGame.Tv.Videos
{
    public static partial class VideoCheck
    {
        /// <summary>WebM: elements in elements, each with a number and a length of its own.</summary>
        private sealed class WebmReader
        {
            private const uint Head = 0x1A45DFA3;
            private const uint DocType = 0x4282;
            private const uint Segment = 0x18538067;
            private const uint Info = 0x1549A966;
            private const uint Scale = 0x2AD7B1;
            private const uint Duration = 0x4489;
            private const uint Tracks = 0x1654AE6B;
            private const uint Track = 0xAE;
            private const uint TrackType = 0x83;
            private const uint Codec = 0x86;
            private const uint Picture = 0xE0;
            private const uint Wide = 0xB0;
            private const uint High = 0xBA;
            private const uint Encodings = 0x6D80;
            private const uint Cluster = 0x1F43B675;

            private readonly Stream stream;
            private readonly VideoFacts facts;
            private int elements;
            private bool webm;
            private bool data;
            private bool tracks;
            private double scale = 1000000d;
            private double duration;
            private int pictures;
            private ulong type;
            private string codec;

            public WebmReader(Stream stream, VideoFacts facts)
            {
                this.stream = stream;
                this.facts = facts;
            }

            public void Read()
            {
                Inside(stream.Length, 0);
                facts.seconds = duration * scale / 1e9d;
                if (facts.problem == null)
                {
                    facts.problem = !webm ? "It is a Matroska file and not WebM." : !data || !tracks ? "The file is not complete." : pictures != 1 ? "It has " + pictures + " pictures in it instead of one." : null;
                }
            }

            private int Next()
            {
                int v = stream.ReadByte();
                if (v < 0)
                {
                    throw new IOException();
                }
                return v;
            }

            private uint Number()
            {
                int first = Next();
                int more = first >= 0x80 ? 0 : first >= 0x40 ? 1 : first >= 0x20 ? 2 : first >= 0x10 ? 3 : throw new IOException();
                uint id = (uint)first;
                for (int i = 0; i < more; i++)
                {
                    id = id << 8 | (uint)Next();
                }
                return id;
            }

            /// <summary>A length, or -1 when the file does not say: until the end.</summary>
            private long Size()
            {
                int first = Next();
                int more = 0;
                while (more < 8 && (first & 0x80 >> more) == 0)
                {
                    more++;
                }
                if (more == 8)
                {
                    throw new IOException();
                }
                long v = first & 0x7F >> more;
                bool unknown = v == 0x7F >> more;
                for (int i = 0; i < more; i++)
                {
                    int next = Next();
                    unknown &= next == 0xFF;
                    v = v << 8 | (long)next;
                }
                return unknown ? -1 : v;
            }

            private void Inside(long to, int depth)
            {
                while (stream.Position < to && facts.problem == null)
                {
                    if (++elements > MostBoxes * 10)
                    {
                        throw new IOException();
                    }
                    uint id = Number();
                    long size = Size();
                    long from = stream.Position;
                    if (size < 0)
                    {
                        if (id != Segment && id != Cluster)
                        {
                            throw new IOException();
                        }
                        // A live recording: the end is not known. What is in it just follows.
                        size = id == Segment ? to - from : 0;
                    }
                    if (size > to - from)
                    {
                        throw new IOException();
                    }
                    Element(id, size, from, depth);
                    stream.Position = Math.Max(from, id == Cluster && size == 0 ? to : from + size);
                }
            }

            private void Element(uint id, long size, long from, int depth)
            {
                switch (id)
                {
                    case Head:
                    case Segment:
                    case Info:
                    case Tracks:
                    case Picture:
                        tracks |= id == Tracks;
                        if (depth < 6)
                        {
                            Inside(from + size, depth + 1);
                        }
                        break;
                    case DocType: webm = Text(size) == "webm"; break;
                    case Scale: scale = Whole(size); break;
                    case Duration: duration = Real(size); break;
                    case Cluster: data = true; break;
                    case Track:
                        type = 0;
                        codec = string.Empty;
                        Inside(from + size, depth + 1);
                        EndTrack();
                        break;
                    case TrackType: type = Whole(size); break;
                    case Codec: codec = Text(size); break;
                    case Wide: facts.width = (int)Math.Min(Whole(size), 100000); break;
                    case High: facts.height = (int)Math.Min(Whole(size), 100000); break;
                    case Encodings: facts.problem = "This kind of WebM cannot be used. Save it again as an MP4 with H.264."; break;
                }
            }

            private void EndTrack()
            {
                if (type == 1)
                {
                    pictures++;
                    facts.problem = facts.problem ?? (codec == "V_VP8" ? null : "The picture is not VP8. Save it as WebM with VP8, or as MP4 with H.264.");
                }
                else if (type == 2)
                {
                    facts.problem = facts.problem ?? (codec == "A_VORBIS" ? null : "The sound is not Vorbis. Save it as WebM with Vorbis, or as MP4 with AAC.");
                }
            }

            private string Text(long size)
            {
                if (size > 64)
                {
                    throw new IOException();
                }
                StringBuilder text = new StringBuilder();
                for (long i = 0; i < size; i++)
                {
                    int c = Next();
                    if (c != 0)
                    {
                        text.Append((char)c);
                    }
                }
                return text.ToString();
            }

            private ulong Whole(long size)
            {
                if (size > 8)
                {
                    throw new IOException();
                }
                ulong v = 0;
                for (long i = 0; i < size; i++)
                {
                    v = v << 8 | (uint)Next();
                }
                return v;
            }

            private double Real(long size)
            {
                if (size != 4 && size != 8)
                {
                    throw new IOException();
                }
                ulong v = Whole(size);
                return size == 8 ? BitConverter.Int64BitsToDouble((long)v) : BitConverter.ToSingle(BitConverter.GetBytes((uint)v), 0);
            }
        }
    }
}
