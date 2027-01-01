using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CityGame.Companies.EditorTools;
using CityGame.Life.EditorTools;
using CityGame.Radio;
using CityGame.Tv.Videos;
using UnityEditor.Media;
using UnityEngine;

namespace CityGame.Tv.EditorTools
{
    /// <summary>Web videos: which links and addresses are allowed, what is in a file, getting it, and that only an approved copy is ever given.</summary>
    public static partial class SelfTestsTv
    {
        private static void Videos()
        {
            Links();
            Addresses();
            string folder = Path.Combine(Path.GetTempPath(), "citygame-tv-video-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string mp4 = MakeVideo(Path.Combine(folder, "good.mp4"), false);
                string webm = MakeVideo(Path.Combine(folder, "good.webm"), true);
                Files(folder, mp4, webm);
                Fetching(folder, mp4);
                Deciding(mp4);
            }
            finally
            {
                VideoFetcher.IsPublic = VideoLink.IsPublic;
                VideoFetcher.MayAsk = VideoLink.MayAsk;
                Directory.Delete(folder, true);
            }
        }

        private static void Links()
        {
            string[] good = { "https://example.org/film.mp4", "https://cdn.site.nl/a/b.webm?x=1", "HTTPS://Example.org/film" };
            foreach (string link in good)
            {
                Check(VideoLink.WhyNot(link, out Uri a) == null && a != null, "a normal link is fine: " + link);
            }
            string[] bad =
            {
                "", "film.mp4", "http://example.org/film.mp4", "ftp://example.org/a.mp4", "file:///etc/passwd", "https://example.org:8443/a.mp4", "https://" + "user:" + "word" + "@example.org/a.mp4", "https://user" + "@example.org/a.mp4",
                "https://127.0.0.1/a.mp4", "https://192.0.2.5/a.mp4", "https://[::1]/a.mp4", "https://2130706433/a.mp4", "https://0x7f000001/a.mp4", "https://0177.1/a.mp4", "https://127.1/a.mp4", "https://203.0.113.5/a.mp4",
                "https://localhost/a.mp4", "https://server/a.mp4", "https://nas.local/a.mp4", "https://db.internal/a.mp4", "https://router.lan/a.mp4", "https://a.localhost/x.mp4", "https://a.localhost./x.mp4",
                "https://example.org\\@127.0.0.1/a.mp4", "https://exa mple.org/a.mp4", "https://example.org/a.mp4\r\nHost: x", "https://" + new string('a', 600) + ".org/a.mp4"
            };
            foreach (string link in bad)
            {
                Check(VideoLink.WhyNot(link, out _) != null, "this link is refused: " + (link.Length > 60 ? link.Substring(0, 60) : link).Replace("\r\n", " "));
            }
        }

