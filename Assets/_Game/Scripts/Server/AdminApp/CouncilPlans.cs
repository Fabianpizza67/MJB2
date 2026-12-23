using System;
using System.Collections.Generic;

namespace CityGame.Server
{
    /// <summary>
    /// Plans of the town council that wait for the owner. There is no council in the game yet: its code will call <see cref="VotePassed"/>, and the
    /// console command testplan does the same. Approving only stores the decision and the price. Blocking, so not for the game thread.
    /// </summary>
    public sealed class CouncilPlans
    {
        public const int MaxShown = 50;
        private const int MaxTitle = 100;
        private const int MaxDescription = 1000;
        private const int MaxPlot = 60;

        private readonly IGameStore store;
        private readonly long maxPriceCents;
        private readonly Action<string> log;

        /// <summary>A new plan waits for a decision.</summary>
        public event Action Waiting;

        public CouncilPlans(IGameStore store, long maxPriceCents, Action<string> log)
        {
            this.store = store;
            this.maxPriceCents = maxPriceCents;
            this.log = log;
        }

        /// <summary>The council agreed on a plan: it is stored and the owner is told. Returns its number. Throws ArgumentException without a title.</summary>
        public long VotePassed(string title, string description, string plot)
        {
            CouncilPlan plan = new CouncilPlan { title = Clean(title, MaxTitle), description = Clean(description, MaxDescription), plot = Clean(plot, MaxPlot) };
            if (plan.title.Length == 0)
            {
                throw new ArgumentException("A plan needs a title.");
            }
            long id = store.AddCouncilPlan(plan);
            Waiting?.Invoke();
            return id;
        }

        public List<CouncilPlan> Shown()
        {
            return store.LoadCouncilPlans(MaxShown);
        }

        /// <summary>Returns null when it is done, or what is wrong.</summary>
        public string Approve(long id, long priceCents, string by)
        {
            if (priceCents < 0 || priceCents > maxPriceCents)
            {
                return "The price must be between 0 and " + maxPriceCents / 100 + " euros.";
            }
            if (!store.DecideCouncilPlan(id, true, priceCents, by))
            {
                return "This plan is not waiting any more.";
            }
            log("council plan " + id + " approved, price " + (priceCents / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " EUR");
            return null;
        }

        public string Reject(long id, string by)
        {
            if (!store.DecideCouncilPlan(id, false, null, by))
            {
                return "This plan is not waiting any more.";
            }
            log("council plan " + id + " rejected");
            return null;
        }

        private static string Clean(string text, int most)
        {
            text = ServerLog.Clean(text).Trim();
            return text.Length > most ? text.Substring(0, most) : text;
        }
    }
}
