using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Haulage
{
    /// <summary>The truck licence: a short course and a driving test with a trailer, at the desk of the driving school.</summary>
    public sealed partial class HaulWorld
    {
        public sealed class TruckLicence
        {
            public DateTime? course;
            public DateTime? issued;
            public DateTime? revoked;

            public bool Valid => issued.HasValue && !revoked.HasValue;
        }

        private static readonly string[] Lessons =
        {
            "A truck with a trailer needs much more road to stop. Full it takes almost twice as long as empty. Brake early and gently.",
            "The trailer cuts the corner. Drive on past the bend before you turn, and look in the mirrors where its wheels go.",
            "Coupling: stand straight in front of the trailer, back up slowly until the plate is under its front, stand still and press the coupling key.",
            "Reversing: steer left and the back of the trailer goes right. Small movements, slowly. Is it going wrong? Drive forward a little and start again.",
            "Weight is on the papers. Too heavy is dangerous and costs a fine, also at the scales in the road.",
            "Food has to stay cold: cooling on, back doors closed. Tie the load down in your head: a hard bump breaks it.",
            "Uncoupling: stand still, set the handbrake, and press the coupling key. The trailer stands on its legs."
        };

        private readonly Dictionary<long, TruckLicence> licences = new Dictionary<long, TruckLicence>();

        private void LoadLicences(LifeData data)
        {
            foreach (LifeRow r in data.Rows(HaulTables.Licences))
            {
                licences[r.Long(0)] = new TruckLicence { course = r.Time(1), issued = r.Time(2), revoked = r.Time(3) };
            }
            LoadTests(data);
        }

        public bool HasLicence(long owner)
        {
            return licences.TryGetValue(owner, out TruckLicence l) && l.Valid;
        }

        /// <summary>One line for the police.</summary>
        public string LicenceLine(long owner)
        {
            return licences.TryGetValue(owner, out TruckLicence l) && l.Valid ? "Truck licence since " + DutchTime.FromUtc(l.issued.Value).ToString("d MMM yyyy", CultureInfo.InvariantCulture) + "."
                : l != null && l.revoked.HasValue ? "NO truck licence: it was taken away." : "NO truck licence.";
        }

        private TruckLicence LicenceOf(long owner)
        {
            if (!licences.TryGetValue(owner, out TruckLicence l))
            {
                licences[owner] = l = new TruckLicence();
            }
            return l;
        }

        private static void Write(LifeChange change, long owner, TruckLicence l)
        {
            change.Write(HaulTables.Licences, owner, l.course, l.issued, l.revoked);
        }

        private void GiveLicence(long owner, LifeChange change)
        {
            TruckLicence l = LicenceOf(owner);
            l.course = l.course ?? life.Now();
            l.issued = life.Now();
            l.revoked = null;
            Write(change, owner, l);
        }

        // ---------------------------------------------------------------- the desk

        private void AddLicenceMenus()
        {
            life.AddMenu("truckschool", AtSchool, SchoolPage, SchoolAct);
            life.AddMenu("trucklessons", AtSchool, LessonsPage, (p, a, act, typed) =>
            {
                life.GoTo("truckschool");
                return null;
            });
            life.AddMenu("truckcheck", (p, a) => WhyNoCheck(p, Plate(a)), CheckPage, CheckAct);
        }

        private string AtSchool(LifePlayer player, string arg)
        {
            return life.CanReach(player.client, DeskKind.DrivingSchool) ? life.Blocked(player.client) : "Walk up to the desk of the driving school first.";
        }

        private MenuPage LessonsPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Driving a truck" };
            for (int i = 0; i < Lessons.Length; i++)
            {
                page.Line(Lessons[i]);
            }
            return page.Button("Back", "back");
        }

        private MenuPage SchoolPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Truck licence" };
            licences.TryGetValue(player.owner, out TruckLicence l);
            if (HasLicence(player.owner))
            {
                page.text = "You have a truck licence. Freight jobs hang on the board of the harbour office.";
                return page.Button("Read the lessons again", "lessons").Button("Back", "school");
            }
            page.text = "For trucks with a trailer, and for the freight jobs of the harbour. A short course, then a driving test on the truck yard and the road.";
            if (!life.Cars.HasLicence(player.owner))
            {
                return page.Line("First you need a normal driving licence.").Button("Back", "school");
            }
            if (TestOf(player.owner) != null)
            {
                return page.Line("Your test is going on. The truck waits on the truck yard at the harbour.").Button("Stop the test", "stop", true).Button("Back", "school");
            }
            page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "with");
            if (l == null || !l.course.HasValue)
            {
                page.Line("Step 1: the course.");
                return page.Button("Take the course   " + Money.Format(Rules.course_cents), "course", true).Button("Back", "school");
            }
            page.Button("Read the lessons", "lessons");
            page.Line("Step 2: the driving test. Couple the trailer, a round over the road, back the trailer into its place, and uncouple it. " + Rules.test_minor_faults
                + " small mistakes are fine. The truck stands on the truck yard at the harbour.");
            return page.Button("Start the driving test   " + Money.Format(Rules.test_cents), "test", true).Button("Back", "school");
        }

        private string SchoolAct(LifePlayer player, string arg, string act, string typed)
        {
            switch (act)
            {
                case "with":
                    player.payCash = !player.payCash;
                    return null;
                case "lessons":
                    life.GoTo("trucklessons");
                    return null;
                case "school":
                    life.GoTo("school");
                    return null;
                case "course": return TakeCourse(player);
                case "test": return StartTest(player);
                case "stop":
                    TestOf(player.owner)?.test.Fail("You stopped.");
                    return null;
                default: return null;
            }
        }

        public string TakeCourse(LifePlayer player)
        {
            TruckLicence l = LicenceOf(player.owner);
            if (l.course.HasValue || l.Valid || !life.Cars.HasLicence(player.owner))
            {
                return life.Cars.HasLicence(player.owner) ? "You took the course already." : "First you need a normal driving licence.";
            }
            LifeChange change = new LifeChange();
            string no = life.Cars.PayTown(player, Rules.course_cents, "driving school", "Truck course", change);
            if (no != null)
            {
                return no;
            }
            l.course = life.Now();
            l.revoked = null;
            Write(change, player.owner, l);
            life.Store(change);
            life.GoTo("trucklessons");
            return "Welcome! Read this, then do the driving test.";
        }
    }
}
