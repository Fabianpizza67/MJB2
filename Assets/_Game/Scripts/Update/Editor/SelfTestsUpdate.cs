using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using CityGame.Core.EditorTools;
using CityGame.Net;
using CityGame.UI;
using UnityEngine;

namespace CityGame.Updates.EditorTools
{
    /// <summary>
    /// The whole way of an update with a web server on this computer and a pretend game in Temp: look, download, check, unpack, replace with the
    /// real helper scripts, and put back when that fails. The folder has a space, an accent and an &amp; in its name on purpose.
    /// </summary>
    public static class SelfTestsUpdate
    {
        private const string Root = "Temp/UpdateTest";
        private static byte[] package;
        private static byte[] manifest;

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "update: " + what);
        }

        public static void Run()
        {
            UpdateFiles.TryDelete(Root);
            Directory.CreateDirectory(Root);
            Manifests();
            Panel();
            Archives();
            package = Zip("Client-Windows", NewGame());
            using (TestWebServer server = new TestWebServer(Answer))
            {
                Downloads(server);
                Replace(server);
            }
            UnixHelper();
            UpdateFiles.TryDelete(Root);
        }

        private static void Manifests()
        {
            Check(GameVersion.Build >= 7 && GameVersion.Protocol >= 19, "this is build " + GameVersion.Build + ", protocol " + GameVersion.Protocol);
            const string good = "{\"build\":7,\"protocol\":12,\"notes\":\"One\\nTwo\",\"windows\":{\"file\":\"a.zip\",\"url\":\"https://github.com/Fabianpizza67/MJB2/releases/download/v7/a.zip\",\"size\":10,"
                + "\"sha256\":\"0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef\"}}";
            UpdateManifest found = UpdateManifest.Read(good);
            Check(found != null && found.build == 7 && found.protocol == 12 && found.notes == "One\nTwo" && UpdateManifest.IsUsable(found.For(RuntimePlatform.WindowsPlayer), false), "a manifest is read");
            Check(!UpdateManifest.IsUsable(found.For(RuntimePlatform.LinuxPlayer), false) && found.For(RuntimePlatform.Android) == null, "a platform without a download has no update");
            Check(UpdateManifest.Read("<html>Not Found</html>") == null && UpdateManifest.Read("{}") == null && UpdateManifest.Read(string.Empty) == null && UpdateManifest.Read("{\"build\":7") == null, "an error page is no manifest");
            UpdatePackage p = found.windows;
            foreach (string bad in new[] { "http://github.com/Fabianpizza67/MJB2/releases/download/v7/a.zip", "https://github.com/someone/else/releases/download/v7/a.zip", "https://example.com/a.zip",
                "https://github.com/Fabianpizza67/MJB2/releases/download/../../../../x/y/a.zip", "file:///c:/a.zip", "http://127.0.0.1/a.zip", null })
            {
                p.url = bad;
                Check(!UpdateManifest.IsUsable(p, false), "no download from " + bad);
            }
            Check(UpdateManifest.IsThisComputer(new Uri("http://127.0.0.1:80/x")) && !UpdateManifest.IsThisComputer(new Uri("http://192.0.2.1/x")) && !UpdateManifest.IsThisComputer(new Uri("http://localhost.example.com/x")),
                "the test address can only be this computer");
            Check(UpdateService.IsNewer(found, 6) && !UpdateService.IsNewer(found, 7) && !UpdateService.IsNewer(found, 8) && !UpdateService.IsNewer(null, 1), "only a higher build number is an update");
            Check(UpdateService.Instance == null, "it does nothing in the editor");
        }

        private static void Panel()
        {
            bool fits = true;
            foreach (Vector2 s in new[] { new Vector2(1280, 720), new Vector2(1920, 1080), new Vector2(3440, 1440), new Vector2(5120, 1440), new Vector2(1024, 768) })
            {
                float scale = Mathf.Max(0.75f, s.y / 1080f);
                Rect r = UpdatePanel.Place(s.x / scale, s.y / scale, 480f, 360f);
                fits &= r.xMin >= 0f && r.yMin >= 0f && r.xMax <= s.x / scale && r.yMax <= s.y / scale;
                fits &= s.x / s.y < 1.5f || r.xMin >= (s.x / scale + 480f) * 0.5f;
            }
            Check(fits, "the panel is on the screen and beside the login window, also on ultrawide");
            Check(UpdatePanel.Size(57L * 1024L * 1024L) == "57 MB" && UpdatePanel.Size(1536L * 1024L) == "1.5 MB" && UpdatePanel.Size(2048L) == "2 KB", "sizes can be read");
        }

        // ---------------------------------------------------------------- archives

        /// <summary>A pretend game. The program is Windows' own command line, so it can show that it was started.</summary>
        private static Dictionary<string, byte[]> Game(string version)
        {
            return new Dictionary<string, byte[]>
            {
                { "Game.exe", File.ReadAllBytes(Path.Combine(Environment.SystemDirectory, "cmd.exe")) },
                { "UnityPlayer.dll", Encoding.ASCII.GetBytes("player " + version) },
                { "Game_Data/globalgamemanagers", Encoding.ASCII.GetBytes("data " + version) },
                { "Game_Data/Managed/code.dll", Encoding.ASCII.GetBytes("code " + version) }
            };
        }

        private static Dictionary<string, byte[]> NewGame()
        {
            Dictionary<string, byte[]> files = Game("new");
            files["Extra/added.txt"] = Encoding.ASCII.GetBytes("added");
            return files;
        }

        private static byte[] Zip(string top, Dictionary<string, byte[]> files)
        {
            MemoryStream result = new MemoryStream();
            using (ZipArchive zip = new ZipArchive(result, ZipArchiveMode.Create, true))
            {
                foreach (KeyValuePair<string, byte[]> file in files)
                {
                    using (Stream to = zip.CreateEntry(top + "/" + file.Key).Open())
                    {
                        to.Write(file.Value, 0, file.Value.Length);
                    }
                }
            }
            return result.ToArray();
        }

        private static byte[] TarGz(params (string name, char kind, byte[] data)[] entries)
        {
            MemoryStream result = new MemoryStream();
            using (GZipStream zip = new GZipStream(result, System.IO.Compression.CompressionLevel.Fastest, true))
            {
                foreach ((string name, char kind, byte[] data) in entries)
                {
                    byte[] head = new byte[512];
                    Encoding.ASCII.GetBytes(name).CopyTo(head, 0);
                    Encoding.ASCII.GetBytes(Convert.ToString(data.Length, 8).PadLeft(11, '0')).CopyTo(head, 124);
                    head[156] = (byte)kind;
                    zip.Write(head, 0, 512);
                    zip.Write(data, 0, data.Length);
                    zip.Write(new byte[(512 - data.Length % 512) % 512], 0, (512 - data.Length % 512) % 512);
                }
                zip.Write(new byte[1024], 0, 1024);
            }
            return result.ToArray();
        }

        private static bool Unpacks(byte[] data, string extension, string folder)
        {
            string archive = Root + "/archive" + extension;
            File.WriteAllBytes(archive, data);
            try
            {
                UpdateFiles.Unpack(archive, folder, () => false);
                return true;
            }
            catch (Exception e) when (e is InvalidDataException || e is IOException)
            {
                return false;
            }
        }

        private static void Archives()
        {
            byte[] big = new byte[70000];
            new System.Random(4).NextBytes(big);
            string folder = Root + "/tar";
            string longName = "Client-Linux/" + new string('d', 60) + "/" + new string('f', 80);
            Check(Unpacks(TarGz(("Client-Linux/", '5', new byte[0]), ("Client-Linux/a.bin", '0', big), ("././@LongLink", 'L', Encoding.ASCII.GetBytes(longName + "\0")), ("short", '0', new byte[] { 1, 2 })), ".tar.gz", folder)
                && Same(File.ReadAllBytes(folder + "/Client-Linux/a.bin"), big) && File.ReadAllBytes(folder + "/" + longName).Length == 2, "tar.gz: files, folders and long names come out right");
            Check(!Unpacks(TarGz(("../evil.txt", '0', new byte[] { 1 })), ".tar.gz", Root + "/evil") && !File.Exists(Root + "/evil.txt"), "tar.gz: nothing lands outside the folder");
            Check(!Unpacks(TarGz(("link", '2', new byte[0])), ".tar.gz", Root + "/evil"), "tar.gz: links are refused");
            byte[] whole = TarGz(("a", '0', big));
            Check(!Unpacks(Part(whole, whole.Length / 2), ".tar.gz", Root + "/half"), "tar.gz: half an archive is refused");
            Check(!Unpacks(Zip("..", new Dictionary<string, byte[]> { { "evil.txt", new byte[] { 1 } } }), ".zip", Root + "/evil") && !File.Exists(Root + "/evil.txt"), "zip: nothing lands outside the folder");
            Check(!Unpacks(Encoding.ASCII.GetBytes("no zip at all"), ".zip", Root + "/evil"), "zip: rubbish is refused");
        }

        private static byte[] Part(byte[] data, int count)
        {
            byte[] part = new byte[count];
            Buffer.BlockCopy(data, 0, part, 0, count);
            return part;
        }

        private static bool Same(byte[] a, byte[] b)
        {
            return a.Length == b.Length && Convert.ToBase64String(a) == Convert.ToBase64String(b);
        }

        // ---------------------------------------------------------------- download

        private static string Sha(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        private static void Answer(string path, string head, Stream stream)
        {
            switch (path)
            {
                case "/latest.json":
                    TestWebServer.Write(stream, "HTTP/1.1 302 Found\r\nLocation: /v2/latest.json\r\nContent-Length: 0\r\n\r\n");
                    return;
                case "/v2/latest.json":
                    TestWebServer.Send(stream, manifest, "application/octet-stream");
                    return;
                case "/game.zip":
                    TestWebServer.Send(stream, package, "application/octet-stream");
                    return;
                case "/damaged.zip":
                    byte[] wrong = (byte[])package.Clone();
                    wrong[wrong.Length / 2] ^= 1;
                    TestWebServer.Send(stream, wrong, "application/octet-stream");
                    return;
                case "/longer.zip":
                    TestWebServer.Write(stream, "HTTP/1.0 200 OK\r\n\r\n");
                    stream.Write(package, 0, package.Length);
                    stream.Write(package, 0, package.Length);
                    return;
                case "/cut.zip":
                    TestWebServer.Write(stream, "HTTP/1.1 200 OK\r\nContent-Length: " + package.Length + "\r\n\r\n");
                    stream.Write(package, 0, package.Length / 2);
                    return;
                case "/stuck.zip":
                    TestWebServer.Write(stream, "HTTP/1.1 200 OK\r\nContent-Length: " + package.Length + "\r\n\r\n");
                    stream.Write(package, 0, package.Length / 2);
                    stream.ReadByte();
                    return;
                case "/away.zip":
                    TestWebServer.Write(stream, "HTTP/1.1 302 Found\r\nLocation: http://192.0.2.1/game.zip\r\nContent-Length: 0\r\n\r\n");
                    return;
                default:
                    TestWebServer.Send(stream, new byte[0], "text/html", "404 Not Found");
                    return;
            }
        }

        private static UpdateInstaller Install(string name)
        {
            string folder = Path.GetFullPath(Root + "/" + name);
            UpdateFiles.TryDelete(folder);
            foreach (KeyValuePair<string, byte[]> file in Game("old"))
            {
                string path = Path.Combine(folder, file.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, file.Value);
            }
            File.WriteAllText(Path.Combine(folder, "mine.txt"), "a file of the player");
            return new UpdateInstaller(folder, "Game.exe", RuntimePlatform.WindowsPlayer);
        }

        private static UpdatePackage Offer(TestWebServer server, string path)
        {
            return new UpdatePackage { file = "game.zip", url = server.Address(path), size = package.Length, sha256 = Sha(package) };
        }

        private static UpdateJob Do(UpdateInstaller installer, UpdatePackage offer, int cancelAfterMs = -1)
        {
            UpdateJob job = new UpdateJob(offer, installer, UpdateManifest.IsThisComputer, 1000);
            job.Start();
            Stopwatch time = Stopwatch.StartNew();
            while (!job.Finished && time.ElapsedMilliseconds < 15000)
            {
                if (cancelAfterMs >= 0 && time.ElapsedMilliseconds > cancelAfterMs)
                {
                    job.Cancel();
                }
                Thread.Sleep(5);
            }
            return job;
        }

        private static string Text(UpdateInstaller game, string file)
        {
            string path = Path.Combine(game.Folder, file);
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        private static bool Untouched(UpdateInstaller game)
        {
            return Text(game, "Game_Data/globalgamemanagers") == "data old" && Text(game, "UnityPlayer.dll") == "player old" && Text(game, "mine.txt") == "a file of the player" && !Directory.Exists(game.Work);
        }

        private static void Downloads(TestWebServer server)
        {
            manifest = Encoding.UTF8.GetBytes("{\"build\":99,\"protocol\":12,\"notes\":\"Test\",\"windows\":{\"file\":\"game.zip\",\"url\":\"" + server.Address("/game.zip") + "\",\"size\":" + package.Length + ",\"sha256\":\"" + Sha(package) + "\"}}");
            UpdateManifest found = UpdateManifest.Read(new UpdateDownload().Text(new Uri(server.Address("/latest.json")), UpdateManifest.MaxBytes, UpdateManifest.IsThisComputer));
            Check(UpdateService.IsNewer(found, GameVersion.Build) && UpdateManifest.IsUsable(found.windows, true), "the manifest is found through a redirect and is newer");
            bool quiet = false;
            try
            {
                new UpdateDownload().Text(new Uri(server.Address("/nothing.json")), UpdateManifest.MaxBytes, UpdateManifest.IsThisComputer);
            }
            catch (UpdateProblem)
            {
                quiet = true;
            }
            Check(quiet, "nothing published is an answer, not a crash");

            UpdateInstaller game = Install("downloads");
            UpdateJob good = Do(game, found.windows);
            Check(good.Step == UpdateStep.Ready && good.Received == package.Length && File.ReadAllText(Path.Combine(game.Work, "new/UnityPlayer.dll")) == "player new"
                && !File.Exists(Path.Combine(game.Work, "download.zip")), "a good download is unpacked and ready (" + good.Step + ", " + good.Problem + ")");
            Check(Text(game, "UnityPlayer.dll") == "player old", "and nothing of the game has changed yet");

            UpdateJob bad = Do(game, Offer(server, "/damaged.zip"));
            Check(bad.Step == UpdateStep.Failed && bad.Problem == UpdateDownload.Damaged && Untouched(game), "a wrong hash is refused and deleted (" + bad.Problem + ")");
            bad = Do(game, Offer(server, "/longer.zip"));
            Check(bad.Step == UpdateStep.Failed && bad.Problem == UpdateDownload.Damaged && Untouched(game), "more bytes than promised are refused (" + bad.Problem + ")");
            bad = Do(game, Offer(server, "/cut.zip"));
            Check(bad.Step == UpdateStep.Failed && bad.Problem == UpdateDownload.Interrupted && Untouched(game), "an interrupted download is deleted (" + bad.Problem + ")");
            bad = Do(game, Offer(server, "/stuck.zip"));
            Check(bad.Step == UpdateStep.Failed && bad.Problem == UpdateDownload.Interrupted && Untouched(game), "a download that stands still gives up (" + bad.Problem + ")");
            bad = Do(game, Offer(server, "/away.zip"));
            Check(bad.Step == UpdateStep.Failed && Untouched(game), "a redirect to another place is refused (" + bad.Problem + ")");
            bad = Do(game, Offer(server, "/gone.zip"));
            Check(bad.Step == UpdateStep.Failed && bad.Problem == UpdateDownload.Interrupted && Untouched(game), "a file that is gone gives a message");
            bad = Do(game, Offer(server, "/stuck.zip"), 200);
            Check(bad.Step == UpdateStep.Cancelled && Untouched(game), "Cancel stops it and cleans up (" + bad.Step + ")");
            byte[] whole = package;
            package = Zip("Client-Windows", new Dictionary<string, byte[]> { { "Game.exe", new byte[] { 1 } } });
            bad = Do(game, Offer(server, "/game.zip"));
            package = whole;
            Check(bad.Step == UpdateStep.Failed && bad.Problem == UpdateInstaller.NotUnpacked && Untouched(game), "an archive without a whole game is refused (" + bad.Problem + ")");
        }

        // ---------------------------------------------------------------- the helpers

        /// <summary>A process that has already ended: the helper does not have to wait.</summary>
        private static int EndedProcess()
        {
            using (Process p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c exit") { UseShellExecute = false, CreateNoWindow = true }))
            {
                p.WaitForExit();
                return p.Id;
            }
        }

        private static bool Until(Func<bool> done, int ms = 20000)
        {
            Stopwatch time = Stopwatch.StartNew();
            while (!done() && time.ElapsedMilliseconds < ms)
            {
                Thread.Sleep(20);
            }
            return done();
        }

        private static void Replace(TestWebServer server)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor)
            {
                return;
            }
            // The arguments make the pretend game write down that it was started, and with what.
            const string arguments = "/d /c \"echo started>started.txt\"";
            UpdateInstaller game = Install("My gam\u00e9 & more (1) 100%");
            Check(Do(game, Offer(server, "/game.zip")).Step == UpdateStep.Ready, "ready in a folder with a difficult name");
            using (Process waiting = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ping.exe"), "-n 4 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true }))
            {
                game.Launch(waiting.Id, arguments, 3).Dispose();
                Thread.Sleep(1200);
                Check(!waiting.HasExited && Text(game, "UnityPlayer.dll") == "player old", "the helper waits until the game has closed");
            }
            Check(Until(() => File.Exists(Path.Combine(game.Folder, "started.txt"))), "the new game is started");
            Check(Text(game, "UnityPlayer.dll") == "player new" && Text(game, "Game_Data/Managed/code.dll") == "code new" && Text(game, "Extra/added.txt") == "added", "all files are the new ones");
            Check(Text(game, "mine.txt") == "a file of the player", "a file that is not part of the game is left alone");
            Check(Until(() => !Directory.Exists(game.Work)), "the working folder is cleaned up");

            game = Install("locked");
            Do(game, Offer(server, "/game.zip"));
            using (new FileStream(Path.Combine(game.Folder, "UnityPlayer.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                game.Launch(EndedProcess(), arguments, 2).Dispose();
                Check(Until(() => File.Exists(Path.Combine(game.Work, UpdateFiles.FailedMark)) && File.Exists(Path.Combine(game.Folder, "started.txt"))), "a file that cannot be replaced: the old game is started again");
            }
            Check(Text(game, "UnityPlayer.dll") == "player old" && Text(game, "Game_Data/globalgamemanagers") == "data old" && Text(game, "Game_Data/Managed/code.dll") == "code old", "everything is put back");
            Thread.Sleep(200);
            string message = game.AfterStart(false);
            Check(message != null && !Directory.Exists(game.Work) && game.AfterStart(false) == null, "the old game says so once and cleans up (" + message + ")");
        }

        /// <summary>The script for Linux and Mac, run by the shell that comes with Git. The real systems are not tested by this.</summary>
        private static void UnixHelper()
        {
            string shell = new[] { "C:/Program Files/Git/bin/sh.exe", "C:/Program Files/Git/usr/bin/sh.exe" }.Find(File.Exists);
            if (shell == null)
            {
                UnityEngine.Debug.Log("UPDATE: the Linux and Mac helper was not tested, there is no sh on this computer.");
                return;
            }
            foreach (bool breaks in new[] { false, true })
            {
                string folder = Path.GetFullPath(Root + "/linux game " + breaks).Replace('\\', '/');
                UpdateInstaller game = new UpdateInstaller(folder, "Game.x86_64", RuntimePlatform.LinuxPlayer);
                Directory.CreateDirectory(folder + "/Game_Data");
                File.WriteAllText(folder + "/Game.x86_64", "#!/bin/sh\necho old $1 > started.txt\n");
                File.WriteAllText(folder + "/Game_Data/globalgamemanagers", "old");
                byte[] archive = TarGz(("Client-Linux/", '5', new byte[0]), ("Client-Linux/Game.x86_64", '0', Encoding.ASCII.GetBytes("#!/bin/sh\necho new $1 > started.txt\n")),
                    ("Client-Linux/Game_Data/globalgamemanagers", '0', Encoding.ASCII.GetBytes("new")), ("Client-Linux/UnityPlayer.so", '0', Encoding.ASCII.GetBytes("new")));
                game.Prepare();
                File.WriteAllBytes(game.Work + "/download.tar.gz", archive);
                game.Stage(game.Work + "/download.tar.gz", () => false);
                using (FileStream hold = breaks ? new FileStream(folder + "/Game_Data/globalgamemanagers", FileMode.Open, FileAccess.Read, FileShare.Read) : null)
                {
                    game.Launch(999999, string.Empty, 2, shell).Dispose();
                    Until(() => File.Exists(folder + "/started.txt") && new FileInfo(folder + "/started.txt").Length > 0);
                }
                string started = (Text(game, "started.txt") ?? string.Empty).Trim();
                string data = Text(game, "Game_Data/globalgamemanagers");
                Check(started == (breaks ? "old -updatefailed" : "new -updated") && data == (breaks ? "old" : "new"), "the shell script " + (breaks ? "puts the old game back" : "replaces the game") + " (" + started + ", " + data + ")");
                Check(breaks ? File.Exists(Path.Combine(game.Work, UpdateFiles.FailedMark)) : Until(() => !Directory.Exists(game.Work)), "the shell script " + (breaks ? "leaves a mark" : "cleans up"));
            }
        }

        private static string Find(this string[] all, Predicate<string> match)
        {
            return Array.Find(all, match);
        }
    }
}
