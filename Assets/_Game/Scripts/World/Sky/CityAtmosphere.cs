using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World
{
    /// <summary>
    /// The state of the air for one moment: how closed the clouds are, mist, the colours of the sky and the fog, and how strong sun and sky light are.
    /// Everything follows from the time, the weather of the server and the date, so all players see the same. Low keeps the simple light it had, only
    /// its sky turns grey with the rain.
    /// </summary>
    public static class CityAtmosphere
    {
        /// <summary>Seconds in which clouds close when it starts to rain.</summary>
        public const float CloudSeconds = 18f;

        /// <summary>Light of the sun and the sky compared with Low, for Low, Medium and High. High has a wider range of brightness to put it in.</summary>
        public static readonly float[] SunBoost = { 1f, 1.35f, 1.75f };
        public static readonly float[] SkyBoost = { 1f, 1.5f, 1.75f };

        private static readonly Color TopRain = new Color(0.47f, 0.51f, 0.56f);
        private static readonly Color HorizonRain = new Color(0.63f, 0.66f, 0.69f);
        private static readonly Color MistDay = new Color(0.74f, 0.77f, 0.79f);

        private static readonly int TopId = Shader.PropertyToID("_CitySkyTop");
        private static readonly int HorizonId = Shader.PropertyToID("_CitySkyHorizon");
        private static readonly int SunWayId = Shader.PropertyToID("_CitySunWay");
        private static readonly int SunGlowId = Shader.PropertyToID("_CitySunGlow");
        private static readonly int CloudsId = Shader.PropertyToID("_CityClouds");

        private static readonly int RainId = Shader.PropertyToID("_CityRain");

        /// <summary>For pictures and tests: this much mist, or below 0 for what the day brings.</summary>
        public static float ForcedMist { get; set; } = -1f;

        /// <summary>0 open sky with some clouds, 1 grey all over.</summary>
        public static float Overcast { get; private set; }

        /// <summary>0 none, 1 thick morning fog.</summary>
        public static float Mist { get; private set; }

        /// <summary>The volumetric clouds are there (CloudDome).</summary>
        public static bool Volumetric { get; set; }

        /// <summary>Counts up whenever the air changed enough to see, for who only wants to work then.</summary>
        public static int Version { get; private set; }

        private static float shownOvercast = -1f;
        private static float shownMist = -1f;
        private static float cleared = -1f;
        private static float falling;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ForcedMist = -1f;
            Overcast = 0f;
            Mist = 0f;
            Volumetric = false;
            shownOvercast = -1f;
            shownMist = -1f;
            cleared = -1f;
        }

        /// <summary>Once per frame, before the sky and the fog are set.</summary>
        public static void Step(float seconds, float hours)
        {
            float wanted = WeatherService.IsRaining ? Mathf.Lerp(0.88f, 1f, WeatherService.StormBlend) : 0f;
            // Whoever comes in while it rains should not see the clouds close first.
            Overcast = cleared < 0f ? wanted : Mathf.MoveTowards(Overcast, wanted, seconds / CloudSeconds);
            cleared = 0f;
            falling = Mathf.MoveTowards(falling, WeatherService.IsRaining ? 1f + 0.6f * WeatherService.StormBlend : 0f, seconds / 6f);
            Shader.SetGlobalFloat(RainId, falling);
            Mist = ForcedMist >= 0f ? ForcedMist : MistAt(System.DateTime.UtcNow.DayOfYear, hours) * (1f - Overcast);
            if (Mathf.Abs(Overcast - shownOvercast) > 0.004f || Mathf.Abs(Mist - shownMist) > 0.004f || Overcast != shownOvercast && (Overcast == 0f || Overcast == 1f))
            {
                shownOvercast = Overcast;
                shownMist = Mist;
                Version++;
            }
        }

        /// <summary>Straight to the weather of now, for pictures.</summary>
        public static void Jump()
        {
            cleared = -1f;
        }

        /// <summary>Morning fog on about one day in four, thickest around eight, gone before noon. The same for everybody.</summary>
        public static float MistAt(int day, float hours)
        {
            uint h = (uint)(day * 374761393 + 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            float chance = ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            if (chance > 0.27f)
            {
                return 0f;
            }
            float strength = 0.45f + 0.55f * (1f - chance / 0.27f);
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4.5f, 7f, hours));
            float fall = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8.5f, 11.5f, hours));
            return strength * rise * fall;
        }

        /// <summary>The colour of far things and of the sky just above the ground.</summary>
        public static Color Horizon(float elevation)
        {
            Color clear = QualityLighting.FogColor(elevation);
            Vector3 w = QualityLighting.TimeWeights(elevation);
            float light = w.x + w.y * 0.42f + w.z * 0.055f;
            Color grey = HorizonRain * (light * (1f - 0.45f * WeatherService.StormBlend));
            Color mist = MistDay * (w.x + w.y * 0.55f + w.z * 0.07f);
            Color c = Color.Lerp(Color.Lerp(clear, grey, Overcast), mist, Mist * 0.85f);
            c.a = 1f;
            return c;
        }

        public static Color Top(float elevation)
        {
            Vector3 w = QualityLighting.TimeWeights(elevation);
            Color clear = SkyController.TopDay * w.x + SkyController.TopDusk * w.y + SkyController.TopNight * w.z;
            float light = w.x + w.y * 0.36f + w.z * 0.035f;
            Color grey = TopRain * (light * (1f - 0.5f * WeatherService.StormBlend));
            Color c = Color.Lerp(Color.Lerp(clear, grey, Overcast), MistDay * (light * 0.95f), Mist * 0.8f);
            c.a = 1f;
            return c;
        }

        /// <summary>The numbers that all shaders share.</summary>
        public static void Push(float elevation, Vector3 sunWay, GraphicsPreset preset)
        {
            Shader.SetGlobalColor(TopId, Top(elevation));
            Shader.SetGlobalColor(HorizonId, Horizon(elevation));
            // The glow stays for a while after the sun went under.
            float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-7f, 1f, elevation));
            float low = 1f - Mathf.InverseLerp(4f, 22f, elevation);
            Color glow = Color.Lerp(new Color(1f, 0.86f, 0.66f) * 0.35f, new Color(1.15f, 0.50f, 0.20f), low);
            float strength = preset == GraphicsPreset.Low ? 0f : up * (1f - Overcast) * (1f - Mist * 0.6f);
            Vector3 way = sunWay.sqrMagnitude > 0.001f ? sunWay.normalized : Vector3.up;
            Shader.SetGlobalVector(SunWayId, new Vector4(way.x, way.y, way.z, strength));
            Shader.SetGlobalColor(SunGlowId, glow);
            Shader.SetGlobalVector(CloudsId, new Vector4(Overcast, Mist, 1f, Volumetric && preset >= GraphicsPreset.High ? 1f : 0f));
        }

        private static float plainSun;
        private static Color plainSky;

        /// <summary>The light of this moment before the quality level does something with it (DayNightCycle).</summary>
        public static void Plain(float sun, Color sky)
        {
            plainSun = sun;
            plainSky = sky;
        }

        /// <summary>Makes sun and sky light as strong as outdoors on Medium and High; Low keeps what DayNightCycle set. Clouds take the sun away and spread its light.</summary>
        public static void Light(Light sun, float elevation, GraphicsPreset preset)
        {
            if (preset == GraphicsPreset.Low)
            {
                if (sun != null && sun.shadowStrength < 1f)
                {
                    sun.shadowStrength = 1f;
                }
                return;
            }
            float shut = Mathf.Max(Overcast, Mist * 0.8f);
            if (sun != null)
            {
                sun.intensity = plainSun * SunBoost[(int)preset] * (1f - 0.93f * shut);
                sun.shadowStrength = 1f - 0.5f * shut;
            }
            Color flat = plainSky.linear;
            float boost = SkyBoost[(int)preset];
            Vector3 w = QualityLighting.TimeWeights(elevation);
            // By day the sky gives much more than the flat light of Low; at night hardly, or the dark would be gone.
            boost = Mathf.Lerp(1f, boost, w.x + w.y * 0.7f);
            float spread = 1f + shut * (0.35f * w.x + 0.15f * w.y);
            Color up = Color.Lerp(flat, Top(elevation).linear, 0.35f) * (1.25f * boost * spread);
            Color side = Color.Lerp(flat, Horizon(elevation).linear, 0.25f) * (0.95f * boost * spread);
            // Light that comes back from the street is a bit warm.
            Color down = flat * (0.62f * boost);
            down.r *= 1.12f;
            down.b *= 0.86f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = up.gamma;
            RenderSettings.ambientEquatorColor = side.gamma;
            RenderSettings.ambientGroundColor = down.gamma;
        }

        /// <summary>From how far things are lost in the haze, as a share of the view distance.</summary>
        public static float FogEnd(float fraction)
        {
            float rain = Mathf.Lerp(1f, 0.72f, Overcast * WeatherService.Wetness);
            float storm = Mathf.Lerp(1f, 0.72f, WeatherService.StormBlend);
            return fraction * rain * storm * Mathf.Lerp(1f, 0.30f, Mist);
        }

        public static float FogStart(float fraction)
        {
            return fraction * Mathf.Lerp(1f, 0.25f, Mathf.Max(Overcast * 0.7f, Mist));
        }
    }
}
