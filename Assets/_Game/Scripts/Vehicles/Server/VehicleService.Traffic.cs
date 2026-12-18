using CityGame.World.Roads;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The server sees who drives through a red light or past a speed camera and raises an event in <see cref="TrafficEvents"/>. Nobody
    /// is stopped or fined: that is for the law step.
    /// </summary>
    public sealed partial class VehicleService
    {
        private const float TrafficSeconds = 0.1f;

        private float nextTraffic;

        private void WatchTraffic()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || Time.unscaledTime < nextTraffic)
            {
                return;
            }
            nextTraffic = Time.unscaledTime + TrafficSeconds;
            double time = manager.ServerTime.Time;
            foreach (VehicleEntry entry in byId.Values)
            {
                if (entry.net == null || !entry.net.IsSpawned || entry.net.Driver == VehicleSeats.Empty)
                {
                    entry.watched = false;
                    continue;
                }
                VehicleState state = entry.net.Authority.State;
                Vector2 now = new Vector2(state.position.x, state.position.z);
                if (entry.watched)
                {
                    Watch(entry.saved.id, entry.watchedAt, now, state.SpeedKmh, time);
                }
                entry.watched = true;
                entry.watchedAt = now;
            }
        }

        /// <summary>One car moved from one point to another.</summary>
        public static void Watch(long car, Vector2 before, Vector2 now, float kmh, double time)
        {
            int arm = TrafficLights.Crossed(before, now);
            if (arm >= 0 && TrafficLights.Cars(TrafficLights.Arms[arm], time) == LightColour.Red)
            {
                TrafficEvents.RaiseRedLight(car, arm, time);
            }
            SpeedZones zones = SpeedZones.City;
            for (int i = 0; i < zones.cameras.Length; i++)
            {
                if (zones.cameras[i].Passed(before, now))
                {
                    TrafficEvents.RaiseSpeedCamera(car, zones.cameras[i].id, kmh, zones.LimitAt(now.x, now.y), time);
                }
            }
        }
    }
}
