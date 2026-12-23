using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Phones.UI;
using CityGame.World;
using CityGame.World.Island;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>The one map, the search, walking routes, and a car route that nothing but the driver or the arrival can end.</summary>
    public static class SelfTestsNavigation
    {
        private static readonly CarGoal A = new CarGoal(new Vector2(100f, 13f), "A");
        private static readonly CarGoal B = new CarGoal(new Vector2(300f, 13f), "B");

        public static void Run()
        {
            Map();
            Searching();
            Walking();
            Keeping();
            Sharing();
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, what);
        }

        private static void Map()
        {
            IslandPlan.Ready();
            // One large piece must be the same as the four pieces it is made of: no seams and no places where another map starts.
            Rect whole = new Rect(-192f, -128f, 256f, 256f);
            Color32[] big = new Color32[256 * 256];
            IslandPlan.Paint(big, 256, 256, whole, MapColours.Warm);
            int different = 0;
            Color32[] small = new Color32[128 * 128];
            for (int part = 0; part < 4; part++)
            {
                int left = part % 2 * 128;
                int low = part / 2 * 128;
                IslandPlan.Paint(small, 128, 128, new Rect(whole.x + left, whole.y + low, 128f, 128f), MapColours.Warm);
                for (int i = 0; i < small.Length; i++)
                {
                    Color32 one = big[(low + i / 128) * 256 + left + i % 128];
                    different += one.r != small[i].r || one.g != small[i].g || one.b != small[i].b ? 1 : 0;
                }
            }
            Check(different == 0, "map: pieces fit together without a seam (" + different + " pixels differ)");
            string outside = string.Empty;
            foreach (MapPlace p in MapPlaces.All)
            {
                outside += PhoneMap.Bounds.Contains(p.at) ? string.Empty : p.name + " ";
            }
            Check(outside.Length == 0, "map: everything with a name is on it " + outside);
            Check(PhoneMap.LevelFor(0.4f) == 0 && PhoneMap.LevelFor(2f) == 1 && PhoneMap.LevelFor(7f) == 2, "map: sharper pieces when zoomed in");
        }

        private static void Searching()
        {
            List<MapPlace> found = new List<MapPlace>();
            MapPlaces.Search("supermarket", found, 60);
            Check(found.Count >= 2 && found[0].name == "Supermarket" && found[0].kind == MapPlace.Kind.Place, "search: a place by its name");
            MapPlaces.Search("schipper", found, 60);
            Check(found.Exists(p => p.kind == MapPlace.Kind.Street && p.name == "Schippersstraat"), "search: a street by the start of its name");
            int right = 0;
            int addresses = 0;
            string wrong = string.Empty;
            foreach (IslandBuilding b in IslandData.Current.buildings)
            {
                if (string.IsNullOrEmpty(b.street) || string.IsNullOrEmpty(b.number))
                {
                    continue;
                }
                addresses++;
                string address = b.street + " " + b.number;
                MapPlaces.Search(address.ToLowerInvariant(), found, 60);
                bool good = found.Count > 0 && found.Exists(p => p.name == address);
                right += good ? 1 : 0;
                wrong += good ? string.Empty : address + ", ";
            }
            Check(right == addresses && addresses > 300, "search: " + right + " of " + addresses + " addresses " + wrong);
            MapPlaces.Search("qqq", found, 60);
            Check(found.Count == 0, "search: nothing for nonsense");
            IslandBuilding any = System.Array.Find(IslandData.Current.buildings, b => !string.IsNullOrEmpty(b.number) && !string.IsNullOrEmpty(b.street));
            Vector3 middle = any.World(new Vector3(0f, 0f, -any.depth * 0.5f));
            Check(MapPlaces.At(new Vector2(middle.x, middle.z), 0.01f).name == any.street + " " + any.number, "tap: a building gives its address");
            Vector2 sea = new Vector2(900f, 250f);
            Check(MapPlaces.At(sea, 1f).at == sea, "tap: any other point is that point");
        }

        private static void Walking()
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            RoadGraph graph = WalkPaths.Graph;
            long made = watch.ElapsedMilliseconds;
            RoadRoute route = new RoadRoute();
            Vector2 start = new Vector2(-60f, 13f);
            string lost = string.Empty;
            int far = 0;
            watch.Restart();
            foreach (MapPlace p in MapPlaces.Places)
            {
                if (!PhoneMap.InTestArea(p.at.y) && !graph.Find(start, p.at, route))
                {
                    lost += p.name + ", ";
                }
            }
            long each = watch.ElapsedMilliseconds / MapPlaces.Places.Count;
            for (int i = 0; i < graph.nodes.Length; i++)
            {
                far += graph.Find(start, graph.nodes[i].At, route) ? 0 : 1;
            }
            Check(lost.Length == 0, "walking: a way to every place " + lost);
            string alone = string.Empty;
            for (int i = 0; i < graph.nodes.Length && far > 0; i++)
            {
                alone += graph.Find(start, graph.nodes[i].At, route) ? string.Empty : graph.nodes[i].At + " ";
            }
            Check(far == 0, "walking: all " + graph.nodes.Length + " points hang together (" + far + " alone: " + alone + ")");
            Check(made < 1500 && each < 20, "walking: the graph is made in " + made + " ms, a route in " + each + " ms");
            string wet = string.Empty;
            HashSet<string> bridges = new HashSet<string>();
            foreach (StreetLine s in IslandData.Current.streets)
            {
                if (s.kind == "bridge")
                {
                    bridges.Add(s.name);
                }
            }
            HashSet<string> streets = new HashSet<string>();
            foreach (RoadEdge e in RoadGraph.City.edges)
            {
                streets.Add(e.street);
            }
            foreach (RoadEdge e in graph.edges)
            {
                if (streets.Contains(e.street) || bridges.Contains(e.street) || e.street.EndsWith("brug") || e.street == "the footbridge" || e.street == "the pier")
                {
                    continue;
                }
                Vector2 a = graph.nodes[e.a].At;
                Vector2 b = graph.nodes[e.b].At;
                float length = Vector2.Distance(a, b);
                for (float d = 0f; d < length; d += 2f)
                {
                    Vector2 p = Vector2.Lerp(a, b, d / length);
                    // The foot of a jetty may stand in the shallows.
                    bool shallow = e.street == "the open ground" && !World.Coast.CoastData.IsOld(p.x, p.y) && World.Coast.CoastData.SeaDepth(p.x, p.y) < 0.7f;
                    if (WalkPaths.Water(p.x, p.y) && !shallow)
                    {
                        wet += e.street + " " + p + "; ";
                        break;
                    }
                }
            }
            Check(wet.Length == 0, "walking: no path leads through water " + wet);
            RouteNavigator walk = new RouteNavigator(graph, true);
            Vector2 door = new Vector2(-60f, 30f);
            Check(walk.Start(new Vector2(-100f, 13f), door, "a door"), "walking: starts");
            double now = 0d;
            walk.Update(new Vector2(-100f, 40f), now += 2d);
            Check(walk.Active && walk.Route.Found, "walking: away from the street the route stays");
            walk.Update(door, now += 2d);
            Check(walk.Arrived, "walking: arrives at the place itself");
        }

        private static void Keeping()
        {
            RouteNavigator nav = new RouteNavigator(RoadGraph.City);
            Vector2 goal = System.Array.Find(RoadGraph.City.places, p => p.name == "Shopping street").At;
            nav.Start(new Vector2(-60f, 13f), goal, "Shopping street");
            double now = 0d;
            bool always = true;
            // Through a canal, over a field, into the sea and to the test area, and back to a street.
            Vector2[] places = { new Vector2(-60f, 0f), new Vector2(60f, -40f), new Vector2(900f, 260f), new Vector2(0f, 600f), new Vector2(-60f, 13f) };
            foreach (Vector2 p in places)
            {
                for (int i = 0; i < 20; i++)
                {
                    nav.Update(p, now += 0.25d);
                    always &= nav.Active && nav.Route.Found && nav.Goal == goal;
                }
            }
            Check(always && !nav.OffRoad, "car route: water, a field and the test area do not end it, and it goes on at the next street");
        }

        // ---------------------------------------------------------------- the shared screen

        /// <summary>One screen with the rules of the game, on a line with a delay.</summary>
        private sealed class Client
        {
            public CarGoal here;
            public bool inCharge;
            public readonly CarRouteShare share = new CarRouteShare();
            public CarGoal car;
            public int sends;

            public void Choose(in CarGoal goal, double now)
            {
                share.Chose(here, now);
                here = goal;
            }

            /// <summary>What a message about something else (the volume, another app) says about the goal.</summary>
            public CarGoal Says => share.Pending ? here : car;
        }

        private sealed class Line
        {
            public CarGoal server;
            public double delay = 0.12d;
            public double now;
            public readonly List<(double at, CarGoal goal)> up = new List<(double, CarGoal)>();
            public readonly List<(double at, CarGoal goal, Client to)> down = new List<(double, CarGoal, Client)>();
            public readonly List<Client> clients = new List<Client>();
            public int drop;

            public void Send(in CarGoal goal)
            {
                if (drop > 0)
                {
                    drop--;
                    return;
                }
                up.Add((now + delay, goal));
            }

            public void Set(in CarGoal goal)
            {
                server = goal;
                foreach (Client c in clients)
                {
                    down.Add((now + delay, goal, c));
                }
            }

            public void Run(double seconds, System.Action each = null)
            {
                for (double end = now + seconds; now < end; now += 0.02d)
                {
                    for (int i = 0; i < up.Count; i++)
                    {
                        if (up[i].at <= now)
                        {
                            if (!up[i].goal.Same(server))
                            {
                                Set(up[i].goal);
                            }
                            up.RemoveAt(i--);
                        }
                    }
                    for (int i = 0; i < down.Count; i++)
                    {
                        if (down[i].at <= now)
                        {
                            down[i].to.car = down[i].goal;
                            down.RemoveAt(i--);
                        }
                    }
                    foreach (Client c in clients)
                    {
                        switch (c.share.Step(c.inCharge, c.here, c.car, now))
                        {
                            case CarGoalStep.Send:
                                c.sends++;
                                Send(c.here);
                                break;
                            case CarGoalStep.Take:
                                c.here = c.car;
                                break;
                            case CarGoalStep.Drop:
                                c.here = default;
                                break;
                        }
                    }
                    each?.Invoke();
                }
            }
        }

        private static Line Two(out Client driver, out Client passenger)
        {
            driver = new Client { inCharge = true };
            passenger = new Client();
            Line line = new Line();
            line.clients.Add(driver);
            line.clients.Add(passenger);
            return line;
        }

        private static void Sharing()
        {
            Line line = Two(out Client driver, out Client passenger);
            driver.Choose(A, line.now);
            line.Run(1d);
            Check(line.server.Same(A) && passenger.here.Same(A) && !driver.share.Pending, "shared route: the passenger sees the route of the driver");

            // An old message of the passenger (volume, another app) that still says "no goal" arrives late.
            Client d = driver;
            bool kept = true;
            line.Send(default);
            line.Run(4d, () => kept &= d.here.Same(A));
            Check(kept && line.server.Same(A) && passenger.here.Same(A), "shared route: an old message without a goal does not end it");

            line.Set(default);
            line.Run(4d, () => kept &= d.here.Same(A));
            Check(kept && line.server.Same(A), "shared route: after the server forgot the screen the driver tells it again");

            driver.Choose(B, line.now);
            line.Send(A);
            line.Run(4d, () => kept &= d.here.Same(B));
            Check(kept && line.server.Same(B) && passenger.here.Same(B), "shared route: a late message with the old goal does not bring it back");

            line.drop = 2;
            driver.Choose(A, line.now);
            line.Run(4d);
            Check(line.server.Same(A), "shared route: a lost message is sent again");

            line.Run(0.05d);
            driver.Choose(default, line.now);
            line.Send(passenger.Says);
            line.Run(6d);
            Check(!line.server.has && !driver.here.has && !passenger.here.has, "shared route: when the driver stops it, it stays stopped");

            passenger.Choose(B, line.now);
            line.Run(1d);
            Check(driver.here.Same(B) && line.server.Same(B), "shared route: the front passenger can pick a destination");

            int sends = driver.sends + passenger.sends;
            line.Run(20d);
            Check(driver.sends + passenger.sends == sends, "shared route: nothing is sent while nothing changes");

            driver.Choose(A, line.now);
            passenger.Choose(B, line.now);
            line.Run(6d);
            Check(driver.here.Same(line.server) && passenger.here.Same(line.server) && line.server.has, "shared route: two choices at the same moment end in one route");
        }
    }
}
