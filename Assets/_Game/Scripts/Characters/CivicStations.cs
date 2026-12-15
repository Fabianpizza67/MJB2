using System.Collections.Generic;
using CityGame.Network;
using UnityEngine;

namespace CityGame.Characters
{
    /// <summary>The places where characters are changed. Each is a collider in the world that the server measures reach to.</summary>
    public enum CivicStation : byte
    {
        WelcomeDesk = 0,
        TownHallCounter = 1,
        BarberChair = 2
    }

    /// <summary>
    /// The colliders of the civic stations on this peer (built by code on every peer, server included), so the server can
    /// check that a request comes from somebody standing at the right place.
    /// </summary>
    public static class CivicStations
    {
        /// <summary>A little more than the client's interaction ray, so latency never blocks an honest player.</summary>
        public const float Reach = 3.5f;

        private static readonly Dictionary<CivicStation, Collider> Colliders = new Dictionary<CivicStation, Collider>();

        public static void Register(CivicStation station, Collider collider)
        {
            Colliders[station] = collider;
        }

        public static void Unregister(CivicStation station, Collider collider)
        {
            if (Colliders.TryGetValue(station, out Collider current) && current == collider)
            {
                Colliders.Remove(station);
            }
        }

        public static Collider Get(CivicStation station)
        {
            return Colliders.TryGetValue(station, out Collider collider) && collider != null ? collider : null;
        }

        /// <summary>Server: true when the player stands close enough to the station.</summary>
        public static bool CanReach(ulong clientId, CivicStation station)
        {
            Collider collider = Get(station);
            return collider != null && ServerChecks.CanReach(clientId, collider, Reach);
        }
    }
}
