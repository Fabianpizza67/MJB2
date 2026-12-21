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
    /// The once-a-second lines are built in a character buffer with number helpers and written through one open file, so a running voice makes no
    /// garbage at all (only the events, a few strings when somebody starts or stops talking, do).
    /// </summary>
    public static class VoiceDiag
    {
        private const long MaxBytes = 256 * 1024;
        private const int LineSize = 1536;
        private const int ScreenSize = 6144;

        private static string path;
        private static long size;
        private static FileStream stream;
        private static readonly char[] Line = new char[LineSize];
        private static readonly byte[] Bytes = new byte[LineSize * 3 + 16];
        private static readonly char[] Screen = new char[ScreenSize];
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private static int length;
        private static int screenLength;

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

        public static void Info(string text)
        {
            Write("info  " + text);
        }

        public static void Error(string text)
        {
            Write("ERROR " + text);
        }

        /// <summary>One line with the time in front, written at once.</summary>
        public static void Write(string text)
        {
            Start();
            Add(text);
            Finish(false);
            Flush();
        }

        // ---------------------------------------------------------------- building a line without garbage

        /// <summary>Starts a line: the time and "stat  " in front.</summary>
        public static void Start()
        {
            length = 0;
            DateTime now = DateTime.Now;
            AddNumber(now.Year, 4);
            Add('-');
            AddNumber(now.Month, 2);
            Add('-');
            AddNumber(now.Day, 2);
            Add(' ');
            AddNumber(now.Hour, 2);
            Add(':');
            AddNumber(now.Minute, 2);
            Add(':');
            AddNumber(now.Second, 2);
            Add('.');
            AddNumber(now.Millisecond, 3);
            Add(' ');
        }

        public static void Add(char c)
        {
            if (length < LineSize)
            {
                Line[length++] = c;
            }
        }

        public static void Add(string text)
        {
            if (text == null)
            {
                return;
            }
            int count = Math.Min(text.Length, LineSize - length);
            text.CopyTo(0, Line, length, count);
            length += count;
        }

        public static void Add(long value)
        {
            if (value < 0)
            {
                Add('-');
                value = -value;
            }
            int digits = 1;
            for (long v = value; v >= 10; v /= 10)
            {
                digits++;
            }
            AddNumber(value, digits);
        }

        /// <summary>A number with a fixed number of decimals (rounded), for example 16.6 with 1 decimal.</summary>
        public static void Add(double value, int decimals)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                Add('-');
                return;
            }
            if (value < 0d)
            {
                Add('-');
                value = -value;
            }
            long scale = 1;
            for (int i = 0; i < decimals; i++)
            {
                scale *= 10;
            }
            long scaled = (long)(value * scale + 0.5d);
            Add(scaled / scale);
            if (decimals > 0)
            {
                Add('.');
                AddNumber(scaled % scale, decimals);
            }
        }

        private static void AddNumber(long value, int digits)
        {
            if (length + digits > LineSize)
            {
                return;
            }
            for (int i = digits - 1; i >= 0; i--)
            {
                Line[length + i] = (char)('0' + (int)(value % 10));
                value /= 10;
            }
            length += digits;
        }

        /// <summary>Ends the line: it goes into the file (and into the overlay when that is on, without the time).</summary>
        public static void Finish(bool toScreen = true)
        {
            Add('\n');
            if (toScreen && Overlay)
            {
                // The overlay shows the line without the time (24 characters) and without "stat  ".
                int from = Math.Min(length, 24 + 6);
                int count = Math.Min(length - from, ScreenSize - screenLength);
                Array.Copy(Line, from, Screen, screenLength, count);
                screenLength += count;
            }
            WriteLine();
        }

        /// <summary>Starts a block of lines for this second.</summary>
        public static void Begin()
        {
            screenLength = 0;
        }

        /// <summary>The block is complete: the overlay text is made (only when the overlay is on) and the file is flushed.</summary>
        public static void End()
        {
            if (Overlay)
            {
                OverlayText = new string(Screen, 0, screenLength);
            }
            Flush();
        }

        private static void WriteLine()
        {
            try
            {
                if (stream == null)
                {
                    stream = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite, 4096);
                    size = stream.Length;
                }
                if (size > MaxBytes)
                {
                    stream.Dispose();
                    stream = null;
                    string old = System.IO.Path.Combine(Application.persistentDataPath, Prefix + ".old.log");
                    File.Delete(old);
                    File.Move(Path, old);
                    size = 0;
                    stream = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite, 4096);
                }
                int count = Utf8.GetBytes(Line, 0, length, Bytes, 0);
                stream.Write(Bytes, 0, count);
                size += count;
            }
            catch (Exception)
            {
                // A log that cannot be written must never break the game.
                stream = null;
            }
        }

        private static void Flush()
        {
            try
            {
                stream?.Flush();
            }
            catch (Exception)
            {
                stream = null;
            }
        }
    }
}
