using System;
using System.Collections.Generic;
using CityGame.Rides;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>A stop of the line: where the bus stands, and the shelter beside it.</summary>
    public struct BusStop
    {
        public string name;

        /// <summary>From the data: about where, how far right of the middle of the bus the shelter stands, and the height of the ground there.</summary>
        public Vector2 near;
        public float side;
        public float ground;

        /// <summary>Metres along the line where the middle of the bus stands.</summary>
        public float at;

        /// <summary>The middle of the shelter on the ground. Its yaw is that of the bus; the open side looks to the road on its left.</summary>
        public Vector3 shelter;
        public float yaw;

        /// <summary>Seconds after the start of the lap that the bus leaves here.</summary>
        public float due;

        /// <summary>A point beside the shelter; x to the right, away from the road, z along it.</summary>
        public Vector3 Beside(float x, float y, float z)
        {
            return shelter + Quaternion.Euler(0f, yaw, 0f) * new Vector3(x, y, z);
        }

        /// <summary>Where somebody waits.</summary>
        public Vector3 Waiting => Beside(-0.6f, 0.05f, 0f);
    }

    /// <summary>
    /// The bus line as numbers: a closed line over the right lanes of the streets, with round corners, stops, speeds and a timetable. Worked out once from
    /// the streets, on every computer the same; it needs no scene and no network.
    /// </summary>
    public sealed class BusLine
    {
        public const string Name = "1";

        /// <summary>The stop at the other end of the city (Town hall).</summary>
        public const int FarEnd = 10;

        /// <summary>From the middle of the street to the middle of the bus.</summary>
        private const float Lane = 1.5f;
        private const float Step = 1f;
        private const float TopSpeed = 12.5f;
        private const float SideGrip = 1.7f;
        public const float Braking = 1.4f;
        public const float Pushing = 1.1f;
        public const float StopSeconds = 9f;
        private const float LightSeconds = 7f;
        private const float Slack = 1.06f;

        private static BusLine city;

        private readonly Vector2[] points;
        private readonly float[] limits;
        private readonly float[] clock;

        public readonly BusStop[] stops;
        public readonly float length;

        /// <summary>Seconds of one lap in the timetable, whole minutes.</summary>
        public readonly float lap;

        /// <summary>Where the line crosses a stop line, and which light belongs to it.</summary>
        public readonly List<KeyValuePair<float, int>> lights = new List<KeyValuePair<float, int>>();

        public static BusLine City => city ?? (city = new BusLine(RoadGraph.City, BusLineData.Route, BusLineData.Stops));

        /// <param name="route">Names of road points in driving order, or "x z" for a point that is not a street.</param>
        /// <param name="wanted">The stops, the start of the line first.</param>
        public BusLine(RoadGraph graph, string[] route, BusStop[] wanted)
        {
            points = Sample(Corners(graph, route), out length);
            limits = Speeds();
            FindLights();
            stops = (BusStop[])wanted.Clone();
            clock = new float[points.Length];
            lap = Timetable();
        }

        // ---------------------------------------------------------------- the line

        private struct Corner
        {
            public Vector2 at;
            public float radius;
        }

        private static Vector2 RightOf(Vector2 d)
        {
            return new Vector2(d.y, -d.x);
        }

        private static List<Corner> Corners(RoadGraph graph, string[] route)
        {
            int n = route.Length;
            Vector2[] at = new Vector2[n];
            bool[] exact = new bool[n];
            for (int i = 0; i < n; i++)
            {
                string[] parts = route[i].Split(' ');
                exact[i] = parts.Length == 2;
                if (exact[i])
                {
                    at[i] = new Vector2(float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
                    continue;
                }
                int node = Array.FindIndex(graph.nodes, r => r.id == route[i]);
                if (node < 0)
                {
                    throw new FormatException("The bus line uses the road point " + route[i] + " that does not exist.");
                }
                at[i] = graph.nodes[node].At;
            }
            List<Corner> corners = new List<Corner>(n);
            for (int i = 0; i < n; i++)
            {
                int p = (i + n - 1) % n;
                int q = (i + 1) % n;
                if (exact[i])
                {
                    corners.Add(new Corner { at = at[i], radius = 9f });
                    continue;
                }
                Vector2 r1 = exact[p] ? Vector2.zero : RightOf((at[i] - at[p]).normalized);
                Vector2 r2 = exact[q] ? Vector2.zero : RightOf((at[q] - at[i]).normalized);
                r1 = r1 == Vector2.zero ? r2 : r1;
                r2 = r2 == Vector2.zero ? r1 : r2;
                // Where the two right lanes meet.
                bool right = r1.x * r2.y - r1.y * r2.x < -0.1f;
                corners.Add(new Corner { at = at[i] + (r1 + r2) / (1f + Mathf.Max(0f, Vector2.Dot(r1, r2))) * Lane, radius = right ? 6.5f : 12f });
            }
            return corners;
        }

        /// <summary>Round corners, and then a point on every metre.</summary>
        private static Vector2[] Sample(List<Corner> corners, out float length)
        {
            int n = corners.Count;
            List<Vector2> line = new List<Vector2>(4096);
            for (int i = 0; i < n; i++)
            {
                Vector2 c = corners[i].at;
                Vector2 to = c - corners[(i + n - 1) % n].at;
                Vector2 on = corners[(i + 1) % n].at - c;
                float turn = Vector2.SignedAngle(to, on) * Mathf.Deg2Rad;
                if (Mathf.Abs(turn) < 0.02f)
                {
                    line.Add(c);
                    continue;
                }
                float tan = Mathf.Tan(Mathf.Abs(turn) * 0.5f);
                float cut = Mathf.Min(corners[i].radius * tan, 0.48f * Mathf.Min(to.magnitude, on.magnitude));
                if (Mathf.Abs(turn) < 0.6f)
                {
                    // A gentle bend gets a wide curve.
                    cut = Mathf.Max(cut, Mathf.Min(6f, 0.48f * Mathf.Min(to.magnitude, on.magnitude)));
                }
                Vector2 a = c - to.normalized * cut;
                Vector2 b = c + on.normalized * cut;
                int parts = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(turn) * 10f));
                Vector2 side = turn > 0f ? -RightOf(to.normalized) : RightOf(to.normalized);
                float radius = cut / tan;
                Vector2 middle = a + side * radius;
                for (int k = 0; k <= parts; k++)
                {
                    float angle = turn * k / parts;
                    Vector2 spoke = -side * radius;
                    line.Add(middle + new Vector2(spoke.x * Mathf.Cos(angle) - spoke.y * Mathf.Sin(angle), spoke.x * Mathf.Sin(angle) + spoke.y * Mathf.Cos(angle)));
                }
                line[line.Count - 1] = b;
            }
            length = 0f;
            for (int i = 0; i < line.Count; i++)
            {
                length += Vector2.Distance(line[i], line[(i + 1) % line.Count]);
            }
            int count = Mathf.FloorToInt(length / Step);
            float step = length / count;
            Vector2[] made = new Vector2[count];
            int at = 0;
            float gone = 0f;
            for (int i = 0; i < count; i++)
            {
                float want = i * step;
                float piece = Vector2.Distance(line[at], line[(at + 1) % line.Count]);
                while (gone + piece < want && at < line.Count - 1)
                {
                    gone += piece;
                    at++;
                    piece = Vector2.Distance(line[at], line[(at + 1) % line.Count]);
                }
                made[i] = Vector2.Lerp(line[at], line[(at + 1) % line.Count], piece > 0f ? (want - gone) / piece : 0f);
            }
            return made;
        }

        public float Wrap(float s)
        {
            s %= length;
            return s < 0f ? s + length : s;
        }

        /// <summary>Metres from one place on the line forward to another.</summary>
        public float Ahead(float from, float to)
        {
            return Wrap(to - from);
        }

        public Vector2 At(float s)
        {
            float f = Wrap(s) / length * points.Length;
            int i = Mathf.Min((int)f, points.Length - 1);
            return Vector2.Lerp(points[i], points[(i + 1) % points.Length], f - i);
        }

        /// <summary>Where a bus stands with both axles on the line. The height is not filled in.</summary>
        /// <param name="aside">Metres to the left of the line.</param>
        public RideState PoseAt(float s, float aside, RideSpec spec)
        {
            Vector2 front = At(s + spec.front);
            Vector2 back = At(s + spec.rear);
            Vector2 along = (front - back).normalized;
            Vector2 middle = back - along * spec.rear - RightOf(along) * aside;
            RideState pose = default;
            pose.x = middle.x;
            pose.z = middle.y;
            pose.yaw = Mathf.Repeat(Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg, 360f);
            return pose;
        }

        /// <summary>The place on the line closest to a point.</summary>
        /// <param name="around">Only this many metres before and after <paramref name="hint"/>, or everywhere when it is 0.</param>
        public float Near(Vector2 p, float hint, float around, out float off)
        {
            int n = points.Length;
            int first = around > 0f ? Mathf.FloorToInt((Wrap(hint) - around) / length * n) : 0;
            int count = around > 0f ? Mathf.Min(n, Mathf.CeilToInt(2f * around / length * n)) : n;
            float best = float.MaxValue;
            int at = 0;
            for (int i = first; i < first + count; i++)
            {
                float d = (points[(i % n + n) % n] - p).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    at = i;
                }
            }
            off = Mathf.Sqrt(best);
            return Wrap(at * length / n);
        }

        // ---------------------------------------------------------------- speeds and times

        private float[] Speeds()
        {
            int n = points.Length;
            float[] v = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = points[(i + 3) % n] - points[i];
                Vector2 b = points[(i + 6) % n] - points[(i + 3) % n];
                float bend = Vector2.Angle(a, b) * Mathf.Deg2Rad / (3f * length / n);
                v[i] = Mathf.Min(TopSpeed, Mathf.Sqrt(SideGrip / Mathf.Max(0.0001f, bend)));
            }
            float ds = length / n;
            for (int i = 2 * n - 1; i >= 0; i--)
            {
                // Slow down in time for what comes.
                float next = v[(i + 1) % n];
                v[i % n] = Mathf.Min(v[i % n], Mathf.Sqrt(next * next + 2f * Braking * 0.7f * ds));
            }
            return v;
        }

        public float LimitAt(float s)
        {
            return limits[Mathf.Min((int)(Wrap(s) / length * limits.Length), limits.Length - 1)];
        }

        private void FindLights()
        {
            for (int i = 0; i < points.Length; i++)
            {
                int light = TrafficLights.Crossed(points[i], points[(i + 1) % points.Length]);
                if (light >= 0)
                {
                    lights.Add(new KeyValuePair<float, int>(i * length / points.Length, light));
                }
            }
        }

        /// <summary>Drives one quiet lap in thought and writes down when it is where.</summary>
        private float Timetable()
        {
            for (int i = 0; i < stops.Length; i++)
            {
                stops[i].at = Near(stops[i].near, 0f, 0f, out _);
                RideState bus = PoseAt(stops[i].at, 0f, BusBody.Spec);
                stops[i].yaw = bus.yaw;
                stops[i].shelter = bus.Position + bus.Rotation * new Vector3(stops[i].side, 0f, 1.2f) + Vector3.up * stops[i].ground;
            }
            float first = stops[0].at;
            Array.Sort(stops, (a, b) => Ahead(first, a.at).CompareTo(Ahead(first, b.at)));
            float ds = length / points.Length;
            float t = 0f;
            float speed = 0f;
            int next = 1;
            int light = 0;
            while (light < lights.Count && lights[light].Key < stops[0].at)
            {
                light++;
            }
            for (int k = 0; k < points.Length; k++)
            {
                float s = stops[0].at + k * ds;
                int index = Mathf.Min((int)(Wrap(s) / ds), points.Length - 1);
                clock[index] = t * Slack;
                float left = next < stops.Length ? Ahead(s, stops[next].at) : Ahead(s, stops[0].at);
                if (left > length * 0.5f)
                {
                    left = 0f;
                }
                if (next < stops.Length && left < ds)
                {
                    t += StopSeconds;
                    speed = 0f;
                    stops[next].due = t * Slack;
                    next++;
                    left = 1000f;
                }
                if (lights.Count > 0 && Ahead(s, lights[light % lights.Count].Key) < ds)
                {
                    t += LightSeconds;
                    light++;
                }
                float top = Mathf.Min(LimitAt(s), Mathf.Sqrt(2f * Braking * 0.7f * Mathf.Max(0.2f, left)));
                speed = Mathf.Min(top, Mathf.Sqrt(speed * speed + 2f * Pushing * ds));
                t += ds / Mathf.Max(0.8f, speed);
            }
            stops[0].due = 0f;
            return Mathf.Ceil((t * Slack + StopSeconds + 6f) / 60f) * 60f;
        }

        /// <summary>Seconds after the start of the lap that a bus in time is here.</summary>
        public float TimeAt(float s)
        {
            return clock[Mathf.Min((int)(Wrap(s) / length * points.Length), points.Length - 1)];
        }

        /// <summary>Where a bus goes, for its signs: the line is a circle, so it is the far end of the half that it is on.</summary>
        public int Destination(int next)
        {
            return next >= 1 && next <= FarEnd ? FarEnd : 0;
        }

        /// <summary>The first stop from here on.</summary>
        public int NextStop(float s)
        {
            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < stops.Length; i++)
            {
                float far = Ahead(s, stops[i].at);
                if (far < least)
                {
                    least = far;
                    best = i;
                }
            }
            return best;
        }

        private static float Flat(Vector3 a, Vector2 b)
        {
            return new Vector2(a.x - b.x, a.z - b.y).magnitude;
        }

        public int NearestStop(Vector2 p)
        {
            int best = 0;
            for (int i = 1; i < stops.Length; i++)
            {
                best = Flat(stops[i].shelter, p) < Flat(stops[best].shelter, p) ? i : best;
            }
            return best;
        }
    }
}
