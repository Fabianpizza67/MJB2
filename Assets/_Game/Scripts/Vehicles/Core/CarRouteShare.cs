using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Where a car's navigation goes, or nowhere.</summary>
    public struct CarGoal
    {
        public bool has;
        public Vector2 at;
        public string name;

        public CarGoal(Vector2 at, string name)
        {
            has = true;
            this.at = at;
            this.name = name;
        }

        public bool Same(in CarGoal other)
        {
            return has == other.has && (!has || at == other.at);
        }
    }

    public enum CarGoalStep : byte
    {
        Nothing,

        /// <summary>Tell the car (the server) what this screen has.</summary>
        Send,

        /// <summary>Take over what the car has.</summary>
        Take,

        /// <summary>The car has no goal any more: stop.</summary>
        Drop
    }

    /// <summary>
    /// Keeps the goal of one screen and the goal of the car the same without ever losing a route by accident. Every message about a screen carries the whole
    /// screen, so an older one (from the other person in front, or an echo of one's own) can say "no goal" without anybody having stopped the route.
    /// The rules: what this player chose stays until the car has it; for the one in charge (the driver, or the front passenger when nobody drives) a goal
    /// that disappears is told again; the others wait a moment before they believe it. Only a real stop ends a route.
    /// </summary>
    public sealed class CarRouteShare
    {
        public const double ResendSeconds = 1d;
        public const double StaleSeconds = 3d;
        public const double BelieveSeconds = 2.5d;

        private bool pending;
        private double nextSend;
        private CarGoal replaced;
        private double replacedAt = double.NegativeInfinity;
        private double missingSince = -1d;

        /// <summary>The player's own choice is not in the car yet.</summary>
        public bool Pending => pending;

        public void Reset()
        {
            pending = false;
            nextSend = 0d;
            replacedAt = double.NegativeInfinity;
            missingSince = -1d;
        }

        /// <summary>The player here picked another goal or stopped the route. <paramref name="before"/> is what there was.</summary>
        public void Chose(in CarGoal before, double now)
        {
            pending = true;
            nextSend = 0d;
            replaced = before;
            replacedAt = now;
            missingSince = -1d;
        }

        public CarGoalStep Step(bool inCharge, in CarGoal here, in CarGoal car, double now)
        {
            if (here.Same(car))
            {
                pending = false;
                missingSince = -1d;
                return CarGoalStep.Nothing;
            }
            if (!pending)
            {
                bool stale = now - replacedAt < StaleSeconds && car.Same(replaced);
                if (!stale && car.has)
                {
                    missingSince = -1d;
                    return CarGoalStep.Take;
                }
                if (!stale && !inCharge)
                {
                    if (missingSince < 0d)
                    {
                        missingSince = now;
                    }
                    if (now - missingSince < BelieveSeconds)
                    {
                        return CarGoalStep.Nothing;
                    }
                    missingSince = -1d;
                    return CarGoalStep.Drop;
                }
                pending = true;
                nextSend = 0d;
            }
            if (now < nextSend)
            {
                return CarGoalStep.Nothing;
            }
            nextSend = now + ResendSeconds;
            return CarGoalStep.Send;
        }
    }
}
