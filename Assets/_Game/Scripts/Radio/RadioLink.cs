using System;
using System.Text;

namespace CityGame.Radio
{
    /// <summary>What a link turned out to be, judged by its first bytes and by what the server calls it.</summary>
    public enum LinkKind : byte
    {
        NeedsMore = 0,
        Mp3 = 1,
        Ogg = 2,
        Playlist = 3,
        Aac = 4,
        Hls = 5,
        Other = 6
    }

    /// <summary>The short messages on the car screen and the phone.</summary>
    public static class RadioTexts
    {
        public const string NotReachable = "Station not reachable";
        public const string Lost = "Connection lost";
        public const string NotSupported = "Format not supported";
        public const string NoAac = "Format not supported: AAC. Use an mp3 link.";
        public const string NoHls = "Format not supported: HLS. Use an mp3 link.";
        public const string NotSafe = "This link is not safe (http). Use an https link.";
    }

    /// <summary>Tells streams, files and playlists apart, and reads the first address out of a .pls or .m3u list.</summary>
    public static class RadioLink
    {
        /// <summary>After this many bytes it must be clear what it is.</summary>
        public const int SniffBytes = 16 * 1024;

        public static LinkKind Judge(string contentType, byte[] data, int count, bool all)
        {
            if (contentType == "audio/aac" || contentType == "audio/aacp" || contentType == "audio/x-aac" || contentType == "audio/mp4" || IsAdts(data, count) || Has(data, count, 4, "ftyp"))
            {
                return LinkKind.Aac;
            }
            if (Has(data, count, 0, "OggS"))
            {
                return LinkKind.Ogg;
            }
            if (Mp3Decoder.LooksLikeMp3(data, count))
            {
                return LinkKind.Mp3;
            }
            if (!all && count < SniffBytes)
            {
                return LinkKind.NeedsMore;
            }
            string text = IsText(data, count) ? Encoding.UTF8.GetString(data, 0, count).TrimStart('\uFEFF', ' ', '\r', '\n', '\t') : string.Empty;
            if (text.IndexOf("#EXT-X-", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return LinkKind.Hls;
            }
            if (text.Length == 0 || text[0] == '<')
            {
                return LinkKind.Other;
            }
            bool named = contentType == "audio/x-mpegurl" || contentType == "audio/mpegurl" || contentType == "audio/x-scpls" || contentType == "application/vnd.apple.mpegurl";
            return named || FirstAddress(text, null) != null ? LinkKind.Playlist : LinkKind.Other;
        }

        /// <summary>The first web address in a .pls or .m3u list, or null.</summary>
        /// <param name="from">Where the list itself came from, for addresses without a host.</param>
        public static Uri FirstAddress(string text, Uri from)
        {
            string[] lines = text.Split('\n');
            bool named = text.IndexOf("[playlist]", StringComparison.OrdinalIgnoreCase) >= 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim().TrimStart('\uFEFF');
                if (named)
                {
                    int equals = line.IndexOf('=');
                    if (equals < 0 || !line.StartsWith("File", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    line = line.Substring(equals + 1).Trim();
                }
                else if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }
                bool web = line.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || line.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
                if (web && Uri.TryCreate(line, UriKind.Absolute, out Uri whole))
                {
                    return whole;
                }
                if (!web && from != null && line.IndexOf(':') < 0 && Uri.TryCreate(from, line, out Uri part) && part.Scheme == from.Scheme)
                {
                    return part;
                }
            }
            return null;
        }

        /// <summary>AAC frames look almost like mp3 frames, but their "layer" is 0. Two in a row, so no mistake.</summary>
        private static bool IsAdts(byte[] data, int count)
        {
            if (!Adts(data, count, 0))
            {
                return false;
            }
            int length = (data[3] & 3) << 11 | data[4] << 3 | data[5] >> 5;
            return length > 7 && Adts(data, count, length);
        }

        private static bool Adts(byte[] data, int count, int at)
        {
            return at + 6 <= count && data[at] == 0xFF && (data[at + 1] & 0xF6) == 0xF0;
        }

        private static bool Has(byte[] data, int count, int at, string word)
        {
            if (at + word.Length > count)
            {
                return false;
            }
            for (int i = 0; i < word.Length; i++)
            {
                if (data[at + i] != word[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsText(byte[] data, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (data[i] < 9)
                {
                    return false;
                }
            }
            return count > 0;
        }
    }
}
