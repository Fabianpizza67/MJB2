using System;
using System.Globalization;

namespace CityGame.Phones.UI
{
    /// <summary>Times on the phone. Texts, calls and payments use the player's own clock; only the status bar shows the time in the city.</summary>
    public static class PhoneFormat
    {
        public static string When(long unix)
        {
            return When(unix, DateTime.Now);
        }

        public static string When(long unix, DateTime now)
        {
            DateTime at = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime;
            string time = at.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (at.Date == now.Date)
            {
                return time;
            }
            return at.ToString(at.Year == now.Year ? "d MMM" : "d MMM yyyy", CultureInfo.InvariantCulture) + " " + time;
        }

        public static string Length(int seconds)
        {
            return (seconds / 60).ToString(CultureInfo.InvariantCulture) + ":" + (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>The first line of a text, cut short for a list.</summary>
        public static string Line(string text, int max)
        {
            int end = text.IndexOf('\n');
            string line = end >= 0 ? text.Substring(0, end) : text;
            return line.Length > max ? line.Substring(0, char.IsHighSurrogate(line[max - 1]) ? max - 1 : max) + "..." : line;
        }
    }
}
