using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace CityGame.Updates
{
    /// <summary>
    /// The working folder of an update, inside the folder of the game so that everything stays on one disk, and unpacking of .zip and .tar.gz.
    /// Nothing in an archive can end up outside the folder it is unpacked in.
    /// </summary>
    public static class UpdateFiles
    {
        public const string WorkFolder = "update-work";
        public const string NewFolder = "new";
        public const string BackupFolder = "backup";
        public const string FailedMark = "failed.txt";
        private const int TarBlock = 512;

        public static string WorkOf(string install)
        {
            return Path.Combine(install, WorkFolder);
        }

        public static void TryDelete(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
                else if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Still in use: it is tried again at the next start.
            }
        }

        /// <summary>
        /// Moves a folder that was just written. Windows can refuse that for a moment while a virus scanner looks at the new files, so it is tried
        /// again for a few seconds. Not for the main thread.
        /// </summary>
        public static void MoveFolder(string from, string to)
        {
            for (int left = 50; ; left--)
            {
                try
                {
                    Directory.Move(from, to);
                    return;
                }
                catch (Exception e) when (left > 0 && Directory.Exists(from) && !Directory.Exists(to) && (e is IOException || e is UnauthorizedAccessException))
                {
                    System.Threading.Thread.Sleep(100);
                }
            }
        }

        public static void Unpack(string archive, string folder, Func<bool> cancelled)
        {
            Directory.CreateDirectory(folder);
            if (archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                UnpackZip(archive, folder, cancelled);
            }
            else
            {
                UnpackTarGz(archive, folder, cancelled);
            }
        }

        /// <summary>Where a name in an archive goes; throws for names that lead out of the folder.</summary>
        public static string Inside(string folder, string name)
        {
            string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(Path.Combine(root, name.Replace('\\', '/').Replace('/', Path.DirectorySeparatorChar)));
            if (!(full + Path.DirectorySeparatorChar).StartsWith(root, StringComparison.Ordinal))
            {
                throw new InvalidDataException("A name in the archive leads outside: " + name);
            }
            return full;
        }

        private static void UnpackZip(string archive, string folder, Func<bool> cancelled)
        {
            using (FileStream file = File.OpenRead(archive))
            using (ZipArchive zip = new ZipArchive(file, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    StopIf(cancelled);
                    string path = Inside(folder, entry.FullName);
                    if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
                    {
                        Directory.CreateDirectory(path);
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (Stream from = entry.Open())
                    using (FileStream to = File.Create(path))
                    {
                        from.CopyTo(to);
                    }
                }
            }
        }

        /// <summary>Plain files and folders are all that the Linux package has; links are refused.</summary>
        private static void UnpackTarGz(string archive, string folder, Func<bool> cancelled)
        {
            using (FileStream file = File.OpenRead(archive))
            using (GZipStream data = new GZipStream(file, CompressionMode.Decompress))
            {
                byte[] head = new byte[TarBlock];
                byte[] buffer = new byte[64 * 1024];
                string longName = null;
                while (true)
                {
                    StopIf(cancelled);
                    Fill(data, head, TarBlock);
                    if (head[0] == 0)
                    {
                        return;
                    }
                    long size = Convert.ToInt64(Text(head, 124, 12).Trim(), 8);
                    char kind = head[156] == 0 ? '0' : (char)head[156];
                    string name = longName ?? (Text(head, 345, 155).Length > 0 ? Text(head, 345, 155) + "/" : string.Empty) + Text(head, 0, 100);
                    longName = null;
                    if (kind == 'L')
                    {
                        if (size > 4096)
                        {
                            throw new InvalidDataException("name too long");
                        }
                        byte[] text = new byte[size];
                        Fill(data, text, (int)size);
                        longName = Encoding.UTF8.GetString(text).TrimEnd('\0');
                    }
                    else if (kind == '5')
                    {
                        Directory.CreateDirectory(Inside(folder, name));
                    }
                    else if (kind == '0')
                    {
                        string path = Inside(folder, name);
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        using (FileStream to = File.Create(path))
                        {
                            for (long left = size; left > 0;)
                            {
                                int part = (int)Math.Min(left, buffer.Length);
                                Fill(data, buffer, part);
                                to.Write(buffer, 0, part);
                                left -= part;
                            }
                        }
                    }
                    else
                    {
                        throw new InvalidDataException("unknown kind of entry: " + kind);
                    }
                    int padding = (int)((TarBlock - size % TarBlock) % TarBlock);
                    Fill(data, buffer, padding);
                }
            }
        }

        private static void StopIf(Func<bool> cancelled)
        {
            if (cancelled())
            {
                throw new UpdateCancelled();
            }
        }

        private static void Fill(Stream from, byte[] to, int count)
        {
            for (int at = 0; at < count;)
            {
                int read = from.Read(to, at, count - at);
                if (read == 0)
                {
                    throw new InvalidDataException("The archive is cut off.");
                }
                at += read;
            }
        }

        private static string Text(byte[] data, int at, int max)
        {
            int length = 0;
            while (length < max && data[at + length] != 0)
            {
                length++;
            }
            return Encoding.UTF8.GetString(data, at, length);
        }
    }
}
