using System;
using UnityEngine;

namespace CityGame.World.Roads
{
    public enum NavTurn : byte
    {
        Straight = 0,
        Left = 1,
        Right = 2,
        TurnAround = 3,
        Arrive = 4
    }

    /// <summary>One thing a voice could say. Nobody listens yet; a spoken navigator only has to subscribe to <see cref="RouteNavigator.Announced"/>.</summary>
    public struct NavAnnouncement
    {
        public enum Kind : byte
        {
            RouteReady,
            TurnAhead,
            Recalculated,
            Arrived
        }

        public Kind kind;
        public NavTurn turn;
        public int metres;
        public string street;
    }

    /// <summary>
    /// Guides one driver or walker to a place: keeps the route, the next turn and its distance, plans again after leaving the route and notices the
    /// arrival. Runs on the player's own computer; call <see cref="Update"/> a few times per second with where the car or the player is.
    /// A route only ends by <see cref="Stop"/>: a plan that fails keeps the one there was.
    /// </summary>
    public sealed class RouteNavigator
    {
        public const float OffRouteMetres = 14f;
        public const float ArriveMetres = 9f;
        private const float WalkArriveMetres = 6f;
        private const float ReplanSeconds = 1f;
        private const float StraightDegrees = 35f;
        private const float AroundDegrees = 150f;
        private static readonly int[] TellAt = { 120, 35 };

        private readonly RoadGraph graph;
        private readonly bool walking;
        private RoadRoute spare = new RoadRoute();
        private Vector2 goal;
        private double nextPlan;
        private int turnCorner;
        private int toldCorner = -1;
        private int told;

        public RouteNavigator(RoadGraph graph, bool walking = false)
        {
            this.graph = graph;
            this.walking = walking;
        }

        public event Action<NavAnnouncement> Announced;

        public RoadRoute Route { get; private set; } = new RoadRoute();
        public bool Active { get; private set; }
        public bool Arrived { get; private set; }

        /// <summary>Far from every street. A car then waits until it is back on one; for a walker the way to the nearest street is shown.</summary>
        public bool OffRoad { get; private set; }
        public string GoalName { get; private set; } = string.Empty;
        public Vector2 Goal => goal;
        public NavTurn Turn { get; private set; }
        public float TurnMetres { get; private set; }

        /// <summary>The street after the next turn, or the place at the end.</summary>
        public string TurnStreet { get; private set; } = string.Empty;
        public float MetresLeft { get; private set; }

        /// <summary>The stretch of the route the car is on (index of its first point).</summary>
        public int Leg { get; private set; }
        public Vector2 OnRoute { get; private set; }
        public int Plans { get; private set; }

        /// <summary>Starts guiding to a point near a street. False when no street leads there.</summary>
        public bool Start(Vector2 from, Vector2 to, string name)
        {
            goal = to;
            GoalName = string.IsNullOrEmpty(name) ? "the chosen point" : name;
            Arrived = false;
            OffRoad = false;
            nextPlan = 0d;
            Active = Plan(from);
            if (Active)
            {
                Follow(from);
                Announced?.Invoke(new NavAnnouncement { kind = NavAnnouncement.Kind.RouteReady, metres = Mathf.RoundToInt(MetresLeft), street = GoalName });
            }
            return Active;
        }

        public void Stop()
        {
            Active = false;
            Arrived = false;
            OffRoad = false;
            Route.Clear();
        }

        private bool Plan(Vector2 from)
        {
            Plans++;
            if (!graph.Find(from, goal, spare))
            {
                return false;
            }
            toldCorner = -1;
            Vector2 end = spare.points[spare.points.Count - 1];
            if (walking && (goal - end).sqrMagnitude > 9f && WalkPaths.Free(end, goal))
            {
                // On foot the last bit goes from the street to the place itself.
                spare.points.Add(goal);
                spare.streets.Add(GoalName);
                spare.length += Vector2.Distance(end, goal);
            }
            RoadRoute old = Route;
            Route = spare;
            spare = old;
            return true;
        }

        /// <summary>The car moved. <paramref name="now"/> is any clock in seconds; it only limits how often a new route is made.</summary>
        public void Update(Vector2 car, double now)
        {
            if (!Active || Arrived)
            {
                return;
            }
            float off = Follow(car);
            if (off > OffRouteMetres)
            {
                if (now < nextPlan)
                {
                    return;
                }
                nextPlan = now + ReplanSeconds;
                OffRoad = graph.Nearest(car).distance > OffRouteMetres;
                if (OffRoad && !walking || !Plan(car))
                {
                    return;
                }
                Follow(car);
                Announced?.Invoke(new NavAnnouncement { kind = NavAnnouncement.Kind.Recalculated, metres = Mathf.RoundToInt(MetresLeft), street = GoalName });
                return;
            }
            OffRoad = false;
            if (MetresLeft <= (walking ? WalkArriveMetres : ArriveMetres))
            {
                Arrived = true;
                Turn = NavTurn.Arrive;
                Announced?.Invoke(new NavAnnouncement { kind = NavAnnouncement.Kind.Arrived, turn = NavTurn.Arrive, street = GoalName });
                return;
            }
            Tell();
        }

        /// <summary>Finds the car on the route and the next turn from there. Returns how far the car is from the route.</summary>
        private float Follow(Vector2 car)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < Route.points.Count; i++)
            {
                Vector2 at = Vector2.Lerp(Route.points[i], Route.points[i + 1], RoadGraph.Along(Route.points[i], Route.points[i + 1], car));
                float distance = Vector2.Distance(at, car);
                if (distance < best - 0.01f)
                {
                    best = distance;
                    Leg = i;
                    OnRoute = at;
                }
            }
            float ahead = Vector2.Distance(OnRoute, Route.points[Leg + 1]);
            Turn = NavTurn.Arrive;
            TurnStreet = GoalName;
            bool found = false;
            float left = ahead;
            for (int i = Leg + 1; i + 1 < Route.points.Count; i++)
            {
                if (!found)
                {
                    NavTurn turn = TurnAt(Route.points[i - 1], Route.points[i], Route.points[i + 1]);
                    if (turn != NavTurn.Straight)
                    {
                        found = true;
                        turnCorner = i;
                        Turn = turn;
                        TurnMetres = left;
                        TurnStreet = Route.streets[i];
                    }
                }
                left += Vector2.Distance(Route.points[i], Route.points[i + 1]);
            }
            MetresLeft = left;
            if (!found)
            {
                turnCorner = Route.points.Count - 1;
                TurnMetres = left;
            }
            return best;
        }

        public static NavTurn TurnAt(Vector2 before, Vector2 corner, Vector2 after)
        {
            // Seen from above with z up, a positive angle is a turn to the left.
            float angle = Vector2.SignedAngle(corner - before, after - corner);
            float size = Mathf.Abs(angle);
            return size < StraightDegrees ? NavTurn.Straight : size > AroundDegrees ? NavTurn.TurnAround : angle > 0f ? NavTurn.Left : NavTurn.Right;
        }

        private void Tell()
        {
            if (turnCorner != toldCorner)
            {
                toldCorner = turnCorner;
                told = 0;
            }
            while (told < TellAt.Length && TurnMetres <= TellAt[told])
            {
                told++;
                if (told == TellAt.Length || TurnMetres > TellAt[told])
                {
                    Announced?.Invoke(new NavAnnouncement { kind = NavAnnouncement.Kind.TurnAhead, turn = Turn, metres = Mathf.RoundToInt(TurnMetres), street = TurnStreet });
                }
            }
        }
    }
}
