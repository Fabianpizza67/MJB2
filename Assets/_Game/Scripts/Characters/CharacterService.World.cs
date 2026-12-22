using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Characters
{
    /// <summary>Entering the world from the waiting room, the arrival area, and the default world hooks.</summary>
    public sealed partial class CharacterService
    {
        /// <summary>Puts a player who waited in the creator into the world: back to the saved place, or off the ferry.</summary>
        private void EnterWorld(CharacterEntry entry)
        {
            if (entry.inWorld)
            {
                return;
            }
            entry.inWorld = true;
            if (entry.hasSavedSpot)
            {
                Place(entry.clientId, entry.savedSpot, entry.savedYaw);
            }
            else
            {
                // Off the ferry. The free redo of the welcome desk at the town hall waits until the first visit there.
                Vector3 side = new Vector3((entry.clientId % 5) * 0.9f - 1.8f, 0f, 0f);
                Place(entry.clientId, CityGame.World.Harbour.Landing + side, CityGame.World.Harbour.LandingYaw);
            }
            RefreshArea(entry);
            Changed?.Invoke(entry.clientId);
        }

        /// <summary>Where this player gets up after collapsing (players stand side by side).</summary>
        public void ArrivalSpot(ulong clientId, out Vector3 position, out float yaw)
        {
            position = settings.ArrivalPosition + new Vector3((clientId % 5) * 0.9f - 1.8f, 0f, 0f);
            yaw = settings.arrival_yaw;
        }

        /// <summary>Server, a few times a second per player: inside or outside the arrival area. Leaving it once ends the free redo.</summary>
        public void RefreshArea(CharacterEntry entry)
        {
            if (!entry.inWorld)
            {
                return;
            }
            Vector3? where = Locate(entry.clientId);
            if (!where.HasValue)
            {
                return;
            }
            bool inside = settings.InArrivalArea(where.Value);
            bool changed = inside != entry.inArrivalArea;
            entry.inArrivalArea = inside;
            if (!inside && changed && entry.record.finished && !entry.record.arrivalDone)
            {
                CharacterRecord next = entry.record.Copy();
                next.arrivalDone = true;
                Commit(entry, next, new CharacterChange { state = next });
                Tell(entry.clientId, "You left the arrival area. From now on changes cost money (town hall, barber).");
                return;
            }
            if (changed)
            {
                Changed?.Invoke(entry.clientId);
            }
        }

        private static Vector3? DefaultLocate(ulong clientId)
        {
            NetworkObject player = PlayerRegistry.Get(clientId);
            return player != null ? player.transform.position : (Vector3?)null;
        }

        private static void DefaultPlace(ulong clientId, Vector3 position, float yaw)
        {
            NetworkObject player = PlayerRegistry.Get(clientId);
            if (player != null)
            {
                player.GetComponent<PlayerController>().ServerTeleport(position, yaw);
            }
        }

        private static void DefaultKick(ulong clientId, string reason)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsServer && manager.ConnectedClients.ContainsKey(clientId) && clientId != NetworkManager.ServerClientId)
            {
                manager.DisconnectClient(clientId, reason);
            }
        }
    }
}
