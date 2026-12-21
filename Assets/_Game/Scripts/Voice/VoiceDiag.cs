using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CityGame.Voice
{
    /// <summary>
    /// The voice diagnostics: a small log file (voice.log, next to the other game logs, it rotates at 256 KB into voice.old.log) and the text of the
    /// on-screen overlay. Written once per second while the microphone or somebody's voice is active, and for starts, stops and errors.
    /// Players can send the file when something sounds wrong.
    /// </summary>
    public static class VoiceDiag
    {
        private const long MaxBytes = 256 * 1024;

        private static string path;
        private static long size;
        private static readonly StringBuilder Text = new StringBuilder(1024);
        private static readonly StringBuilder Screen = new StringBuilder(1024);

        /// <summary>The editor and test clients write voice-test.log, so a player's own voice.log is never mixed up with (or pushed out by) test runs.</summary>
        private static string Prefix => Application.isEditor || CityGame.Core.HeadlessMode.Active ? "voice-test" : "voice";

        /// <summary>The overlay is on (off by default; the key is "Voice diagnostics" in the controls).</summary>
        public static bool Overlay;

        /// <summary>The text of the overlay, rebuilt once per second.</summary>
        public static string OverlayText { get; private set; } = string.Empty;

        /// <summary>Where the log is.</summary>
        public static string Path
        {
            get
            {
                if (path == null)
                {
                    path = System.IO.Path.Combine(Application.persistentDataPath, Prefix + ".log");
                }
                return path;
            }
        }

        public static void Info(string line)
        {
            Write("info  " + line);
        }

        public static void Error(string line)
        {
            Write("ERROR " + line);
        }

        public static void Write(string line)
        {
            try
            {
                string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + line + "\n";
                if (size > MaxBytes)
                {
                    string old = System.IO.Path.Combine(Application.persistentDataPath, Prefix + ".old.log");
                    File.Delete(old);
                    File.Move(Path, old);
                    size = 0;
                }
                File.AppendAllText(Path, text);
                size += text.Length;
            }
            catch (Exception)
            {
                // A log that cannot be written must never break the game.
            }
        }

        /// <summary>Starts a block of lines for this second.</summary>
        public static void Begin()
        {
            Text.Length = 0;
            Screen.Length = 0;
        }

        /// <summary>One line: written to the log (with the time) and shown in the overlay.</summary>
        public static void Line(string line)
        {
            Text.Append(line).Append('\n');
            Screen.Append(line).Append('\n');
        }

        public static void End()
        {
            OverlayText = Screen.ToString();
            if (Text.Length > 0)
            {
                string[] lines = Text.ToString().TrimEnd('\n').Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    Write("stat  " + lines[i]);
                }
            }
        }
    }
}
