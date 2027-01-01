using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace CityGame.Radio
{
    /// <summary>The server answered, but not with something that can be read (404, too many redirects, not http).</summary>
    public sealed class WebAnswerException : IOException
    {
        public WebAnswerException(string message, int status) : base(message)
        {
            Status = status;
        }

        public int Status { get; }
    }

    /// <summary>
    /// One GET request over its own socket, for radio streams and game updates. Unity's own web requests cannot play something without a
    /// length, and .NET's keep connections alive after use; here <see cref="Close"/> ends everything at once, from any thread.
    /// Understands redirects, "ICY 200 OK" (old radio servers), chunked answers and a length. Use it on a background thread: it waits.
    /// </summary>
    public sealed class WebConnection : IDisposable
    {
        private const int MaxHeaderBytes = 32 * 1024;
        private const string Agent = "GameRadio/1.0";

        private readonly object gate = new object();
        private readonly Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly byte[] one = new byte[1];
        private Socket socket;
        private Stream stream;
        private bool closed;
        private bool chunked;
        private long left = -1;
        private static int openSockets;

        /// <summary>Sockets that are open now, of all connections (for tests).</summary>
        public static int OpenSockets => Volatile.Read(ref openSockets);

        /// <summary>How often the server may send this on to another address.</summary>
        public int MostRedirects = 6;

        /// <summary>Asked for every number that a name has, before anything is connected, also after a redirect. One that is not allowed stops everything: a name must not
        /// have a public and a private number. What was asked is what is connected to, so the name cannot change in between.</summary>
        public Func<IPAddress, bool> MayConnect;

        public int Status { get; private set; }

        /// <summary>Where the data really comes from, after redirects.</summary>
        public Uri Address { get; private set; }

        /// <summary>Bytes of the body, or -1 when the server does not say (live radio).</summary>
        public long Length { get; private set; } = -1;

        public string ContentType => Header("Content-Type").Split(';')[0].Trim().ToLowerInvariant();

        public string Header(string name)
        {
            return headers.TryGetValue(name, out string value) ? value : string.Empty;
        }

        /// <summary>Connects and reads the headers. Throws an IOException, SocketException or AuthenticationException when that does not work.</summary>
        /// <param name="allowed">Asked for every address, also after a redirect. Null allows all http(s) addresses.</param>
        public void Open(Uri address, long fromByte = 0, Func<Uri, bool> allowed = null)
        {
            for (int i = 0; i <= MostRedirects; i++)
            {
                if (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps || allowed != null && !allowed(address))
                {
                    throw new WebAnswerException("address not allowed", 0);
                }
                Address = address;
                Connect(address);
                Send(address, fromByte);
                ReadHead();
                if (Status >= 300 && Status < 400 && Header("Location").Length > 0)
                {
                    if (!Uri.TryCreate(address, Header("Location"), out address))
                    {
                        throw new WebAnswerException("bad redirect", Status);
                    }
                    Drop();
                    continue;
                }
                if (Status != 200 && Status != 206)
                {
                    throw new WebAnswerException("status " + Status, Status);
                }
                return;
            }
            throw new WebAnswerException("too many redirects", Status);
        }

        private void Connect(Uri address)
        {
            IPAddress[] found = IPAddress.TryParse(address.DnsSafeHost, out IPAddress literal) ? new[] { literal } : Dns.GetHostAddresses(address.DnsSafeHost);
            if (MayConnect != null && !Array.TrueForAll(found, a => MayConnect(a)))
            {
                throw new WebAnswerException("address not allowed", 0);
            }
            // IPv4 first: on a computer with broken IPv6 the other order waits for nothing.
            Array.Sort(found, (a, b) => (a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1) - (b.AddressFamily == AddressFamily.InterNetwork ? 0 : 1));
            SocketException problem = null;
            for (int i = 0; i < found.Length; i++)
            {
                Socket next = new Socket(found[i].AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                lock (gate)
                {
                    if (closed)
                    {
                        next.Dispose();
                        throw new IOException("closed");
                    }
                    socket = next;
                    Interlocked.Increment(ref openSockets);
                }
                try
                {
                    next.Connect(found[i], address.Port);
                    problem = null;
                    break;
                }
                catch (SocketException e)
                {
                    problem = e;
                    Drop();
                }
            }
            if (problem != null || found.Length == 0)
            {
                throw problem ?? new SocketException((int)SocketError.HostNotFound);
            }
            Stream plain = new NetworkStream(socket, false);
            if (address.Scheme == Uri.UriSchemeHttps)
            {
                SslStream safe = new SslStream(plain, false);
                stream = safe;
                safe.AuthenticateAsClient(address.DnsSafeHost);
            }
            else
            {
                stream = plain;
            }
        }

        private void Send(Uri address, long fromByte)
        {
            string text = "GET " + address.PathAndQuery + " HTTP/1.1\r\nHost: " + (address.IsDefaultPort ? address.Host : address.Host + ":" + address.Port)
                + "\r\nUser-Agent: " + Agent + "\r\nAccept: */*\r\nIcy-MetaData: 0\r\nConnection: close\r\n"
                + (fromByte > 0 ? "Range: bytes=" + fromByte + "-\r\n" : string.Empty) + "\r\n";
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
            // Headers are read in small steps; without this every byte would be a call into the system.
            stream = new BufferedStream(stream, 16 * 1024);
        }

        private void ReadHead()
        {
            headers.Clear();
            int budget = MaxHeaderBytes;
            string first = ReadLine(ref budget);
            string[] parts = first.Split(new[] { ' ' }, 3);
            bool known = parts[0].StartsWith("HTTP/", StringComparison.Ordinal) || parts[0] == "ICY";
            if (!known || parts.Length < 2 || !int.TryParse(parts[1], out int status))
            {
                throw new WebAnswerException("not http", 0);
            }
            Status = status;
            for (string line = ReadLine(ref budget); line.Length > 0; line = ReadLine(ref budget))
            {
                int colon = line.IndexOf(':');
                if (colon > 0)
                {
                    headers[line.Substring(0, colon).Trim()] = line.Substring(colon + 1).Trim();
                }
            }
            chunked = Header("Transfer-Encoding").IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0;
            Length = !chunked && long.TryParse(Header("Content-Length"), out long length) && length >= 0 ? length : -1;
            left = chunked ? 0 : Length;
        }

        private string ReadLine(ref int budget)
        {
            StringBuilder line = new StringBuilder();
            while (true)
            {
                if (stream.Read(one, 0, 1) == 0 || --budget < 0)
                {
                    throw new WebAnswerException("headers cut off", 0);
                }
                if (one[0] == '\n')
                {
                    return line.ToString();
                }
                if (one[0] != '\r')
                {
                    line.Append((char)one[0]);
                }
            }
        }

        /// <summary>Waits for data. 0 is the end.</summary>
        public int Read(byte[] buffer, int offset, int count)
        {
            if (chunked && left == 0 && !NextChunk() || left == 0)
            {
                return 0;
            }
            int read = stream.Read(buffer, offset, left > 0 ? (int)Math.Min(left, count) : count);
            if (left > 0)
            {
                left -= read;
                if (read == 0)
                {
                    throw new IOException("cut off");
                }
                if (chunked && left == 0)
                {
                    int budget = 16;
                    ReadLine(ref budget);
                }
            }
            return read;
        }

        private bool NextChunk()
        {
            int budget = 1024;
            string size = ReadLine(ref budget).Split(';')[0].Trim();
            if (!long.TryParse(size, System.Globalization.NumberStyles.HexNumber, null, out left) || left < 0)
            {
                throw new IOException("bad chunk");
            }
            chunked = left > 0;
            return left > 0;
        }

        private void Drop()
        {
            lock (gate)
            {
                // Only the socket: a TLS goodbye could wait for the network.
                if (socket != null)
                {
                    socket.Dispose();
                    socket = null;
                    Interlocked.Decrement(ref openSockets);
                }
            }
        }

        /// <summary>Ends the connection at once. A thread that waits in Open or Read gets an exception.</summary>
        public void Close()
        {
            lock (gate)
            {
                closed = true;
            }
            Drop();
        }

        public void Dispose()
        {
            Close();
        }
    }
}
