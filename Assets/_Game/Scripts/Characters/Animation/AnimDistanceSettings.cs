using CityGame.Settings;

namespace CityGame.Characters.Animation
{
    /// <summary>
    /// How far away other people are animated in full, at a lower rate, or not drawn at all, per graphics preset.
    /// Defaults (metres): Low 15 / 40, Medium 25 / 60, High 30 / 80. Medium-distance people are updated 15 times per
    /// second with the small details left out. Past the far distance the body and its animation are switched off and
    /// only the networked state is kept; people fade in and out over <see cref="FadeSeconds"/>.
    /// </summary>
    public static class AnimDistanceSettings
    {
        public static readonly float[] MediumDistance = { 15f, 25f, 30f };
        public static readonly float[] FarDistance = { 40f, 60f, 80f };

        /// <summary>A person must come this much closer than a limit before the level changes back (no flicker at the edge).</summary>
        public const float Hysteresis = 3f;

        public const float MediumRate = 15f;
        public const float FadeSeconds = 0.4f;

        public static float Medium => MediumDistance[(int)QualityTier.Current];

        public static float Far => FarDistance[(int)QualityTier.Current];
    }
}
