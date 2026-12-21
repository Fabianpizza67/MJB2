using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// TEST ONLY (it lives in the editor assembly, so no player build can contain it): a UDP relay between the test clients and the real server that adds
    /// delay, jitter, loss and reordering to every datagram in both directions. The numbers can be changed while it runs.
    /// </summary>
    public sealed class UdpImpairmentProxy : IDisposable
    {
        public volatile int latencyMs;
        public volatile int jitterMs;
        public volatile int lossPercent;
        public volatile int reorderPercent;

        private readonly UdpClient front;
        private readonly IPEndPoint server;
        private readonly Dictionary<string, Leg> legs = new Dictionary<string, Leg>();
        private readonly List<Pending> queue = new List<Pending>();
        private readonly object gate = new object();
        private readonly Random random = new Random(3);
        private readonly Thread sender;
        private volatile bool stop;

        public long Forwarded;
        public long Dropped;

        private sealed class Leg
        {
            public IPEndPoint client;
            public UdpClient toServer;
        }

        private struct Pending
        {
            public double due;
            public byte[] data;
            public UdpClient socket;
            public IPEndPoint target;
        }

        public UdpImpairmentProxy(int listenPort, int serverPort)
        {
            server = new IPEndPoint(IPAddress.Loopback, serverPort);
            front = new UdpClient(new IPEndPoint(IPAddress.Loopback, listenPort));
            Thread receive = new Thread(ReceiveFromClients) { IsBackground = true, Name = "impair-in" };
            receive.Start();
            sender = new Thread(SendDue) { IsBackground = true, Name = "impair-out" };
            sender.Start();
        }

        private static double Now()
        {
            return System.Diagnostics.Stopwatch.GetTimestamp() * 1000d / System.Diagnostics.Stopwatch.Frequency;
        }

        private void ReceiveFromClients()
        {
            while (!stop)
            {
                try
                {
                    IPEndPoint from = null;
                    byte[] data = front.Receive(ref from);
                    Leg leg;
                    lock (gate)
                    {
                        string key = from.ToString();
                        if (!legs.TryGetValue(key, out leg))
                        {
                            leg = new Leg { client = from, toServer = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)) };
                            legs[key] = leg;
                            Leg created = leg;
                            new Thread(() => ReceiveFromServer(created)) { IsBackground = true, Name = "impair-leg" }.Start();
                        }
                    }
                    Enqueue(data, leg.toServer, server);
                }
                catch (Exception)
                {
                    if (stop)
                    {
                        return;
                    }
                }
            }
        }

        private void ReceiveFromServer(Leg leg)
        {
            while (!stop)
            {
                try
                {
                    IPEndPoint from = null;
                    byte[] data = leg.toServer.Receive(ref from);
                    Enqueue(data, front, leg.client);
                }
                catch (Exception)
                {
                    if (stop)
                    {
                        return;
                    }
                }
            }
        }

        private void Enqueue(byte[] data, UdpClient socket, IPEndPoint target)
        {
            lock (gate)
            {
                if (lossPercent > 0 && random.Next(100) < lossPercent)
                {
                    Dropped++;
                    return;
                }
                double delay = latencyMs / 2d + (jitterMs > 0 ? random.NextDouble() * jitterMs : 0d);
                if (reorderPercent > 0 && random.Next(100) < reorderPercent)
                {
                    delay += 30d;
                }
                queue.Add(new Pending { due = Now() + delay, data = data, socket = socket, target = target });
            }
        }

        private void SendDue()
        {
            while (!stop)
            {
                Pending ready = default;
                bool have = false;
                lock (gate)
                {
                    double now = Now();
                    int best = -1;
                    for (int i = 0; i < queue.Count; i++)
                    {
                        if (queue[i].due <= now && (best < 0 || queue[i].due < queue[best].due))
                        {
                            best = i;
                        }
                    }
                    if (best >= 0)
                    {
                        ready = queue[best];
                        queue.RemoveAt(best);
                        have = true;
                    }
                }
                if (!have)
                {
                    Thread.Sleep(1);
                    continue;
                }
                try
                {
                    ready.socket.Send(ready.data, ready.data.Length, ready.target);
                    Forwarded++;
                }
                catch (Exception)
                {
                }
            }
        }

        public void Dispose()
        {
            stop = true;
            try
            {
                front.Close();
                lock (gate)
                {
                    foreach (Leg leg in legs.Values)
                    {
                        leg.toServer.Close();
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
