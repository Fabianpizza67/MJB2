namespace CityGame.World
{
    /// <summary>What the sky is doing right now, as everyone sees it.</summary>
    public enum WeatherKind : byte
    {
        /// <summary>No rain, surfaces dry.</summary>
        Dry = 0,
        /// <summary>Raining: surfaces get wet quickly.</summary>
        Raining = 1,
        /// <summary>The rain has stopped and surfaces are drying.</summary>
        Wet = 2
    }

    /// <summary>The weather an admin can set.</summary>
    public enum WeatherSetting : byte
    {
        Clear = 0,
        Rain = 1,
        Storm = 2
    }

    /// <summary>
    /// The weather as the rest of the game sees it. Today only a debug toggle drives it; a full weather system
    /// (forecast, seasons, automatic showers) can later implement this interface or call <see cref="SetRaining"/>
    /// on the server without the surfaces, rain effect or tests changing.
    /// </summary>
    public interface IWeatherService
    {
        WeatherKind State { get; }

        /// <summary>True while it rains.</summary>
        bool IsRaining { get; }

        /// <summary>True while an admin has set a storm (it always rains then).</summary>
        bool IsStorm { get; }

        /// <summary>0 (no storm) to 1 (full storm), eased on every machine so the light changes smoothly.</summary>
        float StormBlend { get; }

        /// <summary>How wet roads and pavements are, 0 (dry) to 1 (soaked), on this machine.</summary>
        float Wetness { get; }

        /// <summary>True when this machine may change the weather (the server, or offline play).</summary>
        bool CanControl { get; }

        /// <summary>Server only: starts or stops the rain. Returns false when this machine may not.</summary>
        bool SetRaining(bool raining);
    }

    /// <summary>Where the active weather lives. Null-safe readers return dry weather when there is none.</summary>
    public static class WeatherService
    {
        public static IWeatherService Current { get; set; }

        public static float Wetness => Current != null ? Current.Wetness : 0f;

        public static bool IsRaining => Current != null && Current.IsRaining;

        public static WeatherKind State => Current != null ? Current.State : WeatherKind.Dry;

        public static bool IsStorm => Current != null && Current.IsStorm;

        public static float StormBlend => Current != null ? Current.StormBlend : 0f;
    }
}
