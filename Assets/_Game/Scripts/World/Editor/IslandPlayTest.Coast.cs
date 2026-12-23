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
            GraphicsSettings.Instance.SetPreset(GraphicsPreset.Low);
            QualitySettings.vSyncCount = 0;
            await AlongTheCoast();
            HarbourShips.TestTime = null;
        }

        /// <summary>From the harbour past the racetrack and the beaches to the west, at 145 km/h: the longest frames say whether loading hitches.</summary>
        private static async Task AlongTheCoast()
        {
            Vector2[] way = { new Vector2(965f, 60f), new Vector2(1000f, -300f), new Vector2(980f, -400f), new Vector2(700f, -404f), new Vector2(400f, -470f), new Vector2(0f, -440f), new Vector2(-240f, -100f) };
            await Go(new Vector3(way[0].x, 0.3f, way[0].y), 180f);
            await Task.Delay(1500);
            System.Collections.Generic.List<float> times = new System.Collections.Generic.List<float>();
            for (int i = 0; i + 1 < way.Length; i++)
            {
                float length = (way[i + 1] - way[i]).magnitude;
                float yaw = Mathf.Atan2(way[i + 1].x - way[i].x, way[i + 1].y - way[i].y) * Mathf.Rad2Deg;
                for (float far = 0f; far < length; far += 40f * Time.unscaledDeltaTime)
                {
                    Vector2 at = Vector2.Lerp(way[i], way[i + 1], far / length);
                    Player.ServerTeleport(new Vector3(at.x, 3f, at.y), yaw);
                    int frame = Time.frameCount;
                    while (Time.frameCount == frame)
                    {
                        await Task.Yield();
                    }
                    times.Add(Time.unscaledDeltaTime * 1000f);
                }
            }
            times.Sort();
            Numbers.AppendLine("Low, along the coast at 145 km/h: " + times.Count + " frames, middle " + times[times.Count / 2].ToString("0.0") + " ms, 99 percent under " + times[times.Count * 99 / 100].ToString("0.0")
                + " ms, longest " + times[times.Count - 1].ToString("0.0") + " ms");
        }
    }
}
