using System;
using System.Collections.Generic;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>One thing that is wrong with a patient, and how far its treatment is.</summary>
    public sealed class Problem
    {
        public Condition condition;

        /// <summary>For a player: what it is on their body. Both empty for somebody of the town.</summary>
        public Injury injury;
        public Sickness sickness;
        public readonly HashSet<string> done = new HashSet<string>();
        public float quality;
        public bool solved;

        public float Left => solved ? 0f : 1f - done.Count / (float)condition.plan.Length;
    }

    /// <summary>Something sudden: a few things help, and there is not much time.</summary>
    public sealed class Emergency
    {
        public string see;
        public string[] right;
        public double until;

        public static readonly Emergency[] Kinds =
        {
            new Emergency { see = "The pressure drops like a stone!", right = new[] { "do:drip", "do:blood", "med:adrenaline" } },
            new Emergency { see = "They choke! Something blocks the airway!", right = new[] { "do:suction" } },
            new Emergency { see = "The heart runs wild: fast, broad beats!", right = new[] { "do:shock", "med:betablocker" } },
            new Emergency { see = "They shake all over: a seizure!", right = new[] { "med:diazepam" } }
        };

        public static readonly Emergency Allergy = new Emergency { see = "Red bumps, a thick throat: they are allergic to that medicine!", right = new[] { "med:adrenaline", "med:antihistamine" } };
        public static readonly Emergency TooMuch = new Emergency { see = "They stop breathing: that was far too much!", right = new[] { "med:antidote" } };

        public Emergency Copy(double until)
        {
            return new Emergency { see = see, right = right, until = until };
        }
    }

    public struct Vitals
    {
        public int pulse;
        public int high;
        public int low;
        public int oxygen;
        public int breath;
        public float heat;

        /// <summary>See MonitorView: 0 normal, 1 irregular, 2 chaos, 3 a flat line.</summary>
        public int rhythm;
    }

    /// <summary>The chart of one patient: a player or somebody of the town. Only facts and arithmetic, nothing of Unity's networking.</summary>
    public sealed class CareCase
    {
        private const int LongestLog = 60;

        /// <summary>"p12" for a player, "t3" for somebody of the town.</summary>
        public string who;
        public string name;
        public int age;
        public float kilos;
        public string allergy;

        /// <summary>O, A, B or AB.</summary>
        public string group;
        public readonly List<Problem> problems = new List<Problem>();
        public readonly HashSet<Question> asked = new HashSet<Question>();
        public bool allergyAsked;
        public readonly HashSet<Exam> examined = new HashSet<Exam>();

        /// <summary>When the answer of a test is there, on the clock of LifeWorld.</summary>
        public readonly Dictionary<MedTest, double> tests = new Dictionary<MedTest, double>();
        public readonly List<string> diagnoses = new List<string>();
        public readonly List<string> log = new List<string>();
        public readonly List<string> mistakes = new List<string>();

        /// <summary>100 is fine, 0 and the heart stops.</summary>
        public float strength = 100f;
        public bool monitor;
        public bool oxygen;
        public bool drip;
        public Emergency emergency;

        /// <summary>The heart stands still until then; 0 = it beats.</summary>
        public double arrestUntil;

        /// <summary>A shock helps (chaos), or only adrenaline (a flat line).</summary>
        public bool shockable;
        public float revived;

        /// <summary>Times the normal healing time of a player.</summary>
        public float heal = 1f;
        public OperationRun run;
        public long doctor;
        public int cents;
        public bool closed;

        /// <summary>A doctor opened the chart at least once.</summary>
        public bool seen;

        /// <summary>A bed is being pushed to another room.</summary>
        public int movingTo = -1;
        public double movingUntil;
        public double specialSince;

        public bool IsPlayer => who[0] == 'p';
        public long Id => long.Parse(who.Substring(1));
        public bool Arrest => arrestUntil > 0d;

        public bool Solved
        {
            get
            {
                for (int i = 0; i < problems.Count; i++)
                {
                    if (!problems[i].solved)
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        public int Danger
        {
            get
            {
                int danger = 0;
                for (int i = 0; i < problems.Count; i++)
                {
                    danger = problems[i].solved ? danger : Math.Max(danger, problems[i].condition.danger);
                }
                return danger;
            }
        }

        public static CareCase Make(string who, string name, long seed)
        {
            // The same person always has the same weight, blood and allergy.
            System.Random r = new System.Random((int)(seed * 7919 + 17));
            string[] groups = { "O", "A", "O", "A", "B", "AB" };
            double allergic = r.NextDouble();
            return new CareCase
            {
                who = who, name = name, age = 19 + r.Next(60), kilos = 52 + r.Next(50), group = groups[r.Next(groups.Length)],
                allergy = allergic < 0.14d ? MedicineBook.Penicillin : allergic < 0.24d ? MedicineBook.AspirinKind : null
            };
        }

        public void Note(DateTime now, string text)
        {
            if (log.Count < LongestLog)
            {
                log.Add(DutchTime.FromUtc(now).ToString("HH:mm") + " " + text);
            }
        }

        public bool Diagnosed(Condition c) => diagnoses.Contains(c.id);

        /// <summary>What the monitor shows: normal, moved by what is wrong and by how weak they are. Treatment brings it back.</summary>
        public Vitals Measure(double clock)
        {
            float weak = 1f - Mathf.Clamp01(strength / 100f);
            float pulse = 74f + weak * 34f;
            float pressure = 122f - weak * 40f;
            float air = 98f - weak * 9f + (oxygen ? 5f : 0f);
            float heat = 36.8f;
            bool irregular = false;
            for (int i = 0; i < problems.Count; i++)
            {
                Condition c = problems[i].condition;
                float left = problems[i].Left;
                pulse += c.pulse * left;
                pressure += (c.pressure < 0 && drip ? 0.6f : 1f) * c.pressure * left;
                air += c.oxygen * left;
                heat += c.fever * left;
                irregular |= c.irregular && left > 0f;
            }
            float wave = Mathf.Sin((float)(clock * 0.37d % 6.2831d));
            Vitals v = new Vitals
            {
                pulse = Mathf.RoundToInt(Mathf.Clamp(pulse + wave * 2f, 38f, 185f)), high = Mathf.RoundToInt(Mathf.Clamp(pressure - wave * 2f, 55f, 210f)), oxygen = Mathf.RoundToInt(Mathf.Clamp(air, 62f, 100f)),
                heat = Mathf.Round(heat * 10f) / 10f, rhythm = irregular ? 1 : 0
            };
            v.low = Mathf.RoundToInt(v.high * 0.64f);
            v.breath = Mathf.RoundToInt(Mathf.Clamp(14f + (98f - v.oxygen) * 0.9f + (v.pulse - 74f) * 0.05f, 4f, 40f));
            if (emergency != null && emergency.right[0] == "do:shock")
            {
                v.pulse = 190;
                v.rhythm = 1;
            }
            if (Arrest)
            {
                return new Vitals { heat = v.heat, oxygen = 60, rhythm = shockable ? 2 : 3 };
            }
            return v;
        }
    }
}
