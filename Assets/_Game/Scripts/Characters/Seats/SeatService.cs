using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Characters.Seats
{
    /// <summary>
    /// Server: who sits where. One player per seat; a seat is freed when its player stands up, walks or jumps away, is
    /// moved by the server, logs out or disconnects. The checks are plain so the tests can run them without a network.
    /// </summary>
    public static class SeatService
    {
        /// <summary>How far (horizontally) a player may stand from a seat's standing spot to sit down.</summary>
        public const float MaxDistance = 3f;
        public const float MaxHeightDifference = 1.5f;

        private static readonly Dictionary<int, ulong> Occupants = new Dictionary<int, ulong>();
        private static readonly Dictionary<ulong, int> SeatOf = new Dictionary<ulong, int>();

        /// <summary>Set by the town: one of its people sits there.</summary>
        public static System.Func<int, bool> Taken { get; set; }

        public static int Occupied => Occupants.Count;

        public static bool IsFree(int seat)
        {
            return !Occupants.ContainsKey(seat);
        }

        /// <summary>Who sits on a seat, or ulong.MaxValue.</summary>
        public static ulong OccupantOf(int seat)
        {
            return Occupants.TryGetValue(seat, out ulong occupant) ? occupant : ulong.MaxValue;
        }

        public static int SeatOfPlayer(ulong clientId)
        {
            return SeatOf.TryGetValue(clientId, out int seat) ? seat : -1;
        }

        /// <summary>Tries to seat a player standing at <paramref name="playerPosition"/>. Returns null or why not.</summary>
        public static string TrySit(ulong clientId, int seat, Vector3 playerPosition)
        {
            if (!SeatRegistry.TryGet(seat, out SeatInfo info))
            {
                return "There is no seat there.";
            }
            if (Occupants.TryGetValue(seat, out ulong occupant) && occupant != clientId)
            {
                return "Someone is already sitting there.";
            }
            if (Taken != null && Taken(seat))
            {
                return "Someone is already sitting there.";
            }
            Vector3 offset = playerPosition - info.standSpot;
            if (Mathf.Abs(offset.y) > MaxHeightDifference || new Vector2(offset.x, offset.z).magnitude > MaxDistance)
            {
                return "That seat is too far away.";
            }
            Free(clientId);
            Occupants[seat] = clientId;
            SeatOf[clientId] = seat;
            return null;
        }

        /// <summary>Frees the seat of a player (nothing happens when the player does not sit).</summary>
        public static bool Free(ulong clientId)
        {
            if (!SeatOf.TryGetValue(clientId, out int seat))
            {
                return false;
            }
            SeatOf.Remove(clientId);
            Occupants.Remove(seat);
            return true;
        }

        /// <summary>A new server session starts with every seat free.</summary>
        public static void Clear()
        {
            Occupants.Clear();
            SeatOf.Clear();
        }
    }
}
