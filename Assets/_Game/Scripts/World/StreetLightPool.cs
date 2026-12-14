using CityGame.Settings;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// A small pool of real (shadowless) point lights that sit in the streetlights nearest to the camera, so the
    /// street gets warm light pools at night without hundreds of lights. Count per quality level: Low 4,
    /// Medium 8, High 16. All other lamps keep their cheap emissive head and glow. The nearest lamps are picked
    /// four times a second with fixed arrays (no allocations); by day every pooled light is off.
    /// </summary>
    public class StreetLightPool : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        public static readonly int[] LightCounts = { 4, 8, 16 };
        public const int MaxLights = 16;
        public const float Range = 18f;
        public const float Intensity = 40f;
        public const float UpdateInterval = 0.25f;
        public static readonly Color LightColor = new Color(1f, 0.8f, 0.55f);

        private readonly Light[] lights = new Light[MaxLights];
        private readonly int[] nearest = new int[MaxLights];
        private readonly float[] nearestDistance = new float[MaxLights];
        private float nextUpdate;

        /// <summary>How many pooled lights are switched on right now.</summary>
        public int ActiveCount { get; private set; }

        private void Start()
        {
            for (int i = 0; i < MaxLights; i++)
            {
                GameObject go = new GameObject("StreetLight_" + i);
                go.transform.SetParent(transform, false);
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = Range;
                light.color = LightColor;
                light.shadows = LightShadows.None;
                light.enabled = false;
                lights[i] = light;
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < nextUpdate)
            {
                return;
            }
            nextUpdate = Time.unscaledTime + UpdateInterval;
            Camera camera = Camera.main;
            Refresh(camera != null ? camera.transform.position : Vector3.zero, QualityTier.Current, CurrentLampFactor());
        }

        private static float CurrentLampFactor()
        {
            DayNightCycle cycle = DayNightCycle.Instance;
            return cycle != null ? cycle.LampFactor : 0f;
        }

        /// <summary>Places the preset's number of lights at the lamps nearest to <paramref name="viewer"/>. Public for tests.</summary>
        public int Refresh(Vector3 viewer, GraphicsPreset preset, float lampFactor)
        {
            int wanted = lampFactor > 0.01f ? Mathf.Min(LightCounts[(int)preset], MaxLights) : 0;
            int found = wanted > 0 ? FindNearest(viewer, wanted) : 0;
            for (int i = 0; i < MaxLights; i++)
            {
                Light light = lights[i];
                if (light == null)
                {
                    continue;
                }
                bool on = i < found;
                if (on)
                {
                    light.transform.position = LampRegistry.Positions[nearest[i]];
                    light.intensity = Intensity * lampFactor;
                }
                if (light.enabled != on)
                {
                    light.enabled = on;
                }
            }
            ActiveCount = found;
            return found;
        }

        private int FindNearest(Vector3 viewer, int wanted)
        {
            int count = 0;
            var positions = LampRegistry.Positions;
            for (int i = 0; i < positions.Count; i++)
            {
                float d = (positions[i] - viewer).sqrMagnitude;
                if (count == wanted && d >= nearestDistance[count - 1])
                {
                    continue;
                }
                int slot = count < wanted ? count++ : wanted - 1;
                while (slot > 0 && nearestDistance[slot - 1] > d)
                {
                    nearestDistance[slot] = nearestDistance[slot - 1];
                    nearest[slot] = nearest[slot - 1];
                    slot--;
                }
                nearestDistance[slot] = d;
                nearest[slot] = i;
            }
            return count;
        }
    }
}
