using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>A police car or an ambulance of the town that goes to somebody who called 112, stands there for a while and drives on.</summary>
    public sealed partial class TownWorld
    {
        private const double StandSeconds = 45d;
        private const double GiveUpSeconds = 240d;

        private sealed class UnitRun
        {
            public bool police;
            public Vector3 at;
            public TownAgent car;
            public double nextTry;
            public double until;
            public bool stands;
        }

        private readonly List<UnitRun> unitRuns = new List<UnitRun>();

        /// <summary>False when the town stands still or has no cars.</summary>
        public bool SendUnit(bool police, Vector3 at)
        {
            if (roads == null || police && Rules.police_percent == 0)
            {
                return false;
            }
            unitRuns.Add(new UnitRun { police = police, at = at, until = Clock() + GiveUpSeconds });
            return true;
        }

        private void UnitRuns(double now)
        {
            for (int i = unitRuns.Count - 1; i >= 0; i--)
            {
                UnitRun run = unitRuns[i];
                bool lost = run.car != null && (run.car.gone || run.car.chase != null);
                if (now >= run.until || lost)
                {
                    if (run.car != null && !lost)
                    {
                        Wander(run.car);
                    }
                    unitRuns.RemoveAt(i);
                    continue;
                }
                if (run.car == null)
                {
                    if (now >= run.nextTry)
                    {
                        run.nextTry = now + 1.5d;
                        run.car = run.police ? TakeUnit(run.at) : Appear(TownKind.Ambulance, run.at, 90f, 260f);
                        if (run.car != null)
                        {
                            SendTo(run.car, run.at, true);
                        }
                    }
                }
                else if (!run.stands && (run.car.drive.arrived || Flat(run.car.now.at, run.at) < HelpMetres * HelpMetres && run.car.drive.speed < 1f))
                {
                    run.car.drive.arrived = true;
                    run.stands = true;
                    run.until = now + StandSeconds;
                }
            }
        }
    }
}
