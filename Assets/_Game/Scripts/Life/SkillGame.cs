using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// Server: a few timing bars in a row, for work that needs a steady hand. Every bar has its green part at another place, and they get faster, so counting
    /// does not help. The server judges by its own clock; the client only draws.
    /// </summary>
    public sealed class SkillGame
    {
        private static int nextBar = 100000;

        private readonly System.Random random;
        private readonly float seconds;
        private readonly float best;
        private readonly float good;
        private readonly float faster;
        private double started;
        private float sum;

        /// <summary>How steady the hands are: 1 normal, less makes the green parts smaller.</summary>
        private readonly float steady;

        /// <param name="seconds">Of the first bar.</param>
        /// <param name="best">Seconds beside the middle that still count as perfect.</param>
        /// <param name="good">Seconds beside the middle that still count.</param>
        public SkillGame(System.Random random, int rounds, float seconds, float best, float good, float steady)
        {
            this.random = random;
            Rounds = Math.Max(1, rounds);
            this.seconds = seconds;
            this.best = best;
            this.good = good;
            this.steady = steady;
            faster = Rounds > 1 ? 0.35f / (Rounds - 1) : 0f;
        }

        public int Rounds { get; }
        public int Round { get; private set; }
        public bool Runs { get; private set; }
        public bool Done => Round >= Rounds;
        public int Bar { get; private set; }

        /// <summary>Where the middle of the green part is, 0 to 1.</summary>
        public float Middle { get; private set; } = 0.5f;
        public float Length => seconds * (1f - faster * Round);

        /// <summary>0 to 1, over all bars.</summary>
        public float Skill => Mathf.Clamp01(sum / Rounds);

        public void Start(double now)
        {
            if (Runs || Done)
            {
                return;
            }
            Runs = true;
            started = now;
            Bar = nextBar++;
            Middle = 0.35f + 0.5f * (float)random.NextDouble();
        }

        /// <summary>The words after a press, or null when it did not count (an old bar, or far too early).</summary>
        public string Stop(int bar, double now)
        {
            if (!Runs || bar != Bar)
            {
                return null;
            }
            float at = (float)(now - started);
            float off = Mathf.Abs(at - Middle * Length);
            if (at < 0.12f)
            {
                return null;
            }
            float points = off <= best * steady ? 1f : off <= good * steady ? 0.6f : 0f;
            sum += points;
            Round++;
            Runs = false;
            return points >= 1f ? "Perfect." : points > 0f ? "Good enough." : at < Middle * seconds ? "Too early!" : "Too late!";
        }

        /// <summary>Draws the bar on a page, with its button, or the button for the next one.</summary>
        public void Show(MenuPage page, string start, string press)
        {
            if (!Runs)
            {
                page.Button(start + " (" + (Round + 1) + " of " + Rounds + ")", "bar");
                return;
            }
            page.bar = Length;
            page.barAt = Middle;
            page.barBest = best * steady;
            page.barGood = good * steady;
            page.barId = Bar;
            page.Button(press, "stop " + Bar);
        }

        /// <summary>The number after "stop ", or -1.</summary>
        public static int BarOf(string act)
        {
            return act.StartsWith("stop ", StringComparison.Ordinal) && int.TryParse(act.Substring(5), out int bar) ? bar : -1;
        }
    }
}