        private static void Addresses()
        {
            // The first and last of every range that is set apart, as bytes.
            byte[][] inside =
            {
                new byte[] { 0, 0, 0, 0 }, new byte[] { 10, 0, 0, 1 }, new byte[] { 10, 255, 255, 255 }, new byte[] { 100, 64, 0, 1 }, new byte[] { 100, 127, 255, 255 }, new byte[] { 127, 0, 0, 1 }, new byte[] { 127, 9, 9, 9 },
                new byte[] { 169, 254, 169, 254 }, new byte[] { 172, 16, 0, 1 }, new byte[] { 172, 31, 255, 1 }, new byte[] { 192, 0, 0, 8 }, new byte[] { 192, 0, 2, 1 }, new byte[] { 192, 88, 99, 1 }, new byte[] { 192, 168, 1, 1 },
                new byte[] { 198, 18, 0, 1 }, new byte[] { 198, 19, 255, 1 }, new byte[] { 198, 51, 100, 7 }, new byte[] { 203, 0, 113, 9 }, new byte[] { 224, 0, 0, 1 }, new byte[] { 239, 1, 1, 1 }, new byte[] { 240, 0, 0, 1 },
                new byte[] { 255, 255, 255, 255 }
            };
            foreach (byte[] a in inside)
            {
                Check(!VideoLink.IsPublic(new IPAddress(a)) && !VideoLink.IsPublic(new IPAddress(a).MapToIPv6()), "never connected to, also not written as IPv6: " + a[0] + " " + a[1] + " " + a[2] + " " + a[3]);
            }
            foreach (string a in new[] { "::", "::1", "fe80::1", "fc00::1", "fd12:3456::1", "fec0::1", "ff02::1", "64:ff9b::7f00:1", "100::1", "2001::1", "2001:db8::1", "2002:7f00:1::", "3fff::1" })
            {
                Check(!VideoLink.IsPublic(IPAddress.Parse(a)), "never connected to: " + a);
            }
            byte[][] outside = { new byte[] { 8, 8, 8, 8 }, new byte[] { 1, 1, 1, 1 }, new byte[] { 100, 63, 1, 1 }, new byte[] { 100, 128, 1, 1 }, new byte[] { 172, 15, 0, 1 }, new byte[] { 172, 32, 0, 1 }, new byte[] { 192, 167, 1, 1 }, new byte[] { 223, 255, 255, 1 } };
            foreach (byte[] a in outside)
            {
                Check(VideoLink.IsPublic(new IPAddress(a)) && VideoLink.IsPublic(new IPAddress(a).MapToIPv6()), "on the public internet: " + a[0] + " " + a[1] + " " + a[2] + " " + a[3]);
            }
            Check(VideoLink.IsPublic(IPAddress.Parse("2a00:1450:400e::1")) && VideoLink.IsPublic(IPAddress.Parse("2606:4700::1111")), "IPv6 on the public internet");
        }

        private static string MakeVideo(string file, bool webm)
        {
            VideoTrackAttributes picture = new VideoTrackAttributes { frameRate = new MediaRational(10), width = 64, height = 48, includeAlpha = false, bitRateMode = UnityEditor.VideoBitrateMode.Low };
            AudioTrackAttributes sound = new AudioTrackAttributes { sampleRate = new MediaRational(48000), channelCount = 1, language = "en" };
            Texture2D dots = new Texture2D(64, 48, TextureFormat.RGBA32, false);
            using (MediaEncoder encoder = new MediaEncoder(file, picture, sound))
            using (Unity.Collections.NativeArray<float> quiet = new Unity.Collections.NativeArray<float>(4800, Unity.Collections.Allocator.Temp))
            {
                for (int i = 0; i < 30; i++)
                {
                    encoder.AddFrame(dots);
                    encoder.AddSamples(quiet);
                }
            }
            UnityEngine.Object.DestroyImmediate(dots);
            Check(new FileInfo(file).Length > 500, "the test makes a video: " + Path.GetFileName(file) + (webm ? " (WebM)" : string.Empty));
            return file;
        }

        private static string Changed(string folder, string from, Func<byte[], byte[]> change)
        {
            string file = Path.Combine(folder, "changed");
            File.WriteAllBytes(file, change(File.ReadAllBytes(from)));
            return VideoCheck.Look(file).problem;
        }

        private static int Find(byte[] data, string letters, int from = 0)
        {
            for (int i = from; i + letters.Length <= data.Length; i++)
            {
                int k = 0;
                while (k < letters.Length && data[i + k] == letters[k])
                {
                    k++;
                }
                if (k == letters.Length)
                {
                    return i;
                }
            }
            return -1;
        }

        private static byte[] Put(byte[] data, string letters, int after, params byte[] bytes)
        {
            int at = Find(data, letters);
            Check(at > 0, "the test finds " + letters);
            Buffer.BlockCopy(bytes, 0, data, at + after, bytes.Length);
            return data;
        }

