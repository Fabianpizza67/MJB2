#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using CityGame.Characters;
using CityGame.Homes;
using CityGame.Net;
using CityGame.Server;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Network.Server
{
    /// <summary>Apartments: loaded at start, handed out at login, and the place where somebody wakes up who was away for a while.</summary>
    public partial class ServerHost
    {
        private void StartHomes(SavedHomes homes)
        {
            HomeService.Logged += ServerLog.Info;
            HomeService service = HomeService.Begin(new HomeSaver(queue), homes);
            ServerLog.Info("Apartments: " + service.Used + " of " + service.Count + " taken, " + homes.keys.Count + " key(s).");
        }

        private static void StopHomes()
        {
            HomeService.Logged -= ServerLog.Info;
            HomeService.End();
        }

        /// <summary>
        /// Where a player comes back: the place they left, or their own bed when their body is gone from the street by now. Makes sure that a
        /// player with a character has an apartment (also everybody from before the apartments existed).
        /// </summary>
        private static SavedPosition ComeBackPlace(OnlineSession session, StoredPlayer player)
        {
            if (player.character == null || !player.character.finished)
            {
                return player.position;
            }
            SavedApartment home = HomeService.Current.Ensure(session.accountId, session.username);
            return AtHome(player.position, player.lastSavedAt, DateTime.UtcNow, home != null ? home.number : 0, CharacterSettings.Current.stay_after_logout_minutes);
        }

        /// <summary>The saved place, or the bed when the player was away longer than the body stays. Public for the self-tests.</summary>
        public static SavedPosition AtHome(SavedPosition saved, DateTime? savedAt, DateTime now, int flat, float stayMinutes)
        {
            bool away = saved.exists && savedAt.HasValue && (now - DateTime.SpecifyKind(savedAt.Value, DateTimeKind.Utc)).TotalMinutes >= stayMinutes;
            if (!away || flat == 0 || !FlatRooms.BedSpot(flat, out Vector3 spot, out float yaw))
            {
                return saved;
            }
            return new SavedPosition { exists = true, x = spot.x, y = spot.y, z = spot.z, yaw = yaw };
        }
    }
}
#endif
