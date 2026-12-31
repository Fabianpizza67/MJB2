using UnityEngine;

namespace CityGame.Core
{
    /// <summary>Short on-screen messages for the local player (shown by the HUD for a few seconds).</summary>
    public static class GameMessages
    {
        public const int Capacity = 4;
        public const float ShowSeconds = 4f;

        private static readonly string[] Texts = new string[Capacity];
        private static readonly float[] Times = new float[Capacity];
        private static int next;

        /// <summary>The most recent message (also used by tests).</summary>
        public static string Last { get; private set; }

        public static void Show(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            text = InputLabels.Fill(text);
            Texts[next] = text;
            Times[next] = Time.unscaledTime;
            next = (next + 1) % Capacity;
            Last = text;
        }

        /// <summary>Message i, newest first, or null when it is empty or older than ShowSeconds.</summary>
        public static string Get(int i)
        {
            int index = ((next - 1 - i) % Capacity + Capacity) % Capacity;
            if (Texts[index] == null || Time.unscaledTime - Times[index] > ShowSeconds)
            {
                return null;
            }
            return Texts[index];
        }

        public static void Clear()
        {
            for (int i = 0; i < Capacity; i++)
            {
                Texts[i] = null;
            }
            Last = null;
        }
    }
}
