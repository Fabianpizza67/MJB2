using System.Collections.Generic;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Who gets a real head light. High: the own car and the nearest others, at most four together. Medium: only the own car. Low: nobody.
    /// All other cars have a soft patch of light on the road instead. Chosen four times a second, without garbage.
    /// </summary>
    public static class CarBeams
    {
        public static readonly int[] MostLights = { 0, 1, 4 };
        public const float Reach = 90f;
        /// <summary>By day nobody sees a beam: below this much night the lights are left out.</summary>
        public const float NightFrom = 0.05f;
        private const float Interval = 0.25f;
        private static readonly int GlowId = Shader.PropertyToID("_CarGlow");

        private static readonly List<VehicleVisual> cars = new List<VehicleVisual>(64);
        private static readonly int[] picked = new int[4];
        private static float[] distances = new float[64];
        private static float next;
        private static int frame = -1;

        /// <summary>How many real lights are on now (tests).</summary>
        public static int ActiveCount { get; private set; }

        public static void Add(VehicleVisual car)
        {
            if (!cars.Contains(car))
            {
                cars.Add(car);
            }
        }

        public static void Remove(VehicleVisual car)
        {
            cars.Remove(car);
        }

        /// <summary>How many lights a quality has room for, seen from a player who does or does not sit in a car with its lights on.</summary>
        public static int Most(GraphicsPreset preset, bool ownCar)
        {
            // The place of the own car stays free for it: others never take it.
            int most = MostLights[(int)preset];
            return ownCar ? most : Mathf.Max(0, most - 1);
        }

        /// <summary>Called by every car every frame; only the first one does something.</summary>
        public static void Tick()
        {
            if (frame == Time.frameCount)
            {
                return;
            }
            frame = Time.frameCount;
            float night = VehicleVisual.Night;
            // The glow round the lamps stays a little visible by day, the light on the road does not.
            Shader.SetGlobalVector(GlowId, new Vector4(Mathf.Lerp(0.2f, 1f, night), night, 0f, 0f));
            if (Time.unscaledTime >= next)
            {
                Choose();
            }
        }

        /// <summary>At once, for example when somebody switches the lights on.</summary>
        public static void Choose()
        {
            next = Time.unscaledTime + Interval;
            Camera cam = Camera.main;
            Vector3 viewer = cam != null ? cam.transform.position : Vector3.zero;
            if (distances.Length < cars.Count)
            {
                distances = new float[cars.Count * 2];
            }
            bool dark = VehicleVisual.Night > NightFrom;
            bool own = false;
            for (int i = 0; i < cars.Count; i++)
            {
                VehicleVisual car = cars[i];
                bool mine = car.IsOwn;
                bool shines = dark && car.HeadlightsOn;
                own |= mine && shines;
                distances[i] = !shines ? float.PositiveInfinity : mine ? -1f : (car.transform.position - viewer).sqrMagnitude;
                car.HasBeam = false;
            }
            int found = NearestPick.Pick(distances, cars.Count, Reach * Reach, Most(QualityTier.Current, own), picked);
            for (int i = 0; i < found; i++)
            {
                cars[picked[i]].HasBeam = true;
            }
            ActiveCount = found;
        }
    }
}
