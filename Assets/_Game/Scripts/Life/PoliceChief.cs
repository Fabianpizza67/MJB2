using System;
using System.Collections.Generic;
using CityGame.Economy;

namespace CityGame.Life
{
    /// <summary>
    /// Server only: the one chief of police. A chief is an officer like the others with more pay, which grows with every day of work. An officer can take the
    /// place when it is free and they worked long enough; a chief who stays away is an officer again.
    /// </summary>
    public sealed class PoliceChief
    {
        private sealed class OfficerPaper
        {
            public long owner;
            public int days;
            public string lastDay = string.Empty;
            public DateTime? chiefSince;
            public int chiefDays;
        }

        private readonly LifeWorld life;
        private readonly Dictionary<long, OfficerPaper> papers = new Dictionary<long, OfficerPaper>();
        private float lookIn = 30f;

        public const string Help = "  policechief [name or none]           who is the chief of police, or makes an officer the chief\n";
        public const string Command = "policechief";

        public PoliceChief(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(PayTables.Officers))
            {
                papers[r.Long(0)] = new OfficerPaper { owner = r.Long(0), days = r.Int(1), lastDay = r.Text(2) ?? string.Empty, chiefSince = r.Time(3), chiefDays = r.Int(4) };
            }
        }

        private JobRules Rules => life.config.jobs;

        private OfficerPaper PaperOf(long owner)
        {
            if (!papers.TryGetValue(owner, out OfficerPaper paper))
            {
                paper = new OfficerPaper { owner = owner };
                papers.Add(owner, paper);
            }
            return paper;
        }

        private static void Write(OfficerPaper p, LifeChange change)
        {
            change.Write(PayTables.Officers, p.owner, p.days, p.lastDay, p.chiefSince, p.chiefDays);
        }

        private void Keep(OfficerPaper p)
        {
            LifeChange change = new LifeChange();
            Write(p, change);
            life.Store(change);
        }

        /// <summary>The account of the chief, or 0. Somebody who is no officer any more is no chief either.</summary>
        public long Chief()
        {
            foreach (OfficerPaper p in papers.Values)
            {
                if (p.chiefSince.HasValue && life.HasJob(p.owner, Jobs.Police))
                {
                    return p.owner;
                }
            }
            return 0;
        }

        public bool IsChief(long owner)
        {
            return owner != 0 && Chief() == owner;
        }

        // ---------------------------------------------------------------- pay

        /// <summary>What a day of the chief is worth in cents, 0 for everybody else.</summary>
        public long PayFor(long owner, string job)
        {
            return job == Jobs.Police && IsChief(owner) ? Rules.ChiefPay(PaperOf(owner).chiefDays) : 0;
        }

        /// <summary>A day was paid: it counts as a day of work.</summary>
        public void Paid(long owner, string job, string day, LifeChange change)
        {
            if (job != Jobs.Police)
            {
                return;
            }
            OfficerPaper p = PaperOf(owner);
            p.chiefDays += IsChief(owner) ? 1 : 0;
            p.days++;
            p.lastDay = day;
            Write(p, change);
        }

        // ---------------------------------------------------------------- at the lockers

        public void Rows(LifePlayer player, MenuPage page)
        {
            long me = player.owner;
            if (!life.HasJob(me, Jobs.Police))
            {
                return;
            }
            long chief = Chief();
            OfficerPaper p = PaperOf(me);
            if (chief == me)
            {
                page.Line("You are the chief of police. Your pay: " + Money.Format(PayFor(me, Jobs.Police)) + " a day. It grows with every day you work, up to " + Money.Format(Rules.police_chief_most_cents)
                    + ". Days as chief: " + p.chiefDays + ".");
                page.Button("Stop as chief and be an officer again", "nochief", true);
            }
            else if (chief != 0)
            {
                page.Line(life.NameOf(chief) + " is the chief of police.");
            }
            else if (p.days >= Rules.police_chief_after_days)
            {
                page.Button("Become the chief of police (" + Money.Format(Rules.police_chief_least_cents) + " a day, growing to " + Money.Format(Rules.police_chief_most_cents) + ")", "chief", true);
            }
            else
            {
                page.Line("The police has no chief. After " + Rules.police_chief_after_days + " paid days as an officer you can become it (you have " + p.days + ").");
            }
        }

        /// <summary>Null when the act is about something else.</summary>
        public string Act(LifePlayer player, string act)
        {
            long me = player.owner;
            if (act == "nochief" && IsChief(me))
            {
                NoLongerChief(me);
                return "You are an officer again.";
            }
            if (act != "chief" || !life.HasJob(me, Jobs.Police) || Chief() != 0 || PaperOf(me).days < Rules.police_chief_after_days)
            {
                return null;
            }
            MakeChief(me);
            return "Congratulations, you are the chief of police now.";
        }

        private void MakeChief(long owner)
        {
            OfficerPaper p = PaperOf(owner);
            p.chiefSince = life.Now();
            p.chiefDays = 0;
            p.lastDay = DutchTime.Day(life.Now());
            Keep(p);
            LifeWorld.Log(life.Person(owner).username + " is the chief of police now.");
        }

        private void NoLongerChief(long owner)
        {
            OfficerPaper p = PaperOf(owner);
            p.chiefSince = null;
            p.chiefDays = 0;
            Keep(p);
        }

        /// <summary>The job stops: also the place of the chief is free again.</summary>
        public void Quit(long owner)
        {
            if (papers.TryGetValue(owner, out OfficerPaper p) && p.chiefSince.HasValue)
            {
                NoLongerChief(owner);
            }
        }

        /// <summary>A chief who never comes makes room for somebody else.</summary>
        public void Second()
        {
            if ((lookIn -= 1f) > 0f)
            {
                return;
            }
            lookIn = 60f;
            long chief = Chief();
            if (chief == 0 || string.CompareOrdinal(PaperOf(chief).lastDay, DutchTime.Day(life.Now().AddDays(-Rules.police_chief_absent_days))) >= 0)
            {
                return;
            }
            NoLongerChief(chief);
            life.TellOwner(chief, "You did not work for a long time, so the police looks for a new chief. You are an officer again.");
            LifeWorld.Log(life.Person(chief).username + " is no longer chief of police: too long away.");
        }

        // ---------------------------------------------------------------- admins

        public string Admin(string by, string name, List<string> args)
        {
            if (name != Command)
            {
                return null;
            }
            long chief = Chief();
            if (args.Count == 0)
            {
                return chief == 0 ? "The police has no chief." : life.Person(chief).username + " is the chief of police, for " + Money.Format(PayFor(chief, Jobs.Police)) + " a day.";
            }
            LifePerson who = args[0] == "none" ? null : life.FindPerson(args[0]);
            if (who == null && args[0] != "none")
            {
                return "There is nobody called \"" + args[0] + "\".";
            }
            if (who != null && !life.HasJob(who.id, Jobs.Police))
            {
                return who.username + " is no police officer. Give the job first: setjob " + who.username + " police";
            }
            if (chief != 0)
            {
                NoLongerChief(chief);
            }
            if (who != null)
            {
                MakeChief(who.id);
                life.TellOwner(who.id, "You are the chief of police now.");
            }
            life.LogAdmin(by, Command + " " + (who != null ? who.username : "none"));
            return who != null ? who.username + " is the chief of police now." : "The police has no chief now.";
        }
    }
}
