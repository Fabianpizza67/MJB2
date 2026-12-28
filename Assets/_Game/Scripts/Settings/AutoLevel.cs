using CityGame.Core;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Settings
{
    /// <summary>
    /// While the player leaves the level to the game: goes from High to Ultra when the computer has more than enough room for it, and back when it does not
    /// hold 120 pictures per second there. It measures how long processor and graphics card work, so waiting for the screen does not count.
    /// </summary>
    public sealed class AutoLevel : MonoBehaviour, IVisualOnly
    {
        private const string FailedKey = "graphics.ultraFailed";
        /// <summary>After so many sessions in which Ultra was too much the game stops trying on this graphics card and screen.</summary>
        private const int MostFails = 2;

        private readonly FrameTiming[] timing = new FrameTiming[1];
        private readonly UltraJudge judge = new UltraJudge();
        private GraphicsPreset watched = GraphicsPreset.Low;
        private bool counting;

        private static string Machine => SystemInfo.graphicsDeviceName + " " + Screen.width + "x" + Screen.height;

        private static int Fails
        {
            get
            {
                string[] parts = PlayerPrefs.GetString(FailedKey, string.Empty).Split('|');
                return parts.Length == 2 && parts[0] == Machine && int.TryParse(parts[1], out int n) ? n : 0;
            }
        }

        private void Update()
        {
            GraphicsSettings settings = GraphicsSettings.Instance;
            // Only in the city itself, with the window in front: menus, loading and a hidden window say nothing about playing.
            bool now = settings != null && settings.Auto && settings.Preset >= GraphicsPreset.High && !Application.isBatchMode && PlayerInteractor.Local != null && !UiFocus.IsOpen && Application.isFocused;
            if (!now)
            {
                counting = false;
                return;
            }
            if (!counting || watched != settings.Preset)
            {
                counting = true;
                watched = settings.Preset;
                judge.Restart(watched == GraphicsPreset.Ultra);
            }
            if (watched == GraphicsPreset.High && (judge.Refused || Fails >= MostFails))
            {
                return;
            }
            FrameTimingManager.CaptureFrameTimings();
            float worked = FrameTimingManager.GetLatestTimings(1, timing) > 0 ? Worked(timing[0]) : 0f;
            switch (judge.Add(worked, Time.unscaledDeltaTime))
            {
                case UltraJudge.Answer.TryUltra:
                    Debug.Log("[Graphics] High takes " + judge.LastMilliseconds.ToString("0.0") + " ms, trying Ultra.");
                    settings.StepTo(GraphicsPreset.Ultra);
                    break;
                case UltraJudge.Answer.BackToHigh:
                    Debug.Log("[Graphics] Ultra takes " + judge.LastMilliseconds.ToString("0.0") + " ms, back to High.");
                    PlayerPrefs.SetString(FailedKey, Machine + "|" + (Fails + 1));
                    settings.StepTo(GraphicsPreset.High);
                    break;
            }
        }

        /// <summary>The longest of the three that work at the same time, in milliseconds. 0 when the graphics card does not tell.</summary>
        public static float Worked(in FrameTiming t)
        {
            if (t.gpuFrameTime <= 0d)
            {
                return 0f;
            }
            double main = System.Math.Max(0d, t.cpuMainThreadFrameTime - t.cpuMainThreadPresentWaitTime);
            return (float)System.Math.Max(t.gpuFrameTime, System.Math.Max(main, t.cpuRenderThreadFrameTime));
        }
    }
}
