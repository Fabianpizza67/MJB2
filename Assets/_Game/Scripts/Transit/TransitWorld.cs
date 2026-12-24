using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.Rides;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>One bus of the line as the server knows it.</summary>
    public sealed class BusEntry
    {
        public int number;
        public BusPilot pilot;
        public BusNet net;
        public readonly ulong[] riders = new ulong[BusBody.Places];
        public Vector3 at;
        public float yaw;

        /// <summary>"Not in service": nobody gets on.</summary>
        public bool off;

        /// <summary>Metres beside the line, while a player drives or just did.</summary>
        public float beside;
        public float lost;

        /// <summary>For the distance of the last second.</summary>
        public Vector3 before;

        public ulong Driver => riders[0];

        public BusEntry()
        {
            for (int i = 0; i < riders.Length; i++)
            {
                riders[i] = RideNet.Nobody;
            }
        }

        public int Passengers
        {
            get
            {
                int n = 0;
                for (int i = 1; i < riders.Length; i++)
                {
                    n += riders[i] != RideNet.Nobody ? 1 : 0;
                }
                return n;
            }
        }
    }

    /// <summary>
    /// Server only: the buses of the line, who is on board, tapping in and out, and the drivers. Nothing of it is stored: after a restart the buses drive
    /// by the timetable again. This file: the buses themselves. TransitWorld.Riding.cs: people. TransitWorld.Pages.cs: timetables, the depot and admins.
    /// </summary>
    public sealed partial class TransitWorld
    {
        private const float LostSeconds = 25f;
        private const float FarBehind = 240f;

        private readonly LifeWorld life;
        private readonly List<BusEntry> buses = new List<BusEntry>();
        private readonly BusLine line = BusLine.City;

        // Replaceable for the self-tests.
        public Func<BusEntry, BusNet> Spawner = BusSpawning.Spawn;
        public Func<double> Clock = DefaultClock;
        public IBusStreet Street = new BusStreet();

        public TransitWorld(LifeWorld life)
        {
            this.life = life;
            AddMenus();
        }

        private TransitRules Rules => life.config.transit;

        public IReadOnlyList<BusEntry> Buses => buses;
        public BusLine Line => line;

        private float Shift(BusEntry b)
        {
            return (b.number - 1) * line.lap / Mathf.Max(1, buses.Count);
        }

        /// <summary>The clock that every computer in the game shares.</summary>
        private static double DefaultClock()
        {
            Unity.Netcode.NetworkManager manager = Unity.Netcode.NetworkManager.Singleton;
            return manager != null && manager.IsListening ? manager.ServerTime.Time : Time.timeAsDouble;
        }

        public void Second()
        {
            while (buses.Count < Rules.buses)
            {
                buses.Add(new BusEntry { number = buses.Count + 1, pilot = new BusPilot(line, Street) });
                if (buses.Count == Rules.buses)
                {
                    for (int i = 0; i < buses.Count; i++)
                    {
                        Listen(buses[i]);
                        OnTime(buses[i]);
                    }
                }
            }
            for (int i = 0; i < buses.Count; i++)
            {
                BusEntry b = buses[i];
                if (b.net == null)
                {
                    b.net = Spawner(b);
                }
                Count(b);
                if (Mathf.Abs(b.pilot.speed) > 1f)
                {
                    life.Bikes.ClearWay(b.at, b.yaw, 1.7f, 24f, 3.7f);
                }
                if (b.Driver != RideNet.Nobody)
                {
                    DriverSecond(b);
                }
                else
                {
                    Recover(b);
                }
            }
        }

        private void Listen(BusEntry b)
        {
            b.pilot.Horn += why => b.net?.ServerHorn();
            b.pilot.Left += stop => b.net?.ServerAnnounce(b.pilot.next);
        }

        /// <summary>To where the timetable has it now.</summary>
        private void OnTime(BusEntry b)
        {
            b.off = false;
            b.beside = 0f;
            b.lost = 0f;
            b.pilot.OnTime(Clock(), Shift(b));
            RideState pose = line.PoseAt(b.pilot.at, 0f, BusBody.Spec);
            if (StandSpots.Floor(new Vector3(pose.x, 0.2f, pose.z), 1f, 2f, out float ground))
            {
                pose.y = ground;
            }
            b.at = b.before = pose.Position;
            b.yaw = pose.yaw;
            b.net?.ServerPlace(pose);
        }

        /// <summary>Beside the road, or so far from its time that waiting would take minutes: an empty bus that nobody looks at starts again.</summary>
        private void Recover(BusEntry b)
        {
            bool away = b.beside > 4f;
            bool wrong = Mathf.Abs(b.pilot.Late(Clock())) > FarBehind;
            b.lost = away || wrong && b.Passengers == 0 ? b.lost + 1f : 0f;
            if (b.lost < LostSeconds || !away && Seen(b))
            {
                return;
            }
            PutOut(b, "This bus goes out of service. The next one comes soon.");
            OnTime(b);
            LifeWorld.Log("Bus " + b.number + " is back on its timetable.");
        }

        private bool Seen(BusEntry b)
        {
            Vector3 there = line.PoseAt(b.pilot.at, 0f, BusBody.Spec).Position;
            foreach (LifePlayer player in life.Players)
            {
                Vector3? at = life.Where(player.client);
                if (at.HasValue && ((at.Value - b.at).sqrMagnitude < 60f * 60f || (at.Value - there).sqrMagnitude < 60f * 60f))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Every frame while nobody drives. The bus calls this itself; it gives back where it stands now, the height not filled in.</summary>
        public bool Drive(BusEntry b, float dt, out RideState pose)
        {
            pose = default;
            if (b.beside > 4f)
            {
                // Left beside the road by its driver: it waits to be fetched.
                return false;
            }
            b.pilot.Tick(dt, Clock());
            pose = line.PoseAt(b.pilot.at, b.pilot.aside, BusBody.Spec);
            pose.speed = b.pilot.speed;
            return true;
        }

        /// <summary>The bus moved, whoever drives.</summary>
        public void Moved(BusEntry b, in RideState bus)
        {
            b.at = bus.Position;
            b.yaw = bus.yaw;
            if (b.Driver != RideNet.Nobody)
            {
                b.beside = b.pilot.Track(bus);
            }
        }

        public void FillTask(LifePlayer player, TaskView view)
        {
            view.drives = player.duty == Jobs.Bus;
        }
    }

    /// <summary>The real street, for the computer drivers.</summary>
    public sealed class BusStreet : IBusStreet
    {
        private static readonly Collider[] Near = new Collider[24];
        private const float Raised = 0.45f;

        private static int Look(in RideState at)
        {
            // From a little above the road: height only matters on the bridges, and those are gentle.
            float ground = StandSpots.Floor(new Vector3(at.x, 1f, at.z), 1f, 3f, out float height) ? height : 0f;
            RideSpec k = BusBody.Spec;
            Vector3 half = new Vector3(k.width * 0.5f + 0.1f, (k.height - Raised) * 0.5f, (k.nose - k.back) * 0.5f);
            Vector3 centre = new Vector3(at.x, ground + Raised + half.y, at.z) + at.Rotation * new Vector3(0f, 0f, (k.nose + k.back) * 0.5f);
            return Physics.OverlapBoxNonAlloc(centre, half, Near, at.Rotation, Vehicles.VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>The bus that asks. Its own box is not in its way.</summary>
        public static Collider Asks;

        public bool Free(in RideState at)
        {
            int n = Look(at);
            for (int i = 0; i < n; i++)
            {
                if (Near[i] != Asks)
                {
                    return false;
                }
            }
            return !LifeWorld.Exists || !LifeWorld.Current.Bikes.RiddenIn(at.Position, at.yaw, 1.8f, 5.5f) && !LifeWorld.Current.Town.SomebodyIn(at.Position, at.yaw, 1.7f, 5.5f);
        }

        public bool Bus(in RideState at)
        {
            int n = Look(at);
            for (int i = 0; i < n; i++)
            {
                if (Near[i] != Asks && Near[i].GetComponent<BusNet>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        public World.Roads.LightColour Light(int arm, double now)
        {
            return World.Roads.TrafficLights.Cars(World.Roads.TrafficLights.Arms[arm], now);
        }
    }

    /// <summary>Server: puts a bus into the world.</summary>
    public static class BusSpawning
    {
        public static BusNet Spawn(BusEntry entry)
        {
            Unity.Netcode.NetworkManager manager = Unity.Netcode.NetworkManager.Singleton;
            GameObject prefab = manager != null && manager.IsServer && manager.IsListening ? Resources.Load<GameObject>(BusNet.PrefabResource) : null;
            if (prefab == null)
            {
                return null;
            }
            BusNet net = UnityEngine.Object.Instantiate(prefab).GetComponent<BusNet>();
            net.Prepare(entry);
            net.NetworkObject.Spawn(true);
            return net;
        }
    }
}
