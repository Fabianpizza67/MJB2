using System;
using System.IO;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading;

namespace CityGame.Radio
{
    /// <summary>
    /// Plays one link: a thread connects, decodes the mp3 and keeps a few seconds of sound ready; <see cref="Mix"/> gives it to the sound card.
    /// Live streams never end and need no more memory than at the start. When the connection drops it tries once more by itself.
    /// Knows nothing of Unity, so it can be tested without a running game.
    /// </summary>
    public sealed class RadioStream
    {
        private const float KeepSeconds = 6f;
        private const float StartSeconds = 1f;
        private const int PatienceMs = 12000;
        private const int RetryWaitMs = 1000;
        private const int SteadyMs = 30000;
        private const int MaxLists = 3;
        private const int MaxBadBytes = 256 * 1024;
        private const int MaxListBytes = 64 * 1024;

        private enum Outcome
        {
            Ended,
            Dropped,
            Stopped,
            Failed
        }

        /// <summary>Everything large, kept for the next station so that changing stations makes no garbage.</summary>
        private sealed class Buffers
        {
            public int rate;
            public SampleRing ring;
            public float[] resampled;
            public readonly Mp3Decoder decoder = new Mp3Decoder();
            public readonly Resampler resampler = new Resampler();
            public readonly byte[] bytes = new byte[RadioLink.SniffBytes];
        }

        private static Buffers spare;
        private static int threads;

        private readonly Uri link;
        private readonly int rate;
        private readonly int patience;
        private readonly int retryWait;
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly object gate = new object();
        private Buffers buffers;
        private WebConnection connection;
        private volatile bool stopped;
        private volatile bool finished;
        private volatile bool flowing;
        private volatile string error;
        private volatile Uri ogg;
        private int waitingSince;
        private int mixing;
        private float lastVolume;
        private long position;
        private bool isFile;

        /// <param name="patienceMs">How long a server may say nothing.</param>
        /// <param name="retryWaitMs">The pause before the one new try.</param>
        public RadioStream(Uri link, int outputRate, int patienceMs = PatienceMs, int retryWaitMs = RetryWaitMs)
        {
            patience = patienceMs;
            retryWait = retryWaitMs;
            this.link = link;
            rate = outputRate;
        }

        /// <summary>Threads of all streams that still run (for tests).</summary>
        public static int RunningThreads => Volatile.Read(ref threads);

        /// <summary>Sound is coming out now; false while connecting or waiting for more.</summary>
        public bool Flowing => flowing;

        /// <summary>Stereo samples that are decoded and wait to be heard.</summary>
        public int Buffered => buffers != null ? buffers.ring.Ready : 0;

        /// <summary>A message when it will not play (any more), otherwise null.</summary>
        public string Error => error;

        /// <summary>The link is an ogg file: this class does not play it, Unity can.</summary>
        public Uri Ogg => ogg;

        /// <summary>A file was played to its end.</summary>
        public bool Ended => finished && error == null && ogg == null && (buffers == null || buffers.ring.Ready == 0);

        public void Start()
        {
            buffers = Interlocked.Exchange(ref spare, null);
            if (buffers == null || buffers.rate != rate)
            {
                buffers = new Buffers { rate = rate, ring = new SampleRing((int)(rate * KeepSeconds)), resampled = new float[2 * Resampler.MaxOutput(1152, 8000, rate)] };
            }
            buffers.ring.Clear();
            buffers.decoder.Reset();
            buffers.resampler.Reset();
            Interlocked.Increment(ref threads);
            new Thread(Work) { IsBackground = true, Name = "Radio" }.Start();
        }

        /// <summary>Ends the connection and the thread. Returns at once; the thread is gone a moment later.</summary>
        public void Stop()
        {
            stopped = true;
            flowing = false;
            stop.Set();
            lock (gate)
            {
                connection?.Close();
            }
        }

        /// <summary>Call this now and then: it gives up on a server that says nothing any more.</summary>
        public void Tick()
        {
            int since = Volatile.Read(ref waitingSince);
            if (since != 0 && unchecked(Environment.TickCount - since) > patience)
            {
                lock (gate)
                {
                    connection?.Close();
                }
            }
        }

