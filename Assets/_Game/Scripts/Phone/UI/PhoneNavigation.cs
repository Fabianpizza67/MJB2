using CityGame.Core;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>
    /// The navigation of the player's own phone, on foot and in a car. It goes on while the phone is away (<see cref="NavigationHud"/> then shows the next
    /// turn) and only ends when the player stops it or arrives. Nothing of it goes over the network.
    /// </summary>
    public static partial class PhoneNavigation
    {
        private static RouteNavigator walk;
        private static RouteNavigator drive;
        private static bool wasInCar;

        private static RouteNavigator Walk => walk ?? (walk = new RouteNavigator(WalkPaths.Graph, true));

        private static RouteNavigator Drive => drive ?? (drive = new RouteNavigator(RoadGraph.City));

        /// <summary>The route is for a car.</summary>
        public static bool Driving { get; private set; }

        public static bool Active { get; private set; }
        public static Vector2 Goal { get; private set; }
        public static string GoalName { get; private set; } = string.Empty;

        /// <summary>The route that is shown, or null.</summary>
        public static RouteNavigator Now => !Active ? null : Bus == BusPart.Ride ? ride : Driving ? drive : walk;

        public static bool Start(Vector2 from, Vector2 to, string name, bool driving)
        {
            Stop();
            RouteNavigator navigator = driving ? Drive : Walk;
            if (!navigator.Start(from, to, name))
            {
                return false;
            }
            Driving = driving;
            Goal = to;
            GoalName = name;
            Active = true;
            return true;
        }

        public static void Stop()
        {
            Active = false;
            EndBus();
            walk?.Stop();
            drive?.Stop();
        }

        /// <summary>The same destination on foot or by car.</summary>
        public static void Switch(Vector2 from, bool driving)
        {
            if (Active && (driving != Driving || Bus != BusPart.None))
            {
                Start(from, Goal, GoalName, driving);
            }
        }

        /// <summary>A few times per second. Getting in or out of a car changes the kind of route.</summary>
        public static void Update(Vector2 at, bool inCar, double now)
        {
            if (inCar != wasInCar)
            {
                wasInCar = inCar;
                Switch(at, inCar);
            }
            if (!Active)
            {
                return;
            }
            if (UpdateBus(at, now))
            {
                return;
            }
            Now.Update(at, now);
            if (Now.Arrived)
            {
                string name = GoalName;
                Stop();
                GameMessages.Show("You have arrived: " + name + ".");
            }
        }

        private static RoadRoute measured;

        /// <summary>How far it is, in metres along the streets, or -1 when there is no way.</summary>
        public static float Distance(Vector2 from, Vector2 to, bool driving)
        {
            measured = measured ?? new RoadRoute();
            RoadGraph graph = driving ? RoadGraph.City : WalkPaths.Graph;
            if (!graph.Find(from, to, measured))
            {
                return -1f;
            }
            float ends = Vector2.Distance(from, measured.points[0]) + Vector2.Distance(to, measured.points[measured.points.Count - 1]);
            return driving ? measured.length : Mathf.Max(Vector2.Distance(from, to), measured.length + ends);
        }

        /// <summary>The line under the distance: the street of the next turn, or what to do.</summary>
        public static string Line(RouteNavigator n)
        {
            return n.OffRoad ? n.Route.streets[0] : n.TurnStreet;
        }
    }
}
