using System;
using System.Collections.Generic;

namespace CityGame.Life
{
    /// <summary>jobs, setjob, clearjob and forcepay.</summary>
    public sealed partial class LifeWorld
    {
        public const string JobHelp =
              "  jobs [name]                          who works where, or the jobs and hours of one player\n"
            + "  setjob <name> <job>                  police, port, cafe, market, courier, bus, doctor or chief\n"
            + "  clearjob <name> [job]                takes one job away, or all\n"
            + "  forcepay <name>                      pays today's work now (then not again at midnight)\n";

        private string JobAdmin(string by, string name, List<string> args)
        {
            if (name != "jobs" && name != "setjob" && name != "clearjob" && name != "forcepay")
            {
                return null;
            }
            if (args.Count == 0)
            {
                return name == "jobs" ? AllJobs() : "Use:\n" + JobHelp;
            }
            LifePerson who = FindPerson(args[0]);
            if (who == null)
            {
                return Nobody(args[0]);
            }
            switch (name)
            {
                case "jobs": return JobsLine(who);
                case "setjob": return SetJob(by, who, args.Count > 1 ? args[1].ToLowerInvariant() : string.Empty);
                case "clearjob": return ClearJob(by, who, args.Count > 1 ? args[1].ToLowerInvariant() : null);
                default: return ForcePay(by, who);
            }
        }

        private string AllJobs()
        {
            List<string> rows = new List<string>();
            foreach (KeyValuePair<long, Dictionary<string, DateTime>> pair in members)
            {
                if (pair.Value.Count > 0)
                {
                    rows.Add(JobsLine(Person(pair.Key)));
                }
            }
            return rows.Count == 0 ? "Nobody has a job yet." : string.Join("\n", rows);
        }

        private string JobsLine(LifePerson who)
        {
            LifePlayer player = Player(ClientOf(who.id));
            List<string> parts = new List<string>();
            foreach (string job in JobsOf(who.id).Keys)
            {
                parts.Add(job + " (" + MinutesToday(who.id, job) + " min today" + (player != null && player.duty == job ? ", at work" : string.Empty) + ")");
            }
            return who.username + "\t" + (parts.Count == 0 ? "no job" : string.Join(", ", parts));
        }

        private string SetJob(string by, LifePerson who, string id)
        {
            JobDef job = Jobs.Find(id);
            if (job == null)
            {
                return "There is no job \"" + id + "\". Use police, port, cafe, market, courier, bus, doctor or chief.";
            }
            if (HasJob(who.id, id))
            {
                return who.username + " already has that job.";
            }
            if (job.id == Jobs.Doctor || job.id == Jobs.Chief)
            {
                // The hospital has only one chief, and keeps its own papers.
                return Medical.Admin(by, job.id == Jobs.Chief ? "makechief" : "makedoctor", new List<string> { who.username });
            }
            if (job.government)
            {
                // An admin's choice goes before the old government job.
                foreach (JobDef other in Jobs.All)
                {
                    if (other.government && other.id != id && HasJob(who.id, other.id))
                    {
                        ClearJob(by, who, other.id);
                    }
                }
            }
            DateTime now = Now();
            JobsOf(who.id)[id] = now;
            Store(new LifeChange().Write(LifeTables.Jobs, who.id, id, now));
            Notify(who.id, LifeView.Phone);
            TellOwner(who.id, "You now work as " + job.name.ToLowerInvariant() + ". Start at " + job.place + ".");
            LogAdmin(by, "setjob " + who.username + " " + id);
            return who.username + " is now " + job.name.ToLowerInvariant() + ".";
        }

        private string ClearJob(string by, LifePerson who, string id)
        {
            List<string> gone = new List<string>();
            foreach (string job in JobsOf(who.id).Keys)
            {
                if (id == null || id == job)
                {
                    gone.Add(job);
                }
            }
            if (gone.Count == 0)
            {
                return who.username + " does not have that job.";
            }
            LifePlayer player = Player(ClientOf(who.id));
            LifeChange change = new LifeChange();
            for (int i = 0; i < gone.Count; i++)
            {
                if (player != null && player.duty == gone[i])
                {
                    EndDuty(player);
                }
                JobsOf(who.id).Remove(gone[i]);
                change.Delete(LifeTables.Jobs, who.id, gone[i]);
            }
            Store(change);
            if (gone.Contains(Jobs.Police))
            {
                Police.Quit(who.id);
            }
            Notify(who.id, LifeView.Phone);
            string all = string.Join(", ", gone);
            TellOwner(who.id, "Your work as " + all + " has ended.");
            LogAdmin(by, "clearjob " + who.username + " " + all);
            return who.username + " no longer works as " + all + ".";
        }

        private string ForcePay(string by, LifePerson who)
        {
            string today = DutchTime.Day(Now());
            long paid = 0;
            foreach (string job in new List<string>(JobsOf(who.id).Keys))
            {
                DutyDay day = DutyOf(who.id, job, today);
                if (day.seconds > 0d && !day.paid)
                {
                    paid += Math.Max(0, PayDay(day, by.Length > 40 ? by.Substring(0, 40) : by));
                }
            }
            if (paid == 0)
            {
                return who.username + " did not work today, or was already paid.";
            }
            LogAdmin(by, "forcepay " + who.username + " " + paid + " cents");
            return who.username + " was paid " + Economy.Money.Format(paid) + " for today.";
        }
    }
}
