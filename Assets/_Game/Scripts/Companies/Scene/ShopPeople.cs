using System.Collections.Generic;
using CityGame.Core;
using CityGame.Life.Scene;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies.Scene
{
    /// <summary>
    /// People of the town who stay in a shop for a while: guests who walk in, sit down at a table, eat and leave, and the town worker behind the register.
    /// Only figures on this computer; who sits where comes from the server. They come and go with the room.
    /// </summary>
    public static class ShopPeople
    {
        private const float WalkSpeed = 1.3f;

        /// <summary>More guests than this are not drawn. The plates on the tables always are.</summary>
        private const int Most = 12;

        private sealed class Sitter
        {
            public int building;
            public int look;
            public bool walks;
            public bool sits;
            public Vector3 chair;
            public float yaw;
            public Vector3[] way;
            public Vector3[] leave;
            public TownPerson person;
        }

        private sealed class Worker
        {
            public Vector3 place;
            public float yaw;
            public TownPerson person;
        }

        /// <summary>By the number of their table.</summary>
        private static readonly Dictionary<long, Sitter> Sitters = new Dictionary<long, Sitter>();

        /// <summary>By building.</summary>
        private static readonly Dictionary<int, Worker> Workers = new Dictionary<int, Worker>();
        private static readonly List<long> Gone = new List<long>();

        public static int SitterCount => Sitters.Count;
        public static int WorkerCount => Workers.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Sitters.Clear();
            Workers.Clear();
        }

        /// <summary>A guest sits at this table on this computer (tests).</summary>
        public static bool Sits(long table)
        {
            return Sitters.TryGetValue(table, out Sitter s) && s.sits;
        }

        /// <summary>
        /// What stands in a shop changed. Whoever is new since <paramref name="before"/> walks in; without it the player has just come near, and everybody
        /// sits already.
        /// </summary>
        public static void Show(int building, List<Fitting> before, List<Fitting> now, bool workers)
        {
            if (HeadlessMode.Active)
            {
                return;
            }
            IslandBuilding b = ShopFloor.Of(building);
            Gone.Clear();
            foreach (KeyValuePair<long, Sitter> pair in Sitters)
            {
                if (pair.Value.building == building)
                {
                    Gone.Add(pair.Key);
                }
            }
            for (int i = 0; i < Gone.Count; i++)
            {
                Sitter s = Sitters[Gone[i]];
                Fitting t = now.Find(f => f.id == Gone[i]);
                if (t != null && t.guest == s.look)
                {
                    // When the table was moved, the guest moves along.
                    Vector3 chair = Chair(b, t, out s.yaw);
                    s.sits &= (s.chair - chair).sqrMagnitude < 0.0001f;
                    s.chair = chair;
                    continue;
                }
                Leave(s);
                Sitters.Remove(Gone[i]);
            }
            Fitting register = null;
            for (int i = 0; i < now.Count; i++)
            {
                Fitting t = now[i];
                register = register == null && t.kind == FittingKind.Register ? t : register;
                if (t.kind == FittingKind.Table && t.guest != 0 && !Sitters.ContainsKey(t.id) && Sitters.Count < Most)
                {
                    Sitter s = new Sitter { building = building, look = t.guest, walks = before != null && before.Exists(o => o.id == t.id && o.guest != t.guest) };
                    s.chair = Chair(b, t, out s.yaw);
                    s.way = ShopFloor.WayIn(b, Beside(b, t), out s.leave);
                    Sitters.Add(t.id, s);
                }
            }
            Staff(building, b, workers ? register : null);
        }

        private static void Staff(int building, IslandBuilding b, Fitting register)
        {
            Workers.TryGetValue(building, out Worker w);
            if (register == null)
            {
                if (w != null)
                {
                    Free(w.person);
                    Workers.Remove(building);
                }
                return;
            }
            Vector3 place = Behind(b, register);
            if (w == null || (w.place - place).sqrMagnitude > 0.01f)
            {
                Free(w?.person);
                Workers[building] = new Worker { place = place, yaw = b.yaw + register.turn };
            }
        }

        // ---------------------------------------------------------------- places

        /// <summary>The first chair of a table, where the feet of the guest go.</summary>
        private static Vector3 Chair(IslandBuilding b, Fitting table, out float yaw)
        {
            yaw = b.yaw + table.turn + 180f;
            return Point(b, table, WorkRooms.GuestChair);
        }

        /// <summary>Next to that chair, as far as the wall allows.</summary>
        private static Vector3 Beside(IslandBuilding b, Fitting table)
        {
            Vector3 beside = WorkRooms.GuestChair + Vector3.left * 0.62f;
            return Inside(b, table, beside) ? Point(b, table, beside) : Point(b, table, WorkRooms.GuestChair + Vector3.forward * 0.4f);
        }

        /// <summary>Behind the register, or at its end when it stands with the back to a wall.</summary>
        private static Vector3 Behind(IslandBuilding b, Fitting register)
        {
            Vector3 behind = new Vector3(0f, 0f, -0.6f);
            return Point(b, register, Inside(b, register, behind) ? behind : Inside(b, register, Vector3.left * 1.1f) ? Vector3.left * 1.1f : Vector3.right * 1.1f);
        }

        private static Vector3 Point(IslandBuilding b, Fitting f, Vector3 local)
        {
            return b.World(new Vector3(f.x, 0f, f.z) + Quaternion.Euler(0f, f.turn, 0f) * local);
        }

        private static bool Inside(IslandBuilding b, Fitting f, Vector3 local)
        {
            Vector3 p = new Vector3(f.x, 0f, f.z) + Quaternion.Euler(0f, f.turn, 0f) * local;
            Rect room = ShopFloor.Room(b);
            return p.x > room.xMin + 0.25f && p.x < room.xMax - 0.25f && p.z > room.yMin + 0.25f && p.z < room.yMax - 0.25f;
        }

        // ---------------------------------------------------------------- every frame

        /// <summary>Makes at most one body in a frame, and lets who arrived sit down.</summary>
        public static void Tick()
        {
            bool made = false;
            foreach (Sitter s in Sitters.Values)
            {
                if (s.person == null && !made)
                {
                    made = true;
                    s.person = TownPerson.Create(null, s.walks ? s.way[0] : s.way[s.way.Length - 1], s.yaw, s.look, 0);
                    if (s.walks)
                    {
                        s.person.Walk(s.way, s.yaw, false);
                    }
                }
                if (s.person != null && !s.sits && !s.person.Walking)
                {
                    s.sits = true;
                    s.person.SitOn(s.chair, s.yaw);
                }
            }
            foreach (KeyValuePair<int, Worker> pair in Workers)
            {
                if (pair.Value.person == null && !made)
                {
                    made = true;
                    pair.Value.person = TownPerson.Create(null, pair.Value.place, pair.Value.yaw, 4100 + pair.Key * 7, 0);
                }
            }
        }

        private static void Leave(Sitter s)
        {
            if (s.person != null)
            {
                s.person.Walk(ShopFloor.Rest(s.leave, s.person.transform.position), 0f, true);
            }
        }

        private static void Free(TownPerson person)
        {
            if (person != null)
            {
                Object.Destroy(person.gameObject);
            }
        }

        /// <summary>The room is gone, or somebody else rents it.</summary>
        public static void Drop(int building)
        {
            Gone.Clear();
            foreach (KeyValuePair<long, Sitter> pair in Sitters)
            {
                if (pair.Value.building == building)
                {
                    Free(pair.Value.person);
                    Gone.Add(pair.Key);
                }
            }
            for (int i = 0; i < Gone.Count; i++)
            {
                Sitters.Remove(Gone[i]);
            }
            if (Workers.TryGetValue(building, out Worker w))
            {
                Free(w.person);
                Workers.Remove(building);
            }
        }

        /// <summary>The connection ended.</summary>
        public static void Clear()
        {
            foreach (Sitter s in Sitters.Values)
            {
                Free(s.person);
            }
            foreach (Worker w in Workers.Values)
            {
                Free(w.person);
            }
            Sitters.Clear();
            Workers.Clear();
        }
    }
}
