using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Races
{
    /// <summary>The circuit as the timing sees it: gates across the track that have to be passed in order. Gate 0 is the start and finish line.</summary>
    public static class TrackLine
    {
        public const int Gates = 24;

        /// <summary>So far beside the asphalt still counts: two wheels on the grass are fine, cutting a corner is not.</summary>
        private const float Beside = 3f;
        private const float PitReach = 5f;

        private static Vector2[] points;
        private static Vector2[] along;
        private static float length;

        public static float Length
        {
            get
            {
                Make();
                return length;
            }
        }

        public static Vector2 Gate(int i)
        {
            Make();
            return points[i];
        }

        public static Vector2 Along(int i)
        {
            Make();
            return along[i];
        }

        private static void Make()
        {
            if (points != null)
            {
                return;
            }
            CoastData d = CoastData.Current;
            int n = d.track.Length / 2;
            Vector2 start = new Vector2(d.startX, d.startZ);
            int first = 0;
            float total = 0f;
            for (int i = 0; i < n; i++)
            {
                total += (P(d.track, i + 1) - P(d.track, i)).magnitude;
                first = (P(d.track, i) - start).sqrMagnitude < (P(d.track, first) - start).sqrMagnitude ? i : first;
            }
            Vector2[] g = new Vector2[Gates];
            along = new Vector2[Gates];
            float far = 0f;
            int next = 0;
            for (int i = 0; i < n && next < Gates; i++)
            {
                Vector2 a = P(d.track, first + i);
                Vector2 b = P(d.track, first + i + 1);
                float step = (b - a).magnitude;
                while (next < Gates && next * total / Gates < far + step)
                {
                    g[next] = Vector2.Lerp(a, b, (next * total / Gates - far) / step);
                    along[next] = (b - a) / step;
                    next++;
                }
                far += step;
            }
            length = total;
            points = g;
        }

        private static Vector2 P(float[] line, int i)
        {
            int n = line.Length / 2;
            i = (i % n + n) % n;
            return new Vector2(line[i * 2], line[i * 2 + 1]);
        }

        /// <summary>True when somebody drove forward through a gate; <paramref name="part"/> is where on this step.</summary>
        public static bool Crosses(int gate, Vector2 from, Vector2 to, out float part)
        {
            Make();
            float a = Vector2.Dot(from - points[gate], along[gate]);
            float b = Vector2.Dot(to - points[gate], along[gate]);
            part = 0f;
            if (a >= 0f || b < 0f)
            {
                return false;
            }
            part = a / (a - b);
            Vector2 at = Vector2.Lerp(from, to, part) - points[gate];
            float beside = Mathf.Abs(at.x * along[gate].y - at.y * along[gate].x);
            return beside <= CoastData.Current.trackWidth * 0.5f + Beside || InPitLane(points[gate] + at);
        }

        /// <summary>The pit lane runs beside the straight, over the start line as well.</summary>
        public static bool InPitLane(Vector2 at)
        {
            float[] pit = CoastData.Current.pit;
            for (int i = 0; i + 3 < pit.Length; i += 2)
            {
                Vector2 a = new Vector2(pit[i], pit[i + 1]);
                Vector2 b = new Vector2(pit[i + 2], pit[i + 3]);
                float t = Mathf.Clamp01(Vector2.Dot(at - a, b - a) / (b - a).sqrMagnitude);
                if ((a + (b - a) * t - at).sqrMagnitude < PitReach * PitReach)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>On the track behind the start line, where a race begins.</summary>
        public static bool OnGrid(Vector2 at)
        {
            Make();
            Vector2 d = at - points[0];
            float back = -Vector2.Dot(d, along[0]);
            float beside = Mathf.Abs(d.x * along[0].y - d.y * along[0].x);
            return back > 0.5f && back < 85f && beside < CoastData.Current.trackWidth * 0.5f;
        }

        public static bool Near(Vector3 at)
        {
            return at.x > 640f && at.x < 1180f && at.z > -700f && at.z < -360f;
        }
    }

    public enum LapEvent
    {
        None,
        /// <summary>Over the line: a lap begins, nothing was finished.</summary>
        Began,
        Lap,
        /// <summary>Over the line without having been everywhere.</summary>
        Cut
    }

    /// <summary>Follows one driver over the gates.</summary>
    public sealed class LapClock
    {
        /// <summary>Faster than this between two looks is not driving.</summary>
        private const float Jump = 12f;

        private Vector2 last;
        private bool known;
        private int next = -1;

        public double Began { get; private set; }
        public double LastLap { get; private set; }

        /// <summary>When the line or a gate was passed last.</summary>
        public double PassedAt { get; private set; }

        /// <summary>Gates since the line, to see who is in front. -1: not over the line yet.</summary>
        public int Passed => next < 0 ? -1 : next == 0 ? TrackLine.Gates - 1 : next - 1;

        public void Reset()
        {
            next = -1;
            known = false;
        }

        public LapEvent Step(Vector2 at, double before, double now)
        {
            Vector2 from = last;
            bool drove = known && (at - from).sqrMagnitude < Jump * Jump;
            last = at;
            if (!known || !drove)
            {
                known = true;
                next = -1;
                return LapEvent.None;
            }
            if (next > 0 && TrackLine.Crosses(next, from, at, out float part))
            {
                PassedAt = before + (now - before) * part;
                next = (next + 1) % TrackLine.Gates;
                return LapEvent.None;
            }
            if (!TrackLine.Crosses(0, from, at, out part))
            {
                return LapEvent.None;
            }
            double when = before + (now - before) * part;
            LapEvent what = next < 0 ? LapEvent.Began : next == 0 ? LapEvent.Lap : LapEvent.Cut;
            LastLap = when - Began;
            Began = when;
            PassedAt = when;
            next = 1;
            return what;
        }
    }
}
