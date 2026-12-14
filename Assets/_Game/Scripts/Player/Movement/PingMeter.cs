using UnityEngine;

namespace CityGame.Player.Movement
{
    /// <summary>
    /// Ping measured with the movement messages: the time until the server answers a command. The server only answers
    /// in its own rhythm, so the fastest answer of the last second is the best estimate of the real network time.
    /// </summary>
    public class PingMeter
    {
        private const float Window = 1f;

        private uint waitingFor;
        private float sentAt;
        private float fastest = float.MaxValue;
        private float windowStart;

        public int Milliseconds { get; private set; }

        public void Sent(uint sequence, float now)
        {
            if (waitingFor == 0)
            {
                waitingFor = sequence;
                sentAt = now;
            }
        }

        public void Answered(uint sequence, float now)
        {
            if (waitingFor != 0 && sequence >= waitingFor)
            {
                fastest = Mathf.Min(fastest, now - sentAt);
                waitingFor = 0;
            }
            if (now - windowStart >= Window && fastest < float.MaxValue)
            {
                Milliseconds = Mathf.RoundToInt(fastest * 1000f);
                fastest = float.MaxValue;
                windowStart = now;
            }
        }
    }
}
