using System.Collections.Generic;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>How the school car drives at one moment.</summary>
    public struct DrivingMoment
    {
        public Vector2 at;
        public float kmh;

        /// <summary>The limit here, or 0 for none.</summary>
        public int limit;
        public bool driving;
        public bool belt;
        public bool lights;
        public bool dark;

        /// <summary>Points of damage of the whole car.</summary>
        public int damage;
    }

    /// <summary>
    /// The driving test as rules only: a route with checkpoints, small mistakes that are counted and big ones that end it. The caller says every second how
    /// the car drives.
    /// </summary>
    public sealed class DrivingTest
    {
        public const float CheckRadius = 9f;
        public const float WarnAway = 16f;
        public const float FailAway = 40f;
        public const int SmallSpeeding = 5;
        public const int BigSpeeding = 20;
        public const int SmallDamage = 3;
        public const int BigDamage = 25;
        private const float GetInSeconds = 300f;
        private const float OutSeconds = 30f;
        private const float MostSeconds = 900f;
        private const float SameFaultWait = 12f;

        private readonly List<Vector2> points = new List<Vector2>();
        private readonly List<bool> checks = new List<bool>();
        private readonly int allowed;
        private readonly Dictionary<string, float> lastFault = new Dictionary<string, float>();

        /// <summary>The point of the route that comes next, also a bend.</summary>
        private int next;
        private float time;
        private float waiting;
        private float speeding;
        private float noBelt;
        private float noLights;
        private int damageBefore = -1;
        private int damageStart;

        public readonly List<string> faults = new List<string>();
        public bool Started { get; private set; }
        public bool Over { get; private set; }
        public bool Passed { get; private set; }

        /// <summary>Why it is over.</summary>
        public string Reason { get; private set; } = string.Empty;

        /// <summary>What the examiner says now; taken away when it was read.</summary>
        public string Say { get; set; }

        public DrivingTest(float[] route, int allowedFaults)
        {
            allowed = allowedFaults;
            for (int i = 0; i + 3 <= route.Length; i += 3)
            {
                points.Add(new Vector2(route[i], route[i + 1]));
                checks.Add(route[i + 2] > 0.5f);
            }
            SkipBends(ref next);
        }

        private void SkipBends(ref int i)
        {
            while (i < points.Count && !checks[i])
            {
                i++;
            }
        }

        /// <summary>The checkpoint to drive to.</summary>
        public Vector2 Goal => points[Mathf.Min(next, points.Count - 1)];

        public int Checks
        {
            get
            {
                int n = 0;
                for (int i = 0; i < checks.Count; i++)
                {
                    n += checks[i] ? 1 : 0;
                }
                return n;
            }
        }

        public int ChecksDone
        {
            get
            {
                int n = 0;
                for (int i = 0; i < next && i < checks.Count; i++)
                {
                    n += checks[i] ? 1 : 0;
                }
                return n;
            }
        }

        public void Fail(string why)
        {
            if (!Over)
            {
                Over = true;
                Reason = why;
            }
        }

        public void RedLight()
        {
            if (Started)
            {
                Fail("You drove through a red light.");
            }
        }

        public void HitPerson()
        {
            Fail("You hit somebody.");
        }

        private void Fault(string what)
        {
            if (lastFault.TryGetValue(what, out float at) && time - at < SameFaultWait)
            {
                return;
            }
            lastFault[what] = time;
            faults.Add(what);
            Say = what + ". That is mistake " + faults.Count + " of at most " + allowed + ".";
            if (faults.Count > allowed)
            {
                Fail("Too many mistakes: " + faults.Count + ".");
            }
        }

        /// <summary>How far a place is from the route: from the checkpoint before to the one that comes next.</summary>
        public float Away(Vector2 at)
        {
            int first = next - 1;
            while (first > 0 && !checks[first])
            {
                first--;
            }
            // Around the start, and just after a checkpoint, the piece before counts too.
            first = Mathf.Max(0, first - 1);
            float best = float.MaxValue;
            for (int i = first; i < next && i + 1 < points.Count; i++)
            {
                Vector2 a = points[i];
                Vector2 ab = points[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(at - a, ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
                best = Mathf.Min(best, (a + ab * t - at).magnitude);
            }
            return best;
        }

        public void Step(DrivingMoment m, float dt)
        {
            if (Over)
            {
                return;
            }
            time += dt;
            if (!Started && !m.driving)
            {
                if (time > GetInSeconds)
                {
                    Fail("You did not come to the car.");
                }
                return;
            }
            if (!Started)
            {
                Started = true;
                time = 0f;
                damageStart = m.damage;
                damageBefore = m.damage;
                Say = "Good day. Follow the marker, keep to the right and mind the speed limit. Belt on first.";
            }
            if (!m.driving)
            {
                waiting += dt;
                if (waiting > OutSeconds)
                {
                    Fail("You left the car.");
                }
                return;
            }
            waiting = 0f;
            if (time > MostSeconds)
            {
                Fail("It took too long.");
                return;
            }
            Watch(m, dt);
            if (Over)
            {
                return;
            }
            float away = Away(m.at);
            if (away > FailAway)
            {
                Fail("You left the route.");
                return;
            }
            if (away > WarnAway)
            {
                Fault("You are leaving the route");
            }
            if (!Over && (points[next] - m.at).magnitude <= CheckRadius)
            {
                next++;
                SkipBends(ref next);
                if (next >= points.Count)
                {
                    Over = true;
                    Passed = true;
                    Reason = faults.Count == 0 ? "Without a single mistake." : faults.Count == 1 ? "With one small mistake." : "With " + faults.Count + " small mistakes.";
                }
            }
        }

        private void Watch(DrivingMoment m, float dt)
        {
            if (m.limit > 0 && m.kmh > m.limit + BigSpeeding)
            {
                Fail("You drove " + Mathf.RoundToInt(m.kmh) + " km/h where " + m.limit + " is allowed.");
                return;
            }
            speeding = m.limit > 0 && m.kmh > m.limit + SmallSpeeding ? speeding + dt : 0f;
            if (speeding >= 3f)
            {
                speeding = 0f;
                Fault("Too fast, " + m.limit + " km/h is allowed here");
            }
            noBelt = !m.belt && m.kmh > 10f ? noBelt + dt : 0f;
            if (noBelt >= 4f)
            {
                noBelt = 0f;
                Fault("Your belt is not on");
            }
            noLights = m.dark && !m.lights && m.kmh > 10f ? noLights + dt : 0f;
            if (noLights >= 6f)
            {
                noLights = 0f;
                Fault("It is dark, put your lights on");
            }
            if (m.damage - damageStart >= BigDamage)
            {
                Fail("The car is badly damaged.");
            }
            else if (m.damage - damageBefore >= SmallDamage)
            {
                Fault("You hit something");
            }
            damageBefore = m.damage;
        }
    }
}
