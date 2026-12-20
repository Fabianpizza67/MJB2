using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace CityGame.Core.EditorTools
{
    /// <summary>A tiny web server on this computer for the radio and update tests. Each request is answered by the test on its own thread.</summary>
    public sealed class TestWebServer : IDisposable
    {
        private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        private readonly Action<string, string, Stream> answer;
        private volatile bool closed;
        private int open;
        private int requests;

        /// <param name="answer">Gets the path, the request's headers and the stream to write the whole answer to.</param>
        public TestWebServer(Action<string, string, Stream> answer)
        {
            this.answer = answer;
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            new Thread(Accept) { IsBackground = true, Name = "Test web server" }.Start();
        }

        public int Port { get; }

        /// <summary>Connections that clients have not closed yet.</summary>
        public int Open => Volatile.Read(ref open);

        public int Requests => Volatile.Read(ref requests);

        public string Address(string path)
        {
            return "http://127.0.0.1:" + Port + path;
        }

        private void Accept()
        {
            try
            {
                while (!closed)
                {
                    TcpClient client = listener.AcceptTcpClient();
                    new Thread(() => Serve(client)) { IsBackground = true }.Start();
                }
            }
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException || e is InvalidOperationException)
            {
                // Stopped.
            }
        }

        private void Serve(TcpClient client)
        {
            Interlocked.Increment(ref open);
            try
            {
                using (client)
                {
                    NetworkStream stream = client.GetStream();
                    StringBuilder head = new StringBuilder();
                    while (head.Length < 4 || head[head.Length - 1] != '\n' || head[head.Length - 3] != '\n')
                    {
                        int next = stream.ReadByte();
                        if (next < 0)
                        {
                            return;
                        }
                        head.Append((char)next);
                    }
                    Interlocked.Increment(ref requests);
                    string text = head.ToString();
                    answer(text.Split(' ')[1], text, stream);
                }
            }
            catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException)
            {
                // The client hung up.
            }
            finally
            {
                Interlocked.Decrement(ref open);
            }
        }

        public static void Write(Stream stream, string text)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }

        /// <summary>A normal answer with a length.</summary>
        public static void Send(Stream stream, byte[] body, string type, string status = "200 OK")
        {
            Write(stream, "HTTP/1.1 " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
            stream.Write(body, 0, body.Length);
        }

        public void Dispose()
        {
            closed = true;
            listener.Stop();
        }
    }
}
