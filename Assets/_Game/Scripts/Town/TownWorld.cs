using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.World;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// Server only: the people and the traffic the computer plays. Only what is near a player exists; it comes and goes where nobody can see it. Nothing of
    /// it is stored. This file: the numbers, coming and going, and the clock. TownWorld.Sight.cs: what players see. TownWorld.People.cs, .Outings.cs and
    /// .Fear.cs: people. TownWorld.Traffic.cs and .Look.cs: cars and bikes. TownWorld.Hits.cs: accidents. TownWorld.Police.cs and .Chase.cs: the law.
    /// </summary>
    public sealed partial class TownWorld
    {
        public const int Slots = 512;
        private const float TurnSeconds = 0.2f;
        private const float PeopleFrom = 22f;
        private const float PeopleTo = 92f;
        private const float PeopleAway = 112f;
        private const float CarsFrom = 45f;
        private const float CarsTo = 290f;
        private const float CarsAway = 335f;
        private const float Cell = 30f;
        private const int LateNumber = 60000;

        private readonly LifeWorld life;
        private readonly List<TownAgent> agents = new List<TownAgent>(200);
        private readonly TownAgent[] slots = new TownAgent[Slots];
        private readonly System.Random random = new System.Random();
        private readonly Dictionary<long, List<int>> placeCells = new Dictionary<long, List<int>>();
        private TownWalks walks;
        private TownRoads roads;
        private TownRoads lanes;
        private ushort lastId;
        private float turnIn;
        private int turnOf;
        private bool ready;

        /// <summary>The clock that all computers share: traffic lights follow it. Replaceable for the self-tests.</summary>
        public Func<double> Clock = SharedClock;

        /// <summary>What there is to say about the time a frame takes, for the performance notes.</summary>
        public float Milliseconds { get; private set; }
        private readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();

        public TownWorld(LifeWorld life)
        {
            this.life = life;
            AddTrafficRules();
        }

        public IReadOnlyList<TownAgent> Agents => agents;
        public TownWalks Walks => walks;
        public TownRoads Roads => roads;
        public TownRoads BikeLanes => lanes;
        public TownRules Rules => life.config.town;
        public TownAgent InSlot(int slot) => slots[slot];

        public TownAgent Find(ushort id)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                if (agents[i].look.id == id)
                {
                    return agents[i];
                }
            }
            return null;
        }

        private static double SharedClock()
        {
            Unity.Netcode.NetworkManager manager = Unity.Netcode.NetworkManager.Singleton;
            return manager != null && manager.IsListening ? manager.ServerTime.Time : Time.timeAsDouble;
        }

        private float Rand(float from, float to)
        {
            return from + (float)random.NextDouble() * (to - from);
        }

        private bool Chance(float part)
        {
            return random.NextDouble() < part;
        }

        /// <summary>Feels out the city once, when the first player is there: then all colliders stand.</summary>
        public void Prepare()
        {
            if (ready)
            {
                return;
            }
            ready = true;
            System.Diagnostics.Stopwatch took = System.Diagnostics.Stopwatch.StartNew();
            walks = TownWalks.Make();
            for (int i = 0; i < walks.places.Count; i++)
            {
                if (walks.links[i].Count == 0)
                {
                    continue;
                }
                long key = CellOf(walks.places[i].x, walks.places[i].z);
                if (!placeCells.TryGetValue(key, out List<int> list))
                {
                    placeCells[key] = list = new List<int>();
                }
                list.Add(i);
            }
            MakeRoads();
            FindOutings();
            LifeWorld.Log("The town is ready: " + walks.places.Count + " places on the pavement, " + walks.Crossings + " crossings, " + roads.all.Count + " lanes, in "
                + took.ElapsedMilliseconds + " ms.");
        }

        private static long CellOf(float x, float z)
        {
            return (long)Mathf.FloorToInt(x / Cell) << 32 ^ (uint)Mathf.FloorToInt(z / Cell);
        }

        // ---------------------------------------------------------------- the clock

        /// <summary>Every frame of the server.</summary>
        public void Frame(float dt)
        {
            watch.Restart();
            FindWatchers();
            if (watchers.Count > 0 && !ready)
            {
                Prepare();
            }
            if (!ready || watchers.Count == 0 && agents.Count == 0)
            {
                return;
            }
            for (int i = 0; i < watchers.Count; i++)
            {
                if (watchers[i].fresh)
                {
                    Fill(watchers[i], 40, 14);
                }
            }
            if ((turnIn -= dt) <= 0f)
            {
                turnIn = TurnSeconds;
                Balance();
            }
            if (!Rules.paused)
            {
                double now = Clock();
                FindMovers();
                FindRigs();
                Honks(now);
                for (int i = 0; i < agents.Count; i++)
                {
                    TownAgent a = agents[i];
                    if (a.gone)
                    {
                        continue;
                    }
                    try
                    {
                        Move(a, dt, now);
                    }
                    catch (System.Exception e)
                    {
                        // One of them that goes wrong is taken away. It must not keep the others, the police and the rides from moving, frame after frame.
                        LifeWorld.Log("ERROR: town " + a.look.kind + " " + a.look.id + " at " + a.now.at + " is taken away: " + e);
                        Remove(a);
                    }
                }
                Accidents(dt, now);
                Ambulances(now);
                UnitRuns(now);
                Police(dt, now);
                Wrap(now);
                Rides(now);
            }
            Sweep();
            watch.Stop();
            Milliseconds = Mathf.Lerp(Milliseconds, (float)watch.Elapsed.TotalMilliseconds, 0.05f);
        }

        private void Move(TownAgent a, float dt, double now)
        {
            if (a.walk != null)
            {
                Walk(a, a.walk, dt, now);
            }
            else if (a.chase != null)
            {
                DriveFree(a, a.chase, dt, now);
            }
            else if (a.drive != null)
            {
                Drive(a, a.drive, dt, now);
            }
        }

        /// <summary>For the self-tests: an officer who got out of a car here and has nothing to do any more.</summary>
        internal TownAgent TestOfficer(Vector3 at)
        {
            TownAgent a = AddPerson(TownKind.Officer, at, -1);
            Leave(a, a.walk);
            return a;
        }

        // ---------------------------------------------------------------- how many, and where they appear

        /// <summary>Busy in the day, quiet at night.</summary>
        public static float Bustle(float hours)
        {
            return hours < 5f ? 0.3f : hours < 8f ? Mathf.Lerp(0.3f, 1f, (hours - 5f) / 3f) : hours < 20f ? 1f : Mathf.Lerp(1f, 0.3f, (hours - 20f) / 4f);
        }

        private static float Hours()
        {
            return DayNightCycle.Instance != null ? DayNightCycle.Instance.ClockHours : 12f;
        }

        private int Wanted(bool people)
        {
            TownRules r = Rules;
            float bustle = Bustle(Hours());
            return people ? Mathf.CeilToInt(TownRules.Share(r.people_alone, r.people_crowded, watchers.Count, r.crowded_from, r.people_percent) * bustle)
                : Mathf.CeilToInt(TownRules.Share(r.traffic_alone, r.traffic_crowded, watchers.Count, r.crowded_from, r.traffic_percent) * Mathf.Lerp(0.5f, 1f, bustle));
        }

        private int Most(bool people)
        {
            TownRules r = Rules;
            return people ? Mathf.RoundToInt(r.people_most * Mathf.Max(1f, r.people_percent / 100f)) : Mathf.RoundToInt(r.traffic_most * Mathf.Max(1f, r.traffic_percent / 100f));
        }

        /// <summary>A few times a second: takes away who is too far from everybody, and looks after one player's surroundings.</summary>
        private void Balance()
        {
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                float away = a.look.IsPerson ? PeopleAway : CarsAway;
                if (!a.busy && NearestWatcher(a.now.at) > away && (a.drive == null || a.drive.tow == null || NearestWatcher(a.drive.tow.at) > away))
                {
                    Remove(a);
                }
            }
            if (watchers.Count == 0)
            {
                return;
            }
            turnOf = (turnOf + 1) % watchers.Count;
            Fill(watchers[turnOf], 4, 2);
        }

        /// <summary>The surroundings of one player: some new ones when there are too few, one less when there are too many.</summary>
        private void Fill(TownWatcher at, int triesPeople, int triesTraffic)
        {
            int people = 0;
            int traffic = 0;
            for (int i = 0; i < agents.Count; i++)
            {
                TownKind kind = agents[i].look.kind;
                people += kind == TownKind.Person ? 1 : 0;
                traffic += kind == TownKind.Car || kind == TownKind.Bike ? 1 : 0;
            }
            int wantPeople = Wanted(true);
            int wantTraffic = Wanted(false);
            int near = Count(at.at, PeopleTo, true);
            for (int i = 0; i < triesPeople && near < wantPeople && people < Most(true) && FreeSlot() >= 0; i++)
            {
                int made = AddPeople(at, wantPeople - near);
                near += made;
                people += made;
            }
            int rolling = Count(at.at, CarsTo, false);
            for (int i = 0; i < triesTraffic && rolling < wantTraffic && traffic < Most(false) && FreeSlot() >= 0; i++)
            {
                int made = AddTraffic(at);
                rolling += made;
                traffic += made;
            }
            // More players came, it got late or an admin asked for less: one at a time, and only who nobody looks at.
            if (near > wantPeople + 3 || people > Most(true))
            {
                TakeOne(at, true);
            }
            if (rolling > wantTraffic + 2 || traffic > Most(false))
            {
                TakeOne(at, false);
            }
        }

        private int Count(Vector3 at, float metres, bool people)
        {
            int n = 0;
            for (int i = 0; i < agents.Count; i++)
            {
                TownKind kind = agents[i].look.kind;
                bool counts = people ? kind == TownKind.Person : kind == TownKind.Car || kind == TownKind.Bike;
                n += counts && !agents[i].gone && Flat(agents[i].now.at, at) < metres * metres ? 1 : 0;
            }
            return n;
        }

        private void TakeOne(TownWatcher at, bool people)
        {
            int from = random.Next(Mathf.Max(1, agents.Count));
            for (int k = 0; k < agents.Count; k++)
            {
                TownAgent a = agents[(from + k) % agents.Count];
                TownKind kind = a.look.kind;
                bool counts = people ? kind == TownKind.Person : kind == TownKind.Car || kind == TownKind.Bike;
                if (counts && !a.busy && !a.gone && Flat(a.now.at, at.at) < CarsTo * CarsTo && Hidden(a))
                {
                    Remove(a);
                    return;
                }
            }
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;
            return x * x + z * z;
        }

        private int FreeSlot()
        {
            for (int i = 0; i < Slots; i++)
            {
                if (slots[i] == null)
                {
                    return i;
                }
            }
            return -1;
        }

        private TownAgent Make(TownKind kind, Vector3 at, float yaw)
        {
            int slot = FreeSlot();
            if (slot < 0)
            {
                return null;
            }
            lastId = lastId >= LateNumber ? (ushort)1 : (ushort)(lastId + 1);
            TownAgent a = new TownAgent { slot = slot, bornAt = Clock() };
            a.look = new TownLook { id = lastId, kind = kind, seed = (byte)random.Next(256) };
            a.now = new TownMove { at = at, yaw = yaw };
            slots[slot] = a;
            agents.Add(a);
            return a;
        }

        private void Remove(TownAgent a)
        {
            if (!a.gone)
            {
                a.gone = true;
                a.walk?.group?.members.Remove(a);
                if (a.drive != null)
                {
                    EndDrive(a.drive);
                }
            }
        }

        /// <summary>Really takes away what is gone, after everybody had their turn.</summary>
        private void Sweep()
        {
            for (int i = agents.Count - 1; i >= 0; i--)
            {
                if (agents[i].gone)
                {
                    slots[agents[i].slot] = null;
                    agents.RemoveAt(i);
                }
            }
        }

        /// <summary>Everything away at once, also in sight. For admins and when the server stops.</summary>
        public int Clear()
        {
            int n = agents.Count;
            for (int i = 0; i < agents.Count; i++)
            {
                Remove(agents[i]);
            }
            Sweep();
            ForgetCases();
            return n;
        }
    }
}
