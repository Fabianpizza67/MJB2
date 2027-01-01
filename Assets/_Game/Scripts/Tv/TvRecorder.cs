using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;

namespace CityGame.Tv
{
    /// <summary>
    /// Writes a show in a file: the same parts that go to the screens, each with its time. Movements, actions and voices, no pictures. The writing itself happens beside the
    /// game, in order. The file: "CGTV1", then packed: kind (1 byte), milliseconds (4), length (2) and the part.
    /// </summary>
    public sealed class TvRecorder
    {
        public static readonly byte[] Mark = Encoding.ASCII.GetBytes("CGTV1");
        private const int Chunk = 32 * 1024;

        public sealed class Result
        {
            public long bytes;
            public string hash;
            public string problem;
        }

        public readonly long id;
        public readonly string file;
        private readonly Func<double> clock;
        private readonly double began;
        private readonly TvWriter waiting = new TvWriter();
        private FileStream stream;
        private DeflateStream packed;
        private Task chain;
        private long written;
        private string problem;
        private double ended = -1d;

        /// <summary>What the writer of the show is called when it is kept.</summary>
        public string name = string.Empty;

        public TvRecorder(long id, string file, Func<double> clock)
        {
            this.id = id;
            this.file = file;
            this.clock = clock;
            began = clock();
            chain = Task.Run(() => Guard(() =>
            {
                stream = new FileStream(TvMedia.PartOf(file), FileMode.Create, FileAccess.Write);
                stream.Write(Mark, 0, Mark.Length);
                packed = new DeflateStream(stream, CompressionLevel.Fastest, true);
            }));
        }

        public double Seconds => (ended >= 0d ? ended : clock()) - began;

        /// <summary>Bytes on the disk until now, and what still waits.</summary>
        public long Bytes => System.Threading.Interlocked.Read(ref written) + waiting.length;
        public bool Failed => problem != null;

        private void Guard(Action work)
        {
            if (problem != null)
            {
                return;
            }
            try
            {
                work();
            }
            catch (Exception e)
            {
                problem = e.GetType().Name;
            }
        }

        public void Add(TvPart part, byte[] data)
        {
            if (data.Length > ushort.MaxValue || ended >= 0d)
            {
                return;
            }
            waiting.U8((int)part);
            waiting.U32((uint)(Seconds * 1000d));
            waiting.U16(data.Length);
            waiting.Bytes(data, data.Length);
            if (waiting.length > Chunk)
            {
                Push();
            }
        }

        private void Push()
        {
            byte[] chunk = waiting.Copy();
            waiting.Begin();
            chain = chain.ContinueWith(_ => Guard(() =>
            {
                packed.Write(chunk, 0, chunk.Length);
                System.Threading.Interlocked.Exchange(ref written, stream.Length);
            }), TaskScheduler.Default);
        }

        /// <summary>The last part is written and the file gets its own name. The answer comes when that is done.</summary>
        public Task<Result> Finish()
        {
            ended = clock();
            Push();
            return chain.ContinueWith(_ =>
            {
                Result r = new Result();
                Guard(() =>
                {
                    packed.Dispose();
                    stream.Dispose();
                    string part = TvMedia.PartOf(file);
                    r.hash = TvMedia.HashOf(part);
                    r.bytes = new FileInfo(part).Length;
                    File.Move(part, file);
                });
                if (problem != null)
                {
                    stream?.Dispose();
                    TvMedia.Remove(TvMedia.PartOf(file));
                }
                r.problem = problem;
                return r;
            }, TaskScheduler.Default);
        }
    }

    /// <summary>A recording that is read into memory to be sent again.</summary>
    public sealed class TvReplay
    {
        private byte[] data;
        private int at;

        /// <summary>Milliseconds of the last part.</summary>
        public uint Length { get; private set; }
        public bool Placed { get; private set; }

        /// <summary>Reads a file, on another thread. Null when it is not one of ours or larger than it may be.</summary>
        public static TvReplay Load(string file, int mostBytes)
        {
            try
            {
                using (FileStream stream = File.OpenRead(file))
                {
                    byte[] mark = new byte[TvRecorder.Mark.Length];
                    if (stream.Read(mark, 0, mark.Length) != mark.Length || Encoding.ASCII.GetString(mark) != Encoding.ASCII.GetString(TvRecorder.Mark))
                    {
                        return null;
                    }
                    using (DeflateStream packed = new DeflateStream(stream, CompressionMode.Decompress))
                    using (MemoryStream all = new MemoryStream())
                    {
                        byte[] buffer = new byte[64 * 1024];
                        int n;
                        while ((n = packed.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            all.Write(buffer, 0, n);
                            if (all.Length > mostBytes)
                            {
                                return null;
                            }
                        }
                        TvReplay r = new TvReplay { data = all.ToArray() };
                        r.Measure();
                        return r;
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
            {
                return null;
            }
        }

        private void Measure()
        {
            int p = 0;
            while (Read(p, out _, out uint time, out int from, out int count))
            {
                Length = time;
                p = from + count;
            }
        }

        private bool Read(int p, out TvPart part, out uint time, out int from, out int count)
        {
            TvReader r = new TvReader(data, p, data.Length - p);
            part = (TvPart)r.U8();
            time = r.U32();
            count = r.U16();
            from = r.at;
            return !r.broken && count <= r.Left;
        }

        private byte[] Part(int from, int count)
        {
            byte[] part = new byte[count];
            Buffer.BlockCopy(data, from, part, 0, count);
            return part;
        }

        /// <summary>Jumps to a moment: the hub learns what is there then, and the screens get it all at once.</summary>
        public void Jump(TvHub hub, uint ms)
        {
            hub.on = false;
            at = 0;
            while (Read(at, out TvPart part, out uint time, out int from, out int count) && time <= ms)
            {
                if (part != TvPart.Step && part != TvPart.Voice)
                {
                    hub.Part(part, Part(from, count));
                }
                at = from + count;
            }
            hub.on = true;
            hub.TellAll();
            Placed = true;
        }

        /// <summary>Sends everything up to this moment. False when the end is reached.</summary>
        public bool Play(TvHub hub, uint ms)
        {
            while (Read(at, out TvPart part, out uint time, out int from, out int count))
            {
                if (time > ms)
                {
                    return true;
                }
                hub.Part(part, Part(from, count));
                at = from + count;
            }
            return false;
        }
    }
}
