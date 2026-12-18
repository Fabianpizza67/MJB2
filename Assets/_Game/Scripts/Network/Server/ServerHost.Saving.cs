#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Health;
using CityGame.Net;
using CityGame.Player;
using CityGame.Server;
using CityGame.World;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network.Server
{
    /// <summary>Positions and the world are saved every minute, when a player leaves and when the server stops.</summary>
    public partial class ServerHost
    {
        private const float SaveInterval = 60f;

        private float nextSave = SaveInterval;

        private void UpdateSaving()
        {
            if (Time.unscaledTime < nextSave)
            {
                return;
            }
            nextSave = Time.unscaledTime + SaveInterval;
            SaveEverything();
        }

        /// <summary>Queues every online player's position and the world state. Money and shops are already saved.</summary>
        public int SaveEverything()
        {
            List<OnlineSession> all = sessions.Snapshot();
            int saved = 0;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkObject player = PlayerRegistry.Get(all[i].clientId);
                if (player != null)
                {
                    QueuePosition(all[i], player.transform.position, player.transform.eulerAngles.y);
                    saved++;
                }
            }
            SaveWorld();
            return saved;
        }

        private void OnPlayerLeaving(ulong clientId, Vector3 position, float yaw)
        {
            OnlineSession session = sessions.FindClient(clientId);
            if (session != null && !closed)
            {
                QueuePosition(session, position, yaw);
            }
        }

        private void QueuePosition(OnlineSession session, Vector3 position, float yaw)
        {
            CharacterEntry character = CharacterService.Exists ? CharacterService.Current.Find(session.clientId) : null;
            if (character != null && !character.inWorld)
            {
                // Still in the character creator (waiting below the city): the saved place stays as it was.
                return;
            }
            float health = PlayerHealth.ForSaving(session.clientId, ref position, ref yaw);
            queue.Add(new PositionJob
            {
                health = health,
                accountId = session.accountId,
                position = new SavedPosition { exists = true, x = position.x, y = position.y, z = position.z, yaw = yaw }
            });
        }

        /// <summary>Saves the clock and the weather now (after an admin changed them), not only at the next minute.</summary>
        public void SaveWorldNow()
        {
            SaveWorld();
        }

        private void SaveWorld()
        {
            DayNightCycle clock = DayNightCycle.Instance;
            WeatherState weather = WeatherState.Instance;
            if (clock == null || weather == null || !clock.IsSpawned)
            {
                return;
            }
            queue.Add(new WorldJob
            {
                world = new SavedWorld
                {
                    exists = true, timeOfDay = clock.ServerHours, clockOffsetHours = clock.ServerOffsetHours, dayCount = clock.DayCount,
                    raining = weather.IsRaining, wetness = weather.Wetness, savedAtUtc = DateTime.UtcNow,
                    storm = weather.IsStorm, clockFrozen = clock.Frozen
                }
            });
        }

        /// <summary>Before the network starts: the clock and the weather continue where they were.</summary>
        private static void RestoreWorld(SavedWorld world)
        {
            if (!world.exists)
            {
                return;
            }
            if (DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.ServerRestore(world.clockOffsetHours, world.dayCount, world.timeOfDay, world.savedAtUtc, world.clockFrozen);
            }
            if (WeatherState.Instance != null)
            {
                WeatherState.Instance.ServerRestore(world.raining, world.wetness, world.storm);
            }
        }
    }
}
#endif
