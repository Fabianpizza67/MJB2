using System.Collections.Generic;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>A way by bus: walk to a stop, ride to another one, walk on. And the line as a street network of one ring, for the route on the map.</summary>
    public sealed class BusTrip
    {
        private const float WalkSpeed = 4f;

        /// <summary>Streets are not straight lines.</summary>
        private const float Around = 1.3f;

        /// <summary>A minute on foot counts as this many in the bus: people take the bus to walk less, not only to be faster.</summary>
        private const float Effort = 2f;
        private const float RingStep = 18f;

        public int board;
        public int leave;

        /// <summary>Seconds in all, with half the time between two buses for waiting.</summary>
        public float seconds;
        public float ride;

        private static RoadGraph ring;
        private static Vector2[] corners;

        private static Vector2 Flat(Vector3 p)
        {
            return new Vector2(p.x, p.z);
        }

        /// <summary>The fastest two stops, or null when going on foot is simply better.</summary>
        public static BusTrip Plan(Vector2 from, Vector2 to, float every)
        {
            BusLine line = BusLine.City;
            BusTrip best = null;
            float least = Vector2.Distance(from, to) * Around / WalkSpeed * Effort;
            for (int a = 0; a < line.stops.Length; a++)
            {
                float first = Vector2.Distance(from, Flat(line.stops[a].shelter)) * Around / WalkSpeed;
                for (int b = 0; b < line.stops.Length; b++)
                {
                    if (a == b)
                    {
                        continue;
                    }
                    float ride = line.stops[b].due - line.stops[a].due;
                    ride += ride > 0f ? 0f : line.lap;
                    float walk = first + Vector2.Distance(Flat(line.stops[b].shelter), to) * Around / WalkSpeed;
                    float all = every * 0.5f + ride + walk;
                    float cost = all + walk * (Effort - 1f);
                    if (cost < least)
                    {
                        least = cost;
                        best = best ?? new BusTrip();
                        best.board = a;
                        best.leave = b;
                        best.seconds = all;
                        best.ride = ride;
                    }
                }
            }
            return best;
        }

        /// <summary>Seconds between two buses now.</summary>
        public static float Every => BusLine.City.lap / Mathf.Max(1, BusNet.All.Count > 0 ? BusNet.All.Count : 4);

        /// <summary>The line in the direction the bus drives.</summary>
        public static RoadGraph Ring
        {
            get
            {
                if (ring == null)
                {
                    BusLine line = BusLine.City;
                    int n = Mathf.CeilToInt(line.length / RingStep);
                    RoadNode[] nodes = new RoadNode[n];
                    RoadEdge[] edges = new RoadEdge[n];
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 p = line.At(i * line.length / n);
                        nodes[i] = new RoadNode { id = i.ToString(), x = p.x, z = p.y };
                        edges[i] = new RoadEdge { from = i.ToString(), to = ((i + 1) % n).ToString(), street = "Bus " + BusLine.Name, oneWay = true };
                    }
                    ring = new RoadGraph(nodes, edges, new RoadPlace[0]);
                }
                return ring;
            }
        }

        /// <summary>The line with only the points where it bends, for drawing.</summary>
        public static Vector2[] Corners
        {
            get
            {
                if (corners == null)
                {
                    BusLine line = BusLine.City;
                    List<Vector2> found = new List<Vector2> { line.At(0f) };
                    for (float s = 4f; s < line.length - 4f; s += 4f)
                    {
                        Vector2 p = line.At(s);
                        if (Vector2.Angle(p - found[found.Count - 1], line.At(s + 4f) - p) > 5f)
                        {
                            found.Add(p);
                        }
                    }
                    corners = found.ToArray();
                }
                return corners;
            }
        }

        private static readonly List<float> Coming = new List<float>(6);

        /// <summary>Seconds until the next bus at a stop as this computer knows it, or -1.</summary>
        public static float NextBus(int stop)
        {
            Collect(stop);
            return Coming.Count > 0 ? Coming[0] : -1f;
        }

        private static void Collect(int stop)
        {
            Coming.Clear();
            for (int i = 0; i < BusNet.All.Count; i++)
            {
                BusNet bus = BusNet.All[i];
                if (bus != null && bus.IsSpawned && !bus.Off)
                {
                    Coming.Add(BusTimes.Seconds(BusLine.City, stop, bus.Next, bus.Stopped, bus.LapStart, bus.Late, bus.Now2));
                }
            }
            Coming.Sort();
        }

        /// <summary>"Next bus: 2 min, 6 min, 11 min".</summary>
        public static string NextText(int stop)
        {
            Collect(stop);
            string text = Coming.Count == 0 ? "No buses now" : "Next bus: ";
            for (int i = 0; i < Coming.Count && i < 3; i++)
            {
                text += (i > 0 ? ", " : string.Empty) + BusTimes.Text(Coming[i]);
            }
            return text;
        }
    }
}
