using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Roads
{
    [Serializable]
    public struct RoadNode
    {
        public string id;
        public float x;
        public float z;

        public Vector2 At => new Vector2(x, z);
    }

    [Serializable]
    public struct RoadEdge
    {
        public string from;
        public string to;
        public string street;
        /// <summary>Only from "from" to "to". No street in the city is one-way yet.</summary>
        public bool oneWay;
        [NonSerialized] public int a;
        [NonSerialized] public int b;
        [NonSerialized] public float length;
    }

    [Serializable]
    public struct RoadPlace
    {
        public string name;
        public float x;
        public float z;

        public Vector2 At => new Vector2(x, z);
    }

    /// <summary>A point on a road: the edge and how far along it (0 at "from", 1 at "to").</summary>
    public struct RoadSpot
    {
        public int edge;
        public float t;
        public Vector2 at;
        public float distance;
    }

    /// <summary>One way to drive: corner points, and the street name of the stretch that starts at each of them.</summary>
    public sealed class RoadRoute
    {
        public readonly List<Vector2> points = new List<Vector2>(24);
        public readonly List<string> streets = new List<string>(24);
        public float length;

        public bool Found => points.Count >= 2;

        public void Clear()
        {
            points.Clear();
            streets.Clear();
            length = 0f;
        }
    }

    /// <summary>
    /// The streets a car can use as points and lines (x, z), from Resources/World/RoadGraph.json. Finds the nearest road and the shortest
    /// way between two points. Nothing here needs a scene, the network or the server.
    /// </summary>
    public sealed class RoadGraph
    {
        public const string Resource = "World/RoadGraph";

        [Serializable]
        private sealed class File
        {
            public RoadNode[] nodes = new RoadNode[0];
            public RoadEdge[] edges = new RoadEdge[0];
            public RoadPlace[] places = new RoadPlace[0];
        }

        private static RoadGraph city;

        public readonly RoadNode[] nodes;
        public readonly RoadEdge[] edges;
        public readonly RoadPlace[] places;

        // Reused for every search, so finding a route makes no garbage.
        private readonly float[] cost;
        private readonly int[] cameBy;
        private readonly bool[] done;
        private readonly List<int> back = new List<int>(24);

        /// <summary>The edges at every node.</summary>
        private readonly int[][] at;

        private RoadGraph(File file) : this(file.nodes, file.edges, file.places)
        {
        }

        public RoadGraph(RoadNode[] nodes, RoadEdge[] edges, RoadPlace[] places)
        {
            this.nodes = nodes;
            this.edges = edges;
            this.places = places;
            Dictionary<string, int> index = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < nodes.Length; i++)
            {
                index.Add(nodes[i].id, i);
            }
            for (int i = 0; i < edges.Length; i++)
            {
                if (!index.TryGetValue(edges[i].from, out edges[i].a) || !index.TryGetValue(edges[i].to, out edges[i].b))
                {
                    throw new FormatException("The road from " + edges[i].from + " to " + edges[i].to + " uses a point that does not exist.");
                }
                edges[i].length = Vector2.Distance(nodes[edges[i].a].At, nodes[edges[i].b].At);
            }
            cost = new float[nodes.Length];
            cameBy = new int[nodes.Length];
            done = new bool[nodes.Length];
            List<int>[] found = new List<int>[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                found[i] = new List<int>(4);
            }
            for (int i = 0; i < edges.Length; i++)
            {
                found[edges[i].a].Add(i);
                found[edges[i].b].Add(i);
            }
            at = Array.ConvertAll(found, f => f.ToArray());
        }

        /// <summary>The city's streets.</summary>
        public static RoadGraph City
        {
            get
            {
                if (city == null)
                {
                    city = Parse(Resources.Load<TextAsset>(Resource).text);
                }
                return city;
            }
        }

        public static RoadGraph Parse(string json)
        {
            return new RoadGraph(JsonUtility.FromJson<File>(json));
        }

        /// <summary>The closest point on any street.</summary>
        public RoadSpot Nearest(Vector2 point)
        {
            RoadSpot best = new RoadSpot { edge = -1, distance = float.MaxValue };
            for (int i = 0; i < edges.Length; i++)
            {
                Vector2 a = nodes[edges[i].a].At;
                Vector2 b = nodes[edges[i].b].At;
                float t = Along(a, b, point);
                Vector2 at = Vector2.Lerp(a, b, t);
                float distance = Vector2.Distance(at, point);
                if (distance < best.distance)
                {
                    best = new RoadSpot { edge = i, t = t, at = at, distance = distance };
                }
            }
            return best;
        }

        /// <summary>How far along a-b the point closest to p is, 0 to 1.</summary>
        public static float Along(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 d = b - a;
            float square = d.sqrMagnitude;
            return square < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, d) / square);
        }

        /// <summary>The shortest way between two points near streets, written into <paramref name="route"/>. False when there is none.</summary>
        public bool Find(Vector2 from, Vector2 to, RoadRoute route)
        {
            route.Clear();
            RoadSpot start = Nearest(from);
            RoadSpot end = Nearest(to);
            if (start.edge < 0 || end.edge < 0)
            {
                return false;
            }
            float direct = Direct(start, end);
            int last = Search(start, end, out float best);
            if (last < 0 && float.IsPositiveInfinity(direct))
            {
                return false;
            }
            if (direct <= best)
            {
                route.points.Add(start.at);
                route.streets.Add(edges[start.edge].street);
                route.points.Add(end.at);
                route.length = direct;
                return true;
            }
            back.Clear();
            for (int n = last; n >= 0; n = cameBy[n] < 0 ? -1 : Other(cameBy[n], n))
            {
                back.Add(n);
            }
            Add(route, start.at, edges[start.edge].street);
            for (int i = back.Count - 1; i >= 0; i--)
            {
                // The stretch that starts here: the edge to the next point, or the last piece on the destination's own street.
                Add(route, nodes[back[i]].At, i > 0 ? edges[cameBy[back[i - 1]]].street : edges[end.edge].street);
            }
            Add(route, end.at, null);
            route.streets.RemoveAt(route.streets.Count - 1);
            for (int i = 1; i < route.points.Count; i++)
            {
                route.length += Vector2.Distance(route.points[i - 1], route.points[i]);
            }
            return route.Found;
        }

        /// <summary>Adds a corner; a point on top of the one before replaces its street, so no stretch has length 0.</summary>
        private static void Add(RoadRoute route, Vector2 point, string street)
        {
            int count = route.points.Count;
            if (count > 0 && (route.points[count - 1] - point).sqrMagnitude < 0.01f)
            {
                if (street != null)
                {
                    route.streets[count - 1] = street;
                    return;
                }
                if (count > 1)
                {
                    // The destination is exactly on the corner before it.
                    route.points.RemoveAt(count - 1);
                    route.streets.RemoveAt(count - 1);
                }
            }
            route.points.Add(point);
            route.streets.Add(street);
        }

        private float Direct(RoadSpot start, RoadSpot end)
        {
            if (start.edge != end.edge || edges[start.edge].oneWay && end.t < start.t)
            {
                return float.PositiveInfinity;
            }
            return Mathf.Abs(end.t - start.t) * edges[start.edge].length;
        }

        private int Other(int edge, int node)
        {
            return edges[edge].a == node ? edges[edge].b : edges[edge].a;
        }

        /// <summary>Dijkstra from both ends of the start's street. Returns the corner to leave for the destination from, or -1.</summary>
        private int Search(RoadSpot start, RoadSpot end, out float best)
        {
            for (int i = 0; i < cost.Length; i++)
            {
                cost[i] = float.PositiveInfinity;
                cameBy[i] = -1;
                done[i] = false;
            }
            RoadEdge first = edges[start.edge];
            cost[first.b] = (1f - start.t) * first.length;
            if (!first.oneWay)
            {
                cost[first.a] = Mathf.Min(cost[first.a], start.t * first.length);
            }
            while (true)
            {
                int node = -1;
                for (int i = 0; i < cost.Length; i++)
                {
                    if (!done[i] && !float.IsPositiveInfinity(cost[i]) && (node < 0 || cost[i] < cost[node]))
                    {
                        node = i;
                    }
                }
                if (node < 0)
                {
                    break;
                }
                done[node] = true;
                for (int k = 0; k < at[node].Length; k++)
                {
                    int i = at[node][k];
                    bool out1 = edges[i].a == node;
                    if (!out1 && edges[i].oneWay)
                    {
                        continue;
                    }
                    int next = out1 ? edges[i].b : edges[i].a;
                    float through = cost[node] + edges[i].length;
                    if (through < cost[next])
                    {
                        cost[next] = through;
                        cameBy[next] = i;
                    }
                }
            }
            RoadEdge last = edges[end.edge];
            float viaA = cost[last.a] + end.t * last.length;
            float viaB = last.oneWay ? float.PositiveInfinity : cost[last.b] + (1f - end.t) * last.length;
            best = Mathf.Min(viaA, viaB);
            return float.IsPositiveInfinity(best) ? -1 : viaA <= viaB ? last.a : last.b;
        }
    }
}
