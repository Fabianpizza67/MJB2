using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CityGame.World
{
    /// <summary>
    /// Per-quality atmosphere, driven by the sun from DayNightCycle:
    /// - Fog on every level (linear, scaled to the camera's view distance) in a colour that follows the time
    ///   of day; it also hides the far clip plane. High starts the haze closer.
    /// - Colour grading for day, dusk and night on the global post-processing volume (only rendered on High).
    /// - Baked reflection probes: on for Medium and High (dimmed at night, since they were baked by day),
    ///   off on Low.
    /// Works on a runtime copy of the volume profile; nothing is written to assets. Values are only pushed when
    /// the sun, the preset or the camera range changed, and never allocate.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class QualityLighting : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        public const string ProbeRootName = "City_ReflectionProbes";

        /// <summary>Fog start as a fraction of the view distance per preset (Low, Medium, High).</summary>
        public static readonly float[] FogStartFraction = { 0.35f, 0.3f, 0.18f };
        public const float FogEndFraction = 0.97f;

        public static readonly Color FogDay = new Color(0.70f, 0.77f, 0.85f);
        public static readonly Color FogDusk = new Color(0.66f, 0.55f, 0.50f);
        public static readonly Color FogNight = new Color(0.05f, 0.06f, 0.10f);

        private Volume volume;
        private ColorAdjustments colorAdjustments;
        private WhiteBalance whiteBalance;
        private MotionBlur motionBlur;
        private const float BlurStrength = 0.35f;
        private ReflectionProbe[] probes = new ReflectionProbe[0];

        private float appliedElevation = float.NaN;
        private float appliedFar = -1f;
        private GraphicsPreset appliedPreset;
        private bool appliedOnce;
        private int appliedAir;

        /// <summary>Weights of the three grading looks for a sun elevation: x day, y dusk, z night (sum 1).</summary>
        public static Vector3 TimeWeights(float elevation)
        {
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, 12f, elevation));
            float night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2f, -10f, elevation));
            return new Vector3(day, Mathf.Max(0f, 1f - day - night), night);
        }

        public static Color FogColor(float elevation)
        {
            Vector3 w = TimeWeights(elevation);
            return FogDay * w.x + FogDusk * w.y + FogNight * w.z;
        }

        public bool ProbesEnabled => probes.Length > 0 && probes[0] != null && probes[0].enabled;

        private void Start()
        {
            volume = FindVolume();
            if (volume != null)
            {
                VolumeProfile profile = volume.profile; // runtime copy, the asset stays untouched
                profile.TryGet(out colorAdjustments);
                profile.TryGet(out whiteBalance);
                profile.TryGet(out motionBlur);
            }
            GameObject probeRoot = GameObject.Find(ProbeRootName);
            if (probeRoot != null)
            {
                probes = probeRoot.GetComponentsInChildren<ReflectionProbe>(true);
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
        }

        private static Volume FindVolume()
        {
            Volume[] volumes = FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i].isGlobal)
                {
                    return volumes[i];
                }
            }
            return null;
        }

        private void LateUpdate()
        {
            DayNightCycle cycle = DayNightCycle.Instance;
            float elevation = cycle != null ? cycle.SunElevation : 15f;
            Camera camera = Camera.main;
            float far = camera != null ? camera.farClipPlane : CityGame.Settings.GraphicsSettings.ViewDistances[0];
            GraphicsPreset preset = QualityTier.Current;
            float blur = MotionBlurSetting.On ? BlurStrength : 0f;
            if (motionBlur != null && motionBlur.intensity.value != blur)
            {
                motionBlur.intensity.Override(blur);
            }
            if (appliedOnce && preset == appliedPreset && appliedAir == CityAtmosphere.Version && Mathf.Abs(far - appliedFar) < 0.5f
                && Mathf.Abs(elevation - appliedElevation) < 0.05f)
            {
                return;
            }
            Apply(elevation, far, preset);
        }

        /// <summary>Pushes fog, grading and probe state. Public so tests and screenshots can drive it.</summary>
        public void Apply(float elevation, float viewDistance, GraphicsPreset preset)
        {
            appliedOnce = true;
            appliedElevation = elevation;
            appliedFar = viewDistance;
            appliedPreset = preset;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = viewDistance * CityAtmosphere.FogStart(FogStartFraction[(int)preset]);
            RenderSettings.fogEndDistance = viewDistance * CityAtmosphere.FogEnd(FogEndFraction);
            RenderSettings.fogColor = CityAtmosphere.Horizon(elevation);
            appliedAir = CityAtmosphere.Version;

            Vector3 w = TimeWeights(elevation);
            if (colorAdjustments != null)
            {
                colorAdjustments.postExposure.Override(0.22f * w.x + 0.08f * w.y + 0.35f * w.z);
                colorAdjustments.contrast.Override(9f * w.x + 10f * w.y + 8f * w.z);
                colorAdjustments.saturation.Override(6f * w.x + 12f * w.y - 18f * w.z);
            }
            if (whiteBalance != null)
            {
                whiteBalance.temperature.Override(2f * w.x + 22f * w.y - 18f * w.z);
                whiteBalance.tint.Override(0f * w.x + 4f * w.y + 2f * w.z);
            }

            bool probesOn = preset != GraphicsPreset.Low;
            float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-4f, 8f, elevation));
            for (int i = 0; i < probes.Length; i++)
            {
                if (probes[i] == null)
                {
                    continue;
                }
                if (probes[i].enabled != probesOn)
                {
                    probes[i].enabled = probesOn;
                }
                probes[i].intensity = Mathf.Lerp(0.12f, 1f, daylight);
            }
        }
    }
}
