#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;

namespace CityGame.Network.Server
{
    /// <summary>
    /// Reads command lines from standard input on a background thread. When there is no input (a service started
    /// without a console) the thread simply ends; on the VM standard input is a pipe that cityserver-console writes to.
    /// </summary>
    public static class ServerConsole
    {
        private static readonly ConcurrentQueue<string> Lines = new ConcurrentQueue<string>();
        private static bool started;

        public static void StartReading()
        {
            if (started)
            {
                return;
            }
            started = true;
            new Thread(Read) { IsBackground = true, Name = "CityConsole" }.Start();
        }

        public static bool TryNext(out string line)
        {
            return Lines.TryDequeue(out line);
        }

        private static void Read()
        {
            try
            {
                using (StreamReader reader = new StreamReader(Console.OpenStandardInput()))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        Lines.Enqueue(line);
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is ObjectDisposedException || e is UnauthorizedAccessException)
            {
                // No usable standard input: the in-game admin panel still works.
            }
        }
    }
}
#endif
