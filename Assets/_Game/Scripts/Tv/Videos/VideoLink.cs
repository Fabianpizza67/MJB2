using System;
using System.Net;
using System.Net.Sockets;

namespace CityGame.Tv.Videos
{
    /// <summary>
    /// Which links and which addresses the server may ever connect to for a web video. Only https on its normal port, only names, and only addresses on the public
    /// internet: never the server itself, the network it stands in, or the services of a cloud provider.
    /// </summary>
    public static class VideoLink
    {
        public const int Longest = 500;

        private static readonly string[] InsideNames = { "localhost", "local", "localdomain", "internal", "intranet", "lan", "home", "corp", "private", "arpa", "test", "invalid", "example", "onion" };

        /// <summary>What is wrong with a link, or null with the address. Nothing is looked up here.</summary>
        public static string WhyNot(string text, out Uri address)
        {
            address = null;
            string link = (text ?? string.Empty).Trim();
            if (link.Length == 0)
            {
                return "Paste the link of a video file first.";
            }
            if (link.Length > Longest)
            {
                return "That link is too long.";
            }
            for (int i = 0; i < link.Length; i++)
            {
                if (link[i] <= ' ' || link[i] > '~' || link[i] == '\\')
                {
                    return "That is not a link. It has to begin with https:// and have no spaces.";
                }
            }
            if (!link.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || !Uri.TryCreate(link, UriKind.Absolute, out Uri found))
            {
                return "That is not a link that works here. It has to begin with https://";
            }
            if (!MayAsk(found))
            {
                return "That address is not allowed. Use the normal link of a video file on a website.";
            }
            address = found;
            return null;
        }

        /// <summary>Also asked for every address that a website sends on to.</summary>
        public static bool MayAsk(Uri a)
        {
            if (a.Scheme != Uri.UriSchemeHttps || a.Port != 443 || a.UserInfo.Length > 0 || a.HostNameType != UriHostNameType.Dns || a.AbsoluteUri.Length > Longest * 4)
            {
                return false;
            }
            string host = a.DnsSafeHost.TrimEnd('.').ToLowerInvariant();
            int dot = host.LastIndexOf('.');
            if (dot <= 0 || IPAddress.TryParse(host, out _))
            {
                return false;
            }
            string last = host.Substring(dot + 1);
            bool letters = false;
            for (int i = 0; i < last.Length; i++)
            {
                letters |= char.IsLetter(last[i]);
            }
            return letters && Array.IndexOf(InsideNames, last) < 0;
        }

        /// <summary>An address on the public internet. Everything that is set apart for something else is not.</summary>
        public static bool IsPublic(IPAddress a)
        {
            if (a.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (a.IsIPv4MappedToIPv6)
                {
                    return IsPublic(a.MapToIPv4());
                }
                byte[] s = a.GetAddressBytes();
                // Only 2000::/3 is given out. In it are also old ways to wrap an IPv4 address, and addresses for examples.
                bool given = (s[0] & 0xE0) == 0x20;
                bool special = s[0] == 0x20 && s[1] == 0x01 && s[2] < 0x02 || s[0] == 0x20 && s[1] == 0x01 && s[2] == 0x0D && s[3] == 0xB8 || s[0] == 0x20 && s[1] == 0x02 || s[0] == 0x3F && s[1] == 0xFF && s[2] < 0x10;
                return given && !special;
            }
            if (a.AddressFamily != AddressFamily.InterNetwork)
            {
                return false;
            }
            byte[] b = a.GetAddressBytes();
            switch (b[0])
            {
                case 0:
                case 10:
                case 127:
                    return false;
                case 100: return b[1] < 64 || b[1] > 127;
                case 169: return b[1] != 254;
                case 172: return b[1] < 16 || b[1] > 31;
                case 192: return b[1] != 168 && !(b[1] == 0 && (b[2] == 0 || b[2] == 2)) && !(b[1] == 88 && b[2] == 99);
                case 198: return b[1] != 18 && b[1] != 19 && !(b[1] == 51 && b[2] == 100);
                case 203: return !(b[1] == 0 && b[2] == 113);
                default: return b[0] < 224;
            }
        }
    }
}
