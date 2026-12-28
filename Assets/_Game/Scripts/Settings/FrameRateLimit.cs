using UnityEngine;

namespace CityGame.Settings
{
    /// <summary>How many pictures per second at most: as many as the screen shows (also 200 and more), a number, or no limit. Changing the quality level resets this in Unity, so it is set again then.</summary>
    public static class FrameRateLimit
    {
        public static readonly string[] Labels = { "Screen", "60", "120", "200", "No limit" };
        private static readonly int[] Limits = { 0, 60, 120, 200, -1 };
        private const string Key = "graphics.frameRate";

        private static int choice = -1;

        public static int Choice
        {
            get
            {
                choice = choice < 0 ? Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, Limits.Length - 1) : choice;
                return choice;
            }
            set
            {
                choice = Mathf.Clamp(value, 0, Limits.Length - 1);
                PlayerPrefs.SetInt(Key, choice);
                Apply();
            }
        }

        /// <summary>What Unity is told for a choice: wait for the screen or not, and the most pictures per second (-1 is no limit).</summary>
        public static void For(int index, out int vSync, out int most)
        {
            vSync = Limits[index] == 0 ? 1 : 0;
            most = Limits[index] == 0 ? -1 : Limits[index];
        }

        public static void Apply()
        {
            if (Core.HeadlessMode.Active || Application.isBatchMode)
            {
                return;
            }
            For(Choice, out int vSync, out int most);
            QualitySettings.vSyncCount = vSync;
            Application.targetFrameRate = most;
        }
    }
}
