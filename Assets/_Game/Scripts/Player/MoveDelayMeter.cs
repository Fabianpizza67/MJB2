using UnityEngine;

namespace CityGame.Player
{
    /// <summary>
    /// Measures how long the local player waits between pressing a move key while standing still and really moving.
    /// Also keeps how far the player lags behind a perfect instant start. Plain numbers, no allocations.
    /// </summary>
    public class MoveDelayMeter
    {
        private const float MovedDistance = 0.005f;
        private const float StillSeconds = 0.2f;

        private Vector3 lastPosition;
        private Vector3 startPosition;
        private float stillFor;
        private float startTime;
        private int startFrame;
        private bool wanted;
        private bool waiting;

        /// <summary>The meter of this computer's own player, for the overlay and the tests.</summary>
        public static MoveDelayMeter Local { get; } = new MoveDelayMeter();

        /// <summary>Number of starts measured so far.</summary>
        public int Count { get; private set; }

        /// <summary>Last start: time from the key press to the first visible movement. Zero = in the same frame.</summary>
        public float Milliseconds { get; private set; }

        public int Frames { get; private set; }

        public void Reset()
        {
            Count = 0;
            Milliseconds = 0f;
            Frames = 0;
            stillFor = 0f;
            wanted = false;
            waiting = false;
        }

        /// <summary>Once per frame, after the movement of that frame.</summary>
        public void Sample(bool wantsToMove, Vector3 position, int frame, float time, float deltaTime)
        {
            if (wantsToMove && !wanted && stillFor >= StillSeconds)
            {
                waiting = true;
                startFrame = frame;
                startTime = time;
                // Where the player stood before this frame, so a move in the same frame counts as zero delay.
                startPosition = lastPosition;
            }
            wanted = wantsToMove;
            if (!wantsToMove)
            {
                waiting = false;
            }
            if (waiting && Flat(position - startPosition) > MovedDistance)
            {
                waiting = false;
                Frames = frame - startFrame;
                Milliseconds = (time - startTime) * 1000f;
                Count++;
            }
            stillFor = !wantsToMove && Flat(position - lastPosition) < 0.0005f ? stillFor + deltaTime : 0f;
            lastPosition = position;
        }

        private static float Flat(Vector3 v)
        {
            return Mathf.Sqrt(v.x * v.x + v.z * v.z);
        }
    }
}
