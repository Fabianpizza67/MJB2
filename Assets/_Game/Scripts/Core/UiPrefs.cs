using System;
using UnityEngine;

namespace CityGame.Core
{
    /// <summary>Display choices for windows that follow them (the phone and the health bar): size and high contrast. Kept on this computer.</summary>
    public static class UiPrefs
    {
        public const float MinScale = 0.75f;
        public const float MaxScale = 1.4f;

        private const string KeyScale = "ui.scale";
        private const string KeyContrast = "ui.highContrast";

        private static bool loaded;
        private static float scale = 1f;
        private static bool highContrast;

        /// <summary>Raised after a change, so cached styles can be made again.</summary>
        public static event Action Changed;

        public static float Scale
        {
            get
            {
                Load();
                return scale;
            }
            set
            {
                Load();
                scale = Clamp(value);
                PlayerPrefs.SetFloat(KeyScale, scale);
                Changed?.Invoke();
            }
        }

        public static bool HighContrast
        {
            get
            {
                Load();
                return highContrast;
            }
            set
            {
                Load();
                highContrast = value;
                PlayerPrefs.SetInt(KeyContrast, value ? 1 : 0);
                Changed?.Invoke();
            }
        }

        public static float Clamp(float value)
        {
            return float.IsNaN(value) ? 1f : Mathf.Clamp(value, MinScale, MaxScale);
        }

        private static void Load()
        {
            if (!loaded)
            {
                loaded = true;
                scale = Clamp(PlayerPrefs.GetFloat(KeyScale, 1f));
                highContrast = PlayerPrefs.GetInt(KeyContrast, 0) == 1;
            }
        }
    }
}
