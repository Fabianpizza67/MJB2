using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace CityGame.Server
{
    /// <summary>
    /// Tells the paired device that something needs attention, on its own thread so the game never waits for it. The texts are fixed: a notification
    /// can be read on a locked screen, so it never has a name, address or amount in it. The same kind is sent at most once a minute.
    /// </summary>
    public sealed class PushNotifier : IDisposable
    {
        public enum Kind
        {
            Plan,
            Warning,
            Report,
            Started,
            PairingFailed,
            Paired,
            Unpaired,
            Picture,
            Television
        }

        private struct Item
        {
            public Kind kind;
            public string address;
        }

        private const int MaxWaiting = 100;
        private const int Tries = 3;
        private const int RetryMs = 5000;
        private const double SameKindSeconds = 60d;

        private readonly FcmSender sender;
        private readonly Func<AdminDevice> device;
        private readonly Func<DateTime> clock;
        private readonly BlockingCollection<Item> waiting = new BlockingCollection<Item>(MaxWaiting);
        private readonly Dictionary<Kind, DateTime> lastSent = new Dictionary<Kind, DateTime>();
        private readonly ManualResetEventSlim stopping = new ManualResetEventSlim(false);
        private string goneAddress;

        /// <summary><paramref name="sender"/> null = notifications are off; everything else keeps working.</summary>
        public PushNotifier(FcmSender sender, Func<AdminDevice> device, Func<DateTime> clock)
        {
            this.sender = sender;
            this.device = device;
            this.clock = clock;
            if (sender != null)
            {
                new Thread(Run) { IsBackground = true, Name = "CityPush" }.Start();
            }
        }

        public bool Ready => sender != null && !string.IsNullOrEmpty(device()?.pushToken);

        public void Tell(Kind kind)
        {
            Tell(kind, device()?.pushToken);
        }

        /// <summary>To this address, also when the device was just unpaired.</summary>
        public void Tell(Kind kind, string address)
        {
            if (sender == null || string.IsNullOrEmpty(address) || stopping.IsSet)
            {
                return;
            }
            lock (lastSent)
            {
                DateTime now = clock();
                if (lastSent.TryGetValue(kind, out DateTime last) && (now - last).TotalSeconds < SameKindSeconds)
                {
                    return;
                }
                lastSent[kind] = now;
            }
            waiting.TryAdd(new Item { kind = kind, address = address });
        }

        public static PushMessage TextOf(Kind kind)
        {
            switch (kind)
            {
                case Kind.Plan:
                    return new PushMessage { title = "Council plan", body = "A plan is waiting for your decision.", screen = "plans" };
                case Kind.Warning:
                    return new PushMessage { title = "Warning", body = "The server saw something suspicious.", screen = "reports" };
                case Kind.Report:
                    return new PushMessage { title = "Player report", body = "A player sent a report.", screen = "reports" };
                case Kind.Picture:
                    return new PushMessage { title = "Picture reported", body = "It is hidden until you have looked at it.", screen = "reports" };
                case Kind.Television:
                    return new PushMessage { title = "Television", body = "A report or a web video waits for you.", screen = "tv" };
                case Kind.Started:
                    return new PushMessage { title = "Server started", body = "The server is running.", screen = "home" };
                case Kind.PairingFailed:
                    return new PushMessage { title = "Pairing refused", body = "Somebody tried to pair a device and failed.", screen = "home" };
                case Kind.Paired:
                    return new PushMessage { title = "Device paired", body = "This device can now manage the server.", screen = "home" };
                default:
                    return new PushMessage { title = "Device removed", body = "This device was removed on the server.", screen = "home" };
            }
        }

        private void Run()
        {
            try
            {
                foreach (Item item in waiting.GetConsumingEnumerable())
                {
                    Send(item);
                }
            }
            catch (Exception e) when (e is ObjectDisposedException || e is OperationCanceledException)
            {
                // The server stops.
            }
        }

        private void Send(Item item)
        {
            string problem = null;
            for (int i = 0; i < Tries && !stopping.IsSet; i++)
            {
                FcmSender.Result result;
                try
                {
                    result = sender.Send(item.address, TextOf(item.kind), false, out problem);
                }
                catch (Exception e)
                {
                    // Only the type: the message could hold a part of a key.
                    result = FcmSender.Result.Failed;
                    problem = e.GetType().Name;
                }
                if (result == FcmSender.Result.Sent)
                {
                    return;
                }
                if (result == FcmSender.Result.DeviceGone)
                {
                    if (goneAddress != item.address)
                    {
                        goneAddress = item.address;
                        ServerLog.Info("Notifications: the device does not listen any more. It gives a new address when its app is opened.");
                    }
                    return;
                }
                stopping.Wait(RetryMs);
            }
            if (!stopping.IsSet)
            {
                ServerLog.Info("Notifications: one could not be sent (" + problem + ").");
            }
        }

        public void Dispose()
        {
            if (stopping.IsSet)
            {
                return;
            }
            stopping.Set();
            waiting.CompleteAdding();
        }
    }
}
