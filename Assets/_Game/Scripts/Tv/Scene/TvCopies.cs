using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Tv.Scene
{
    /// <summary>One web video on this computer.</summary>
    internal sealed class TvCopy
    {
        public long id;
        public string hash;
        public long bytes;
        public string file;

        /// <summary>The whole file is here, and it is exactly the one that the admin approved.</summary>
        public bool ready;
        public bool failed;
        public long got;
        public float needed;
        internal float asked;
        internal string part;
        internal FileStream stream;
        internal Task<string> check;
        internal bool checksPart;

        public int Percent => bytes > 0 ? (int)(got * 100 / bytes) : 0;
    }

    /// <summary>
    /// The web videos that this computer got from the game server, in a folder that may be emptied at any time. Nothing ever comes from the internet: a copy is asked from the
    /// server in pieces, and is only used when it is the same to the last bit as what the server says it is. One is fetched at a time.
    /// </summary>
    internal static class TvCopies
    {
        private const long MostKept = 600L * 1048576L;
        private const long LargestCopy = 1000L * 1048576L;
        private const float AskAgain = 6f;
        private const float ForgetAfter = 10f;

        private static readonly Dictionary<long, TvCopy> Copies = new Dictionary<long, TvCopy>();
        private static readonly List<TvCopy> Old = new List<TvCopy>();
        private static string folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Copies.Clear();
            folder = null;
        }

        /// <summary>The copy, as far as it is. Call it again and again as long as it is needed. Null when the numbers cannot be right.</summary>
        public static TvCopy Get(long id, string hash, string ending, long bytes)
        {
            if (id <= 0 || bytes <= 0 || bytes > LargestCopy || ending != "mp4" && ending != "webm" || !IsHash(hash))
            {
                return null;
            }
            if (Copies.TryGetValue(id, out TvCopy c) && c.hash != hash)
            {
                Drop(c);
                c = null;
            }
            if (c == null)
            {
                Open();
                c = new TvCopy { id = id, hash = hash, bytes = bytes, file = Path.Combine(folder, hash + "." + ending) };
                c.part = c.file + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".part";
                Copies.Add(id, c);
                if (File.Exists(c.file))
                {
                    string file = c.file;
                    c.check = Task.Run(() => HashOf(file));
                }
            }
            c.needed = Time.unscaledTime;
            return c;
        }

        private static bool IsHash(string hash)
        {
            if (hash == null || hash.Length != 64)
            {
                return false;
            }
            for (int i = 0; i < hash.Length; i++)
            {
                if (!(hash[i] >= '0' && hash[i] <= '9' || hash[i] >= 'a' && hash[i] <= 'f'))
                {
                    return false;
                }
            }
            return true;
        }

        private static string HashOf(string file)
        {
            try
            {
                return TvMedia.HashOf(file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return string.Empty;
            }
        }

        /// <summary>The folder, with what was used longest ago thrown away when it is too much.</summary>
        private static void Open()
        {
            if (folder != null)
            {
                return;
            }
            folder = Path.Combine(Application.temporaryCachePath, "tv-videos");
            try
            {
                FileInfo[] files = Directory.CreateDirectory(folder).GetFiles();
                Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                long all = 0;
                for (int i = 0; i < files.Length; i++)
                {
                    all += files[i].Length;
                    bool half = files[i].Name.EndsWith(".part", StringComparison.Ordinal) && (DateTime.UtcNow - files[i].LastWriteTimeUtc).TotalHours > 2d;
                    if (all > MostKept || half)
                    {
                        files[i].Delete();
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("The folder for television cannot be tidied: " + e.GetType().Name);
            }
        }

        private static void Drop(TvCopy c)
        {
            c.stream?.Dispose();
            c.stream = null;
            if (c.got > 0 && !c.ready && !c.checksPart)
            {
                TvMedia.Remove(c.part);
            }
            Copies.Remove(c.id);
        }

        /// <summary>An admin looked at a copy that nobody else may see: it does not stay on this computer.</summary>
        public static void Erase(long id)
        {
            if (Copies.TryGetValue(id, out TvCopy c))
            {
                Drop(c);
                TvMedia.Remove(c.file);
            }
        }

        public static void Clear()
        {
            Old.AddRange(Copies.Values);
            for (int i = 0; i < Old.Count; i++)
            {
                Drop(Old[i]);
            }
            Old.Clear();
        }

        /// <summary>Every frame.</summary>
        public static void Tick()
        {
            if (Copies.Count == 0)
            {
                return;
            }
            float now = Time.unscaledTime;
            TvCopy next = null;
            foreach (TvCopy c in Copies.Values)
            {
                if (c.check != null)
                {
                    if (c.check.IsCompleted)
                    {
                        Checked(c);
                    }
                }
                else if (now - c.needed > ForgetAfter)
                {
                    Old.Add(c);
                }
                else if (!c.ready && !c.failed && (next == null || c.got > next.got))
                {
                    next = c;
                }
            }
            for (int i = 0; i < Old.Count; i++)
            {
                Drop(Old[i]);
            }
            Old.Clear();
            if (next != null && now - next.asked > AskAgain)
            {
                Ask(next);
            }
        }

        private static void Ask(TvCopy c)
        {
            c.asked = Time.unscaledTime;
            LifeNet.Instance?.WantVideo(c.id, c.got);
        }

        private static void Checked(TvCopy c)
        {
            bool good = c.check.Result == c.hash;
            c.check = null;
            try
            {
                if (c.checksPart && good)
                {
                    File.Delete(c.file);
                    File.Move(c.part, c.file);
                }
                if (good)
                {
                    File.SetLastWriteTimeUtc(c.file, DateTime.UtcNow);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Another window of the game uses the same file: that one is as good.
                good = File.Exists(c.file);
            }
            if (!good)
            {
                TvMedia.Remove(c.checksPart ? c.part : c.file);
                c.failed = c.checksPart;
                c.got = 0;
            }
            c.checksPart = false;
            c.ready = good;
        }

        internal static void OnPart(long id, long from, byte[] data)
        {
            if (data == null || data.Length == 0 || !Copies.TryGetValue(id, out TvCopy c) || c.ready || c.failed || c.check != null || from != c.got || from + data.Length > c.bytes)
            {
                return;
            }
            try
            {
                c.stream = c.stream ?? new FileStream(c.part, FileMode.Create, FileAccess.Write, FileShare.Read);
                c.stream.Write(data, 0, data.Length);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("A video cannot be kept on this computer: " + e.GetType().Name);
                c.failed = true;
                return;
            }
            c.got += data.Length;
            c.asked = Time.unscaledTime;
            if (c.got == c.bytes)
            {
                c.stream.Dispose();
                c.stream = null;
                string part = c.part;
                c.checksPart = true;
                c.check = Task.Run(() => HashOf(part));
            }
            else if (c.got % LifeNet.VideoPiece == 0)
            {
                Ask(c);
            }
        }
    }
}
