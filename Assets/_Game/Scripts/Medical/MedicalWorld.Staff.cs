using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>The people who work in the hospital: the course and exam for doctors, the one chief who hires, and what they earn.</summary>
    public sealed partial class MedicalWorld
    {
        private const float ExamNeeded = 0.55f;

        private sealed class DoctorPaper
        {
            public long owner;
            public DateTime? courseAt;
            public DateTime? passedAt;

            /// <summary>Asked to be hired, and waits for the chief.</summary>
            public DateTime? askedAt;
            public int days;
            public string lastDay = string.Empty;

            /// <summary>The day that the number of treatments and the skill below belong to.</summary>
            public string treatDay = string.Empty;
            public int treated;
            public float skillSum;
            public DateTime? chiefSince;
            public int chiefDays;
        }

        private readonly Dictionary<long, DoctorPaper> papers = new Dictionary<long, DoctorPaper>();
        private readonly Dictionary<long, SkillGame> exams = new Dictionary<long, SkillGame>();
        private float staffIn = 30f;

        private void LoadStaff(LifeData data)
        {
            foreach (LifeRow row in data.Rows(MedicalTables.Doctors))
            {
                papers[row.Long(0)] = new DoctorPaper
                {
                    owner = row.Long(0), courseAt = row.Time(1), passedAt = row.Time(2), askedAt = row.Time(3), days = row.Int(4), lastDay = row.Text(5) ?? string.Empty,
                    treatDay = row.Text(6) ?? string.Empty, treated = row.Int(7), skillSum = row.Float(8), chiefSince = row.Time(9), chiefDays = row.Int(10)
                };
            }
        }

        private DoctorPaper PaperOf(long owner)
        {
            if (!papers.TryGetValue(owner, out DoctorPaper paper))
            {
                paper = new DoctorPaper { owner = owner };
                papers.Add(owner, paper);
            }
            return paper;
        }

        private static void Write(DoctorPaper p, LifeChange change)
        {
            change.Write(MedicalTables.Doctors, p.owner, p.courseAt, p.passedAt, p.askedAt, p.days, p.lastDay, p.treatDay, p.treated, Math.Round(p.skillSum, 2), p.chiefSince, p.chiefDays);
        }

        private void Keep(DoctorPaper p)
        {
            LifeChange change = new LifeChange();
            Write(p, change);
            life.Store(change);
        }

        // ---------------------------------------------------------------- who is at work

        public static bool IsStaffJob(string job) => job == Jobs.Doctor || job == Jobs.Chief;

        /// <summary>A doctor (or the chief) who clocked in and can use their hands.</summary>
        public bool AtWork(LifePlayer player)
        {
            return player != null && IsStaffJob(player.duty) && !player.cuffed && player.bed < 0 && !Of(player.owner).body.down;
        }

        public int DoctorsAtWork()
        {
            int n = 0;
            for (int i = 0; i < life.Players.Count; i++)
            {
                n += AtWork(life.Players[i]) && !Idle(life.Players[i]) ? 1 : 0;
            }
            return n;
        }

        /// <summary>Somebody who went to make tea does not keep the ambulance of the town at home.</summary>
        private bool Idle(LifePlayer player)
        {
            return player.idle > life.config.jobs.idle_minutes * 60f;
        }

        private LifePlayer AnyDoctor()
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (AtWork(life.Players[i]) && !Idle(life.Players[i]))
                {
                    return life.Players[i];
                }
            }
            return null;
        }

        private long Chief()
        {
            List<long> all = life.With(Jobs.Chief);
            return all.Count > 0 ? all[0] : 0;
        }

        // ---------------------------------------------------------------- pay

        /// <summary>A treatment counts for the pay of today; good hands count more.</summary>
        private void CountWork(LifePlayer doctor, float skill, bool done)
        {
            DoctorPaper p = PaperOf(doctor.owner);
            string today = DutchTime.Day(life.Now());
            if (p.treatDay != today)
            {
                p.treatDay = today;
                p.treated = 0;
                p.skillSum = 0f;
            }
            p.treated += done ? 1 : 0;
            p.skillSum += done ? skill : 0f;
            Keep(p);
        }

        /// <summary>What a day in the hospital is worth in cents, 0 for another job.</summary>
        public long PayFor(long owner, string job, string day)
        {
            if (!IsStaffJob(job))
            {
                return 0;
            }
            DoctorPaper p = PaperOf(owner);
            if (job == Jobs.Chief)
            {
                return Math.Min(Rules.chief_most_cents, Rules.chief_least_cents + (long)Rules.chief_growth_cents * p.chiefDays);
            }
            float good = p.treatDay == day ? Mathf.Clamp01(p.skillSum / Rules.doctor_treatments) : 0f;
            return Mathf.RoundToInt(Mathf.Lerp(Rules.doctor_least_cents, Rules.doctor_most_cents, good));
        }

        /// <summary>A day was paid: it counts as a day of work.</summary>
        public void Paid(long owner, string job, string day, LifeChange change)
        {
            if (!IsStaffJob(job))
            {
                return;
            }
            DoctorPaper p = PaperOf(owner);
            p.days++;
            p.chiefDays += job == Jobs.Chief ? 1 : 0;
            p.lastDay = day;
            Write(p, change);
        }

        // ---------------------------------------------------------------- the reception: becoming a doctor

        private void StaffRows(LifePlayer player, MenuPage page)
        {
            long me = player.owner;
            if (life.HasJob(me, Jobs.Doctor) || life.HasJob(me, Jobs.Chief))
            {
                page.Line("You work here. The lockers are at the back, on the right of the scan room.");
                if (life.HasJob(me, Jobs.Doctor) && Chief() == 0)
                {
                    if (PaperOf(me).days >= Rules.chief_after_days)
                    {
                        page.Button("Become the chief of the hospital", "chief", true);
                    }
                    else
                    {
                        page.Line("The hospital has no chief. After " + Rules.chief_after_days + " days of work as a doctor you can become it (you have " + PaperOf(me).days + ").");
                    }
                }
                return;
            }
            DoctorPaper p = PaperOf(me);
            if (p.passedAt.HasValue)
            {
                if (!p.askedAt.HasValue)
                {
                    page.Line("You passed the exam for doctors.");
                    page.Button("I want to work here as a doctor", "ask");
                }
                else if (Chief() == 0 || life.Now() - p.askedAt.Value > TimeSpan.FromDays(Rules.answer_days))
                {
                    page.Button("Start as a doctor", "ask");
                }
                else
                {
                    page.Line("The chief of the hospital still has to say yes to you.");
                }
                return;
            }
            if (!p.courseAt.HasValue)
            {
                page.Line("Work here as a doctor: " + Money.Format(Rules.doctor_least_cents) + " to " + Money.Format(Rules.doctor_most_cents) + " a day. First you follow the course.");
                page.Button("Follow the course for doctors (" + Money.Format(Rules.course_cents) + ")", "course", true);
                return;
            }
            double wait = Rules.course_minutes * 60d - (life.Now() - p.courseAt.Value).TotalSeconds;
            if (wait > 0d)
            {
                page.Line("You follow the course for doctors. The exam is in " + BodyText.Minutes((float)wait) + ".");
                page.Line("Lesson 1: scan first, and treat what bleeds before anything else.");
                page.Line("Lesson 2: stitch cuts, set broken bones, bandage bruises. Press when the needle is in the green part.");
                page.Line("Lesson 3: a treatment that is done well heals twice as fast.");
                return;
            }
            page.Button("Do the exam for doctors", "exam");
        }

        private string StaffAct(LifePlayer player, string act)
        {
            long me = player.owner;
            DoctorPaper p = PaperOf(me);
            switch (act)
            {
                case "course":
                    if (p.courseAt.HasValue)
                    {
                        return null;
                    }
                    LifeChange change = new LifeChange();
                    string no = life.Pay(player.client, Rules.course_cents, player.payCash, "Course for doctors", change);
                    if (no != null)
                    {
                        return no;
                    }
                    p.courseAt = life.Now();
                    Write(p, change);
                    life.Store(change);
                    return "Welcome to the course. Come back in " + BodyText.Minutes(Rules.course_minutes * 60f) + " for the exam.";
                case "exam":
                    if (!p.courseAt.HasValue || p.passedAt.HasValue || (life.Now() - p.courseAt.Value).TotalSeconds < Rules.course_minutes * 60d)
                    {
                        return null;
                    }
                    exams[me] = new SkillGame(life.random, 6, Rules.step_seconds, 0.1f, 0.22f, 1f);
                    life.GoTo("doctorexam");
                    return null;
                case "ask":
                    if (!p.passedAt.HasValue || life.HasJob(me, Jobs.Doctor) || life.HasJob(me, Jobs.Chief))
                    {
                        return null;
                    }
                    if (life.GovernmentJob(me) != null)
                    {
                        return "You can have one government job. Quit as " + life.GovernmentJob(me).name.ToLowerInvariant() + " first, at the town hall.";
                    }
                    if (Chief() == 0 || p.askedAt.HasValue && life.Now() - p.askedAt.Value > TimeSpan.FromDays(Rules.answer_days))
                    {
                        Hire(me);
                        return "Welcome! Put on your work clothes at the lockers, at the back on the right.";
                    }
                    if (p.askedAt.HasValue)
                    {
                        return null;
                    }
                    p.askedAt = life.Now();
                    Keep(p);
                    life.TellOwner(Chief(), life.NameOf(me) + " wants to work as a doctor. Answer in your office in the hospital.");
                    return "The chief of the hospital will answer you.";
                case "chief":
                    if (Chief() != 0 || !life.HasJob(me, Jobs.Doctor) || p.days < Rules.chief_after_days)
                    {
                        return null;
                    }
                    if (player.duty.Length > 0)
                    {
                        return "Stop your work at the lockers first.";
                    }
                    MakeChief(me);
                    return "Congratulations, you are the chief of the hospital now.";
                default: return null;
            }
        }

        private void Hire(long owner)
        {
            DoctorPaper p = PaperOf(owner);
            p.askedAt = null;
            p.passedAt = p.passedAt ?? life.Now();
            Keep(p);
            life.PutInJob(owner, Jobs.Find(Jobs.Doctor));
        }

        private void MakeChief(long owner)
        {
            DoctorPaper p = PaperOf(owner);
            p.chiefSince = life.Now();
            p.chiefDays = 0;
            p.askedAt = null;
            p.passedAt = p.passedAt ?? life.Now();
            p.lastDay = DutchTime.Day(life.Now());
            Keep(p);
            StopJob(owner, Jobs.Doctor);
            life.PutInJob(owner, Jobs.Find(Jobs.Chief));
        }

        private void StopJob(long owner, string job)
        {
            LifePlayer player = life.Player(life.ClientOf(owner));
            if (player != null && player.duty == job)
            {
                life.EndDuty(player);
            }
            if (life.HasJob(owner, job))
            {
                life.QuitJob(owner, job);
            }
        }

        // ---------------------------------------------------------------- the exam, the lockers and the office

        private void AddStaffMenus()
        {
            life.AddMenu("doctorexam", (p, a) => exams.ContainsKey(p.owner) && life.CanReach(p.client, DeskKind.HospitalDesk) ? null : "The exam is at the reception.", ExamPage, (p, a, act, t) => ExamAct(p, act));
            life.AddMenu("hospitallocker", (p, a) => life.CanReach(p.client, DeskKind.HospitalLocker) ? life.Blocked(p.client) : "Walk up to the lockers first.", LockerPage, (p, a, act, t) => LockerAct(p, act));
            life.AddMenu("hospitalchief", (p, a) => life.CanReach(p.client, DeskKind.HospitalChief) ? life.Blocked(p.client) : "Walk up to the desk first.", OfficePage, (p, a, act, t) => OfficeAct(p, act));
        }

        private MenuPage ExamPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Exam for doctors", text = "Six times: press when the needle is in the green part. It gets faster." };
            exams[player.owner].Show(page, "Next stitch", "Needle through!");
            return page;
        }

        private string ExamAct(LifePlayer player, string act)
        {
            SkillGame game = exams[player.owner];
            if (act == "bar")
            {
                game.Start(life.Clock());
                return null;
            }
            string how = game.Stop(SkillGame.BarOf(act), life.Clock());
            if (!game.Done)
            {
                return how;
            }
            exams.Remove(player.owner);
            life.GoTo("hospital");
            if (game.Skill < ExamNeeded)
            {
                return how + " Not good enough: " + Mathf.RoundToInt(game.Skill * 100f) + " of 100, you need " + Mathf.RoundToInt(ExamNeeded * 100f) + ". You can try again.";
            }
            DoctorPaper p = PaperOf(player.owner);
            p.passedAt = life.Now();
            Keep(p);
            return "You passed with " + Mathf.RoundToInt(game.Skill * 100f) + " of 100!";
        }

        private string MyJob(LifePlayer player)
        {
            return life.HasJob(player.owner, Jobs.Chief) ? Jobs.Chief : life.HasJob(player.owner, Jobs.Doctor) ? Jobs.Doctor : null;
        }

        private MenuPage LockerPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Lockers of the hospital" };
            string job = MyJob(player);
            if (job == null)
            {
                page.text = "Only for people who work here. Ask at the reception.";
                return page;
            }
            if (player.duty != job)
            {
                page.text = "Put on your white coat and start your work.";
                return page.Button("Start work", "start");
            }
            page.text = "At work today: " + life.MinutesToday(player.owner, job) + " minutes. Pay for today so far: " + Money.Format(PayFor(player.owner, job, DutchTime.Day(life.Now())))
                + ", from " + life.config.jobs.minutes_needed + " minutes on.";
            page.Line("Patients are in the ward and the treatment rooms. An emergency in town shows on your screen: take an ambulance.");
            page.Button("Put an ambulance in front of the door", "ambulance");
            return page.Button("Stop work", "stop");
        }

        private string LockerAct(LifePlayer player, string act)
        {
            string job = MyJob(player);
            if (job == null)
            {
                return null;
            }
            switch (act)
            {
                case "start": return life.ClockIn(player, job);
                case "stop":
                    DropPatients(player);
                    return player.duty == job ? life.ClockOut(player) : null;
                case "ambulance": return AtWork(player) ? BringAmbulance() : null;
                default: return null;
            }
        }

        private MenuPage OfficePage(LifePlayer player, string arg)
        {
            long chief = Chief();
            MenuPage page = new MenuPage { title = "Chief of the hospital" };
            if (chief != player.owner)
            {
                page.text = chief == 0 ? "The hospital has no chief now." : life.NameOf(chief) + " is the chief of the hospital and decides who works here.";
                return page;
            }
            DoctorPaper mine = PaperOf(chief);
            page.text = "Your pay: " + Money.Format(PayFor(chief, Jobs.Chief, string.Empty)) + " a day. It grows with every day you work, up to " + Money.Format(Rules.chief_most_cents)
                + ". Days as chief: " + mine.chiefDays + ".";
            foreach (DoctorPaper p in papers.Values)
            {
                if (p.askedAt.HasValue)
                {
                    page.Line(life.NameOf(p.owner) + " wants to work here.");
                    page.Button("Hire " + life.NameOf(p.owner), "hire " + p.owner);
                    page.Button("Say no to " + life.NameOf(p.owner), "refuse " + p.owner, true);
                }
            }
            List<long> doctors = life.With(Jobs.Doctor);
            page.Line(doctors.Count == 0 ? "No doctors work here yet." : "Doctors:");
            for (int i = 0; i < doctors.Count; i++)
            {
                DoctorPaper p = PaperOf(doctors[i]);
                page.Button("Let go: " + life.NameOf(doctors[i]) + " (" + p.days + " days, last: " + (p.lastDay.Length > 0 ? p.lastDay : "never") + ")", "fire " + doctors[i], true);
            }
            return page.Button("Stop as chief and become a doctor again", "resign", true);
        }

        private string OfficeAct(LifePlayer player, string act)
        {
            if (Chief() != player.owner)
            {
                return null;
            }
            if (act == "resign")
            {
                NoLongerChief(player.owner);
                return "You are a doctor again.";
            }
            string[] parts = act.Split(' ');
            if (parts.Length != 2 || !long.TryParse(parts[1], out long owner))
            {
                return null;
            }
            DoctorPaper p = PaperOf(owner);
            if (parts[0] == "fire" && life.HasJob(owner, Jobs.Doctor))
            {
                StopJob(owner, Jobs.Doctor);
                life.TellOwner(owner, "You do not work in the hospital any more.");
                return life.NameOf(owner) + " does not work here any more.";
            }
            if (!p.askedAt.HasValue)
            {
                return null;
            }
            if (parts[0] == "refuse")
            {
                p.askedAt = null;
                Keep(p);
                life.TellOwner(owner, "The chief of the hospital said no this time.");
                return "You said no.";
            }
            if (life.GovernmentJob(owner) != null)
            {
                return "They have another government job now.";
            }
            Hire(owner);
            life.TellOwner(owner, "You are hired as a doctor! Your work clothes are in the lockers of the hospital.");
            return "Hired.";
        }

        private void NoLongerChief(long owner)
        {
            StopJob(owner, Jobs.Chief);
            DoctorPaper p = PaperOf(owner);
            p.chiefSince = null;
            p.chiefDays = 0;
            Keep(p);
            life.PutInJob(owner, Jobs.Find(Jobs.Doctor));
        }

        /// <summary>A chief who never comes makes room for somebody else.</summary>
        private void StaffSecond()
        {
            if ((staffIn -= 1f) > 0f)
            {
                return;
            }
            staffIn = 60f;
            CheckAmbulances();
            long chief = Chief();
            DoctorPaper p = chief != 0 ? PaperOf(chief) : null;
            if (p == null || string.CompareOrdinal(p.lastDay, DutchTime.Day(life.Now().AddDays(-Rules.chief_absent_days))) >= 0)
            {
                return;
            }
            NoLongerChief(chief);
            life.TellOwner(chief, "You did not work for a long time, so the hospital looks for a new chief. You are a doctor again.");
            LifeWorld.Log(life.NameOf(chief) + " is no longer chief of the hospital: too long away.");
        }
    }
}
