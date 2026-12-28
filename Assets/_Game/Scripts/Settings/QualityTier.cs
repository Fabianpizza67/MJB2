using UnityEngine;

namespace CityGame.Settings
{
    /// <summary>
    /// The active graphics preset, read straight from the active quality level, so every visual component
    /// follows the settings window, the editor quality dropdown and tests alike. Allocation free after the
    /// first call (the level names are cached).
    /// </summary>
    public static class QualityTier
    {
        private static string[] names;
        private static GraphicsPreset[] presets;

        /// <summary>
        /// Preset of the active quality level: Low, Medium or High. Ultra counts as High here, so everything that only knows three levels just works.
        /// What Ultra does more asks for <see cref="Ultra"/> or <see cref="Exact"/>.
        /// </summary>
        public static GraphicsPreset Current
        {
            get
            {
                GraphicsPreset exact = Exact;
                return exact > GraphicsPreset.High ? GraphicsPreset.High : exact;
            }
        }

        /// <summary>The active level itself, Ultra too.</summary>
        public static GraphicsPreset Exact => ForLevel(QualitySettings.GetQualityLevel());

        public static bool Ultra => Exact == GraphicsPreset.Ultra;

        /// <summary>Preset for a quality level index: matched by name, otherwise clamped by index.</summary>
        public static GraphicsPreset ForLevel(int level)
        {
            if (names == null || level >= names.Length)
            {
                Cache();
            }
            if (level < 0 || level >= presets.Length)
            {
                return GraphicsPreset.High;
            }
            return presets[level];
        }

        private static void Cache()
        {
            names = QualitySettings.names;
            presets = new GraphicsPreset[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                presets[i] = (GraphicsPreset)Mathf.Clamp(i, 0, GraphicsSettings.PresetNames.Length - 1);
                for (int p = 0; p < GraphicsSettings.PresetNames.Length; p++)
                {
                    if (names[i] == GraphicsSettings.PresetNames[p])
                    {
                        presets[i] = (GraphicsPreset)p;
                    }
                }
            }
        }
    }
}
