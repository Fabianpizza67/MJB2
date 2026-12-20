using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading;
using CityGame.Core.EditorTools;
using UnityEditor;

namespace CityGame.Radio.EditorTools
{
    /// <summary>The radio against a web server on this computer, and against real stations when there is internet.</summary>
    public static partial class SelfTestsRadio
    {
        private const int GoneMs = 5000;
        private const string Ok = "HTTP/1.0 200 OK\r\nContent-Type: audio/mpeg\r\n";
        private static int drops;

        /// <summary>What a listener would have heard.</summary>
        private sealed class Heard
        {
            public readonly List<float> sound = new List<float>();
            public string error;
            public bool ended;
            public Uri ogg;
            public int gaps;

            public float Seconds => sound.Count / 2f / Rate;

            public float Loudness
            {
                get
                {
                    double sum = 0.0;
                    for (int i = 0; i < sound.Count; i++)
                    {
                        sum += sound[i] * sound[i];
                    }
                    return (float)Math.Sqrt(sum / Math.Max(1, sound.Count));
                }
            }
        }

        private static void Network()
        {
            byte[] tone = Tone("tone-44-stereo");
            byte[] twenty = Join(tone, tone, tone, tone, tone, tone, tone, tone, tone, tone);
            using (TestWebServer server = new TestWebServer((path, head, stream) => Answer(path, head, stream, tone, twenty)))
            {
                Plays(server, "/live", "a live stream without a length");
                Plays(server, "/redirect", "a stream behind two redirects");
                Plays(server, "/titles", "a stream that sends titles nobody asked for");
                Plays(server, "/icy", "an old server that answers ICY 200 OK");
                Plays(server, "/chunked", "a chunked stream");
                Plays(server, "/list.pls", "a .pls list");
                Plays(server, "/list.m3u", "an .m3u list");
                Heard file = Listen(server.Address("/file.mp3"), 30f);
                Check(file.ended && file.error == null && Math.Abs(file.Seconds - 2.05f) < 0.15f, "an mp3 file plays once, to its end (" + file.Seconds + " s, " + file.error + ")");
                Heard cut = Listen(server.Address("/cutfile.mp3"), 60f);
                Check(cut.ended && cut.error == null && Math.Abs(cut.Seconds - 20.5f) < 0.6f, "a file that is cut off halfway goes on where it was (" + cut.Seconds + " s, " + cut.error + ")");
                Fails(server, "/missing", RadioTexts.NotReachable);
                Fails(server, "/page", RadioTexts.NotSupported);
                Fails(server, "/aac", RadioTexts.NoAac);
                Fails(server, "/hls.m3u8", RadioTexts.NoHls);
                Fails(server, "/selflist.m3u", RadioTexts.NotSupported);
                Fails(server, "/silent", RadioTexts.NotReachable);
                Check(Listen(server.Address("/ogg"), 5f).ogg != null, "an ogg file is left to Unity");
                drops = 0;
                Heard once = Listen(server.Address("/droponce"), 25f);
                Check(once.error == null && once.Seconds >= 24.9f, "a stream that drops once comes back by itself (" + once.Seconds + " s, " + once.error + ")");
                Heard gone = Listen(server.Address("/dropalways"), 60f);
                Check(gone.error == RadioTexts.Lost && gone.Seconds > 30f, "a stream that keeps dropping says so, after what was received is played (" + gone.Seconds + " s, " + gone.error + ")");
                Check(Gone() && Until(() => server.Open == 0), "no thread or connection is left after all this (" + State() + ", server " + server.Open + ")");
                StopsAnywhere(server);
            }
            Heard closed = Listen("http://127.0.0.1:9/x", 5f);
            Check(closed.error == RadioTexts.NotReachable && Gone(), "nobody there: " + closed.error);
        }

        private static void Plays(TestWebServer server, string path, string what)
        {
            Heard heard = Listen(server.Address(path), 6f);
            float left = heard.sound.Count > 4 * Rate ? Level(heard.sound, 0, 2, Rate, 440f) : 0f;
            Check(heard.error == null && heard.Seconds >= 5.9f && heard.gaps == 0 && left > 0.34f && left < 0.39f, what + " plays cleanly (" + heard.Seconds + " s, level " + left + ", gaps " + heard.gaps + ", " + heard.error + ")");
        }

        private static void Fails(TestWebServer server, string path, string message)
        {
            Heard heard = Listen(server.Address(path), 5f);
            Check(heard.error == message && heard.sound.Count == 0, path + " says: " + message + " (" + heard.error + ")");
        }

