namespace CityGame.Settings
{
    /// <summary>Decides, from the time the computer really works on one picture, whether it can have Ultra. Only numbers, so it can be tested.</summary>
    public sealed class UltraJudge
    {
        public enum Answer
        {
            Wait,
            TryUltra,
            BackToHigh
        }

        /// <summary>120 pictures per second, the least that Ultra may ever give, with a little room.</summary>
        public const float MostOnUltra = 1000f / 126f;

        /// <summary>Ultra asks about twice as much of the graphics card, so there has to be that much room on High before it is tried.</summary>
        public const float MostOnHigh = 1000f / 230f;

        public const float LookSeconds = 10f;
        public const float SettleSeconds = 5f;
        private const int BadLooks = 2;
        private const int GoodLooks = 2;

        private readonly float[] times = new float[4096];
        private readonly float[] sorted = new float[4096];
        private int count;
        private float seconds;
        private float settle = SettleSeconds;
        private int good;
        private int bad;
        private bool ultra;

        /// <summary>It was tried in this session and it was too much.</summary>
        public bool Refused { get; private set; }

        /// <summary>The slow pictures of the last look: 19 of 20 were quicker.</summary>
        public float LastMilliseconds { get; private set; }

        /// <summary>A change of level, a loading screen or an open menu: what was measured says nothing.</summary>
        public void Restart(bool onUltra)
        {
            ultra = onUltra;
            count = 0;
            seconds = 0f;
            good = 0;
            bad = 0;
            settle = SettleSeconds;
        }

        /// <param name="milliseconds">The longest of processor and graphics card for this picture, without waiting for the screen. 0 or less when unknown.</param>
        public Answer Add(float milliseconds, float frameSeconds)
        {
            if (settle > 0f)
            {
                settle -= frameSeconds;
                return Answer.Wait;
            }
            seconds += frameSeconds;
            if (milliseconds > 0f && count < times.Length)
            {
                times[count++] = milliseconds;
            }
            if (seconds < LookSeconds)
            {
                return Answer.Wait;
            }
            int n = count;
            count = 0;
            seconds = 0f;
            if (n < 200)
            {
                // Too few numbers: this computer does not tell how long it works. On Ultra that itself means that it is slow.
                return ultra ? Bad() : Answer.Wait;
            }
            System.Array.Copy(times, sorted, n);
            System.Array.Sort(sorted, 0, n);
            LastMilliseconds = sorted[(int)(n * 0.95f)];
            if (ultra)
            {
                if (LastMilliseconds > MostOnUltra)
                {
                    return Bad();
                }
                bad = 0;
                return Answer.Wait;
            }
            if (Refused || LastMilliseconds > MostOnHigh)
            {
                good = 0;
                return Answer.Wait;
            }
            return ++good >= GoodLooks ? Answer.TryUltra : Answer.Wait;
        }

        private Answer Bad()
        {
            // Much too slow goes back at once, a bit too slow only when it stays that way.
            if (++bad < BadLooks && LastMilliseconds < MostOnUltra * 1.4f)
            {
                return Answer.Wait;
            }
            Refused = true;
            return Answer.BackToHigh;
        }
    }
}
