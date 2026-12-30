using System.Collections.Generic;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>A line to drive along: a lane, or the bend from one lane to the next.</summary>
    public sealed class DrivePiece
    {
        public Vector2[] points;
        public float[] far;
        public float length;

        /// <summary>The lane it is (edge x 2, plus 1 for the way back), or -1 for a bend.</summary>
        public int lane = -1;

        /// <summary>For a bend: the crossing it lies on and the lanes it joins.</summary>
        public int node = -1;
        public int from = -1;
        public int to = -1;

        /// <summary>Degrees to the right.</summary>
        public float turn;

        /// <summary>For the turn of a semi: it ends this far into the next lane, and these points along its middle it comes over (see SemiRoads).</summary>
        public float skip;
        public Vector2[] swept;

        /// <summary>So many metres before the stop line of the lane that comes the other way have to be empty while a semi turns, or 0.</summary>
        public float clear;

        public Vector2 At(float s)
        {
            if (s <= 0f)
            {
                return points[0] + (points[1] - points[0]).normalized * s;
            }
            int n = points.Length;
            if (s >= length)
            {
                return points[n - 1] + (points[n - 1] - points[n - 2]).normalized * (s - length);
            }
            int i = 1;
            while (i < n - 1 && far[i] < s)
            {
                i++;
            }
            return Vector2.Lerp(points[i - 1], points[i], (s - far[i - 1]) / Mathf.Max(0.0001f, far[i] - far[i - 1]));
        }

        public static DrivePiece Of(Vector2[] points)
        {
            DrivePiece p = new DrivePiece { points = points, far = new float[points.Length] };
            for (int i = 1; i < points.Length; i++)
            {
                p.far[i] = p.far[i - 1] + Vector2.Distance(points[i - 1], points[i]);
            }
            p.length = p.far[points.Length - 1];
            return p;
        }
    }

    /// <summary>
    /// The lanes of the streets for traffic of the computer, made from <see cref="RoadGraph"/>: everybody drives on the right, dead ends are left out so
    /// that nobody has to turn round, and the bends between two lanes are made when they are first needed. Cars and bikes each have their own set.
    /// </summary>
    public sealed class TownRoads
    {
        public const float CarOffset = 1.55f;
        private const float Touch = 2.5f;

        public readonly RoadGraph graph;
        public readonly DrivePiece[] lanes;

        /// <summary>The traffic light at the end of a lane, or -1.</summary>
        public readonly int[] arm;
        public readonly bool[] used;
        public readonly List<int> all = new List<int>();

        /// <summary>More than two streets meet here.</summary>
        public readonly bool[] crossing;
        private readonly List<int>[] leaves;
        private readonly List<int>[] arrives;
        private readonly Dictionary<long, DrivePiece> bends = new Dictionary<long, DrivePiece>();
        private readonly Dictionary<long, bool> conflicts = new Dictionary<long, bool>();
        private readonly bool[] done;

        /// <param name="offset">Metres right of the middle for an edge.</param>
        /// <param name="open">Can be driven on at all.</param>
        public TownRoads(RoadGraph graph, System.Func<int, float> offset, System.Func<int, bool> open)
        {
            this.graph = graph;
            int n = graph.edges.Length;
            lanes = new DrivePiece[n * 2];
            arm = new int[n * 2];
            used = new bool[n];
            crossing = new bool[graph.nodes.Length];
            leaves = new List<int>[graph.nodes.Length];
            arrives = new List<int>[graph.nodes.Length];
            done = new bool[n * 2];
            int[] degree = new int[graph.nodes.Length];
            for (int i = 0; i < n; i++)
            {
                used[i] = open(i) && graph.edges[i].length > 3f;
                degree[graph.edges[i].a] += used[i] ? 1 : 0;
                degree[graph.edges[i].b] += used[i] ? 1 : 0;
            }
            // Dead ends, and what becomes one without them.
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int i = 0; i < n; i++)
                {
                    if (used[i] && (degree[graph.edges[i].a] < 2 || degree[graph.edges[i].b] < 2))
                    {
                        used[i] = false;
                        degree[graph.edges[i].a]--;
                        degree[graph.edges[i].b]--;
                        changed = true;
                    }
                }
            }
            for (int i = 0; i < leaves.Length; i++)
            {
                leaves[i] = new List<int>(4);
                arrives[i] = new List<int>(4);
                crossing[i] = degree[i] > 2;
            }
            for (int i = 0; i < n; i++)
            {
                if (used[i])
                {
                    Lane(i, 0, offset(i));
                    if (!graph.edges[i].oneWay)
                    {
                        Lane(i, 1, offset(i));
                    }
                }
            }
        }

        private void Lane(int edge, int back, float offset)
        {
            RoadEdge e = graph.edges[edge];
            int from = back == 0 ? e.a : e.b;
            int to = back == 0 ? e.b : e.a;
            Vector2 a = graph.nodes[from].At;
            Vector2 b = graph.nodes[to].At;
            Vector2 along = (b - a) / e.length;
            Vector2 right = new Vector2(along.y, -along.x) * offset;
            int id = edge * 2 + back;
            arm[id] = Light(b, -along);
            float start = Mathf.Min(Setback(from, edge, Light(a, along), along), e.length * 0.42f);
            float end = Mathf.Min(Setback(to, edge, arm[id], -along), e.length * 0.42f);
            DrivePiece lane = DrivePiece.Of(new[] { a + along * start + right, b - along * end + right });
            lane.lane = id;
            lane.node = to;
            lanes[id] = lane;
            leaves[from].Add(id);
            arrives[to].Add(id);
            all.Add(id);
        }

        private static int Light(Vector2 node, Vector2 outward)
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

        /// <summary>How far before the middle of a crossing a lane ends: at the stop line, or where the bend has to begin.</summary>
        private float Setback(int node, int edge, int light, Vector2 outward)
        {
            if (light >= 0)
            {
                return TrafficLights.Arms[light].stop + 0.4f;
            }
            if (crossing[node])
            {
                return 7.5f;
            }
            // Two streets: straight on needs nothing, a corner needs room.
            for (int i = 0; i < graph.edges.Length; i++)
            {
                RoadEdge e = graph.edges[i];
                if (i == edge || !used[i] || e.a != node && e.b != node)
                {
                    continue;
                }
                Vector2 other = (graph.nodes[e.a == node ? e.b : e.a].At - graph.nodes[node].At).normalized;
                return 0.6f + 6.5f * Mathf.Clamp01(Vector2.Angle(-outward, other) / 70f);
            }
            return 1f;
        }

        public int NodeAfter(int lane)
        {
            return lanes[lane].node;
        }

        /// <summary>The lanes one can go on to: everything but turning round.</summary>
        public int Next(int lane, int choice)
        {
            List<int> from = leaves[NodeAfter(lane)];
            int n = 0;
            for (int i = 0; i < from.Count; i++)
            {
                if (from[i] >> 1 != lane >> 1 && n++ == choice)
                {
                    return from[i];
                }
            }
            return -1;
        }

        public int Choices(int lane)
        {
            List<int> from = leaves[NodeAfter(lane)];
            int n = 0;
            for (int i = 0; i < from.Count; i++)
            {
                n += from[i] >> 1 != lane >> 1 ? 1 : 0;
            }
            return n;
        }

        public DrivePiece Bend(int from, int to)
        {
            long key = (long)from << 32 | (uint)to;
            if (!bends.TryGetValue(key, out DrivePiece bend))
            {
                Vector2 a = lanes[from].points[1];
                Vector2 b = lanes[to].points[0];
                Vector2 wayA = (a - lanes[from].points[0]).normalized;
                Vector2 wayB = (lanes[to].points[1] - b).normalized;
                float handle = Vector2.Distance(a, b) * 0.39f;
                Vector2[] points = new Vector2[13];
                for (int i = 0; i < points.Length; i++)
                {
                    float t = i / 12f;
                    float u = 1f - t;
                    points[i] = u * u * u * a + 3f * u * u * t * (a + wayA * handle) + 3f * u * t * t * (b - wayB * handle) + t * t * t * b;
                }
                bend = DrivePiece.Of(points);
                bend.node = NodeAfter(from);
                bend.from = from;
                bend.to = to;
                bend.turn = -Vector2.SignedAngle(wayA, wayB);
                bends[key] = bend;
            }
            return bend;
        }

        /// <summary>Two that drive these bends at once could touch.</summary>
        public bool Conflict(DrivePiece a, DrivePiece b)
        {
            if (a.from == b.from)
            {
                return false;
            }
            long key = ((long)a.from * 4096 + a.to) << 32 | (uint)(b.from * 4096 + b.to);
            if (!conflicts.TryGetValue(key, out bool touch))
            {
                touch = Touches(a, b, Touch);
                conflicts[key] = touch;
            }
            return touch;
        }

        public static bool Touches(DrivePiece a, DrivePiece b, float metres)
        {
            for (int i = 0; i < a.points.Length; i++)
            {
                for (int k = 0; k < b.points.Length; k++)
                {
                    if ((a.points[i] - b.points[k]).sqrMagnitude < metres * metres)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>The lane nearest to a place, the closest point on it, and how far away that is.</summary>
        public int Nearest(Vector2 at, out float s, out float distance)
        {
            int best = -1;
            s = 0f;
            distance = float.MaxValue;
            for (int i = 0; i < all.Count; i++)
            {
                DrivePiece lane = lanes[all[i]];
                float t = RoadGraph.Along(lane.points[0], lane.points[1], at);
                float d = (Vector2.Lerp(lane.points[0], lane.points[1], t) - at).sqrMagnitude;
                if (d < distance)
                {
                    distance = d;
                    best = all[i];
                    s = t * lane.length;
                }
            }
            distance = Mathf.Sqrt(distance);
            return best;
        }

        /// <summary>
        /// Metres to drive from the end of every lane to the start of <paramref name="lane"/>, into <paramref name="into"/>. For a vehicle that has to be
        /// somewhere. By lane and not by crossing: nobody turns round at a crossing, so it matters where one comes from.
        /// </summary>
        public void Plan(int lane, float[] into)
        {
            for (int i = 0; i < into.Length; i++)
            {
                into[i] = float.PositiveInfinity;
                done[i] = false;
            }
            Before(lane, 0f, into);
            while (true)
            {
                int next = -1;
                for (int i = 0; i < into.Length; i++)
                {
                    if (!done[i] && !float.IsPositiveInfinity(into[i]) && (next < 0 || into[i] < into[next]))
                    {
                        next = i;
                    }
                }
                if (next < 0)
                {
                    return;
                }
                done[next] = true;
                Before(next, into[next] + lanes[next].length, into);
            }
        }

        /// <summary>The lanes from which one can drive on to this one.</summary>
        private void Before(int lane, float metres, float[] into)
        {
            RoadEdge e = graph.edges[lane >> 1];
            List<int> ways = arrives[(lane & 1) == 0 ? e.a : e.b];
            for (int i = 0; i < ways.Count; i++)
            {
                if (ways[i] >> 1 != lane >> 1)
                {
                    into[ways[i]] = Mathf.Min(into[ways[i]], metres);
                }
            }
        }

        public float[] NewPlan()
        {
            return new float[lanes.Length];
        }
    }
}