        /// <summary>Adds the sound to a buffer of the sound card. Called on the sound card's own thread; never waits and makes no garbage.</summary>
        public void Mix(float[] target, int channels, float volume)
        {
            Interlocked.Increment(ref mixing);
            if (!stopped && buffers != null)
            {
                SampleRing ring = buffers.ring;
                bool last = finished;
                if (!flowing && (ring.Ready >= rate * StartSeconds || last && ring.Ready > 0))
                {
                    lastVolume = 0f;
                    flowing = true;
                }
                if (flowing)
                {
                    int wanted = target.Length / channels;
                    if (ring.Mix(target, channels, lastVolume, volume) < wanted)
                    {
                        flowing = false;
                    }
                    lastVolume = volume;
                }
            }
            Interlocked.Decrement(ref mixing);
        }

        // ---------------------------------------------------------------- the thread

        private void Work()
        {
            try
            {
                Play();
            }
            catch (Exception e)
            {
                // Nothing may ever escape from a thread: it would end the game.
                if (!stopped)
                {
                    error = RadioTexts.NotSupported;
                    UnityEngine.Debug.LogWarning("The radio stopped: " + e.GetType().Name + " " + e.Message);
                }
            }
            finally
            {
                CloseConnection();
                GiveBack();
                Interlocked.Decrement(ref threads);
            }
        }

        /// <summary>The buffers go to the next stream, once the sound card has let go of them.</summary>
        private void GiveBack()
        {
            if (!stopped)
            {
                // It ended or failed by itself: keep them until somebody calls Stop, there can be sound left to play.
                stop.WaitOne();
            }
            while (Volatile.Read(ref mixing) != 0)
            {
                Thread.Sleep(1);
            }
            Interlocked.Exchange(ref spare, buffers);
        }

        private void Play()
        {
            Uri target = link;
            bool retried = false;
            bool heard = false;
            while (!stopped)
            {
                int started = Environment.TickCount;
                long before = buffers.decoder.Frames;
                Outcome outcome = Session(ref target, heard && isFile);
                heard |= buffers.decoder.Frames > before;
                if (outcome == Outcome.Ended)
                {
                    finished = true;
                    return;
                }
                if (outcome != Outcome.Dropped)
                {
                    return;
                }
                retried &= unchecked(Environment.TickCount - started) < SteadyMs;
                if (retried)
                {
                    Drain();
                    error = heard ? RadioTexts.Lost : RadioTexts.NotReachable;
                    return;
                }
                retried = true;
                stop.WaitOne(retryWait);
            }
        }

        private void Drain()
        {
            while (!stopped && flowing && buffers.ring.Ready > 0)
            {
                stop.WaitOne(20);
            }
        }

        /// <summary>One connection, from asking to the end.</summary>
        private Outcome Session(ref Uri target, bool resume)
        {
            try
            {
                for (int lists = 0; lists <= MaxLists; lists++)
                {
                    WebConnection web = NewConnection();
                    if (web == null)
                    {
                        return Outcome.Stopped;
                    }
                    Wait(true);
                    web.Open(target, resume ? position : 0L);
                    Wait(false);
                    if (resume)
                    {
                        return web.Status == 206 ? Decode(web, 0, new IcyFilter(0)) : Outcome.Dropped;
                    }
                    IcyFilter titles = new IcyFilter(int.TryParse(web.Header("icy-metaint"), out int every) ? every : 0);
                    int count = Sniff(web, ref titles, out LinkKind kind);
                    switch (kind)
                    {
                        case LinkKind.Mp3:
                            isFile = web.Length >= 0;
                            position = count;
                            buffers.decoder.Reset();
                            return Decode(web, count, titles);
                        case LinkKind.Ogg:
                            ogg = target;
                            return Outcome.Failed;
                        case LinkKind.Playlist:
                            Uri first = RadioLink.FirstAddress(ReadList(web, count), web.Address);
                            if (first == null)
                            {
                                return Failed(RadioTexts.NotSupported);
                            }
                            target = first;
                            CloseConnection();
                            break;
                        case LinkKind.Aac:
                            return Failed(RadioTexts.NoAac);
                        case LinkKind.Hls:
                            return Failed(RadioTexts.NoHls);
                        default:
                            return Failed(RadioTexts.NotSupported);
                    }
                }
                return Failed(RadioTexts.NotSupported);
            }
            catch (WebAnswerException e)
            {
                // "Not found" stays not found; a busy server may answer the second time.
                return e.Status >= 500 || e.Status == 0 ? StoppedOr(Outcome.Dropped) : stopped ? Outcome.Stopped : Failed(RadioTexts.NotReachable);
            }
            catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException || e is AuthenticationException || e is InvalidOperationException || e is AggregateException || e is NullReferenceException)
            {
                // The last three come out of .NET's TLS code when the socket is closed under it.
                return StoppedOr(Outcome.Dropped);
            }
            finally
            {
                Wait(false);
                CloseConnection();
            }
        }

