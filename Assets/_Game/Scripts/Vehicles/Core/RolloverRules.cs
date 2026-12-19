using System;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What a rollover does to the car and how people push it back (vehicles.config.json, "rollover").</summary>
    [Serializable]
    public class RolloverConfig
    {
        /// <summary>A roll at this speed or faster breaks the engine of any car.</summary>
        public float engine_breaks_kmh = 95f;
        /// <summary>An engine with less health than this already breaks at the lower speed.</summary>
        public float damaged_engine_below = 60f;
        public float damaged_engine_breaks_kmh = 40f;
        /// <summary>Body damage of a roll: points on the sides and the windows for every km/h above this speed.</summary>
        public float damage_from_kmh = 20f;
        public float points_per_kmh = 0.5f;
        /// <summary>One person needs this long to push a car back; more people share the work, up to push_helpers.</summary>
        public float push_seconds = 5f;
        public float push_min_seconds = 2f;
        public int push_helpers = 3;

        public void Validate()
        {
            engine_breaks_kmh = Mathf.Clamp(engine_breaks_kmh, 1f, 1000f);
            damaged_engine_below = Mathf.Clamp(damaged_engine_below, 0f, 100f);
            damaged_engine_breaks_kmh = Mathf.Clamp(damaged_engine_breaks_kmh, 1f, engine_breaks_kmh);
            damage_from_kmh = Mathf.Clamp(damage_from_kmh, 0f, 300f);
            points_per_kmh = Mathf.Clamp(points_per_kmh, 0f, 20f);
            push_seconds = Mathf.Clamp(push_seconds, 0.5f, 120f);
            push_min_seconds = Mathf.Clamp(push_min_seconds, 0.5f, push_seconds);
            push_helpers = Mathf.Clamp(push_helpers, 1, 10);
        }
    }

    /// <summary>The rules of rollovers without any objects, so the tests can check every case. Only the server decides with them.</summary>
    public static class RolloverRules
    {
        /// <summary>Nobody pushes: the progress is gone again after this many seconds.</summary>
        private const float LoseSeconds = 2.5f;

        /// <summary>How long this many people need to push a car back.</summary>
        public static float PushSeconds(RolloverConfig config, int people)
        {
            return Mathf.Max(config.push_min_seconds, config.push_seconds / Mathf.Clamp(people, 1, config.push_helpers));
        }

        /// <summary>The progress (0..1) after <paramref name="dt"/> seconds.</summary>
        public static float Push(RolloverConfig config, float progress, int people, float dt)
        {
            return Mathf.Clamp01(people > 0 ? progress + dt / PushSeconds(config, people) : progress - dt / LoseSeconds);
        }

        /// <summary>A light roll does nothing to a healthy engine; a fast one, or one with an engine that was already bad, breaks it.</summary>
        public static bool BreaksEngine(RolloverConfig config, float kmh, float engineHealth)
        {
            return kmh >= config.engine_breaks_kmh || engineHealth < config.damaged_engine_below && kmh >= config.damaged_engine_breaks_kmh;
        }

        /// <summary>Damage points on the sides and the windows.</summary>
        public static float Points(RolloverConfig config, float kmh)
        {
            return Mathf.Max(0f, kmh - config.damage_from_kmh) * config.points_per_kmh;
        }
    }
}