        private static void Files(string folder, string mp4, string webm)
        {
            VideoFacts a = VideoCheck.Look(mp4);
            Check(a.problem == null && a.ending == "mp4" && a.width == 64 && a.height == 48 && Math.Abs(a.seconds - 3d) < 0.3d, "a normal MP4 is good: " + a.problem + " " + a.width + "x" + a.height + ", " + a.seconds + " s");
            VideoFacts b = VideoCheck.Look(webm);
            Check(b.problem == null && b.ending == "webm" && b.width == 64 && Math.Abs(b.seconds - 3d) < 0.3d, "a normal WebM is good: " + b.problem + " " + b.width + "x" + b.height + ", " + b.seconds + " s");
            Check(Changed(folder, mp4, d => Encoding.ASCII.GetBytes("<!DOCTYPE html><html><body>film.mp4</body></html>")) != null, "a web page with another name is not");
            Check(Changed(folder, mp4, d => new byte[] { 77, 90, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }) != null, "a program is not");
            Check(Changed(folder, mp4, d => new byte[0]) != null && Changed(folder, mp4, d => Encoding.ASCII.GetBytes("\0\0\0\x0cftypmp42")) != null, "an empty one is not");
            Check(Changed(folder, mp4, d => Put(d, "avc1", 0, (byte)'h', (byte)'v', (byte)'c', (byte)'1'))?.Contains("hvc1") == true, "another kind of picture is refused, with its name");
            Check(Changed(folder, mp4, d => Put(d, "url ", 7, 0))?.Contains("another file") == true, "an MP4 that points to another address is refused");
            Check(Changed(folder, mp4, d => Put(d, "avc1", 28, 0x0F, 0x00, 0x08, 0x70))?.Contains("3840") == true, "a picture that is too large is refused");
            Check(Changed(folder, webm, d => Put(d, "V_VP8", 0, (byte)'V', (byte)'_', (byte)'A', (byte)'V', (byte)'1')) != null, "a WebM of another kind is refused");
            byte[] whole = File.ReadAllBytes(mp4);
            System.Random random = new System.Random(3);
            int good = 0;
            for (int i = 0; i < 300; i++)
            {
                // Damaged files: never an exception, and never endless.
                string no = Changed(folder, i % 2 == 0 ? mp4 : webm, d =>
                {
                    for (int k = 0; k < 20; k++)
                    {
                        d[random.Next(i % 4 < 2 ? 200 : d.Length)] = (byte)random.Next(256);
                    }
                    Array.Resize(ref d, random.Next(20, d.Length));
                    return d;
                });
                good += no == null ? 1 : 0;
            }
            Check(good < 100, "most damaged files are refused, and none breaks the server: " + good + " of 300 were still good");
        }

        // ---------------------------------------------------------------- a website that is not nice

        private sealed class Site : IDisposable
        {
            private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            public readonly List<string> asked = new List<string>();
            public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

            public Site(Func<string, NetworkStream, bool> answer)
            {
                listener.Start();
                new Thread(() =>
                {
                    try
                    {
                        while (true)
                        {
                            TcpClient client = listener.AcceptTcpClient();
                            ThreadPool.QueueUserWorkItem(_ =>
                            {
                                try
                                {
                                    using (client)
                                    {
                                        NetworkStream s = client.GetStream();
                                        byte[] b = new byte[4096];
                                        int n = s.Read(b, 0, b.Length);
                                        string path = Encoding.ASCII.GetString(b, 0, n).Split(' ')[1];
                                        lock (asked)
                                        {
                                            asked.Add(path);
                                        }
                                        answer(path, s);
                                    }
                                }
                                catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException)
                                {
                                }
                            });
                        }
                    }
                    catch (Exception e) when (e is SocketException || e is ObjectDisposedException || e is InvalidOperationException)
                    {
                    }
                }) { IsBackground = true }.Start();
            }

            public void Dispose()
            {
                listener.Stop();
            }
        }

        private static bool Say(NetworkStream s, string head, byte[] body = null)
        {
            byte[] h = Encoding.ASCII.GetBytes("HTTP/1.1 " + head + "\r\n\r\n");
            s.Write(h, 0, h.Length);
            if (body != null)
            {
                s.Write(body, 0, body.Length);
            }
            return true;
        }

        private static VideoFetched Get(string folder, string link, long most = 10000000, int seconds = 10, double longest = 60d)
        {
            Task<VideoFetched> work = VideoFetcher.Fetch(new VideoOrder { link = link, file = Path.Combine(folder, "7"), mostBytes = most, mostSeconds = longest, seconds = seconds });
            Check(work.Wait(20000), "getting a file ends: " + link);
            bool left = work.Result.problem != null && (File.Exists(Path.Combine(folder, "7.part")) || File.Exists(Path.Combine(folder, "7.mp4")));
            Check(!left, "nothing is left of a file that is not good: " + link);
            return work.Result;
        }

