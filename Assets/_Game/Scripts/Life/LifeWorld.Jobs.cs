using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.World.Interiors;

namespace CityGame.Life
{
    /// <summary>Who has which job, and the time on duty.</summary>
    public sealed partial class LifeWorld
    {
        private sealed class DutyDay
        {
            public long owner;
            public string job;
            public string day;
            public double seconds;
            public bool paid;
        }

        private const float DutySaveSeconds = 60f;

        private readonly Dictionary<long, Dictionary<string, DateTime>> members = new Dictionary<long, Dictionary<string, DateTime>>();
        private readonly Dictionary<string, DutyDay> duty = new Dictionary<string, DutyDay>();

        /// <summary>Cents paid per person and day, also what was paid by hand, for the most somebody can earn in a day.</summary>
        private readonly Dictionary<string, long> paidOn = new Dictionary<string, long>();
        private readonly HashSet<string> ledger = new HashSet<string>();
        private string settledDay = string.Empty;

        /// <summary>Makes sure the wallet of somebody who is not here can take money (account, stored cash, stored bank). Set by the online server.</summary>
        public Action<string, long, long> OpenWallet = (account, cash, bank) => { };

        private static string DutyKey(long owner, string job, string day) => owner + "|" + job + "|" + day;

        private void LoadJobs(LifeData data)
        {
            foreach (LifeRow row in data.Rows(LifeTables.Jobs))
            {
                if (Jobs.Find(row.Text(1)) != null)
                {
                    JobsOf(row.Long(0))[row.Text(1)] = row.Time(2) ?? DateTime.UtcNow;
                }
            }
            string old = DutchTime.Day(DateTime.UtcNow.AddDays(-60));
            foreach (LifeRow row in data.Rows(LifeTables.Duty))
            {
                DutyDay day = new DutyDay { owner = row.Long(0), job = row.Text(1), day = row.Text(2), seconds = row.Double(3), paid = row.Bool(4) };
                if (!day.paid || string.CompareOrdinal(day.day, old) > 0)
                {
                    duty[DutyKey(day.owner, day.job, day.day)] = day;
                }
            }
            foreach (LifeRow row in data.Rows(LifeTables.Pay))
            {
                CountPaid(row.Long(0), row.Text(1), row.Text(2), row.Long(3));
            }
        }

        private void CountPaid(long owner, string job, string day, long cents)
        {
            ledger.Add(DutyKey(owner, job, day));
            if (CompanyWorld.IsDuty(job))
            {
                // Pay from a company does not count for what the town pays at most.
                return;
            }
            string key = owner + "|" + day;
            paidOn[key] = (paidOn.TryGetValue(key, out long before) ? before : 0) + cents;
        }

        private Dictionary<string, DateTime> JobsOf(long owner)
        {
            if (!members.TryGetValue(owner, out Dictionary<string, DateTime> jobs))
            {
                jobs = new Dictionary<string, DateTime>();
                members.Add(owner, jobs);
            }
            return jobs;
        }

        public bool HasJob(long owner, string job)
        {
            return members.TryGetValue(owner, out Dictionary<string, DateTime> jobs) && jobs.ContainsKey(job);
        }

        public bool OnDuty(ulong clientId, string job)
        {
            LifePlayer player = Player(clientId);
            return player != null && player.duty == job;
        }

        // ---------------------------------------------------------------- taking and quitting

        public string TakeJob(long owner, string id)
        {
            JobDef job = Jobs.Find(id);
            Dictionary<string, DateTime> mine = JobsOf(owner);
            if (job == null || mine.ContainsKey(id))
            {
                return job == null ? "There is no such job." : "You already work there.";
            }
            foreach (string other in mine.Keys)
            {
                if (job.government && Jobs.Find(other).government)
                {
                    return "You can have one government job. Quit as " + Jobs.Find(other).name.ToLowerInvariant() + " first.";
                }
            }
            string no = job.asked ? "Ask at the reception of the hospital. A doctor follows the course first, and the chief decides who starts." : WhyNoJob(owner, job);
            if (no != null)
            {
                return no;
            }
            PutInJob(owner, job);
            return "Welcome! Start your work at " + job.place + ".";
        }

        /// <summary>Writes somebody down for a job. The caller has checked that they may have it.</summary>
        public void PutInJob(long owner, JobDef job)
        {
            Dictionary<string, DateTime> mine = JobsOf(owner);
            string id = job.id;
            DateTime now = Now();
            mine[id] = now;
            Store(new LifeChange().Write(LifeTables.Jobs, owner, id, now));
            Notify(owner, LifeView.Phone);
            Log(Person(owner).username + " took the job " + id + ".");
        }

        /// <summary>The government job of somebody, or null.</summary>
        public JobDef GovernmentJob(long owner)
        {
            foreach (string id in JobsOf(owner).Keys)
            {
                if (Jobs.Find(id).government)
                {
                    return Jobs.Find(id);
                }
            }
            return null;
        }