        /// <summary>Stop in every state: while connecting, while it waits for data and while the buffer is full.</summary>
        private static void StopsAnywhere(TestWebServer server)
        {
            foreach (string path in new[] { "/silent", "/slow", "/live", "/list.pls" })
            {
                for (int wait = 0; wait <= 90; wait += 30)
                {
                    RadioStream stream = new RadioStream(new Uri(server.Address(path)), Rate);
                    stream.Start();
                    Thread.Sleep(wait);
                    stream.Stop();
                    if (!Gone())
                    {
                        Check(false, "stop after " + wait + " ms of " + path + " leaves nothing behind (" + State() + ")");
                        return;
                    }
                }
            }
            Check(Until(() => server.Open == 0), "stop works at any moment, and the server sees the connection close");
        }

        private static bool Until(Func<bool> done)
        {
            Stopwatch time = Stopwatch.StartNew();
            while (!done() && time.ElapsedMilliseconds < GoneMs)
            {
                Thread.Sleep(2);
            }
            return done();
        }

        private static bool Gone()
        {
            return Until(() => RadioStream.RunningThreads == 0 && WebConnection.OpenSockets == 0);
        }

        private static string State()
        {
            return RadioStream.RunningThreads + " threads, " + WebConnection.OpenSockets + " sockets";
        }

        /// <summary>Plays a link as fast as it is decoded. Only a wait much longer than decoding takes counts as a gap.</summary>
        private static Heard Listen(string link, float seconds, int patience = 600, int limitMs = 20000)
        {
            Heard heard = new Heard();
            RadioStream stream = new RadioStream(new Uri(link), Rate, patience, 50);
            float[] card = new float[2048];
            Stopwatch time = Stopwatch.StartNew();
            bool flowed = false;
            int waited = 0;
            stream.Start();
            while (heard.Seconds < seconds && stream.Error == null && stream.Ogg == null && !stream.Ended && time.ElapsedMilliseconds < limitMs)
            {
                stream.Tick();
                if (stream.Flowing && stream.Buffered < card.Length / 2 && waited < 30)
                {
                    waited++;
                    Thread.Sleep(1);
                    continue;
                }
                waited = 0;
                Array.Clear(card, 0, card.Length);
                stream.Mix(card, 2, 1f);
                if (stream.Flowing)
                {
                    heard.sound.AddRange(card);
                }
                else
                {
                    heard.gaps += flowed ? 1 : 0;
                    Thread.Sleep(1);
                }
                flowed = stream.Flowing;
            }
            heard.error = stream.Error;
            heard.ended = stream.Ended;
            heard.ogg = stream.Ogg;
            stream.Stop();
            return heard;
        }

        private static void Text(Stream stream, string text, string type)
        {
            TestWebServer.Send(stream, Encoding.ASCII.GetBytes(text), type);
        }

        private static void Answer(string path, string head, Stream stream, byte[] tone, byte[] twenty)
        {
            string host = "http://127.0.0.1:" + head.Substring(head.IndexOf("Host: 127.0.0.1:", StringComparison.Ordinal) + 16).Split('\r')[0];
            switch (path)
            {
                case "/redirect":
                    TestWebServer.Write(stream, "HTTP/1.1 302 Found\r\nLocation: /redirect2\r\nContent-Length: 0\r\n\r\n");
                    return;
                case "/redirect2":
                    TestWebServer.Write(stream, "HTTP/1.1 301 Moved\r\nLocation: " + host + "/live\r\n\r\n");
                    return;
                case "/live":
                    Live(stream, Ok + "\r\n", twenty);
                    return;
                case "/slow":
                    Live(stream, Ok + "\r\n", new byte[3000]);
                    return;
                case "/titles":
                    Live(stream, Ok + "icy-metaint: 700\r\n\r\n", WithTitles(twenty, 700));
                    return;
                case "/icy":
                    Live(stream, "ICY 200 OK\r\nicy-name: Test\r\n\r\n", twenty);
                    return;
                case "/chunked":
                    TestWebServer.Write(stream, "HTTP/1.1 200 OK\r\nContent-Type: audio/mpeg\r\nTransfer-Encoding: chunked\r\n\r\n");
                    for (int at = 0; at < twenty.Length; at += 3001)
                    {
                        int count = Math.Min(3001, twenty.Length - at);
                        TestWebServer.Write(stream, count.ToString("x") + "\r\n");
                        stream.Write(twenty, at, count);
                        TestWebServer.Write(stream, "\r\n");
                    }
                    Hold(stream);
                    return;
                case "/list.pls":
                    Text(stream, "[playlist]\nFile1=" + host + "/live\n", "audio/x-scpls");
                    return;
                case "/list.m3u":
                    Text(stream, "#EXTM3U\n#EXTINF:-1,Test\n/live\n", "audio/x-mpegurl");
                    return;
                case "/selflist.m3u":
                    Text(stream, "/selflist.m3u\n", "audio/x-mpegurl");
                    return;
                case "/file.mp3":
                    TestWebServer.Send(stream, tone, "audio/mpeg");
                    return;
                case "/cutfile.mp3":
                    int range = head.IndexOf("Range: bytes=", StringComparison.Ordinal);
                    int from = range < 0 ? 0 : int.Parse(head.Substring(range + 13).Split('-')[0]);
                    TestWebServer.Write(stream, "HTTP/1.1 " + (from > 0 ? "206 Partial Content" : "200 OK") + "\r\nContent-Type: audio/mpeg\r\nContent-Length: " + (twenty.Length - from) + "\r\n\r\n");
                    stream.Write(twenty, from, from > 0 ? twenty.Length - from : twenty.Length / 2);
                    return;
                case "/page":
                    Text(stream, "<html><body>Hello</body></html>", "text/html");
                    return;
                case "/aac":
                    TestWebServer.Send(stream, new byte[2000], "audio/aac");
                    return;
                case "/hls.m3u8":
                    Text(stream, "#EXTM3U\n#EXT-X-TARGETDURATION:10\n#EXTINF:10,\npart1.ts\n", "application/vnd.apple.mpegurl");
                    return;
                case "/ogg":
                    Text(stream, "OggS" + new string('x', 500), "audio/ogg");
                    return;
                case "/silent":
                    Hold(stream);
                    return;
                case "/droponce":
                case "/dropalways":
                    TestWebServer.Write(stream, Ok + "\r\n");
                    stream.Write(twenty, 0, twenty.Length);
                    if (path == "/droponce" && Interlocked.Increment(ref drops) > 1)
                    {
                        Hold(stream);
                    }
                    return;
                default:
                    TestWebServer.Send(stream, new byte[0], "text/html", "404 Not Found");
                    return;
            }
        }