        private static void Fetching(string folder, string mp4)
        {
            byte[] film = File.ReadAllBytes(mp4);
            int inside = 0;
            using (Site site = new Site((path, s) =>
            {
                switch (path)
                {
                    case "/good.mp4": return Say(s, "200 OK\r\nContent-Type: video/mp4\r\nContent-Length: " + film.Length, film);
                    case "/away.mp4": return Say(s, "302 Found\r\nLocation: /good.mp4");
                    case "/round.mp4": return Say(s, "302 Found\r\nLocation: /round.mp4");
                    case "/inside.mp4": return Say(s, "302 Found\r\nLocation: https://192.0.2.5/a.mp4");
                    case "/meta.mp4": return Say(s, "301 Moved\r\nLocation: http://192.0.2.7/latest");
                    case "/page.mp4": return Say(s, "200 OK\r\nContent-Type: text/html", Encoding.ASCII.GetBytes("<html>"));
                    case "/lie.mp4": return Say(s, "200 OK\r\nContent-Type: video/mp4", Encoding.ASCII.GetBytes("#!/bin/sh\necho this is not a film at all"));
                    case "/large.mp4": return Say(s, "200 OK\r\nContent-Length: 999999999", film);
                    case "/endless.mp4":
                        Say(s, "200 OK\r\nContent-Type: video/mp4", film);
                        while (true)
                        {
                            s.Write(film, 0, film.Length);
                        }
                    case "/slow.mp4":
                        Say(s, "200 OK\r\nContent-Type: video/mp4");
                        Thread.Sleep(8000);
                        return true;
                    case "/cut.mp4": return Say(s, "200 OK\r\nContent-Length: " + film.Length, new ArraySegment<byte>(film, 0, film.Length / 2).ToArray());
                    default: return Say(s, "404 Not Found");
                }
            }))
            {
                string home = "http://127.0.0.1:" + site.Port;
                // The real rules first: nothing may even be asked.
                Check(Get(folder, home + "/good.mp4").problem != null && Get(folder, "https://127.0.0.1/good.mp4").problem != null && site.asked.Count == 0, "with the real rules this computer itself is never asked anything");
                VideoFetcher.MayAsk = a => a.Scheme == "https" ? VideoLink.MayAsk(a) : true;
                Check(Get(folder, home + "/good.mp4").problem != null && site.asked.Count == 0, "also when only the number is wrong, and not the name");

                // This computer counts as public from here on, all else stays as it is.
                VideoFetcher.IsPublic = a =>
                {
                    inside += IPAddress.IsLoopback(a) || VideoLink.IsPublic(a) ? 0 : 1;
                    return IPAddress.IsLoopback(a) || VideoLink.IsPublic(a);
                };
                VideoFetched got = Get(folder, home + "/good.mp4");
                Check(got.problem == null && got.ending == "mp4" && got.seconds >= 3 && got.bytes == film.Length && got.hash == TvMedia.HashOf(mp4) && TvMedia.HashOf(Path.Combine(folder, "7.mp4")) == got.hash, "a good file comes, the same to the last bit: " + got.problem);
                File.Delete(Path.Combine(folder, "7.mp4"));
                Check(Get(folder, home + "/away.mp4").problem == null, "being sent on once is fine");
                File.Delete(Path.Combine(folder, "7.mp4"));
                site.asked.Clear();
                string no = Get(folder, home + "/round.mp4").problem;
                Check(no != null && site.asked.Count <= 4, "but not again and again: " + site.asked.Count + " times");
                Check(Get(folder, home + "/inside.mp4").problem != null, "being sent on to an address inside is refused");
                Check(Get(folder, home + "/meta.mp4").problem != null && inside == 1, "also one that is not public behind another name: the number is looked at again after being sent on");
                Check(Get(folder, home + "/page.mp4").problem?.Contains("web page") == true, "a web page is refused");
                Check(Get(folder, home + "/lie.mp4").problem?.Contains("not a video") == true, "something else with the name of a video is refused");
                Check(Get(folder, home + "/large.mp4").problem?.Contains("too large") == true, "a file that says it is too large is not even begun");
                Check(Get(folder, home + "/endless.mp4", 3000000).problem?.Contains("too large") == true, "one that does not say so is stopped at the limit");
                Check(Get(folder, home + "/slow.mp4", 1000000, 1).problem?.Contains("too long") == true, "a website that is too slow is stopped");
                Check(Get(folder, home + "/cut.mp4").problem != null, "a file that breaks off is not kept");
                Check(Get(folder, home + "/nothing.mp4").problem?.Contains("404") == true, "a file that is not there");
                Check(Get(folder, home + "/good.mp4", 1000000, 10, 1d).problem?.Contains("minutes") == true, "one that is too long to watch");
                Check(WebConnection.OpenSockets == 0, "no connection stays open");
            }
        }

