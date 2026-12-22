using System.Collections.Generic;
using CityGame.Life.Scene;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies.Scene
{
    /// <summary>
    /// Town people who shop at a company: they walk in from the street, look at a shelf, pay at the register and leave. Only figures; what they buy is
    /// decided and counted on the server.
    /// </summary>
    public static class ShopVisitors
    {
        private const float WalkSpeed = 1.3f;

        private sealed class Guest
        {
            public int building;
            public TownPerson person;
            public Vector3[] leave;
            public float leavesAt;
        }

        private static readonly Dictionary<int, Guest> Guests = new Dictionary<int, Guest>();
        private static readonly List<int> Gone = new List<int>();

        public static int Count => Guests.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Guests.Clear();
        }

        public static void Come(int id, int building, long shelf, long register, int seed)
        {
            IReadOnlyList<Fitting> fittings = ShopScene.FittingsOf(building);
            if (Guests.ContainsKey(id) || fittings == null || !ShopScene.HasRoom(building))
            {
                return;
            }
            Fitting s = null;
            Fitting r = null;
            for (int i = 0; i < fittings.Count; i++)
            {
                s = fittings[i].id == shelf ? fittings[i] : s;
                r = fittings[i].id == register ? fittings[i] : r;
            }
            if (s == null || r == null)
            {
                return;
            }
            IslandBuilding b = ShopFloor.Of(building);
            Vector3[] way = ShopFloor.Visit(b, s, r, out Vector3[] leave);
            TownPerson person = TownPerson.Create(null, way[0], b.yaw + 180f, seed, 0);
            person.Walk(way, b.yaw + r.turn + 180f, false);
            Guests.Add(id, new Guest { building = building, person = person, leave = leave, leavesAt = Time.time + ShopFloor.Length(way) / WalkSpeed + 5f });
        }

        /// <summary>The shop closed, or the fitting is gone: turn around.</summary>
        public static void TurnAround(int id)
        {
            if (Guests.TryGetValue(id, out Guest guest))
            {
                guest.leavesAt = 0f;
            }
        }

        public static void Tick()
        {
            if (Guests.Count == 0)
            {
                return;
            }
            Gone.Clear();
            foreach (KeyValuePair<int, Guest> pair in Guests)
            {
                Guest g = pair.Value;
                if (g.person == null)
                {
                    Gone.Add(pair.Key);
                }
                else if (g.leave != null && Time.time >= g.leavesAt)
                {
                    if (g.leavesAt > 0f)
                    {
                        g.person.Nod();
                    }
                    bool outside = ShopFloor.Of(g.building).Local(g.person.transform.position).z > 0f;
                    g.person.Walk(outside ? new[] { g.leave[g.leave.Length - 1] } : g.leave, 0f, true);
                    g.leave = null;
                }
            }
            for (int i = 0; i < Gone.Count; i++)
            {
                Guests.Remove(Gone[i]);
            }
        }

        public static void Clear()
        {
            foreach (Guest guest in Guests.Values)
            {
                if (guest.person != null)
                {
                    Object.Destroy(guest.person.gameObject);
                }
            }
            Guests.Clear();
        }
    }
}
