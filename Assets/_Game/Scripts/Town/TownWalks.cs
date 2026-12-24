using System.Collections.Generic;
using CityGame.Rides;
using CityGame.Vehicles;
using CityGame.World.Island;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>One way on from a place on the pavement.</summary>
    public struct WalkLink
    {
        public int to;

        /// <summary>Over the road. <see cref="arm"/> is the traffic light that counts there, or -1.</summary>
        public bool cross;
        public int arm;
    }

    /// <summary>
    /// The pavements of the city as places and links, for people of the computer. The streets come from <see cref="RoadGraph"/> and
    /// <see cref="WalkPaths"/>; where exactly one can walk beside them is felt with the same colliders the players walk on, so a tree, a lamp post or a
    /// terrace is walked around. Made once on the server.
    /// </summary>
    public sealed class TownWalks
    {
        private const float Step = 2f;
        private const float KeepEvery = 8f;
        private const float LinkMetres = 13f;
        private const float Kerb = 0.08f;
        private const float HighestPavement = 0.34f;
        private const float Room = 0.3f;
        private const int LeastTogether = 12;
        private static readonly float[] Beside = { 6.3f, 5.9f, 5.5f, 6.7f, 7.1f, 4.8f, 4.4f, 5.1f, 4f };
        private static readonly float[] Around = { 0f, 0.4f, -0.4f, 0.8f, -0.8f, 1.2f, -1.2f, 1.6f };

        public readonly List<Vector3> places = new List<Vector3>(4000);
        public readonly List<List<WalkLink>> links = new List<List<WalkLink>>(4000);

        /// <summary>Loose ends that still have to be joined to something.</summary>
        private readonly List<int> ends = new List<int>();
        private readonly HashSet<string> carStreets = new HashSet<string>();

        public int Crossings { get; private set; }

        public static TownWalks Make()
        {
            Physics.SyncTransforms();
            TownWalks w = new TownWalks();
            RoadGraph roads = RoadGraph.City;
            int[] degree = new int[roads.nodes.Length];
            foreach (RoadEdge e in roads.edges)
            {
                degree[e.a]++;
                degree[e.b]++;
                w.carStreets.Add(e.street);
            }
            for (int i = 0; i < roads.edges.Length; i++)
            {
                w.Street(roads, i, degree);
            }
            foreach (RoadEdge e in WalkPaths.Graph.edges)
            {
                if (!w.carStreets.Contains(e.street))
                {
                    w.Path(WalkPaths.Graph.nodes[e.a].At, WalkPaths.Graph.nodes[e.b].At);
                }
            }
            w.JoinEnds();
            w.DropSmall();
            return w;
        }

        // ---------------------------------------------------------------- where one can stand

        /// <summary>Somebody can stand here. The height comes back; pavement = higher than the road.</summary>
        public static bool Stands(Vector2 p, bool pavement, out Vector3 spot)
        {
            spot = new Vector3(p.x, 0f, p.y);
            if (!StandSpots.Floor(new Vector3(p.x, pavement ? 0.5f : 2.4f, p.y), 0.8f, 3.4f, out float y) || pavement && (y < Kerb || y > HighestPavement) || y < -0.3f)
            {
                return false;
            }
            spot.y = y;
            return !Physics.CheckCapsule(spot + Vector3.up * 0.45f, spot + Vector3.up * 1.5f, Room, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>The whole line can be walked.</summary>
        public static bool Clear(Vector3 a, Vector3 b, bool pavement)
        {
            Vector2 from = new Vector2(a.x, a.z);
            Vector2 to = new Vector2(b.x, b.z);
            int n = Mathf.CeilToInt(Vector2.Distance(from, to) / 0.6f);
            float before = a.y;
            for (int i = 1; i < n; i++)
            {
                if (!Stands(Vector2.Lerp(from, to, i / (float)n), pavement, out Vector3 spot) || Mathf.Abs(spot.y - before) > 0.35f)
                {
                    return false;
                }
                before = spot.y;
            }
            return true;
        }

        private int Add(Vector3 at)
        {
            places.Add(at);
            links.Add(new List<WalkLink>(3));
            return places.Count - 1;
        }

        private void Link(int a, int b, bool cross = false, int arm = -1)
        {
            if (a == b || a < 0 || b < 0 || links[a].Exists(l => l.to == b))
            {
                return;
            }
            links[a].Add(new WalkLink { to = b, cross = cross, arm = arm });
            links[b].Add(new WalkLink { to = a, cross = cross, arm = arm });
        }

        // ---------------------------------------------------------------- along the streets

        private void Street(RoadGraph roads, int index, int[] degree)
        {
            RoadEdge e = roads.edges[index];
            Vector2 a = roads.nodes[e.a].At;
            Vector2 b = roads.nodes[e.b].At;
            Vector2 along = (b - a) / Mathf.Max(0.01f, e.length);
            Vector2 right = new Vector2(along.y, -along.x);
            bool bridge = e.street.EndsWith("brug", System.StringComparison.Ordinal);
            int armA = ArmAt(a, along);
            int armB = ArmAt(b, -along);
            float crossA = Crossing(armA, degree[e.a], e.length, bridge);
            float crossB = Crossing(armB, degree[e.b], e.length, bridge);
            int[] atA = { -1, -1 };
            int[] atB = { -1, -1 };
            for (int side = 0; side < 2; side++)
            {
                Vector2 way = side == 0 ? right : -right;
                float best = bridge ? 2.75f : BestOffset(a, along, way, e.length);
                if (best > 0f)
                {
                    Chain(a, along, way, e.length, best, !bridge, crossA, crossB, out atA[side], out atB[side]);
                }
            }
            Cross(atA, armA);
            Cross(atB, armB);
        }

        private static float Crossing(int arm, int degree, float length, bool bridge)
        {
            if (bridge || arm < 0 && degree < 3 || length < 24f)
            {
                return -1f;
            }
            return arm >= 0 ? (TrafficLights.Arms[arm].crossingFrom + TrafficLights.Arms[arm].crossingTo) * 0.5f : 8f;
        }

        private static int ArmAt(Vector2 node, Vector2 outward)
        {
            LightArm[] arms = TrafficLights.Arms;
            for (int i = 0; i < arms.Length; i++)
            {
                if (arms[i].open && (arms[i].centre - node).sqrMagnitude < 4f && Vector2.Dot(arms[i].outward, outward) > 0.9f)
                {
                    return i;
                }
            }
            return -1;
        }

        private static float BestOffset(Vector2 a, Vector2 along, Vector2 way, float length)
        {
            float best = -1f;
            int most = Mathf.Max(1, Mathf.FloorToInt(length / 8f / 3f));
            for (int i = 0; i < Beside.Length; i++)
            {
                int n = 0;
                for (float d = 4f; d < length - 3f; d += 4f)
                {
                    n += Stands(a + along * d + way * Beside[i], true, out _) ? 1 : 0;
                }
                if (n > most)
                {
                    most = n;
                    best = Beside[i];
                }
            }
            return best;
        }

        private void Chain(Vector2 a, Vector2 along, Vector2 way, float length, float offset, bool pavement, float crossA, float crossB, out int atA, out int atB)
        {
            atA = atB = -1;
            int last = -1;
            float lastAt = 0f;
            float lastOff = 0f;
            Vector3 held = default;
            bool holds = false;
            // A bridge starts beside the street it comes from, not in the middle of it.
            float skip = pavement ? 1f : 4.4f;
            for (float d = skip; d <= length - skip * 0.9f;)
            {
                bool forced = Mathf.Abs(d - crossA) < 0.01f || Mathf.Abs(d - (length - crossB)) < 0.01f;
                bool found = false;
                Vector3 spot = default;
                float off = 0f;
                for (int i = 0; i < Around.Length && !found; i++)
                {
                    // Close to where the last one was: no zigzag.
                    off = Mathf.Max(pavement ? 3.6f : 2.2f, offset + (last < 0 ? 0f : (lastOff - offset) * 0.5f) + (pavement ? Around[i] : Around[i] * 0.25f));
                    found = Stands(a + along * d + way * off, pavement, out spot);
                }
                if (found && last >= 0 && !Clear(places[last], spot, pavement))
                {
                    if (holds && Clear(held, spot, pavement))
                    {
                        int mid = Add(held);
                        Link(last, mid);
                        last = mid;
                    }
                    else
                    {
                        Close(ref last, holds, held);
                    }
                    holds = false;
                }
                if (!found)
                {
                    Close(ref last, holds, held);
                    holds = false;
                }
                else if (last < 0 || forced || d - lastAt >= KeepEvery || Mathf.Abs(off - lastOff) > 0.3f)
                {
                    int now = Add(spot);
                    if (last < 0)
                    {
                        ends.Add(now);
                    }
                    Link(last, now);
                    last = now;
                    lastAt = d;
                    lastOff = off;
                    holds = false;
                    atA = Mathf.Abs(d - crossA) < 0.01f ? now : atA;
                    atB = Mathf.Abs(d - (length - crossB)) < 0.01f ? now : atB;
                }
                else
                {
                    held = spot;
                    holds = true;
                }
                float next = d + Step;
                // A little more than d: rounding must never make a step of nothing.
                next = crossA > d + 0.05f && crossA < next ? crossA : next;
                d = crossB > 0f && length - crossB > d + 0.05f && length - crossB < next ? length - crossB : next;
            }
            Close(ref last, holds, held);
        }

        /// <summary>A line of places ends here: at the last point that was good.</summary>
        private void Close(ref int last, bool holds, Vector3 held)
        {
            if (last >= 0 && holds)
            {
                int end = Add(held);
                Link(last, end);
                last = end;
            }
            if (last >= 0)
            {
                ends.Add(last);
            }
            last = -1;
        }

        private void Cross(int[] sides, int arm)
        {
            if (sides[0] >= 0 && sides[1] >= 0 && Clear(places[sides[0]], places[sides[1]], false))
            {
                Link(sides[0], sides[1], true, arm);
                Crossings++;
            }
        }

        // ---------------------------------------------------------------- paths, alleys and squares

        private void Path(Vector2 a, Vector2 b)
        {
            float length = Vector2.Distance(a, b);
            int last = -1;
            float lastAt = 0f;
            for (float d = 0f; d <= length; d += Step)
            {
                Vector2 p = Vector2.Lerp(a, b, d / Mathf.Max(0.01f, length));
                bool good = Stands(p, false, out Vector3 spot) && RoadGraph.City.Nearest(p).distance > 3.6f;
                if (!good || last >= 0 && !Clear(places[last], spot, false))
                {
                    Close(ref last, false, default);
                    continue;
                }
                if (last < 0 || d - lastAt >= KeepEvery || d + Step > length)
                {
                    int now = Add(spot);
                    if (last < 0)
                    {
                        ends.Add(now);
                    }
                    Link(last, now);
                    last = now;
                    lastAt = d;
                }
            }
            Close(ref last, false, default);
        }

        /// <summary>Corners: every loose end gets links to places close by that can be reached without stepping on the road.</summary>
        private void JoinEnds()
        {
            List<KeyValuePair<float, int>> near = new List<KeyValuePair<float, int>>();
            for (int k = 0; k < ends.Count; k++)
            {
                int me = ends[k];
                Vector3 at = places[me];
                near.Clear();
                for (int i = 0; i < places.Count; i++)
                {
                    float x = places[i].x - at.x;
                    float z = places[i].z - at.z;
                    float square = x * x + z * z;
                    if (i != me && square < LinkMetres * LinkMetres)
                    {
                        near.Add(new KeyValuePair<float, int>(square, i));
                    }
                }
                near.Sort((p, q) => p.Key.CompareTo(q.Key));
                int made = 0;
                for (int i = 0; i < near.Count && made < 2 && i < 10; i++)
                {
                    int to = near[i].Value;
                    if (!links[me].Exists(l => l.to == to) && Clear(at, places[to], OnPavement(at) && OnPavement(places[to])))
                    {
                        Link(me, to);
                        made++;
                    }
                }
            }
        }

        private static bool OnPavement(Vector3 at)
        {
            return at.y >= Kerb && at.y <= HighestPavement;
        }

        /// <summary>Islands of a few places are no use: somebody would walk up and down there for ever.</summary>
        private void DropSmall()
        {
            int[] group = new int[places.Count];
            Stack<int> open = new Stack<int>();
            List<int> members = new List<int>();
            for (int i = 0; i < group.Length; i++)
            {
                if (group[i] != 0)
                {
                    continue;
                }
                members.Clear();
                group[i] = 1;
                open.Push(i);
                while (open.Count > 0)
                {
                    int n = open.Pop();
                    members.Add(n);
                    for (int k = 0; k < links[n].Count; k++)
                    {
                        if (group[links[n][k].to] == 0)
                        {
                            group[links[n][k].to] = 1;
                            open.Push(links[n][k].to);
                        }
                    }
                }
                Largest = Mathf.Max(Largest, members.Count);
                for (int k = 0; k < members.Count && members.Count < LeastTogether; k++)
                {
                    links[members[k]].Clear();
                }
            }
        }

        /// <summary>Places that hang together in the biggest part.</summary>
        public int Largest { get; private set; }

        /// <summary>The nearest place with a way on, or -1.</summary>
        public int Nearest(Vector3 at, float within)
        {
            int best = -1;
            float least = within * within;
            for (int i = 0; i < places.Count; i++)
            {
                float x = places[i].x - at.x;
                float z = places[i].z - at.z;
                float square = x * x + z * z;
                if (square < least && links[i].Count > 0)
                {
                    least = square;
                    best = i;
                }
            }
            return best;
        }
    }
}
