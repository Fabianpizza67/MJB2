using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;

namespace CityGame.Tv
{
    /// <summary>
    /// The folder on the server with the recordings and the web videos: files that never change after they are finished, so a backup only has to copy new ones. Recordings are
    /// recordings/12.show, videos videos/7.mp4. A file that is not finished ends with .part.
    /// </summary>
    public sealed class TvMedia
    {
        public const string RecordingEnding = ".show";
        private const string Unfinished = ".part";

        public readonly string folder;

        /// <summary>Free room on the disk in MB, below 0 when it is not known. The online server sets it.</summary>
        public Func<long> Free = () => -1;

        public TvMedia(string folder)
        {
            this.folder = folder;
            Directory.CreateDirectory(Recordings);
            Directory.CreateDirectory(Videos);
            Directory.CreateDirectory(Waiting);
        }

        private string Recordings => Path.Combine(folder, "recordings");
        private string Videos => Path.Combine(folder, "videos");

        /// <summary>Videos that an admin has not looked at yet. They stay out of the backups.</summary>
        private string Waiting => Path.Combine(folder, "waiting");

        public string RecordingFile(long id)
        {
            return Path.Combine(Recordings, id + RecordingEnding);
        }

        public string VideoFile(long id, string ending)
        {
            return Path.Combine(Videos, id + "." + ending);
        }

        public string WaitingFile(long id, string ending)
        {
            return Path.Combine(Waiting, id + "." + ending);
        }

        public static string PartOf(string file)
        {
            return file + Unfinished;
        }

        public static void Remove(string file)
        {
            try
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Life.LifeWorld.Log("Television: a file could not be deleted (" + e.GetType().Name + "): " + Path.GetFileName(file));
            }
        }

        /// <summary>At the start: what was not finished goes, and files that nothing belongs to any more when they are older than some days (the database can be an older copy).</summary>
        public void Tidy(HashSet<string> known, double orphanDays)
        {
            foreach (string part in new[] { Recordings, Videos, Waiting })
            {
                foreach (string file in Directory.GetFiles(part))
                {
                    if (file.EndsWith(Unfinished, StringComparison.Ordinal) || !known.Contains(Path.GetFullPath(file)) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(file)).TotalDays >= orphanDays)
                    {
                        Remove(file);
                    }
                }
            }
        }

        /// <summary>The highest number that a file has here, also of files that the database does not know (it can be an older copy). New ones never get a number that is used.</summary>
        public long Highest(bool recordings)
        {
            long most = 0;
            foreach (string part in recordings ? new[] { Recordings } : new[] { Videos, Waiting })
            {
                foreach (string file in Directory.GetFiles(part))
                {
                    most = Math.Max(most, long.TryParse(Path.GetFileName(file).Split('.')[0], out long id) ? id : 0);
                }
            }
            return most;
        }

        public static string HashOf(string file)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(file))
            {
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
            }
        }
    }
}
