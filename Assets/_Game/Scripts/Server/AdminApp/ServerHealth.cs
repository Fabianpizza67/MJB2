using System;
using System.Globalization;
using System.IO;

namespace CityGame.Server
{
    /// <summary>How the server is doing: time between ticks over the last minute, memory and disk. Ticks are counted on the game thread.</summary>
    public sealed class ServerHealth
    {
        private const float WindowSeconds = 60f;

        private float window;
        private float worst;
        private int ticks;
        private float lastAverage;
        private float lastWorst;

        /// <summary>Milliseconds between two ticks, in the last whole minute (or since the start).</summary>
        public float AverageTickMs => lastAverage > 0f || ticks == 0 ? lastAverage : window * 1000f / ticks;

        public float WorstTickMs => lastWorst > 0f ? Math.Max(lastWorst, worst) : worst;

        /// <summary>Game thread, every tick.</summary>
        public void Tick(float seconds)
        {
            window += seconds;
            ticks++;
            worst = Math.Max(worst, seconds * 1000f);
            if (window >= WindowSeconds)
            {
                lastAverage = window * 1000f / ticks;
                lastWorst = worst;
                window = 0f;
                worst = 0f;
                ticks = 0;
            }
        }

        /// <summary>Megabytes this program uses, and what the machine has and has left. 0 = not known (only Linux tells).</summary>
        public static void Memory(out long usedMb, out long totalMb, out long freeMb)
        {
            usedMb = ReadKilobytes("/proc/self/status", "VmRSS:") / 1024;
            totalMb = ReadKilobytes("/proc/meminfo", "MemTotal:") / 1024;
            freeMb = ReadKilobytes("/proc/meminfo", "MemAvailable:") / 1024;
        }

        /// <summary>Megabytes on the disk this folder is on. 0 = not known.</summary>
        public static void Disk(string folder, out long freeMb, out long totalMb)
        {
            freeMb = 0;
            totalMb = 0;
            try
            {
                DriveInfo drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder)));
                freeMb = drive.AvailableFreeSpace / (1024 * 1024);
                totalMb = drive.TotalSize / (1024 * 1024);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                // Shown as unknown.
            }
        }

        private static long ReadKilobytes(string file, string label)
        {
            try
            {
                if (!File.Exists(file))
                {
                    return 0;
                }
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i].StartsWith(label, StringComparison.Ordinal))
                    {
                        string number = lines[i].Substring(label.Length).Replace("kB", string.Empty).Trim();
                        return long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out long value) ? value : 0;
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Shown as unknown.
            }
            return 0;
        }
    }
}
