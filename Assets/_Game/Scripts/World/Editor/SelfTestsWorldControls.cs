using System;
using CityGame.Core.EditorTools;
using CityGame.Net;
using CityGame.Server;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Admin control of the clock and the weather without Play mode: the words of settime and setweather, setting and freezing
    /// the clock (a frozen clock keeps its time and does not count days while the server is off), the three weathers, and the
    /// storm and frozen flags surviving a save in a store (-nodb here, the MariaDB test copy from SelfTestsStore).
    /// </summary>
    public static class SelfTestsWorldControls
    {
        public static void Run()
        {
            Words();
            Clock();
            Weather();
            MemoryStore memory = new MemoryStore(() => DateTime.UtcNow);
            StoreRoundTrip(memory, () => memory, "[-nodb] ");
        }

        private static void Words()
        {
            bool ok = WorldControlRules.TryParseTime("21:30", out float evening) && Mathf.Approximately(evening, 21.5f)
                && WorldControlRules.TryParseTime("7:05", out float early) && Mathf.Abs(early - (7f + 5f / 60f)) < 0.001f
                && WorldControlRules.TryParseTime(" Night ", out float night) && Mathf.Approximately(night, WorldControlRules.Night)
                && WorldControlRules.TryParseTime("morning", out float morning) && morning > 8f && morning < 11f;
            SelfTests.Check(ok, "world: settime understands HH:MM and the named times");
            SelfTests.Check(!WorldControlRules.TryParseTime("24:00", out _) && !WorldControlRules.TryParseTime("12:5", out _) && !WorldControlRules.TryParseTime("-1:00", out _)
                && !WorldControlRules.TryParseTime("12:60", out _) && !WorldControlRules.TryParseTime("lunch", out _) && !WorldControlRules.TryParseTime("1:2:3", out _),
                "world: settime refuses impossible times and unknown words");
            SelfTests.Check(WorldControlRules.TryParseWeather("STORM", out WeatherSetting storm) && storm == WeatherSetting.Storm
                && WorldControlRules.TryParseWeather("clear", out WeatherSetting clear) && clear == WeatherSetting.Clear
                && !WorldControlRules.TryParseWeather("snow", out _), "world: setweather understands clear, rain and storm only");
            SelfTests.Check(WorldControlRules.FormatTime(23.999f) == "00:00" && WorldControlRules.FormatTime(9.5f) == "09:30", "world: times are shown as HH:MM");
            SelfTests.Check(Mathf.Approximately(DayNightCycle.OffsetFor(23f, 10f), 13f) && Mathf.Approximately(DayNightCycle.OffsetFor(2f, 22f), 4f),
                "world: the clock offset wraps around midnight");
        }

        private static void Clock()
        {
            GameObject go = new GameObject("TestClock");
            try
            {
                DayNightCycle clock = go.AddComponent<DayNightCycle>();
                clock.ServerSetHours(23f);
                SelfTests.Check(Mathf.Abs(SunMath.DeltaHours(clock.ClockHours, 23f)) < 0.02f && !clock.Frozen, "world: settime moves the clock");
                clock.ServerFreeze(true);
                float frozenAt = clock.ClockHours;
                clock.ServerSetHours(7.5f);
                SelfTests.Check(clock.Frozen && Mathf.Abs(clock.ClockHours - 7.5f) < 0.001f && Mathf.Abs(frozenAt - 23f) < 0.02f,
                    "world: a frozen clock stays frozen and takes a new time");
                clock.ServerFreeze(false);
                SelfTests.Check(!clock.Frozen && Mathf.Abs(SunMath.DeltaHours(clock.ClockHours, 7.5f)) < 0.02f, "world: unfreezing runs on from the frozen time");

                clock.ServerRestore(5f, 4, 20f, DateTime.UtcNow.AddHours(-30), true);
                SelfTests.Check(clock.Frozen && clock.DayCount == 4 && Mathf.Abs(clock.ClockHours - 20f) < 0.001f,
                    "world: a frozen clock comes back at its time and counts no days while the server was off");
                clock.ServerRestore(5f, 4, 20f, DateTime.UtcNow.AddHours(-30), false);
                SelfTests.Check(!clock.Frozen && clock.DayCount == 6, "world: a running clock counts the days the server was off");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void Weather()
        {
            GameObject go = new GameObject("TestWeather");
            IWeatherService before = WeatherService.Current;
            try
            {
                WeatherState weather = go.AddComponent<WeatherState>();
                weather.SetWeather(WeatherSetting.Storm);
                SelfTests.Check(weather.IsStorm && weather.IsRaining && weather.Setting == WeatherSetting.Storm, "weather: a storm rains");
                weather.Advance(WeatherState.StormFadeSeconds * 0.5f);
                float half = weather.StormBlend;
                weather.Advance(WeatherState.StormFadeSeconds);
                SelfTests.Check(half > 0.3f && half < 0.7f && Mathf.Approximately(weather.StormBlend, 1f), "weather: a storm builds up over " + WeatherState.StormFadeSeconds + " s");
                weather.SetWeather(WeatherSetting.Rain);
                SelfTests.Check(!weather.IsStorm && weather.IsRaining && weather.Setting == WeatherSetting.Rain, "weather: rain without the storm");
                weather.SetWeather(WeatherSetting.Storm);
                weather.SetRaining(false);
                SelfTests.Check(!weather.IsStorm && !weather.IsRaining && weather.Setting == WeatherSetting.Clear, "weather: stopping the rain also ends the storm");
                weather.ServerRestore(false, 0.4f, true);
                SelfTests.Check(weather.IsStorm && weather.IsRaining && Mathf.Approximately(weather.StormBlend, 1f), "weather: a saved storm comes back as a storm");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                WeatherService.Current = before;
            }
        }

        /// <summary>The storm and frozen flags survive a save and a fresh store object.</summary>
        public static void StoreRoundTrip(IGameStore store, Func<IGameStore> reopen, string prefix)
        {
            WriteQueue queue = new WriteQueue(store);
            SavedWorld before = store.LoadWorld();
            try
            {
                DateTime at = new DateTime(2026, 12, 17, 20, 0, 0, DateTimeKind.Utc);
                queue.Add(new WorldJob
                {
                    world = new SavedWorld { exists = true, timeOfDay = 21.25f, clockOffsetHours = 3f, dayCount = 9, raining = true, wetness = 0.5f, savedAtUtc = at, storm = true, clockFrozen = true }
                });
                Flush(queue);
                SavedWorld back = reopen().LoadWorld();
                SelfTests.Check(back.exists && back.storm && back.clockFrozen && back.raining && Mathf.Abs(back.timeOfDay - 21.25f) < 0.001f && back.dayCount == 9,
                    prefix + "world: storm and frozen clock are saved");
                queue.Add(new WorldJob { world = new SavedWorld { exists = true, timeOfDay = 8f, dayCount = 9, savedAtUtc = at } });
                Flush(queue);
                back = reopen().LoadWorld();
                SelfTests.Check(!back.storm && !back.clockFrozen && !back.raining, prefix + "world: clear weather and a running clock are saved");
            }
            finally
            {
                if (before.exists)
                {
                    queue.Add(new WorldJob { world = before });
                    queue.Publish();
                    queue.WaitUntilStored(10000);
                }
                queue.Dispose();
            }
        }

        private static void Flush(WriteQueue queue)
        {
            queue.Publish();
            if (!queue.WaitUntilStored(10000))
            {
                throw new TimeoutException("the store did not take the changes");
            }
        }
    }
}
