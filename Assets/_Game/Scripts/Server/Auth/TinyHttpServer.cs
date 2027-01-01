using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace CityGame.Server
{
    public sealed class HttpRequest
    {
        public string method;
        public string path;
        public string body = string.Empty;

        /// <summary>The address of the machine that really opened the connection (the proxy, usually).</summary>
        public IPAddress remote;

        public readonly Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string Header(string name)
        {
            return headers.TryGetValue(name, out string value) ? value : null;
        }
    }

    public struct HttpReply
    {
        public int status;
        public string json;

        /// <summary>Instead of text: a piece of a file.</summary>
        public byte[] data;

        public HttpReply(int status, string json)
        {
            this.status = status;
            this.json = json;
            data = null;
        }

        public HttpReply(byte[] data)
        {
            status = 200;
            json = string.Empty;
            this.data = data;
        }
    }

    /// <summary>
    /// A deliberately small HTTP server for the auth API: one request per connection, small bodies only, a hard
    /// time limit per request and a fixed number of threads. Used instead of HttpListener because that has no size
    /// and time limits in Mono and refuses requests whose Host header (set by nginx) is not its own address.
    /// </summary>
    public sealed class TinyHttpServer : IDisposable
    {
        public const int MaxHeaderBytes = 8192;
        public const int MaxBodyBytes = 4096;
        private const int RequestTimeoutMs = 5000;
        private const int Workers = 6;
        private const int MaxQueued = 64;

        private readonly TcpListener listener;
        private readonly Func<HttpRequest, HttpReply> handler;
        private readonly BlockingCollection<TcpClient> queue = new BlockingCollection<TcpClient>(MaxQueued);
        private volatile bool stopping;

        public TinyHttpServer(IPEndPoint endPoint, Func<HttpRequest, HttpReply> handler)
        {
            listener = new TcpListener(endPoint);
            this.handler = handler;
        }

        /// <summary>The port actually in use (tests ask for port 0).</summary>
        public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

        public void Start()
        {
            listener.Start(MaxQueued);
            new Thread(Accept) { IsBackground = true, Name = "CityAuthAccept" }.Start();
            for (int i = 0; i < Workers; i++)
            {
                new Thread(Work) { IsBackground = true, Name = "CityAuthWorker" + i }.Start();
            }
        }

        public void Dispose()
        {
            if (stopping)
            {
                return;
            }
            stopping = true;
            listener.Stop();
            queue.CompleteAdding();
        }

        private void Accept()
        {
            while (!stopping)
            {
                TcpClient client = null;
                try
                {
                    client = listener.AcceptTcpClient();
                    if (!queue.TryAdd(client))
                    {
                        client.Close();
                    }
                }
                catch (Exception e) when (e is SocketException || e is ObjectDisposedException || e is InvalidOperationException)
                {
                    client?.Close();
                    if (!stopping)
                    {
                        Thread.Sleep(50);
                    }
                }
            }
        }

        private void Work()
        {
            foreach (TcpClient client in queue.GetConsumingEnumerable())
            {
                try
                {
                    using (client)
                    {
                        Serve(client);
                    }
                }
                catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException)
                {
                    // The other side hung up.
                }
                catch (Exception e)
                {
                    // Only the type: the message could quote the request.
                    ServerLog.Error("Auth request failed: " + e.GetType().Name + ".");
                }
            }
        }

        private void Serve(TcpClient client)
        {
            client.NoDelay = true;
            client.SendTimeout = RequestTimeoutMs;
            NetworkStream stream = client.GetStream();
            int status = Read(client, stream, out HttpRequest request);
            if (status == 0)
            {
                return;
            }
            HttpReply reply;
            if (status != 200)
            {
                reply = new HttpReply(status, "{\"ok\":false,\"code\":\"bad_request\",\"message\":\"Bad request.\"}");
            }
            else
            {
                try
                {
                    reply = handler(request);
                }
                catch (Exception e)
                {
                    ServerLog.Error("Auth request failed: " + e.GetType().Name + ".");
                    reply = new HttpReply(500, "{\"ok\":false,\"code\":\"unavailable\",\"message\":\"Server error.\"}");
                }
            }
            byte[] body = reply.data ?? Encoding.UTF8.GetBytes(reply.json);
            byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + reply.status.ToString(CultureInfo.InvariantCulture) + " " + Reason(reply.status)
                + "\r\nContent-Type: " + (reply.data != null ? "application/octet-stream" : "application/json; charset=utf-8") + "\r\nContent-Length: " + body.Length.ToString(CultureInfo.InvariantCulture)
                + "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
            stream.Write(head, 0, head.Length);
            stream.Write(body, 0, body.Length);
            client.Client.Shutdown(SocketShutdown.Send);
        }

        /// <summary>Reads one request. Returns 200, an error status, or 0 when the client went away.</summary>
        private static int Read(TcpClient client, NetworkStream stream, out HttpRequest request)
        {
            request = new HttpRequest { remote = ((IPEndPoint)client.Client.RemoteEndPoint).Address };
            DateTime end = DateTime.UtcNow.AddMilliseconds(RequestTimeoutMs);
            byte[] buffer = new byte[MaxHeaderBytes + MaxBodyBytes];
            int length = 0;
            int headerEnd = -1;
            while (headerEnd < 0)
            {
                int limit = Math.Min(buffer.Length, MaxHeaderBytes);
                if (length >= limit)
                {
                    return 431;
                }
                int read = ReadSome(stream, buffer, length, limit - length, end);
                if (read <= 0)
                {
                    return 0;
                }
                headerEnd = FindHeaderEnd(buffer, Math.Max(0, length - 3), length + read);
                length += read;
            }

            string[] lines = Encoding.ASCII.GetString(buffer, 0, headerEnd).Split(new[] { "\r\n" }, StringSplitOptions.None);
            string[] start = lines[0].Split(' ');
            if (start.Length != 3 || !start[2].StartsWith("HTTP/1.", StringComparison.Ordinal))
            {
                return 400;
            }
            request.method = start[0];
            int query = start[1].IndexOf('?');
            request.path = query >= 0 ? start[1].Substring(0, query) : start[1];
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon <= 0)
                {
                    return 400;
                }
                string name = lines[i].Substring(0, colon).Trim();
                string value = lines[i].Substring(colon + 1).Trim();
                request.headers[name] = request.headers.TryGetValue(name, out string earlier) ? earlier + ", " + value : value;
            }
            if (request.Header("transfer-encoding") != null)
            {
                return 411;
            }

            int bodyLength = 0;
            string lengthText = request.Header("content-length");
            if (lengthText != null && !int.TryParse(lengthText, NumberStyles.None, CultureInfo.InvariantCulture, out bodyLength))
            {
                return 400;
            }
            if (bodyLength > MaxBodyBytes)
            {
                return 413;
            }
            int bodyStart = headerEnd + 4;
            while (length < bodyStart + bodyLength)
            {
                int read = ReadSome(stream, buffer, length, bodyStart + bodyLength - length, end);
                if (read <= 0)
                {
                    return 0;
                }
                length += read;
            }
            request.body = Encoding.UTF8.GetString(buffer, bodyStart, bodyLength);
            return 200;
        }

        private static int ReadSome(NetworkStream stream, byte[] buffer, int offset, int count, DateTime end)
        {
            int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
            if (left <= 0)
            {
                return -1;
            }
            stream.ReadTimeout = left;
            return stream.Read(buffer, offset, count);
        }

        private static int FindHeaderEnd(byte[] buffer, int from, int length)
        {
            for (int i = from; i + 3 < length; i++)
            {
                if (buffer[i] == '\r' && buffer[i + 1] == '\n' && buffer[i + 2] == '\r' && buffer[i + 3] == '\n')
                {
                    return i;
                }
            }
            return -1;
        }

        private static string Reason(int status)
        {
            switch (status)
            {
                case 200:
                    return "OK";
                case 401:
                    return "Unauthorized";
                case 403:
                    return "Forbidden";
                case 404:
                    return "Not Found";
                case 429:
                    return "Too Many Requests";
                case 503:
                    return "Service Unavailable";
                default:
                    return status < 500 ? "Bad Request" : "Error";
            }
        }
    }
}
