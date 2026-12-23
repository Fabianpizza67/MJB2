using System;
using System.Threading.Tasks;
using CityGame.Settings;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>With ISLAND_SPOTS=coast in the environment: frame times and pictures at the harbour, the marina, a beach and the racetrack, in calm weather and in a storm.</summary>
    public static partial class IslandPlayTest
    {
        private static bool OnlyCoast => Environment.GetEnvironmentVariable("ISLAND_SPOTS") == "coast";

        private static async Task MeasureCoast()
        {
            HarbourShips.TestTime = new DateTime(2026, 12, 26, 15, 0, 0, DateTimeKind.Utc);
            Spot[] spots =
            {
                new Spot { name = "old city spawn", place = new Vector3(-7f, 0.3f, 7f), yaw = 90f },
                new Spot { name = "harbour, big ship", place = new Vector3(965f, 0.3f, 60f), yaw = 90f },
                new Spot { name = "marina", place = new Vector3(676f, 0.3f, 158f), yaw = 75f },
                new Spot { name = "beach in the west", place = new Vector3(-322f, 0.6f, -100f), yaw = 300f },
                new Spot { name = "beach in the south", place = new Vector3(300f, 1.2f, -505f), yaw = 120f },
                new Spot { name = "racetrack", place = new Vector3(834f, 0.3f, -440f), yaw = 105f },
                new Spot { name = "race stand", place = new Vector3(1012f, 2.4f, -419.4f), yaw = 225f },
                new Spot { name = "race office", place = new Vector3(952f, 0.3f, -409f), yaw = 180f },
                new Spot { name = "drag strip", place = new Vector3(717f, 0.3f, -383.5f), yaw = 85f },
                new Spot { name = "old city, again", place = new Vector3(-7f, 0.3f, 7f), yaw = 90f }
            };
            string wanted = Environment.GetEnvironmentVariable("ISLAND_PRESETS");
            foreach (GraphicsPreset preset in new[] { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High })
            {
                if (!string.IsNullOrEmpty(wanted) && !wanted.Contains(preset.ToString()))
                {
                    continue;
                }
                GraphicsSettings.Instance.SetPreset(preset);
                QualitySettings.vSyncCount = 0;
                await Go(spots[0].place, spots[0].yaw);
                await WarmUp();
                foreach (Spot spot in spots)
                {
                    await Go(spot.place, spot.yaw);
                    await Task.Delay(1800);
                    await One(preset + " " + spot.name);
                    await Picture(preset + "-" + spot.name.Replace(' ', '-').Replace(",", string.Empty));
                }
                if (preset == GraphicsPreset.High)
                {
                    await Go(spots[4].place, spots[4].yaw);
                    WeatherState.Instance.SetWeather(WeatherSetting.Storm);
                    SeaWaves.Set(SeaWaves.Storm);
                    await Task.Delay(1500);
                    await One(preset + " beach in a storm");
                    await Picture(preset + "-storm");
                    WeatherState.Instance.SetWeather(WeatherSetting.Clear);
                    SeaWaves.Set(SeaWaves.Calm);
                }
            }
            HarbourShips.TestTime = null;
        }
    }
}
