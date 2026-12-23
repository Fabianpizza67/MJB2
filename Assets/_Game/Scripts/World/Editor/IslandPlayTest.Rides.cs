using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Bikes;
using CityGame.Life;
using CityGame.Rides;
using CityGame.Settings;
using CityGame.Transit;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>With ISLAND_SPOTS=rides in the environment: the frame at the market with nothing, with 25 bikes, and with 25 bikes and all buses in view; and along the bus line.</summary>
    public static partial class IslandPlayTest
    {
        private static bool OnlyRides => Environment.GetEnvironmentVariable("ISLAND_SPOTS") == "rides";

        private static async Task MeasureRides()
        {
            LifeWorld life = LifeWorld.Current;
            BusLine line = BusLine.City;
            await Go(new Vector3(584f, 0.3f, -123.5f), 95f);
            GraphicsSettings.Instance.SetPreset(GraphicsPreset.Low);
            QualitySettings.vSyncCount = 0;
            await WarmUp();
            List<BikeNet> bikes = new List<BikeNet>();
            foreach (BikeNet bike in UnityEngine.Object.FindObjectsByType<BikeNet>(FindObjectsSortMode.None))
            {
                bikes.Add(bike);
            }
            Check(bikes.Count >= 25, "there are bikes to measure: " + bikes.Count);
            foreach (GraphicsPreset preset in new[] { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High })
            {
                GraphicsSettings.Instance.SetPreset(preset);
                QualitySettings.vSyncCount = 0;
                foreach (string what in new[] { "nothing", "25 bikes", "25 bikes and 4 buses", "nothing, again" })
                {
                    bool near = what.StartsWith("25");
                    for (int i = 0; i < bikes.Count; i++)
                    {
                        bikes[i].ServerPlace(new RideState { x = near ? 594f + i * 0.9f : -900f, y = 0.15f, z = near ? -126.5f - i % 3 * 1.6f : 900f, yaw = 20f });
                    }
                    for (int i = 0; i < life.Transit.Buses.Count; i++)
                    {
                        // Beside its line a bus waits where it is; that keeps the picture the same.
                        BusEntry bus = life.Transit.Buses[i];
                        bus.beside = 99f;
                        bus.lost = -9999f;
                        RideState at = line.PoseAt(line.stops[0].at + i * 10.5f, 0f, BusBody.Spec);
                        at.y = what.EndsWith("buses") ? 0.02f : -60f;
                        bus.net.ServerPlace(at);
                    }
                    await Task.Delay(1500);
                    int seen = 0;
                    foreach (BikeNet bike in bikes)
                    {
                        seen += Vector3.Distance(bike.transform.position, Player.transform.position) < 45f && bike.GetComponentInChildren<MeshRenderer>().isVisible ? 1 : 0;
                    }
                    Check(near ? seen > 20 : seen == 0, preset + " " + what + ": " + seen + " bikes in view");
                    await One(preset + " market, " + what + " (" + seen + " seen)");
                    if (near)
                    {
                        await Picture(preset + "-" + what.Replace(' ', '-'));
                    }
                }
            }
            GraphicsSettings.Instance.SetPreset(GraphicsPreset.Low);
            QualitySettings.vSyncCount = 0;
            for (int i = 0; i < life.Transit.Buses.Count; i++)
            {
                life.Transit.Buses[i].beside = 0f;
            }
            await AlongTheLine(line);
        }

        /// <summary>Past half of the stops at 90 km/h, twice as fast as a bus: does loading the streets hitch?</summary>
        private static async Task AlongTheLine(BusLine line)
        {
            List<float> times = new List<float>();
            await Go(new Vector3(line.At(0f).x, 0.3f, line.At(0f).y), 90f);
            await Task.Delay(1500);
            float far = 0f;
            while (far < 1700f)
            {
                far += 25f * Time.unscaledDeltaTime;
                RideState at = line.PoseAt(far, 0f, BusBody.Spec);
                Player.ServerTeleport(new Vector3(at.x, 2f, at.z), at.yaw);
                int frame = Time.frameCount;
                while (Time.frameCount == frame)
                {
                    await Task.Yield();
                }
                times.Add(Time.unscaledDeltaTime * 1000f);
            }
            times.Sort();
            Numbers.AppendLine("Low, along the bus line at 90 km/h with everything driving: " + times.Count + " frames, middle " + times[times.Count / 2].ToString("0.0") + " ms, 99 percent under "
                + times[times.Count * 99 / 100].ToString("0.0") + " ms, longest " + times[times.Count - 1].ToString("0.0") + " ms");
        }
    }
}
