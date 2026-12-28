using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CityGame.Settings
{
    /// <summary>
    /// Low only: when the graphics card cannot keep up, the picture is worked out a little smaller, and bigger again when there is room. It never goes above
    /// what the player chose. The menus and texts stay sharp. Off on the other levels, and it can be switched off. On every level: blurred sight after a head
    /// injury is a smaller picture too, so it costs nothing.
    /// </summary>
    public sealed class AutoResolution : MonoBehaviour, Core.IVisualOnly
    {
        public const float Least = 0.6f;
        private const string Key = "graphics.autoResolution";
        private const float Step = 0.1f;
        /// <summary>Milliseconds of the graphics card: above the first it gets smaller, below the second a bigger picture still fits.</summary>
        private const float TooLong = 15f;
        private const float Fits = 12.5f;
        private const float LookSeconds = 1.5f;

        private static int on = -1;
        private readonly FrameTiming[] timing = new FrameTiming[1];
        private float sum;
        private int frames;
        private float lookAt;
        private float now = 1f;

        /// <summary>Milliseconds per frame of the graphics card at the last look, 0 when unknown.</summary>
        public static float Milliseconds { get; private set; }

        /// <summary>The part of the full size it draws at now.</summary>
        public static float Scale { get; private set; } = 1f;

        public static bool On
        {
            get
            {
                on = on < 0 ? PlayerPrefs.GetInt(Key, 1) : on;
                return on == 1;
            }
            set
            {
                on = value ? 1 : 0;
                PlayerPrefs.SetInt(Key, on);
            }
        }

        /// <summary>The next size after a while of so many milliseconds per frame.</summary>
        public static float Next(float scale, float most, float milliseconds)
        {
            if (milliseconds > TooLong)
            {
                return Mathf.Max(Mathf.Min(Least, most), scale - (milliseconds > TooLong * 1.5f ? Step * 2f : Step));
            }
            float bigger = Mathf.Min(most, scale + Step);
            return milliseconds > 0f && milliseconds * (bigger * bigger) / (scale * scale) < Fits ? bigger : Mathf.Min(scale, most);
        }

        private void Update()
        {
            GraphicsSettings settings = GraphicsSettings.Instance;
            if (settings == null)
            {
                return;
            }
            if (!On || QualityTier.Current != GraphicsPreset.Low)
            {
                Use(settings.RenderScale);
                return;
            }
            if (Medical.UI.Senses.Blur > 0f)
            {
                // The small picture says nothing about what this computer can do.
                Use(now);
                sum = 0f;
                frames = 0;
                return;
            }
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0d)
            {
                sum += (float)timing[0].gpuFrameTime;
                frames++;
            }
            if (Time.unscaledTime < lookAt)
            {
                Use(now);
                return;
            }
            Milliseconds = frames > 5 ? sum / frames : 0f;
            // A computer that does not tell how long its graphics card works keeps the size the player chose.
            Use(frames > 5 ? Next(now, settings.RenderScale, Milliseconds) : Mathf.Min(now, settings.RenderScale));
            lookAt = Time.unscaledTime + LookSeconds;
            sum = 0f;
            frames = 0;
        }

        private const float BlurSteps = 8f;
        private const float MostBlurred = 0.2f;

        private void Use(float scale)
        {
            now = Mathf.Clamp(scale, GraphicsSettings.MinRenderScale, GraphicsSettings.MaxRenderScale);
            Scale = now;
            // In a few steps: every other size is a new set of pictures for the graphics card.
            float blur = Mathf.Round(Medical.UI.Senses.Blur * BlurSteps) / BlurSteps;
            float shown = blur > 0f ? Mathf.Lerp(now, Mathf.Min(now, MostBlurred), Mathf.Sqrt(blur)) : now;
            UniversalRenderPipelineAsset urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (urp != null && Mathf.Abs(urp.renderScale - shown) > 0.001f)
            {
                urp.renderScale = shown;
            }
        }
    }
}