        // ---------------------------------------------------------------- only what an admin approved

        private static string Ask(Studio s, string name, long id, string rest = null)
        {
            List<string> args = new List<string> { id.ToString() };
            if (rest != null)
            {
                args.Add(rest);
            }
            return s.tv.Admin("admin", name, args);
        }

        private static void Deciding(string mp4)
        {
            Studio s = Make();
            TvVideo none = s.tv.SendVideo(1, "https://example.org/a.mp4", out string no);
            Check(!s.rig.Read(Ann, "tvapp").Contains("web videos") && none == null, "without a server that can fetch, there are no web videos: " + no);
            List<VideoOrder> orders = new List<VideoOrder>();
            s.tv.Fetcher = order =>
            {
                orders.Add(order);
                File.Copy(mp4, order.file + ".mp4", true);
                return Task.FromResult(new VideoFetched { ending = "mp4", seconds = 3, bytes = new FileInfo(mp4).Length, hash = TvMedia.HashOf(mp4) });
            };
            string told = null;
            s.tv.AdminNeeded += text => told = text;
            string said = s.rig.Choose(Ann, "tvvideos", "Send it in", "https://example.org/my_film.mp4");
            TvVideo v = s.tv.VideosOf(1)[0];
            Check(said.StartsWith("Sent", StringComparison.Ordinal) && v.name == "my film" && v.state == TvVideoState.Sent && orders.Count == 0 && told != null, "a player sends a link in: the admin hears it, and nothing is opened");
            Check(!s.tv.MayHave(Ann, v, false) && !s.tv.MayHave(Ann, v, true) && !s.rig.Read(Ann, "tvvideo:" + v.id).Contains("Play it"), "there is nothing to play yet");
            Check(s.rig.Choose(Ann, "tvvideos", "Send it in", "https://192.0.2.5/a.mp4").StartsWith("That address", StringComparison.Ordinal), "a link to the inside is refused at once");
            s.tv.SendVideo(1, "https://example.org/two.mp4", out _);
            Check(s.tv.SendVideo(1, "https://example.org/three.mp4", out no) == null && no.StartsWith("An admin has to look", StringComparison.Ordinal), "a limit on what waits");
            Check(Ask(s, "approvevideo", v.id).StartsWith("Fetch it first", StringComparison.Ordinal), "nobody approves what was not fetched");

            Check(Ask(s, "fetchvideo", v.id).StartsWith("The server is getting", StringComparison.Ordinal) && orders.Count == 1 && orders[0].link == "https://example.org/my_film.mp4" && orders[0].mostBytes == s.tv.Rules.video_mb * 1048576L, "the admin lets the server fetch it");
            Run(s, 1.1f);
            string copy = s.tv.FileOf(v);
            Check(v.state == TvVideoState.Waiting && copy.Contains("waiting") && File.Exists(copy) && s.tv.Admin("admin", "videos", new List<string>()).Contains("WATCH IT NOW"), "then the server has its own copy");
            Check(!s.tv.MayHave(Ann, v, false) && s.tv.MayHave(Cor, v, true), "only an admin can watch it");
            s.channel.hub.Watch(Cor, true);
            s.tv.Play(s.channel, TvKind.Video, v.id, true);
            Check(!s.tv.MayHave(Cor, v, false), "a trick to play it before that gives nobody the copy");
            s.tv.StopPlaying(s.channel);

            s.tv.Admin("admin", "approvevideo", new List<string> { v.id.ToString() });
            Check(v.state == TvVideoState.Approved && !File.Exists(copy) && s.tv.FileOf(v).Contains("videos") && TvMedia.HashOf(s.tv.FileOf(v)) == v.hash, "approved: exactly this copy is kept");
            Check(!s.tv.MayHave(Cor, v, false), "nobody gets it while it is not on");
            s.sent.Clear();
            Check(s.rig.Choose(Ann, "tvvideo:" + v.id, "again and again").StartsWith("It is on", StringComparison.Ordinal) && s.tv.MayHave(Cor, v, false) && !s.tv.MayHave(Bob, v, false), "on a channel: who is near such a television gets it, nobody else");
            byte[] head = s.sent.FindLast(p => p.client == Cor && p.part == TvPart.Head).data;
            TvReader r = new TvReader(head, 0, head.Length);
            Check(TvHead.Read(ref r, out TvHead h) && h.kind == TvKind.Video && h.hash == v.hash && h.video == v.id && Encoding.UTF8.GetString(head).IndexOf("example.org", StringComparison.Ordinal) < 0, "the television hears which copy, and never the link");
            Run(s, 1.5f);
            s.sent.Clear();
            s.channel.hub.Watch(Bob, true);
            head = s.sent.FindLast(p => p.client == Bob && p.part == TvPart.Head).data;
            r = new TvReader(head, 0, head.Length);
            TvHead.Read(ref r, out h);
            Check(h.since > 1f && h.since < 2f, "who comes later begins where it is now: " + h.since);

            StoreReplay replay = new StoreReplay(s.rig);
            LifeRig later = new LifeRig(null, replay.data).Join(Ann);
            later.life.Tv.UseMedia(new TvMedia(s.folder), 0d);
            Check(later.life.Tv.Video(v.id).state == TvVideoState.Approved && File.Exists(s.tv.FileOf(v)), "a restart keeps an approved video");

            string file = s.tv.FileOf(v);
            Check(Ask(s, "rejectvideo", v.id, "not yours").Contains("deleted") && v.state == TvVideoState.Rejected && !File.Exists(file) && s.channel.playKind == TvKind.Nothing && !s.tv.MayHave(Cor, v, true), "also later it can be rejected: off the air and deleted at once");
            Check(s.rig.Read(Ann, "tvvideo:" + v.id).Contains("not yours"), "the player reads why");

            TvVideo two = s.tv.VideosOf(1).Find(x => x.link.Contains("two"));
            Ask(s, "fetchvideo", two.id);
            Run(s, 1.1f);
            file = s.tv.FileOf(two);
            s.tv.Admin("admin", "rejectvideo", new List<string> { two.id.ToString() });
            Check(!File.Exists(file) && two.state == TvVideoState.Rejected, "a copy that is rejected after looking is deleted at once");

            s.tv.Fetcher = order => Task.FromResult(new VideoFetched { problem = "It is not a video file." });
            TvVideo four = s.tv.SendVideo(1, "https://example.org/four.mp4", out _);
            Ask(s, "fetchvideo", four.id);
            Run(s, 1.1f);
            Check(four.state == TvVideoState.Failed && s.tv.FileOf(four) == null && s.tv.Admin("admin", "videos", new List<string>()).Contains("did not work"), "fetching that does not work says why");
            TaskCompletionSource<VideoFetched> slow = new TaskCompletionSource<VideoFetched>();
            string late = null;
            s.tv.Fetcher = order =>
            {
                late = order.file + ".mp4";
                return slow.Task;
            };
            TvVideo five = s.tv.SendVideo(1, "https://example.org/five.mp4", out _);
            Ask(s, "fetchvideo", five.id);
            s.tv.DeleteVideo(five);
            File.Copy(mp4, late);
            slow.SetResult(new VideoFetched { ending = "mp4", bytes = 1, hash = "x" });
            Run(s, 1.1f);
            Check(!File.Exists(late) && s.tv.Video(five.id) == null, "thrown away while it was coming: the file goes too");
            s.tv.Ban("admin", s.rig.life.Person(1), 2d);
            Check(s.tv.SendVideo(1, "https://example.org/six.mp4", out no) == null && no.Contains("cannot broadcast"), "who may not broadcast cannot send videos in");
            Done(s);
        }
    }
}
