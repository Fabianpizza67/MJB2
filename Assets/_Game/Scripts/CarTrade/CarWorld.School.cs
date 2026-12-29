using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.CarTrade
{
    /// <summary>Who followed the course, passed the theory and has a driving licence, and the desk of the driving school with the theory exam.</summary>
    public sealed partial class CarWorld
    {
        public sealed class Licence
        {
            public DateTime? course;
            public DateTime? theory;
            public DateTime? issued;
            public DateTime? revoked;

            public bool Valid => issued.HasValue && !revoked.HasValue;
        }

        private readonly Dictionary<long, Licence> licences = new Dictionary<long, Licence>();
        private readonly Dictionary<long, TheoryExam> exams = new Dictionary<long, TheoryExam>();
        private readonly System.Random random = new System.Random();

        private void LoadLicences(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.Licences))
            {
                licences[r.Long(0)] = new Licence { course = r.Time(1), theory = r.Time(2), issued = r.Time(3), revoked = r.Time(4) };
            }
            LoadTests(data);
        }

        public bool HasLicence(long owner)
        {
            return licences.TryGetValue(owner, out Licence l) && l.Valid;
        }

        /// <summary>When the licence was given, or null without one.</summary>
        public DateTime? LicenceSince(long owner)
        {
            return licences.TryGetValue(owner, out Licence l) && l.Valid ? l.issued : null;
        }

        /// <summary>One line for the tablet of the police.</summary>
        public string LicenceLine(long owner)
        {
            DateTime? since = LicenceSince(owner);
            return since.HasValue ? "Driving licence since " + DutchTime.FromUtc(since.Value).ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture) + "."
                : licences.TryGetValue(owner, out Licence l) && l.revoked.HasValue ? "NO driving licence: it was taken away." : "NO driving licence.";
        }

        private Licence LicenceOf(long owner)
        {
            if (!licences.TryGetValue(owner, out Licence l))
            {
                l = new Licence();
                licences.Add(owner, l);
            }
            return l;
        }

        private static void Write(LifeChange change, long owner, Licence l)
        {
            change.Write(LifeTables.Licences, owner, l.course, l.theory, l.issued, l.revoked);
        }

        public void GiveLicence(long owner, LifeChange change)
        {
            Licence l = LicenceOf(owner);
            l.course = l.course ?? life.Now();
            l.theory = l.theory ?? life.Now();
            l.issued = life.Now();
            l.revoked = null;
            Write(change, owner, l);
        }

        /// <summary>Gone, and the course has to be done again.</summary>
        public void TakeLicence(long owner)
        {
            Licence l = LicenceOf(owner);
            l.course = null;
            l.theory = null;
            l.issued = null;
            l.revoked = life.Now();
            LifeChange change = new LifeChange();
            Write(change, owner, l);
            life.Store(change);
        }

        // ---------------------------------------------------------------- the desk

        private void AddSchoolMenus()
        {
            life.AddMenu("school", AtSchool, SchoolPage, SchoolAct);
            life.AddMenu("lessons", AtSchool, LessonsPage, (p, a, act, typed) => Go("school"));
            life.AddMenu("theory", AtSchool, TheoryPage, TheoryAct);
        }

        private string Go(string page)
        {
            life.GoTo(page);
            return null;
        }

        private string AtSchool(LifePlayer player, string arg)
        {
            return life.CanReach(player.client, DeskKind.DrivingSchool) ? life.Blocked(player.client) : "Walk up to the desk of the driving school first.";
        }

        private MenuPage SchoolPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Driving school" };
            licences.TryGetValue(player.owner, out Licence l);
            if (HasLicence(player.owner))
            {
                page.text = "You have a driving licence. It is on your ID card.";
                return page.Button("Read the rules again", "lessons").Button("Truck licence", "truck");
            }
            page.Button("Truck licence", "truck");
            page.text = "A driving licence in three steps: the course, the theory test and the driving test.";
            if (TestOf(player.owner) != null)
            {
                return page.Line("Your driving test is going on. The car waits in the car park across the street.").Button("Stop the test", "stop", true);
            }
            if (l == null || !l.course.HasValue)
            {
                page.Line("Step 1: the course, with as many theory tests as you need.");
                page.Button(PayWith(player), "with");
                return page.Button("Take the course   " + Money.Format(Rules.course_cents), "course", true);
            }
            page.Button("Read the rules", "lessons");
            if (!l.theory.HasValue)
            {
                int count = Math.Min(Rules.theory_questions, DrivingSchool.Current.questions.Length);
                page.Line("Step 2: the theory test. " + count + " questions, " + Rules.RightAnswersNeeded(count) + " have to be right. You can try as often as you like.");
                return page.Button("Start the theory test", "theory");
            }
            page.Line("Step 3: the driving test, about five minutes. The examiner sits next to you. Follow the marker. " + Rules.test_minor_faults + " small mistakes are fine. "
                + "A red light, hitting somebody, driving much too fast, a badly damaged car or leaving the route ends it.");
            page.Button(PayWith(player), "with");
            return page.Button("Start the driving test   " + Money.Format(Rules.test_cents), "test", true);
        }

        private string SchoolAct(LifePlayer player, string arg, string act, string typed)
        {
            switch (act)
            {
                case "with":
                    player.payCash = !player.payCash;
                    return null;
                case "lessons": return Go("lessons");
                case "truck": return Go("truckschool");
                case "course": return TakeCourse(player);
                case "theory": return StartTheory(player);
                case "test": return StartTest(player);
                case "stop":
                    EndTestOf(player.owner, "You stopped.");
                    return null;
                default: return null;
            }
        }

        private MenuPage LessonsPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Rules of the road" };
            string[] lessons = DrivingSchool.Current.lessons;
            for (int i = 0; i < lessons.Length; i++)
            {
                page.Line(lessons[i]);
            }
            return page.Button("Back", "back");
        }

        public string TakeCourse(LifePlayer player)
        {
            Licence l = LicenceOf(player.owner);
            if (l.course.HasValue || l.Valid)
            {
                return "You took the course already.";
            }
            LifeChange change = new LifeChange();
            string no = PayTown(player, Rules.course_cents, "driving school", "Driving course", change);
            if (no != null)
            {
                return no;
            }
            l.course = life.Now();
            Write(change, player.owner, l);
            life.Store(change);
            return "Welcome! Read the rules, then do the theory test.";
        }

        public string StartTheory(LifePlayer player)
        {
            Licence l = LicenceOf(player.owner);
            if (!l.course.HasValue || l.theory.HasValue)
            {
                return l.theory.HasValue ? "You passed the theory test already." : "Take the course first.";
            }
            exams[player.owner] = new TheoryExam(DrivingSchool.Current, Rules.theory_questions, random);
            return Go("theory");
        }

        /// <summary>The theory test somebody is doing, or null.</summary>
        public TheoryExam ExamOf(long owner)
        {
            return exams.TryGetValue(owner, out TheoryExam exam) ? exam : null;
        }

        private MenuPage TheoryPage(LifePlayer player, string arg)
        {
            TheoryExam exam = ExamOf(player.owner);
            MenuPage page = new MenuPage { title = "Theory test" };
            if (exam == null)
            {
                return page.Line("There is no test going on.").Button("Back", "back");
            }
            page.title = "Theory test, question " + (exam.At + 1) + " of " + exam.Count;
            page.text = exam.Question;
            for (int i = 0; i < exam.Answers; i++)
            {
                // The number of the question is in the act, so a second click cannot answer the next one.
                page.Button(exam.Answer(i), "a " + exam.At + " " + i);
            }
            return page;
        }

        private string TheoryAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = act.Split(' ');
            if (parts.Length != 3 || !NumberOf(parts[1], out long question) || !NumberOf(parts[2], out long answer))
            {
                return Go("school");
            }
            return AnswerTheory(player, (int)Math.Min(question, 1000), (int)Math.Min(answer, 1000));
        }

        public string AnswerTheory(LifePlayer player, int question, int answer)
        {
            TheoryExam exam = ExamOf(player.owner);
            if (exam == null || exam.At != question || !exam.Give(answer) || !exam.Done)
            {
                return null;
            }
            exams.Remove(player.owner);
            life.GoTo("school");
            int needed = Rules.RightAnswersNeeded(exam.Count);
            string score = exam.Right + " of " + exam.Count + " right";
            if (exam.Right < needed)
            {
                return "Not passed: " + score + ", you need " + needed + ". Read the rules and try again.";
            }
            Licence l = LicenceOf(player.owner);
            l.theory = life.Now();
            LifeChange change = new LifeChange();
            Write(change, player.owner, l);
            life.Store(change);
            return "Passed! " + score + ". Now the driving test.";
        }
    }
}
