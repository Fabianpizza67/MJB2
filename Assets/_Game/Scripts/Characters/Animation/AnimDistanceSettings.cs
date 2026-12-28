using CityGame.Settings;

namespace CityGame.Characters.Animation
{
    /// <summary>
    /// How far away other people are animated in full, at a lower rate, or not drawn at all, per graphics preset.
    /// Defaults (metres): Low 12 / 36, Medium 25 / 60, High 30 / 80. Medium-distance people are updated 15 times per
    /// second with the small details left out. Past the far distance the body and its animation are switched off and
    /// only the networked state is kept; people fade in and out over <see cref="FadeSeconds"/>.
    /// </summary>
    public static class AnimDistanceSettings
    {
        public static readonly float[] MediumDistance = { 12f, 25f, 30f };
        public static readonly float[] FarDistance = { 36f, 60f, 80f };

        /// <summary>A person must come this much closer than a limit before the level changes back (no flicker at the edge).</summary>
        public const float Hysteresis = 3f;

        public const float MediumRate = 15f;

        /// <summary>Seconds between two poses of somebody no camera sees: enough to be right when one turns round.</summary>
        public const float UnseenSeconds = 0.25f;
        public const float FadeSeconds = 0.4f;

        /// <summary>Poses per second for people a bit further away: smoother on High and Ultra.</summary>
        public static float Rate => QualityTier.Current == GraphicsPreset.High ? 30f : MediumRate;

        /// <summary>Up to here people have the finest body (fingers, a sculpted face).</summary>
        public static float Fine => QualityTier.Ultra ? 26f : 14f;

        public static float Medium => MediumDistance[(int)QualityTier.Current];

        public static float Far => FarDistance[(int)QualityTier.Current];
    }
}
