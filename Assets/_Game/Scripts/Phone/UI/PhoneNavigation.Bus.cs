using CityGame.Rides;
using CityGame.Transit;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>Going somewhere with the bus: on foot to the stop, waiting and riding, and on foot from the last stop.</summary>
    public static partial class PhoneNavigation
    {
        public enum BusPart : byte
        {
            None,
            ToStop,
            Ride,
            FromStop
        }

        private const float AtStop = 14f;
        private const float WalkedOff = 45f;

        private static RouteNavigator ride;
        private static bool aboard;
        private static int textFor;

        private static RouteNavigator RideNavigator => ride ?? (ride = new RouteNavigator(BusTrip.Ring));

        /// <summary>Which part of a trip by bus this is.</summary>
        public static BusPart Bus { get; private set; }
        public static BusTrip Trip { get; private set; }

        /// <summary>While waiting and riding, instead of turns: what to do, and how long it takes.</summary>
        public static string BusFirst { get; private set; } = string.Empty;
        public static string BusSecond { get; private set; } = string.Empty;

        private static Vector2 StopAt(int stop)
        {
            Vector3 p = BusLine.City.stops[stop].Waiting;
            return new Vector2(p.x, p.z);
        }

        /// <summary>False when going on foot is simply better.</summary>
        public static bool StartBus(Vector2 from, Vector2 to, string name)
        {
            BusTrip trip = BusTrip.Plan(from, to, BusTrip.Every);
            if (trip == null)
            {
                return false;
            }
            Stop();
            if (!Walk.Start(from, StopAt(trip.board), "Bus stop " + BusLine.City.stops[trip.board].name))
            {
                return false;
            }
            Trip = trip;
            Bus = BusPart.ToStop;
            Driving = false;
            Goal = to;
            GoalName = string.IsNullOrEmpty(name) ? "the chosen point" : name;
            aboard = false;
            textFor = -1;
            Active = true;
            return true;
        }

        private static void EndBus()
        {
            Bus = BusPart.None;
            Trip = null;
            ride?.Stop();
        }

        /// <summary>True when the trip by bus took care of this update.</summary>
        private static bool UpdateBus(Vector2 at, double now)
        {
            BusNet bus = RideNet.Local as BusNet;
            if (Bus == BusPart.None || Bus == BusPart.FromStop)
            {
                return false;
            }
            if (Bus == BusPart.ToStop)
            {
                Walk.Update(at, now);
                if (bus == null && !Walk.Arrived && (at - StopAt(Trip.board)).magnitude > AtStop)
                {
                    return true;
                }
                Bus = BusPart.Ride;
                RideNavigator.Start(StopAt(Trip.board), StopAt(Trip.leave), "Bus stop " + BusLine.City.stops[Trip.leave].name);
            }
            if (bus != null)
            {
                aboard = true;
                RideNavigator.Update(at, now);
                Tell(bus);
                return true;
            }
            if (!aboard)
            {
                if ((at - StopAt(Trip.board)).magnitude > WalkedOff)
                {
                    // Walked away from the stop: look again for the best way from here.
                    Again(at);
                    return true;
                }
                Tell(null);
                return true;
            }
            if ((at - StopAt(Trip.leave)).magnitude < 80f || (at - Goal).magnitude < 150f)
            {
                Bus = BusPart.FromStop;
                Walk.Start(at, Goal, GoalName);
                return true;
            }
            Again(at);
            return true;
        }

        private static void Again(Vector2 at)
        {
            Vector2 to = Goal;
            string name = GoalName;
            if (!StartBus(at, to, name))
            {
                Start(at, to, name, false);
            }
        }

        private static void Tell(BusNet bus)
        {
            BusLine line = BusLine.City;
            int stops = 0;
            float seconds;
            if (bus == null)
            {
                seconds = BusTrip.NextBus(Trip.board);
            }
            else
            {
                stops = (Trip.leave - (bus.Stopped >= 0 ? bus.Stopped : bus.Next - 1) + 2 * line.stops.Length) % line.stops.Length;
                seconds = BusTimes.Seconds(line, Trip.leave, bus.Next, bus.Stopped, bus.LapStart, bus.Late, bus.Now2);
            }
            int key = (bus == null ? 0 : 100000) + stops * 1000 + (seconds < 0f ? 999 : Mathf.RoundToInt(seconds / 15f));
            if (key == textFor)
            {
                return;
            }
            textFor = key;
            string to = line.stops[Trip.leave].name;
            if (bus == null)
            {
                BusFirst = seconds < 0f ? "Wait for the bus" : "Bus " + BusLine.Name + ": " + BusTimes.Text(seconds);
                BusSecond = "Ride to " + to;
                return;
            }
            BusFirst = stops == 0 ? "Get off now" : stops == 1 ? "Get off at the next stop" : "Get off after " + stops + " stops";
            BusSecond = to + ", " + BusTimes.Text(seconds);
        }
    }
}
