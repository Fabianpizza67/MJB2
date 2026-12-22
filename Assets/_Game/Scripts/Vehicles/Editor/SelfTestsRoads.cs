using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.World;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>Roads without Play mode: the road graph and routes, guiding and planning again, traffic lights, speed zones and the sign plan.</summary>
    public static class SelfTestsRoads
    {
        public static void Run()
        {
            Graph();
            Routes();
            Guiding();
            Lights();
            RedLights();
            Zones();
            Signs();
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, what);
        }

        private static Vector2 Node(string id)
        {
            return System.Array.Find(RoadGraph.City.nodes, n => n.id == id).At;
        }

        private static Vector2 Place(string name)
        {
            return System.Array.Find(RoadGraph.City.places, p => p.name == name).At;
        }

        private static void Graph()
        {
            RoadGraph g = RoadGraph.City;
            bool lengths = true;
            bool named = true;
            for (int i = 0; i < g.edges.Length; i++)
            {
                RoadEdge e = g.edges[i];
                lengths &= Mathf.Abs(e.length - Vector2.Distance(g.nodes[e.a].At, g.nodes[e.b].At)) < 0.01f && e.length > 1f;
                named &= !string.IsNullOrEmpty(e.street);
            }
            Check(g.nodes.Length >= 75 && g.edges.Length >= 100 && lengths && named, "roads: " + g.nodes.Length + " points and " + g.edges.Length + " streets with lengths and names");
            RoadRoute route = new RoadRoute();
            bool all = true;
            bool inside = true;
            for (int i = 0; i < g.places.Length; i++)
            {
                for (int j = 0; j < g.places.Length; j++)
                {
                    all &= i == j || g.Find(g.places[i].At, g.places[j].At, route) && route.length >= Vector2.Distance(g.places[i].At, g.places[j].At) - 10f;
                }
                inside &= MapLayout.InPlayArea(new Vector3(g.places[i].x, 0f, g.places[i].z));
            }
            Check(all, "roads: there is a route between every two of the " + g.places.Length + " places, never shorter than the straight line");
            Check(inside, "roads: every place is in the city (the car test area is not a destination)");
        }

        private static void Routes()
        {
            RoadGraph g = RoadGraph.City;
            RoadRoute route = new RoadRoute();
            // Straight over the middle bridge: down Stadslaan, over the bridge, through Parklaan.
            bool found = g.Find(Node("t_mid"), Node("p_mid"), route);
            Check(found && Mathf.Abs(route.length - 134f) < 0.5f, "route: the shopping street to the park goes straight over the middle bridge (" + route.length.ToString("0") + " m)");
            // Both ends in the west: the west bridge is shorter than the middle one.
            g.Find(new Vector2(-130f, 13f), new Vector2(-130f, -13f), route);
            Check(Mathf.Abs(route.length - 56f) < 0.5f && route.streets.Contains("Westerbrug"), "route: the nearest bridge is used (" + route.length.ToString("0") + " m)");
            g.Find(new Vector2(20f, 13f), new Vector2(60f, 13f), route);
            Check(Mathf.Abs(route.length - 40f) < 0.5f, "route: two points on one street are joined directly");
            g.Find(new Vector2(30f, 20f), new Vector2(60f, 60f), route);
            Check(route.Found && route.points.Count >= 2, "route: points beside the road start at the nearest street");
        }

        private static void Guiding()
        {
            RouteNavigator nav = new RouteNavigator(RoadGraph.City);
            List<NavAnnouncement> told = new List<NavAnnouncement>();
            nav.Announced += told.Add;
            Check(nav.Start(new Vector2(-60f, 13f), Place("Shopping street"), "Shopping street"), "navigation: starts");
            Check(nav.Turn == NavTurn.Left && Mathf.Abs(nav.TurnMetres - 60f) < 1f && nav.TurnStreet == "Stadslaan", "navigation: first turn is left into Stadslaan after 60 m");
            double now = 0d;
            for (float x = -60f; x <= 0f; x += 2f)
            {
                nav.Update(new Vector2(x, 13f), now += 0.2d);
            }
            for (float z = 13f; z <= 60f; z += 2f)
            {
                nav.Update(new Vector2(0f, z), now += 0.2d);
            }
            Check(nav.Turn == NavTurn.Right && nav.TurnStreet == "Winkelstraat" && nav.Plans == 1, "navigation: then right into the Winkelstraat, still the first route");
            for (float x = 0f; x <= 38f; x += 2f)
            {
                nav.Update(new Vector2(x, 67f), now += 0.2d);
            }
            Check(nav.Arrived && told.Exists(t => t.kind == NavAnnouncement.Kind.Arrived), "navigation: tells the arrival");

            nav.Start(new Vector2(-60f, 13f), Place("Shopping street"), "Shopping street");
            int before = nav.Plans;
            nav.Update(new Vector2(0f, 13f), now += 1d);
            // Goes over the bridge instead of left.
            nav.Update(new Vector2(0f, -13f), now += 2d);
            int after = nav.Plans;
            Check(after == before + 1 && told.Exists(t => t.kind == NavAnnouncement.Kind.Recalculated) && !nav.OffRoad, "navigation: a wrong turn makes a new route");
            Check(nav.Route.points[0].y < 0f && Mathf.Abs(nav.MetresLeft - 119f) < 2f, "navigation: the new route starts where the car is (" + nav.MetresLeft.ToString("0") + " m)");
            for (int i = 0; i < 20; i++)
            {
                nav.Update(new Vector2(60f + i * 0.1f, -40f), now += 0.02d);
            }
            Check(nav.Plans - after <= 1, "navigation: plans at most once per second, however often it is asked");
            nav.Update(new Vector2(60f, -40f), now += 5d);
            Check(nav.OffRoad && nav.Active, "navigation: far from every street it waits");
            nav.Stop();
            Check(!nav.Active && !nav.Route.Found, "navigation: stops");
            Check(RouteNavigator.TurnAt(Vector2.zero, Vector2.up, new Vector2(1f, 1f)) == NavTurn.Right && RouteNavigator.TurnAt(Vector2.zero, Vector2.up, new Vector2(-1f, 1f)) == NavTurn.Left
                && RouteNavigator.TurnAt(Vector2.zero, Vector2.up, Vector2.zero) == NavTurn.TurnAround, "navigation: knows left from right");
        }

        private static void Lights()
        {
            bool safe = true;
            bool order = true;
            bool opposite = true;
            bool repeats = true;
            int[] greens = new int[2];
            for (int j = 0; j < TrafficLights.Junctions.Length; j++)
            {
                LightColour lastX = TrafficLights.Cars(j, false, 0d);
                LightColour lastZ = TrafficLights.Cars(j, true, 0d);
                for (int i = 1; i <= 420; i++)
                {
                    double t = i * 0.1d;
                    LightColour x = TrafficLights.Cars(j, false, t);
                    LightColour z = TrafficLights.Cars(j, true, t);
                    safe &= x == LightColour.Red || z == LightColour.Red;
                    order &= x == lastX || Follows(lastX, x);
                    order &= z == lastZ || Follows(lastZ, z);
                    lastX = x;
                    lastZ = z;
                    greens[0] += x == LightColour.Green ? 1 : 0;
                    greens[1] += z == LightColour.Green ? 1 : 0;
                    opposite &= (TrafficLights.Walkers(j, false, t) == WalkSign.Red || x == LightColour.Red) && (TrafficLights.Walkers(j, true, t) == WalkSign.Red || z == LightColour.Red);
                    repeats &= x == TrafficLights.Cars(j, false, t + 1000d * TrafficLights.Cycle);
                }
            }
            Check(safe, "lights: the two directions never drive at the same time");
            Check(order, "lights: always green, orange, red, green");
            Check(opposite, "lights: walkers only have green while the cars of that street have red");
            Check(greens[0] == 200 * TrafficLights.Junctions.Length && greens[1] == 120 * TrafficLights.Junctions.Length, "lights: 20 s green on the main streets and 12 s on the side streets");
            Check(repeats && TrafficLights.Describe(12345.678d) == TrafficLights.Describe(12345.678d), "lights: the same time always gives the same colours, also after days");
            HashSet<int> ids = new HashSet<int>();
            for (int i = 0; i < TrafficLights.Arms.Length; i++)
            {
                ids.Add(TrafficLights.Arms[i].id);
            }
            Check(ids.Count == TrafficLights.Junctions.Length * 4 && TrafficLights.Junctions.Length >= 16, "lights: " + ids.Count + " lights with their own number");
        }

        private static bool Follows(LightColour from, LightColour to)
        {
            return from == LightColour.Green ? to == LightColour.Orange : from == LightColour.Orange ? to == LightColour.Red : to == LightColour.Green;
        }

        private static void RedLights()
        {
            List<string> seen = new List<string>();
            System.Action<long, int, double> heard = (car, light, time) => seen.Add(car + " " + light);
            TrafficEvents.RedLightPassed += heard;
            try
            {
                // Eastbound into the middle junction: the arm that points west, number 1 x 4 + 1.
                double green = 8.5d;
                double red = 35d;
                Vector2 before = new Vector2(-9f, 11f);
                Vector2 after = new Vector2(-8f, 11f);
                Check(TrafficLights.Crossed(before, after) == 5 && TrafficLights.Crossed(after, before) == -1, "red light: only driving into the junction counts");
                Check(TrafficLights.Crossed(new Vector2(-9f, 15f), new Vector2(-8f, 15f)) == -1, "red light: the other side of the street does not count");
                Check(TrafficLights.Cars(1, false, green) == LightColour.Green && TrafficLights.Cars(1, false, red) == LightColour.Red, "red light: test times are green and red");
                VehicleService.Watch(7, before, after, 40f, green);
                Check(seen.Count == 0, "red light: nothing at green");
                VehicleService.Watch(7, before, after, 40f, red);
                Check(seen.Count == 1 && seen[0] == "7 5", "red light: an event with the car and the light");
            }
            finally
            {
                TrafficEvents.RedLightPassed -= heard;
            }
        }

        private static void Zones()
        {
            SpeedZones z = SpeedZones.City;
            Check(z.LimitAt(-30f, 13f) == 50 && z.LimitAt(60f, -13f) == 50, "speed zones: 50 on the main streets");
            Check(z.LimitAt(-35f, 77f) == 30 && z.LimitAt(40f, 67f) == 30 && z.LimitAt(0f, 40f) == 30 && z.LimitAt(0f, -40f) == 30, "speed zones: 30 on the square, the shopping street and both lanes");
            Check(z.LimitAt(-120f, 67f) == 80 && z.LimitAt(-70f, 67f) == 50, "speed zones: 80 on the Poortweg, 50 where the houses begin");
            Check(z.LimitAt(0f, VehicleTestAreaLayout.World(Vector3.zero).z) == SpeedZones.None, "speed zones: none on the test area");
            SpeedCameraLine line = new SpeedCameraLine { id = 3, x = 10f, z = 13f, halfWidth = 4f, acrossX = false };
            Check(line.Passed(new Vector2(9f, 12f), new Vector2(11f, 12f)) && line.Passed(new Vector2(11f, 12f), new Vector2(9f, 12f)) && !line.Passed(new Vector2(9f, 30f), new Vector2(11f, 30f))
                && !line.Passed(new Vector2(5f, 12f), new Vector2(9f, 12f)), "speed cameras: the line sees cars in both directions and nothing beside it");
        }

        private static void Signs()
        {
            RoadSignPlan plan = RoadSignPlan.Load();
            bool known = plan.poles.Length > 0;
            bool right = true;
            HashSet<SignKind> used = new HashSet<SignKind>();
            string wrong = string.Empty;
            foreach (SignPole pole in plan.poles)
            {
                foreach (string name in pole.signs)
                {
                    if (!System.Enum.IsDefined(typeof(SignKind), name))
                    {
                        known = false;
                        wrong += " " + name;
                        continue;
                    }
                    SignKind kind = RoadSignsPart.KindOf(name);
                    used.Add(kind);
                    int limit = kind == SignKind.Limit30 ? 30 : kind == SignKind.Limit50 ? 50 : kind == SignKind.Limit80 ? 80 : 0;
                    if (limit > 0 && LimitBehind(pole) != limit)
                    {
                        right = false;
                        wrong += " " + name + " at " + pole.x + "," + pole.z + " (" + LimitBehind(pole) + ")";
                    }
                }
            }
            Check(known, "signs: every sign in the plan exists" + wrong);
            Check(right, "signs: every speed sign says what the zone behind it has" + wrong);
            Check(used.Contains(SignKind.GiveWay) && used.Contains(SignKind.Priority) && used.Contains(SignKind.NoEntry) && used.Contains(SignKind.Parking) && used.Contains(SignKind.NoParking)
                && used.Contains(SignKind.Crossing), "signs: priority, give way, no entry, parking, no parking and crossings are used (" + used.Count + " kinds)");
            foreach (SignKind kind in System.Enum.GetValues(typeof(SignKind)))
            {
                float most = 0f;
                foreach (Vector2 p in SignShapes.Outline(kind))
                {
                    most = Mathf.Max(most, Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)));
                }
                Check(most <= 1.001f && SignShapes.HalfSize(kind) > 0.2f, "signs: " + kind + " fits its picture");
            }
        }

        /// <summary>The limit on the street a little past the sign, for somebody who reads it.</summary>
        private static int LimitBehind(SignPole pole)
        {
            float angle = pole.facing * Mathf.Deg2Rad;
            Vector2 ahead = new Vector2(pole.x, pole.z) - new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * 8f;
            Vector2 road = RoadGraph.City.Nearest(ahead).at;
            return SpeedZones.City.LimitAt(road.x, road.y);
        }
    }
}
