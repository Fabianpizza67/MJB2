using Unity.Netcode;
using UnityEngine;

namespace CityGame.World.Coast
{
    /// <summary>
    /// The waves of the open sea. The same sum of three waves is in CityWater.shader, driven by the clock of the server, so a boat rides on the waves you
    /// see and everybody sees the same ones. Their height follows the weather: calm, choppy in rain, high in a storm. Canals stay flat.
    /// </summary>
    public static class SeaWaves
    {
        public const float Calm = 0.10f;
        public const float Rain = 0.22f;
        public const float Storm = 0.62f;

        /// <summary>Metres from the old quays where the waves reach their full height.</summary>
        private const float FullAt = 40f;

        // Direction x, z, length in metres and share of the height. The same numbers are in the shader.
        private static readonly Vector4[] Parts = { new Vector4(0.80f, 0.60f, 38f, 0.55f), new Vector4(-0.35f, 0.94f, 23f, 0.30f), new Vector4(0.96f, -0.28f, 14f, 0.15f) };
        private const float Turns = 1000f;

        private static readonly int TimeId = Shader.PropertyToID("_CitySeaTime");
        private static readonly int HeightId = Shader.PropertyToID("_CitySeaHeight");

        /// <summary>The height of the biggest waves now, in metres from the calm level.</summary>
        public static float Height { get; private set; } = Calm;

        /// <summary>The clock of the waves in seconds, the same on every computer.</summary>
        public static float Clock
        {
            get
            {
                NetworkManager m = NetworkManager.Singleton;
                double t = m != null && m.IsListening ? m.ServerTime.Time : Time.timeAsDouble;
                return (float)(t % Turns);
            }
        }

        public static float HeightFor(bool raining, float storm)
        {
            return Mathf.Lerp(raining ? Rain : Calm, Storm, Mathf.Clamp01(storm));
        }

        /// <summary>Once per frame on a computer with a screen, and on the server before the boats move.</summary>
        public static void Tick(float seconds)
        {
            IWeatherService w = WeatherService.Current;
            float wanted = w != null ? HeightFor(w.IsRaining, w.StormBlend) : Calm;
            Height = Mathf.MoveTowards(Height, wanted, seconds * 0.03f);
            Shader.SetGlobalFloat(TimeId, Clock);
            Shader.SetGlobalFloat(HeightId, Height);
        }

        /// <summary>For tests and pictures: this height at once.</summary>
        public static void Set(float height)
        {
            Height = height;
        }

        /// <summary>0 at the old quays and in the canals, 1 in the open sea.</summary>
        public static float Room(float x, float z)
        {
            float best = float.MaxValue;
            for (int i = 0; i < CoastData.Old.Length; i++)
            {
                Rect r = CoastData.Old[i];
                float dx = Mathf.Max(0f, Mathf.Max(r.xMin - x, x - r.xMax));
                float dz = Mathf.Max(0f, Mathf.Max(r.yMin - z, z - r.yMax));
                best = Mathf.Min(best, dx * dx + dz * dz);
            }
            return Mathf.Clamp01(Mathf.Sqrt(best) / FullAt);
        }

        /// <summary>The water surface at a place: metres above the calm level.</summary>
        public static float At(float x, float z, float clock)
        {
            float depth = MapLayout.WaterLevel - CoastData.Current.HeightAt(x, z);
            float free = Mathf.Clamp01(depth / 3f) * Room(x, z);
            if (free <= 0f || CoastData.IsOld(x, z))
            {
                return 0f;
            }
            float sum = 0f;
            for (int i = 0; i < Parts.Length; i++)
            {
                sum += Parts[i].w * Mathf.Sin(Phase(i, x, z, clock));
            }
            return sum * Height * free;
        }

        private static float Phase(int i, float x, float z, float clock)
        {
            // A whole number of waves in the time after which the clock starts again, so nothing jumps then.
            float k = 2f * Mathf.PI / Parts[i].z;
            float speed = Mathf.Round(Mathf.Sqrt(9.81f * k) * Turns / (2f * Mathf.PI)) * 2f * Mathf.PI / Turns;
            return k * (Parts[i].x * x + Parts[i].y * z) + speed * clock;
        }
    }
}
