using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Tv
{
    /// <summary>A camera of a show: one that hangs on a wall (its piece of furniture) or a video camera in the hand of somebody (their account).</summary>
    public struct TvCamera : IEquatable<TvCamera>
    {
        public long piece;
        public long holder;

        public bool IsSet => piece != 0 || holder != 0;

        public bool Equals(TvCamera other)
        {
            return piece == other.piece && holder == other.holder;
        }
    }

    /// <summary>Where a camera is now and how it looks.</summary>
    public struct TvEye
    {
        public Vector3 at;
        public float yaw;
        public float pitch;

        /// <summary>Vertical, in degrees.</summary>
        public float angle;

        /// <summary>The home or business that it is in, 0 outside.</summary>
        public int place;

        /// <summary>Whoever carries it, for a camera in the hand.</summary>
        public ulong carrier;
    }

    /// <summary>
    /// Somebody makes a show on a channel: the cameras, the words on the screen, and whether it is live, recorded, or only being prepared. Only in memory: after a
    /// restart of the server every show is over.
    /// </summary>
    public sealed class TvShow
    {
        public readonly TvChannel channel;

        /// <summary>What the cameras see and the microphones hear. It reaches the screens while the show is live.</summary>
        public readonly TvHub hub;
        public long owner;
        public TvCamera camera;
        public string title = string.Empty;
        public string text = string.Empty;

        /// <summary>Microphones are on.</summary>
        public bool sound = true;
        public bool live;
        public TvRecorder recorder;

        /// <summary>People who may film and talk for this show, besides the owner.</summary>
        public readonly HashSet<long> crew = new HashSet<long>();

        /// <summary>On the clock of LifeWorld.</summary>
        public double began;
        public double lastSeen;
        public double lostSince = -1d;

        // What the sampler keeps between steps.
        public TvScene scene;
        public double nextStep;
        public int serial;
        public readonly Dictionary<long, ushort> numbers = new Dictionary<long, ushort>();
        public readonly Dictionary<ushort, TvKnown> known = new Dictionary<ushort, TvKnown>();
        public ushort lastNumber;
        public bool piecesChanged;

        // Who is near a camera or a microphone, and since when they have been told.
        public readonly Dictionary<ulong, double> heard = new Dictionary<ulong, double>();
        public readonly HashSet<ulong> seen = new HashSet<ulong>();

        /// <summary>The numbers whose account the hub knows.</summary>
        public readonly HashSet<ushort> told = new HashSet<ushort>();

        public TvShow(TvChannel channel)
        {
            this.channel = channel;
            owner = channel.owner;
            hub = new TvHub(channel.id, channel.hub) { Send = channel.hub.Send, Skips = channel.hub.Skips, on = false };
        }

        public bool Recording => recorder != null;

        /// <summary>Somebody can see this, now or later.</summary>
        public bool OnAir => live || Recording;

        public bool IsCrew(long account)
        {
            return account == owner || crew.Contains(account);
        }

        /// <summary>The number that somebody or something has in this show.</summary>
        public ushort NumberOf(long key)
        {
            if (!numbers.TryGetValue(key, out ushort number))
            {
                number = ++lastNumber;
                if (number == 0)
                {
                    number = lastNumber = 1;
                }
                numbers.Add(key, number);
            }
            return number;
        }
    }

    /// <summary>What the screens know about one person or vehicle.</summary>
    public sealed class TvKnown
    {
        public long key;

        /// <summary>How it looked when it was told.</summary>
        public ulong looks;
        public double last;
        public Vector3 at;
        public double atTime;
    }
}