        private Outcome StoppedOr(Outcome outcome)
        {
            return stopped ? Outcome.Stopped : outcome;
        }

        private Outcome Failed(string message)
        {
            error = message;
            return Outcome.Failed;
        }

        /// <summary>Reads until it is clear what this is. Returns the bytes in the buffer.</summary>
        private int Sniff(WebConnection web, ref IcyFilter titles, out LinkKind kind)
        {
            byte[] bytes = buffers.bytes;
            int count = 0;
            while (true)
            {
                int read = Read(web, bytes, count, bytes.Length - count);
                // The titles are counted from the first byte on, so every piece goes through the filter once.
                int kept = count == 0 ? titles.Clean(bytes, read) : CleanTail(ref titles, bytes, count, read);
                count += kept;
                kind = RadioLink.Judge(web.ContentType, bytes, count, read == 0);
                if (kind != LinkKind.NeedsMore)
                {
                    return count;
                }
            }
        }

        private static int CleanTail(ref IcyFilter titles, byte[] bytes, int at, int count)
        {
            byte[] tail = new byte[count];
            Buffer.BlockCopy(bytes, at, tail, 0, count);
            int kept = titles.Clean(tail, count);
            Buffer.BlockCopy(tail, 0, bytes, at, kept);
            return kept;
        }

        private string ReadList(WebConnection web, int count)
        {
            MemoryStream all = new MemoryStream();
            all.Write(buffers.bytes, 0, count);
            for (int read = 1; read > 0 && all.Length < MaxListBytes;)
            {
                read = Read(web, buffers.bytes, 0, buffers.bytes.Length);
                all.Write(buffers.bytes, 0, read);
            }
            return Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length);
        }

        private Outcome Decode(WebConnection web, int count, IcyFilter titles)
        {
            Mp3Decoder decoder = buffers.decoder;
            SampleRing ring = buffers.ring;
            long rubbish = decoder.Rubbish;
            long frames = decoder.Frames;
            bool last = false;
            while (!stopped)
            {
                decoder.Add(buffers.bytes, 0, count);
                for (int samples = decoder.Next(last); samples > 0; samples = decoder.Next(last))
                {
                    int most = Resampler.MaxOutput(samples, decoder.SampleRate, rate);
                    while (ring.Room < most)
                    {
                        if (stop.WaitOne(15))
                        {
                            return Outcome.Stopped;
                        }
                    }
                    ring.Write(buffers.resampled, buffers.resampler.Run(decoder.Samples, samples, decoder.Channels, decoder.SampleRate, rate, buffers.resampled));
                }
                if (decoder.Frames > frames)
                {
                    frames = decoder.Frames;
                    rubbish = decoder.Rubbish;
                }
                else if (decoder.Rubbish - rubbish > MaxBadBytes)
                {
                    return Failed(RadioTexts.NotSupported);
                }
                if (last)
                {
                    return Outcome.Ended;
                }
                int read = Read(web, buffers.bytes, 0, buffers.bytes.Length);
                position += read;
                // A live stream has no end: if it stops, the connection dropped.
                last = read == 0;
                if (last && !isFile)
                {
                    return StoppedOr(Outcome.Dropped);
                }
                count = titles.Clean(buffers.bytes, read);
            }
            return Outcome.Stopped;
        }

        private int Read(WebConnection web, byte[] bytes, int offset, int count)
        {
            Wait(true);
            int read = web.Read(bytes, offset, count);
            Wait(false);
            return read;
        }

        private void Wait(bool on)
        {
            int now = Environment.TickCount;
            Volatile.Write(ref waitingSince, on ? now == 0 ? 1 : now : 0);
        }

        private WebConnection NewConnection()
        {
            lock (gate)
            {
                connection?.Close();
                connection = stopped ? null : new WebConnection();
                return connection;
            }
        }

        private void CloseConnection()
        {
            lock (gate)
            {
                connection?.Close();
                connection = null;
            }
        }
    }
}
