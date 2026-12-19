using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What is under the tyres, as far as the ears care.</summary>
    public enum RoadKind
    {
        Smooth,
        Rough,
        Grass
    }

    /// <summary>The sums behind the car sounds: which loops play how fast and how loud, and how many cars get them. No Unity objects, so all of it is tested.</summary>
    public static class CarSoundRules
    {
        public const float MaxDistance = 70f;
        public const float SirenDistance = 260f;
        public const float SpeedOfSound = 343f;
        /// <summary>A hybrid drives on its battery below this speed and this many revs.</summary>
        private const float ElectricSpeed = 50f / 3.6f;
        private const float ElectricRpm = 2600f;

        private static readonly int[] FullCars = { 3, 4, 6 };
        private static readonly int[] SimpleCars = { 3, 6, 8 };

        /// <summary>Cars with all their sounds: the nearest few, and the own car always.</summary>
        public static int Full(GraphicsPreset preset)
        {
            return FullCars[(int)preset];
        }

        /// <summary>The next nearest cars: one plain engine loop each.</summary>
        public static int Simple(GraphicsPreset preset)
        {
            return SimpleCars[(int)preset];
        }

        // ---------------------------------------------------------------- engine

        /// <summary>Between which two loops an engine speed lies: the lower one, and 0..1 how far it is to the next.</summary>
        public static int Band(EngineVoice v, float rpm, out float toNext)
        {
            const int last = EngineSynth.Steps - 1;
            float place = Mathf.Log(Mathf.Max(rpm, 1f) / v.idle) / Mathf.Log(v.redline / v.idle) * last;
            place = Mathf.Clamp(place, 0f, last);
            int lower = Mathf.Min((int)place, last - 1);
            toNext = place - lower;
            return lower;
        }

        /// <summary>How fast a loop has to play to sound like this engine speed.</summary>
        public static float Pitch(float rpm, float loopRpm)
        {
            return Mathf.Clamp(rpm / Mathf.Max(1f, loopRpm), 0.25f, 3f);
        }

        /// <summary>Where a second loop has to start so both are at the same point of the engine's cycle (both begin with cylinder one).</summary>
        public static int SamePlace(int place, float loopRpm, float otherRpm, int otherLength)
        {
            float cycles = place * loopRpm / (120f * SoundMath.Rate);
            int samples = Mathf.RoundToInt((cycles - Mathf.Floor(cycles)) * 120f * SoundMath.Rate / otherRpm);
            return Mathf.Clamp(samples, 0, otherLength - 1);
        }

        /// <summary>Crossfade: together the two loops stay equally loud.</summary>
        public static float FadeOut(float t)
        {
            return Mathf.Cos(Mathf.Clamp01(t) * Mathf.PI * 0.5f);
        }

        public static float FadeIn(float t)
        {
            return Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI * 0.5f);
        }

        /// <summary>Louder with more revs, and much louder with the throttle open.</summary>
        public static float EngineVolume(float load, float revs)
        {
            return 0.26f + 0.24f * Mathf.Clamp01(revs) + 0.5f * Mathf.Clamp01(load);
        }

        public static bool OnBattery(VehicleModelConfig model, float speed, float rpm, bool batteryLeft)
        {
            return model.Energy == EnergyKind.Electric || model.Energy == EnergyKind.Hybrid && batteryLeft && Mathf.Abs(speed) < ElectricSpeed && rpm < ElectricRpm;
        }

        /// <summary>A motor hums louder the faster it turns, and a bit more when it works.</summary>
        public static float MotorVolume(float load, float turns)
        {
            return Mathf.Clamp01(turns * 1.6f) * (0.45f + 0.55f * Mathf.Clamp01(load));
        }

        /// <summary>At the red line with the throttle open the engine is cut off and on, fourteen times a second.</summary>
        public static float Limiter(float rpm, float redline, float load, float time)
        {
            return rpm < redline * 0.985f || load < 0.2f || Mathf.Repeat(time * 14f, 1f) < 0.55f ? 1f : 0.3f;
        }

        /// <summary>Higher when it comes, lower when it goes. The speed is how fast it moves away, m/s.</summary>
        public static float Doppler(float awaySpeed)
        {
            return Mathf.Clamp(SpeedOfSound / Mathf.Max(60f, SpeedOfSound + awaySpeed), 0.75f, 1.35f);
        }

        // ---------------------------------------------------------------- tyres and wind

        public static RoadKind RoadOf(string surface)
        {
            switch (surface)
            {
                case "grass": return RoadKind.Grass;
                case "cobbles":
                case "paving":
                case "wood": return RoadKind.Rough;
                default: return RoadKind.Smooth;
            }
        }

        public static float SquealVolume(float slip, float speed, RoadKind road)
        {
            return road == RoadKind.Grass ? 0f : Mathf.Clamp01((slip - 0.25f) * 1.6f) * Mathf.Clamp01(Mathf.Abs(speed) / 10f) * (road == RoadKind.Rough ? 0.6f : 1f);
        }

        public static float RoadVolume(float speed, RoadKind road)
        {
            float v = Mathf.Clamp01((Mathf.Abs(speed) - 1f) / 34f);
            return Mathf.Sqrt(v) * (road == RoadKind.Smooth ? 0.4f : road == RoadKind.Rough ? 0.75f : 0.65f);
        }

        /// <summary>Wind grows with the square of the speed; an open window lets it in. <paramref name="closed"/>: 1 = all shut.</summary>
        public static float WindVolume(float speed, float closed)
        {
            float v = Mathf.Abs(speed) / 45f;
            return Mathf.Clamp01(v * v * Mathf.Lerp(1.5f, 0.45f, closed));
        }

        /// <summary>How loud the indicator relay is next to a car.</summary>
        public static float TickOutside(float distance)
        {
            return 0.14f * Mathf.Clamp01(1f - distance / 10f);
        }

        // ---------------------------------------------------------------- crashes

        /// <summary>How loud a crash is from the health it cost (all parts together).</summary>
        public static float CrashVolume(int lost)
        {
            return Mathf.Clamp(0.35f + lost / 70f, 0.35f, 1f);
        }

        public static bool IsHeavy(int lost)
        {
            return lost >= 18;
        }

        public static CarSound HornOf(VehicleTier tier)
        {
            switch (tier)
            {
                case VehicleTier.Cheap: return CarSound.HornCheap;
                case VehicleTier.Top: return CarSound.HornTop;
                case VehicleTier.Super: return CarSound.HornSuper;
                case VehicleTier.Police: return CarSound.HornPolice;
                default: return CarSound.HornMid;
            }
        }
    }
}