        /// <summary>Everybody with this job.</summary>
        public List<long> With(string job)
        {
            List<long> all = new List<long>();
            foreach (KeyValuePair<long, Dictionary<string, DateTime>> pair in members)
            {
                if (pair.Value.ContainsKey(job))
                {
                    all.Add(pair.Key);
                }
            }
            return all;
        }

        public string QuitJob(long owner, string id)
        {
            LifePlayer player = Player(ClientOf(owner));
            if (player != null && player.duty == id)
            {
                return "Clock out first, at " + Jobs.Find(id).place + ".";
            }
            if (!JobsOf(owner).Remove(id))
            {
                return "You do not work there.";
            }
            if (id == Jobs.Police)
            {
                Police.Quit(owner);
            }
            Store(new LifeChange().Delete(LifeTables.Jobs, owner, id));
            Notify(owner, LifeView.Phone);
            Log(Person(owner).username + " quit the job " + id + ".");
            return "You quit. Thank you for your work.";
        }

        // ---------------------------------------------------------------- on duty

        private void JobsJoin(LifePlayer player)
        {
            player.duty = string.Empty;
        }

        private void JobsLeave(LifePlayer player)
        {
            EndDuty(player);
        }

        public string ClockIn(LifePlayer player, string id)
        {
            JobDef job = Jobs.Find(id);
            if (!HasJob(player.owner, id))
            {
                return "You do not work here. The job board is in the town hall.";
            }
            return NeedsLicence(player.owner, job) ?? BeginDuty(player, id, job.uniform);
        }

        /// <summary>What somebody works as, in words.</summary>
        private string WorkName(string duty)
        {
            JobDef job = Jobs.Find(duty);
            Company company = Companies.OfDuty(duty);
            return job != null ? job.name.ToLowerInvariant() : company != null ? "one of the people of " + company.name : "somebody else";
        }

        /// <summary>Starts the clock for a job of the town or a company. The caller has checked that they work there.</summary>
        public string BeginDuty(LifePlayer player, string id, byte uniform)
        {
            if (player.duty.Length > 0)
            {
                return player.duty == id ? "You are already at work." : "You are still at work as " + WorkName(player.duty) + ". Stop there first.";
            }
            JobDef job = Jobs.Find(id);
            string no = job != null ? StartGear(player, job) : null;
            if (no != null)
            {
                return no;
            }
            player.duty = id;
            player.idle = 0f;
            player.idleTold = false;
            player.uniform = uniform;
            ShowStatus(player);
            Notify(player.owner, LifeView.Task);
            Notify(player.owner, LifeView.Phone);
            Log(Person(player.owner).username + " clocked in as " + id + ".");
            return "You are at work. Have a good day!";
        }

        public string ClockOut(LifePlayer player)
        {
            if (player.duty.Length == 0)
            {
                return "You are not at work.";
            }
            string no = EndGear(player);
            if (no != null)
            {
                return no;
            }
            int minutes = MinutesToday(player.owner, player.duty);
            EndDuty(player);
            return "You are done. Today: " + minutes + " minutes at work" + (minutes >= config.jobs.minutes_needed ? ", so you get paid at midnight." : ". From " + config.jobs.minutes_needed + " minutes on you get paid.");
        }

        /// <summary>Stops the work without questions: leaving, a cell, no longer in the job.</summary>
        public void EndDuty(LifePlayer player)
        {
            if (string.IsNullOrEmpty(player.duty))
            {
                return;
            }
            string job = player.duty;
            SaveDuty(DutyOf(player.owner, job, DutchTime.Day(Now())));
            LostGear(player);
            player.duty = string.Empty;
            player.uniform = 0;
            player.crate = false;
            player.parcel = false;
            player.parcels.Clear();
            ShowStatus(player);
            Notify(player.owner, LifeView.Task);
            Notify(player.owner, LifeView.Phone);
            Log(Person(player.owner).username + " stopped working as " + job + ".");
        }

        private DutyDay DutyOf(long owner, string job, string day)
        {
            string key = DutyKey(owner, job, day);
            if (!duty.TryGetValue(key, out DutyDay found))
            {
                found = new DutyDay { owner = owner, job = job, day = day };
                duty.Add(key, found);
            }
            return found;
        }

        private void SaveDuty(DutyDay day)
        {
            if (day.seconds > 0d)
            {
                Store(new LifeChange().Write(LifeTables.Duty, day.owner, day.job, day.day, (int)day.seconds, day.paid));
            }
        }

        public int MinutesToday(long owner, string job)
        {
            return duty.TryGetValue(DutyKey(owner, job, DutchTime.Day(Now())), out DutyDay day) ? (int)(day.seconds / 60d) : 0;
        }

