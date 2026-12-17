using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Shows a car that somebody else drives: remembers the last received snapshots and plays them back a little late along the car's own
    /// driving clock, so it moves evenly however irregularly messages arrive. When messages stop for a moment (packet loss) it carries on
    /// along the last speed for at most <see cref="MaxExtrapolation"/>.
    /// </summary>
    public sealed class VehiclePlayback
    {
        private const int Capacity = 32;
        private const float ClockAverage = 0.05f;
        private const float MaxClockSpeedup = 0.05f;
        private const float ClockJump = 0.3f;
        public const float MaxExtrapolation = 0.15f;

        private struct Sample
        {
            public double time;
            public VehicleSnapshot snapshot;
            public bool jumped;
        }

        private readonly Sample[] samples = new Sample[Capacity];
        private int count;
        private int newest = -1;
        private double offset;
        private double targetOffset;
        private bool running;

        public VehiclePlayback(float delay)
        {
            Delay = delay;
        }

        public float Delay { get; set; }

        public bool HasSamples => count > 0;

        /// <summary>The newest snapshot received (for a car that is parked).</summary>
        public VehicleSnapshot Newest => count > 0 ? samples[newest].snapshot : default;

        public void Clear()
        {
            count = 0;
            newest = -1;
            running = false;
        }

        public void Add(double time, in VehicleSnapshot snapshot, bool jumped, double now)
        {
            if (count > 0 && time <= samples[newest].time && !jumped)
            {
                if (time == samples[newest].time)
                {
                    samples[newest].snapshot = snapshot;
                }
                return;
            }
            if (count > 0 && time <= samples[newest].time)
            {
                time = samples[newest].time + 0.0001d;
            }
            double difference = time - now;
            if (!running || System.Math.Abs(difference - targetOffset) > ClockJump)
            {
                offset = difference;
                targetOffset = difference;
                running = true;
            }
            else
            {
                targetOffset += (difference - targetOffset) * ClockAverage;
            }
            newest = (newest + 1) % Capacity;
            count = Mathf.Min(count + 1, Capacity);
            samples[newest] = new Sample { time = time, snapshot = snapshot, jumped = jumped };
        }

        /// <summary>The snapshot to show now. False before the first message.</summary>
        public bool Read(double now, float deltaTime, out VehicleSnapshot shown)
        {
            shown = default;
            if (count == 0)
            {
                return false;
            }
            double step = System.Math.Max(-MaxClockSpeedup * deltaTime, System.Math.Min(MaxClockSpeedup * deltaTime, targetOffset - offset));
            offset += step;
            double time = now + offset - Delay;

            Sample next = samples[newest];
            if (time >= next.time)
            {
                shown = next.snapshot;
                float ahead = Mathf.Min((float)(time - next.time), MaxExtrapolation);
                if (Mathf.Abs(shown.speed) > 0.5f && ahead > 0f)
                {
                    float yawRad = shown.yaw * Mathf.Deg2Rad;
                    shown.position += new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad)) * (shown.speed * ahead);
                }
                return true;
            }
            for (int i = 1; i < count; i++)
            {
                Sample from = samples[(newest - i + Capacity) % Capacity];
                if (from.time <= time)
                {
                    float part = next.jumped ? 1f : Mathf.Clamp01((float)((time - from.time) / (next.time - from.time)));
                    shown = VehicleSnapshot.Lerp(from.snapshot, next.snapshot, part);
                    return true;
                }
                next = from;
            }
            shown = next.snapshot;
            return true;
        }
    }
}
