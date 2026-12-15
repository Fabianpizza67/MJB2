using UnityEngine;

namespace CityGame.Player.Movement
{
    /// <summary>
    /// Shows another player smoothly: remembers the last received places and plays them back a little late (Delay), so
    /// there is nearly always a next place to move to. Time is the moving player's own movement clock, which makes
    /// the speed even, however irregular the messages arrive.
    /// </summary>
    public class RemotePlayback
    {
        private const int Capacity = 32;
        private const float ClockAverage = 0.05f;
        private const float MaxClockSpeedup = 0.05f;
        private const float ClockJump = 0.3f;

        private struct Sample
        {
            public double time;
            public Vector3 position;
            public float yaw;
            /// <summary>True when the player stood still from here until shortly before the next sample.</summary>
            public bool resting;
            public bool jumped;
            /// <summary>Animation values (AnimPack) that came with this place.</summary>
            public uint anim;
        }

        private readonly Sample[] samples = new Sample[Capacity];
        private readonly float interval;
        private int count;
        private int newest = -1;
        private double offset;
        private double targetOffset;
        private bool running;

        /// <param name="delay">How late other players are shown, in seconds.</param>
        /// <param name="interval">Time between two messages of a moving player.</param>
        public RemotePlayback(float delay, float interval)
        {
            Delay = delay;
            this.interval = interval;
        }

        public float Delay { get; set; }

        public bool HasSamples => count > 0;

        /// <param name="time">The player's movement clock.</param>
        /// <param name="now">This computer's clock at arrival.</param>
        /// <param name="jumped">The player was put somewhere else: do not slide there.</param>
        public void Add(double time, Vector3 position, float yaw, bool resting, bool jumped, double now, uint anim = 0)
        {
            if (count > 0 && time <= samples[newest].time && !jumped)
            {
                if (time == samples[newest].time)
                {
                    samples[newest].resting |= resting;
                    samples[newest].anim = anim;
                }
                // Late or double.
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
            samples[newest] = new Sample { time = time, position = position, yaw = yaw, resting = resting, jumped = jumped, anim = anim };
        }

        /// <summary>Animation values of the place shown by the last Read.</summary>
        public uint Anim { get; private set; }

        /// <summary>The place to show now. False before the first message.</summary>
        public bool Read(double now, float deltaTime, out Vector3 position, out float yaw)
        {
            position = Vector3.zero;
            yaw = 0f;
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
                position = next.position;
                yaw = next.yaw;
                Anim = next.anim;
                return true;
            }
            for (int i = 1; i < count; i++)
            {
                Sample from = samples[(newest - i + Capacity) % Capacity];
                if (from.time <= time)
                {
                    double start = from.resting ? System.Math.Max(from.time, next.time - interval) : from.time;
                    float part = next.jumped ? 0f : Mathf.Clamp01((float)((time - start) / (next.time - start)));
                    position = Vector3.Lerp(from.position, next.position, part);
                    yaw = Mathf.LerpAngle(from.yaw, next.yaw, part);
                    Anim = part < 0.5f ? from.anim : next.anim;
                    return true;
                }
                next = from;
            }
            // Older than anything remembered.
            position = next.position;
            yaw = next.yaw;
            Anim = next.anim;
            return true;
        }
    }
}
