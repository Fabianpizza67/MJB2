using System;
using System.IO;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using CityGame.Radio;

namespace CityGame.Updates
{
    /// <summary>The player pressed Cancel.</summary>
    public sealed class UpdateCancelled : Exception
    {
    }

    /// <summary>Something went wrong that the player should read about.</summary>
    public sealed class UpdateProblem : Exception
    {
        public UpdateProblem(string message) : base(message)
        {
        }
    }

    /// <summary>Downloads one file to disk and checks its size and sha256 on the way. Half and wrong files are deleted. Use it on a background thread.</summary>
    public sealed class UpdateDownload
    {
        public const string Interrupted = "The download was interrupted. Check your internet connection and try again.";
        public const string Damaged = "The download was damaged and has been deleted. Please try again.";
        public const string NoSpace = "The download could not be saved. Is there enough space on the disk, and may the game write in its own folder?";
        private const int BufferBytes = 128 * 1024;
        private const int PatienceMs = 30000;

        private readonly object gate = new object();
        private readonly int patience;
        private WebConnection connection;
        private Timer watch;
        private int lastNews;
        private long received;
        private volatile bool cancelled;

        public UpdateDownload(int patienceMs = PatienceMs)
        {
            patience = patienceMs;
        }

        public long Received => Interlocked.Read(ref received);

        public bool Cancelled => cancelled;

        /// <summary>From any thread. The download ends with <see cref="UpdateCancelled"/>.</summary>
        public void Cancel()
        {
            cancelled = true;
            Close();
        }

        private void Close()
        {
            lock (gate)
            {
                connection?.Close();
            }
        }

        private WebConnection Open(Uri address, Func<Uri, bool> allowed)
        {
            WebConnection web = new WebConnection();
            lock (gate)
            {
                connection = web;
            }
            if (cancelled)
            {
                throw new UpdateCancelled();
            }
            Volatile.Write(ref lastNews, Environment.TickCount);
            watch = new Timer(_ =>
            {
                if (unchecked(Environment.TickCount - Volatile.Read(ref lastNews)) > patience)
                {
                    Close();
                }
            }, null, 250, 250);
            web.Open(address, 0L, allowed);
            return web;
        }

        private void End()
        {
            watch?.Dispose();
            watch = null;
            Close();
        }

        /// <summary>A small text, or an UpdateProblem.</summary>
        public string Text(Uri address, int maxBytes, Func<Uri, bool> allowed)
        {
            try
            {
                WebConnection web = Open(address, allowed);
                byte[] buffer = new byte[maxBytes];
                int count = 0;
                for (int read = 1; read > 0 && count < maxBytes; count += read)
                {
                    read = web.Read(buffer, count, maxBytes - count);
                }
                return Encoding.UTF8.GetString(buffer, 0, count).TrimStart('\uFEFF');
            }
            catch (Exception e) when (IsNetwork(e))
            {
                throw cancelled ? (Exception)new UpdateCancelled() : new UpdateProblem(Interrupted);
            }
            finally
            {
                End();
            }
        }

        public void ToFile(UpdatePackage package, string path, Func<Uri, bool> allowed)
        {
            bool good = false;
            try
            {
                string hash;
                using (FileStream file = Create(path))
                using (SHA256 sha = SHA256.Create())
                {
                    WebConnection web = Open(new Uri(package.url), allowed);
                    byte[] buffer = new byte[BufferBytes];
                    while (true)
                    {
                        int read = web.Read(buffer, 0, buffer.Length);
                        if (cancelled)
                        {
                            throw new UpdateCancelled();
                        }
                        if (read == 0)
                        {
                            break;
                        }
                        Volatile.Write(ref lastNews, Environment.TickCount);
                        Save(file, buffer, read);
                        sha.TransformBlock(buffer, 0, read, null, 0);
                        if (Interlocked.Add(ref received, read) > package.size)
                        {
                            throw new UpdateProblem(Damaged);
                        }
                    }
                    sha.TransformFinalBlock(buffer, 0, 0);
                    hash = BitConverter.ToString(sha.Hash).Replace("-", string.Empty);
                }
                if (Received < package.size)
                {
                    throw new UpdateProblem(Interrupted);
                }
                if (!string.Equals(hash, package.sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UpdateProblem(Damaged);
                }
                good = true;
            }
            catch (Exception e) when (IsNetwork(e))
            {
                throw cancelled ? (Exception)new UpdateCancelled() : new UpdateProblem(Interrupted);
            }
            finally
            {
                End();
                if (!good)
                {
                    UpdateFiles.TryDelete(path);
                }
            }
        }

        private static FileStream Create(string path)
        {
            try
            {
                return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new UpdateProblem(NoSpace);
            }
        }

        private static void Save(FileStream file, byte[] buffer, int count)
        {
            try
            {
                file.Write(buffer, 0, count);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Not a network problem, although it is the same kind of exception.
                throw new UpdateProblem(NoSpace);
            }
        }

        private static bool IsNetwork(Exception e)
        {
            return e is IOException || e is SocketException || e is ObjectDisposedException || e is AuthenticationException || e is InvalidOperationException || e is AggregateException || e is NullReferenceException;
        }
    }
}
