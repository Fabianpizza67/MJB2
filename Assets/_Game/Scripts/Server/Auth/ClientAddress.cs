using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace CityGame.Server
{
    /// <summary>
    /// Finds the real address of an HTTP client behind nginx. The forwarding headers are believed only when the
    /// connection itself comes from a trusted proxy; from anyone else they are ignored because anyone can send them.
    /// </summary>
    public static class ClientAddress
    {
        /// <summary>One spelling per address (IPv4-mapped IPv6 becomes IPv4), or null when it is not an IP address.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }
            text = text.Trim();
            // "1.2.3.4:5678" and "[::1]:5678" are addresses with a port.
            if (text[0] == '[')
            {
                int end = text.IndexOf(']');
                text = end > 0 ? text.Substring(1, end - 1) : text;
            }
            else if (text.IndexOf(':') == text.LastIndexOf(':') && text.IndexOf(':') > 0)
            {
                text = text.Substring(0, text.IndexOf(':'));
            }
            bool looksRight = text.IndexOf(':') >= 0 || text.Split('.').Length == 4;
            return looksRight && IPAddress.TryParse(text, out IPAddress address) ? Normalize(address) : null;
        }

        public static string Normalize(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }
            else if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0)
            {
                address = new IPAddress(address.GetAddressBytes());
            }
            return address.ToString();
        }

        /// <summary>
        /// The client's address. With a trusted proxy: the right-most X-Forwarded-For entry that is not a trusted
        /// proxy itself (entries further left were supplied by the client), else X-Real-IP, else the socket.
        /// </summary>
        public static string Resolve(IPAddress socketAddress, string forwardedFor, string realIp, IReadOnlyList<string> trustedProxies)
        {
            string socket = Normalize(socketAddress);
            if (!IsTrusted(socket, trustedProxies))
            {
                return socket;
            }
            if (!string.IsNullOrEmpty(forwardedFor))
            {
                string[] hops = forwardedFor.Split(',');
                for (int i = hops.Length - 1; i >= 0; i--)
                {
                    string hop = Normalize(hops[i]);
                    if (hop == null)
                    {
                        break;
                    }
                    if (!IsTrusted(hop, trustedProxies))
                    {
                        return hop;
                    }
                }
            }
            return Normalize(realIp) ?? socket;
        }

        public static bool IsTrusted(string normalized, IReadOnlyList<string> trustedProxies)
        {
            for (int i = 0; trustedProxies != null && i < trustedProxies.Count; i++)
            {
                if (trustedProxies[i] == normalized)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Key for rate limits: IPv6 users own a whole /64, so they are counted per /64.</summary>
        public static string LimitKey(string normalized)
        {
            if (!IPAddress.TryParse(normalized, out IPAddress address) || address.AddressFamily != AddressFamily.InterNetworkV6)
            {
                return normalized;
            }
            byte[] bytes = address.GetAddressBytes();
            Array.Clear(bytes, 8, 8);
            return new IPAddress(bytes) + "/64";
        }

        /// <summary>For the admin log, which is kept longer than addresses may be: without the last part.</summary>
        public static string Masked(string address)
        {
            int cut = address.LastIndexOfAny(new[] { '.', ':' });
            return cut > 0 ? address.Substring(0, cut + 1) + "x" : "x";
        }
    }
}