        /// <summary>Sends and keeps the line open, like a station.</summary>
        private static void Live(Stream stream, string head, byte[] sound)
        {
            TestWebServer.Write(stream, head);
            stream.Write(sound, 0, sound.Length);
            Hold(stream);
        }

        /// <summary>Says nothing until the client hangs up.</summary>
        private static void Hold(Stream stream)
        {
            stream.ReadTimeout = 30000;
            stream.ReadByte();
        }

        // ---------------------------------------------------------------- real stations

        /// <summary>Two real stations. Without internet this is skipped, not failed.</summary>
        private static void Live()
        {
            if (!HasInternet())
            {
                UnityEngine.Debug.Log("RADIO LIVE: skipped, no internet.");
                return;
            }
            List<RadioStations.Entry> stations = RadioStations.All;
            string[] results = TryStations(stations.GetRange(0, Math.Min(6, stations.Count)), 4f, out int good);
            Check(good >= 2, "at least two of the first six real stations play (" + string.Join("; ", results) + ")");
            Check(Gone(), "real stations: no thread or connection is left (" + State() + ")");
        }

        private static bool HasInternet()
        {
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                return false;
            }
            foreach (string site in new[] { "https://github.com/robots.txt", "https://www.wikipedia.org/robots.txt" })
            {
                using (WebConnection web = new WebConnection())
                using (new Timer(_ => web.Close(), null, 5000, Timeout.Infinite))
                {
                    try
                    {
                        web.Open(new Uri(site));
                        return true;
                    }
                    catch (Exception e) when (!(e is OutOfMemoryException))
                    {
                        // Try the next one.
                    }
                }
            }
            return false;
        }

        [MenuItem("City/Check All Radio Stations", priority = 114)]
        public static void CheckAll()
        {
            string[] results = TryStations(RadioStations.All, 10f, out int good);
            string text = "RADIO STATIONS " + good + " of " + results.Length + " play\n" + string.Join("\n", results);
            if (good == results.Length)
            {
                UnityEngine.Debug.Log(text);
            }
            else
            {
                UnityEngine.Debug.LogError(text);
            }
        }

        /// <summary>All at the same time, each on its own thread: connect, decode, and listen whether there is sound and not silence.</summary>
        private static string[] TryStations(List<RadioStations.Entry> stations, float seconds, out int good)
        {
            string[] lines = new string[stations.Count];
            int count = 0;
            Thread[] work = new Thread[stations.Count];
            for (int i = 0; i < work.Length; i++)
            {
                int at = i;
                work[i] = new Thread(() =>
                {
                    Stopwatch time = Stopwatch.StartNew();
                    Heard heard = Listen(stations[at].link, seconds, 12000, 30000);
                    bool plays = heard.error == null && heard.Seconds >= seconds - 0.1f && heard.Loudness > 0.002f;
                    if (plays)
                    {
                        Interlocked.Increment(ref count);
                    }
                    lines[at] = (plays ? "ok   " : "FAIL ") + stations[at].name + ": " + heard.Seconds.ToString("0.0") + " s of sound in " + (time.ElapsedMilliseconds / 1000f).ToString("0.0") + " s, loudness "
                        + heard.Loudness.ToString("0.000") + " " + heard.error;
                }) { IsBackground = true };
                work[i].Start();
            }
            foreach (Thread thread in work)
            {
                thread.Join();
            }
            good = count;
            return lines;
        }
    }
}
