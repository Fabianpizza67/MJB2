using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// force-feedback.log in the folder of the game's own log: every step and error of force feedback, so a player can send it. Starts new
    /// with each start of the game. Holds nothing about the player: no names, accounts, addresses or folders. Safe from any thread.
    /// </summary>
    public static class WheelForceLog
    {
        public const string FileName = "force-feedback.log";
        private const int MostLines = 4000;
        private const int Kept = 14;

        private static readonly object Gate = new object();
        private static readonly string[] Recent = new string[Kept];
        private static string path;
        private static string last;
        private static int lines;

        /// <summary>The full path, for the page in the game.</summary>
        public static string FilePath => path ?? string.Empty;

        /// <summary>Call on the main thread before anything is written.</summary>
        public static void Open()
        {
            if (path != null)
            {
                return;
            }
            string head = "Force feedback log of " + Application.productName + " " + Application.version + ", " + SystemInfo.operatingSystem + ", Unity " + Application.unityVersion
                + (Application.isEditor ? " (editor)" : string.Empty) + ", " + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            lock (Gate)
            {
                path = Path.Combine(Application.persistentDataPath, FileName);
                Store(head + Environment.NewLine, false);
            }
        }

        public static void Write(string line)
        {
            lock (Gate)
            {
                // The same message every few seconds (a wheel that stays away) is written once.
                if (line == last || lines >= MostLines)
                {
                    return;
                }
                last = line;
                Recent[lines % Kept] = line;
                lines++;
                if (path != null)
                {
                    Store(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + "  " + line + Environment.NewLine, true);
                }
            }
        }

        /// <summary>One step and what DirectInput answered.</summary>
        public static void Result(string step, int result)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            Write((result < 0 ? "FAILED  " : "ok      ") + step + ": " + DirectInputErrors.Name(result));
#else
            Write((result < 0 ? "FAILED  " : "ok      ") + step + ": " + result.ToString("X8"));
#endif
        }

        public static string Ids(int vendor, int product)
        {
            return vendor == 0 && product == 0 ? "USB ids unknown" : "USB " + vendor.ToString("X4") + ":" + product.ToString("X4");
        }

        /// <summary>The newest lines, for the page in the game.</summary>
        public static void AppendRecent(StringBuilder text)
        {
            lock (Gate)
            {
                for (int i = Mathf.Max(0, lines - Kept); i < lines; i++)
                {
                    text.Append("  ").Append(Recent[i % Kept]).Append('\n');
                }
            }
        }

        private static void Store(string text, bool append)
        {
            try
            {
                if (append)
                {
                    File.AppendAllText(path, text);
                }
                else
                {
                    File.WriteAllText(path, text);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // A log that cannot be written must not stop the forces; the page in the game still shows the newest lines.
                lines = Mathf.Max(lines, 0);
            }
        }
    }
}
