using CityGame.Settings;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>
    /// The few numbers the island's shader needs (night, brick lines, the tired lamps of the apartments) and a pool of three small lights without
    /// shadows for people inside a building; the rooms themselves carry their light in the mesh.
    /// </summary>
    public sealed class IslandLighting : MonoBehaviour
    {
        private const int Lights = 3;
        private const float Range = 7f;
        private const float Strength = 5f;

        private static readonly int Night = Shader.PropertyToID("_CityNight");
        private static readonly int Lines = Shader.PropertyToID("_CityLines");
        private static readonly int Flicker = Shader.PropertyToID("_CityFlicker");

        private readonly Light[] lights = new Light[Lights];
        private float next;

        /// <summary>The tired lamps: mostly steady, now and then a short dip. 0.55 to 1, never a hard flash.</summary>
        public static float FlickerAt(float time)
        {
            float slow = Mathf.PerlinNoise(time * 0.7f, 3.1f);
            float quick = Mathf.PerlinNoise(time * 9f, 7.7f);
            float dip = Mathf.InverseLerp(0.62f, 0.75f, slow) * Mathf.InverseLerp(0.35f, 0.65f, quick);
            return 1f - 0.45f * dip;
        }

        private void Awake()
        {
            for (int i = 0; i < Lights; i++)
            {
                GameObject go = new GameObject("RoomLight_" + i);
                go.transform.SetParent(transform, false);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = Range;
                l.intensity = Strength;
                l.color = new Color(1f, 0.88f, 0.72f);
                l.shadows = LightShadows.None;
                l.enabled = false;
                lights[i] = l;
            }
        }

        private void Update()
        {
            Shader.SetGlobalFloat(Flicker, FlickerAt(Time.time));
            if (Time.unscaledTime < next)
            {
                return;
            }
            next = Time.unscaledTime + 0.25f;
            DayNightCycle day = DayNightCycle.Instance;
            Shader.SetGlobalFloat(Night, day != null ? day.LampFactor : 0f);
            Shader.SetGlobalFloat(Lines, QualityTier.Current == GraphicsPreset.Low ? 0f : 1f);
            Camera eye = Camera.main;
            InteriorStreamer rooms = InteriorStreamer.Instance;
            int count = eye != null && rooms != null ? rooms.NearestLamps(eye.transform.position, lights) : 0;
            for (int i = 0; i < Lights; i++)
            {
                bool on = i < count;
                if (lights[i].enabled != on)
                {
                    lights[i].enabled = on;
                }
            }
        }
    }
}
