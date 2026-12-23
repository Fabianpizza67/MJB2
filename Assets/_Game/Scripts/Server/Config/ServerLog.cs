using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace CityGame.Server
{
    /// <summary>
    /// The server's log: one line per event to the console (journald on the VM) and to a file per day.
    /// Never pass passwords, tokens, email addresses or player IP addresses to it; addresses belong in login_log,
    /// which is cleaned up on a schedule.
    /// </summary>
    public static class ServerLog
    {
        private static readonly object Gate = new object();
        private static string folder;
        private static int keepDays;
        private static string currentDay;
        private static StreamWriter writer;
        private static bool hooked;
        private const int ProblemsKept = 20;
        private static readonly Queue<string> Recent = new Queue<string>();
        private static int errors;
        private static int warnings;

        /// <summary>Errors and warnings in the log since the server started.</summary>
        public static int ErrorCount => Volatile.Read(ref errors);
        public static int WarningCount => Volatile.Read(ref warnings);

        /// <summary>Starts the daily file and also records Unity's own warnings and errors in it.</summary>
        public static void Open(string logFolder, int daysToKeep)
        {
            lock (Gate)
            {
                folder = logFolder;
                keepDays = daysToKeep;
                currentDay = null;
                if (!hooked)
                {
                    hooked = true;
                    Application.logMessageReceivedThreaded += OnUnityLog;
                }
            }
        }

        public static void Close()
        {
            lock (Gate)
            {
                if (hooked)
                {
                    Application.logMessageReceivedThreaded -= OnUnityLog;
                    hooked = false;
                }
                writer?.Dispose();
                writer = null;
                folder = null;
            }
        }

        public static void Info(string text)
        {
            Debug.Log("[Server] " + Clean(text));
        }

        public static void Warning(string text)
        {
            Debug.LogWarning("[Server] " + Clean(text));
        }

        /// <summary>Self-tests that break the store on purpose set this: their errors are logged as plain lines marked "expected".</summary>
        public static volatile bool ExpectErrors;

        public static void Error(string text)
        {
            if (ExpectErrors)
            {
                Debug.Log("[Server] (expected in this test) " + Clean(text));
                return;
            }
            Debug.LogError("[Server] " + Clean(text));
        }

        /// <summary>One line only: control characters could fake extra log lines.</summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            StringBuilder builder = null;
            for (int i = 0; i < text.Length; i++)
            {
                if (!char.IsControl(text[i]))
                {
                    continue;
                }
                builder = builder ?? new StringBuilder(text);
                builder[i] = ' ';
            }
            return builder != null ? builder.ToString() : text;
        }

        /// <summary>The last errors and warnings, newest first.</summary>
        public static List<string> RecentProblems()
        {
            lock (Gate)
            {
                List<string> lines = new List<string>(Recent);
                lines.Reverse();
                return lines;
            }
        }

        private static void Count(string message, LogType type)
        {
            if (type == LogType.Warning)
            {
                warnings++;
            }
            else
            {
                errors++;
            }
            if (Recent.Count >= ProblemsKept)
            {
                Recent.Dequeue();
            }
            Recent.Enqueue(DateTime.UtcNow.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC  " + Clean(message.Length > 300 ? message.Substring(0, 300) : message));
        }

        private static void OnUnityLog(string message, string stackTrace, LogType type)
        {
            lock (Gate)
            {
                if (type != LogType.Log)
                {
                    Count(message, type);
                }
                if (folder == null)
                {
                    return;
                }
                try
                {
                    DateTime now = DateTime.UtcNow;
                    string day = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
                    if (day != currentDay)
                    {
                        Roll(day, now);
                    }
                    writer.Write(now.ToString("HH:mm:ss'Z' ", CultureInfo.InvariantCulture));
                    writer.Write(type);
                    writer.Write(' ');
                    writer.WriteLine(message);
                    if (type == LogType.Exception)
                    {
                        writer.WriteLine(stackTrace);
                    }
                    writer.Flush();
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    // A full or read-only disk must not take the game down; the console still has everything.
                    folder = null;
                    Console.Error.WriteLine("Server log file disabled: " + e.Message);
                }
            }
        }

        private static void Roll(string day, DateTime now)
        {
            writer?.Dispose();
            writer = null;
            Directory.CreateDirectory(folder);
            writer = new StreamWriter(new FileStream(Path.Combine(folder, "server-" + day + ".log"), FileMode.Append,
                FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false));
            currentDay = day;
            string[] files = Directory.GetFiles(folder, "server-*.log");
            for (int i = 0; i < files.Length; i++)
            {
                if (File.GetLastWriteTimeUtc(files[i]) < now.AddDays(-keepDays))
                {
                    File.Delete(files[i]);
                }
            }
        }
    }
}
