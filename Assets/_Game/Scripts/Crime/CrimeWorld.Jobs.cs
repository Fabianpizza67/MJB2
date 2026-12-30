using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>Things that take a few seconds and stop when somebody walks away: tying, cutting loose, emptying a till, getting a driver out.</summary>
    public sealed partial class CrimeWorld
    {
        private sealed class CrimeJob
        {
            public LifePlayer player;
            public string text;
            public double until;

            /// <summary>Can it go on? Asked every second.</summary>
            public Func<bool> still;
            public Func<string> done;
            public string stopped;
        }

        private readonly List<CrimeJob> jobs = new List<CrimeJob>();

        private string Start(LifePlayer player, float seconds, string text, string stopped, Func<bool> still, Func<string> done)
        {
            for (int i = 0; i < jobs.Count; i++)
            {
                if (jobs[i].player == player)
                {
                    return "One thing at a time.";
                }
            }
            jobs.Add(new CrimeJob { player = player, text = text, stopped = stopped, until = life.Clock() + seconds, still = still, done = done });
            life.Act(player);
            life.GoTo(string.Empty);
            life.Notify(player.owner, LifeView.Task);
            return text;
        }

        /// <summary>The same for a place where somebody has to stay with a weapon in the hand.</summary>
        internal string StartAt(LifePlayer player, float seconds, Vector3 at, float metres, string text, string stopped, Func<string> done)
        {
            return Start(player, seconds, text, stopped, () => Weapons.Threatens(life.Held(player)?.id) && life.Where(player.client) is Vector3 now && (now - at).sqrMagnitude < metres * metres, done);
        }

        private string JobText(LifePlayer player)
        {
            for (int i = 0; i < jobs.Count; i++)
            {
                if (jobs[i].player == player)
                {
                    return jobs[i].text;
                }
            }
            return null;
        }

        partial void JobsSecond()
        {
            for (int i = jobs.Count - 1; i >= 0; i--)
            {
                CrimeJob job = jobs[i];
                bool still = life.Blocked(job.player.client) == null && job.still();
                if (still && life.Clock() < job.until)
                {
                    continue;
                }
                jobs.RemoveAt(i);
                string answer = still ? job.done() : job.stopped;
                life.Notify(job.player.owner, LifeView.Task);
                if (!string.IsNullOrEmpty(answer))
                {
                    life.Tell(job.player.client, answer);
                }
            }
            HeistSecond();
        }

        partial void LeaveJobs(LifePlayer player)
        {
            jobs.RemoveAll(j => j.player == player);
        }

        partial void StopJobs(LifePlayer player, string why)
        {
            if (jobs.RemoveAll(j => j.player == player) > 0)
            {
                life.Notify(player.owner, LifeView.Task);
                if (why != null)
                {
                    life.Tell(player.client, why);
                }
            }
        }

        // ---------------------------------------------------------------- the rows and what they do

        partial void TownRows(LifePlayer player, MenuPage page)
        {
            if (player.duty == Jobs.Police)
            {
                OfficerRows(player, page);
                return;
            }
            OfficerRow(player, page);
            CitizenRow(player, page);
            TruckRows(player, page);
            HeistRows(player, page);
        }

        partial void MoreActs(LifePlayer player, string act, string rest, ref string answer)
        {
            switch (act)
            {
                case "rob": answer = Rob(player, rest); break;
                case "citizen": answer = RobCitizen(player); break;
                case "tie": answer = Tie(player, rest); break;
                case "cut": answer = CutLoose(player, rest); break;
                case "lead": answer = LeadTied(player, rest); break;
                case "truck": answer = StopTruck(player); break;
                case "towntruck": answer = StopTownTruck(player); break;
                case "drill": answer = StartHeist(player); break;
                case "unjam": answer = Unjam(player); break;
                case "vault": answer = TakeShare(player); break;
                default: MoreLaw(player, act, rest, ref answer); break;
            }
        }

        partial void MoreLaw(LifePlayer player, string act, string rest, ref string answer);
    }
}