        private void JobsSecond()
        {
            string today = DutchTime.Day(Now());
            for (int i = 0; i < list.Count; i++)
            {
                LifePlayer player = list[i];
                if (player.duty.Length == 0)
                {
                    continue;
                }
                bool idle = player.idle > config.jobs.idle_minutes * 60f;
                if (idle && !player.idleTold)
                {
                    Tell(player.client, "Your working time stands still: you did nothing for a while.");
                }
                player.idleTold = idle;
                if (idle || Collapsed(player.client) || player.cuffed || IsDetained(player.owner))
                {
                    continue;
                }
                DutyDay day = DutyOf(player.owner, player.duty, today);
                double before = Math.Floor(day.seconds / DutySaveSeconds);
                day.seconds += 1d;
                if (Math.Floor(day.seconds / DutySaveSeconds) != before)
                {
                    SaveDuty(day);
                    if ((int)day.seconds == config.jobs.minutes_needed * 60)
                    {
                        Tell(player.client, "You worked long enough for today's pay. It comes at midnight." + (OwnPay(player.owner, player.duty, today) == 0 && config.jobs.full_minutes > config.jobs.minutes_needed
                            ? " It grows until " + config.jobs.full_minutes + " minutes of work." : string.Empty));
                    }
                }
            }
            if (today != settledDay)
            {
                settledDay = today;
                Settle(today);
            }
        }

        // ---------------------------------------------------------------- the board and the phone

        private void AddJobMenus()
        {
            AddMenu("jobs", (p, a) => CanReach(p.client, DeskKind.JobBoard) ? null : "Walk up to the job board first.", (p, a) => JobBoardPage(p, true), (p, a, act, t) => JobBoardAct(p, act));
            AddMenu("myjobs", null, (p, a) => JobBoardPage(p, false), (p, a, act, t) => null);
            AddMenu("port", (p, a) => CanReach(p.client, DeskKind.HarbourDesk) ? Blocked(p.client) : "Walk up to the desk first.", (p, a) => DeskPage(p, Jobs.Port, "Harbour office").Button("Freight board: jobs with a truck", "freight"), (p, a, act, t) => PortAct(p, act));
            AddMenu("post", (p, a) => CanReach(p.client, DeskKind.PostDesk) ? Blocked(p.client) : "Walk up to the counter first.", (p, a) => DeskPage(p, Jobs.Courier, "Post office"), (p, a, act, t) => WorkAct(p, Jobs.Courier, act));
        }

        private string PortAct(LifePlayer player, string act)
        {
            if (act == "freight")
            {
                GoTo("haulboard");
                return null;
            }
            return WorkAct(player, Jobs.Port, act);
        }

        private MenuPage DeskPage(LifePlayer player, string job, string title)
        {
            MenuPage page = new MenuPage { title = title };
            WorkRows(player, job, page);
            return page;
        }

        private MenuPage JobBoardPage(LifePlayer player, bool board)
        {
            MenuPage page = new MenuPage
            {
                title = board ? "Jobs" : "My work", text = "Work at least " + config.jobs.minutes_needed + " minutes a day in a job and you get " + Money.Format(config.jobs.pay_cents)
                    + " for it at midnight, growing to " + Money.Format(config.jobs.daily_cap_cents) + " for " + config.jobs.full_minutes + " minutes. That is also the most for all jobs together."
            };
            if (board)
            {
                page.Button("Companies of players that look for people", "companies");
            }
            for (int i = 0; i < Jobs.All.Length; i++)
            {
                JobDef job = Jobs.All[i];
                bool mine = HasJob(player.owner, job.id);
                if (!board && !mine)
                {
                    continue;
                }
                page.Line(job.name + (job.government ? " (government)" : " (company)") + ": " + job.about + (mine ? "\nYou work here. Start at " + job.place + ". Today: " + MinutesToday(player.owner, job.id)
                    + " minutes" + (player.duty == job.id ? ", at work now" : string.Empty) + "." : string.Empty));
                if (board)
                {
                    if (job.asked && !mine)
                    {
                        page.Line("Ask at the reception of the hospital.");
                        continue;
                    }
                    page.Button((mine ? "Quit as " : "Become ") + job.name.ToLowerInvariant(), (mine ? "quit " : "take ") + job.id, mine);
                }
            }
            if (!board && page.rows.Count == 0)
            {
                page.Line("You have no job yet. The job board is in the town hall.");
            }
            if (!board && player.parcels.Count > 0)
            {
                page.Line("Parcels to deliver:");
                for (int i = 0; i < player.parcels.Count; i++)
                {
                    page.Line("  " + player.parcels[i].street + " " + player.parcels[i].number);
                }
            }
            return page;
        }

        private string JobBoardAct(LifePlayer player, string act)
        {
            if (act == "companies")
            {
                GoTo("cojobs");
                return null;
            }
            return act.StartsWith("take ", StringComparison.Ordinal) ? TakeJob(player.owner, act.Substring(5)) : act.StartsWith("quit ", StringComparison.Ordinal) ? QuitJob(player.owner, act.Substring(5)) : null;
        }
    }
}
