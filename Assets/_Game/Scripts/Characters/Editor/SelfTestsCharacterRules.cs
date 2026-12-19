using System;
using System.Collections.Generic;
using CityGame.Core.EditorTools;

namespace CityGame.Characters.EditorTools
{
    /// <summary>Self-tests of the pure character rules: names and the bad-word filter, citizen numbers, looks and settings.</summary>
    public static class SelfTestsCharacterRules
    {
        public static void Run()
        {
            Names();
            Filter();
            Citizens();
            Looks();
            Settings();
        }

        private static void Names()
        {
            NameFilter filter = NameFilter.FromResources();
            string[] good = { "Jan", "Anne-Marie", "D'Angelo", "Van der Berg", "Zoë", "José", "Łukasz", "Ødegaard", "Nguyễn", "Αλέξανδρος", "Мария", "李", "李小龍",
                "Ng", "O'Neill", "Jean-Luc", "Ïsa", "Cassandra", "Sussex", "Dickens", "Eikelboom", "Ana Lucía" };
            for (int i = 0; i < good.Length; i++)
            {
                string problem = NameRules.Check(good[i], "Name", filter);
                if (good[i] == "李")
                {
                    SelfTests.Check(problem != null, "names: one character is too short (" + good[i] + ")");
                    continue;
                }
                SelfTests.Check(problem == null, "names: '" + good[i] + "' is allowed (" + problem + ")");
            }
            string[] bad =
            {
                "", "J", "Abcdefghijklmnopqrstu", " Jan", "Jan ", "Jan  Piet", "Jan3", "R2D2", "Jan!", "Jan_Piet", "-Jan", "Jan-", "Jan--Piet", "Jan '",
                "'Jan", "Jan.", "Jan@", "Jan\tPiet", "😀Jan", "Kanker", "FUCK", "Kut", "Hitler", "Shit-Head", "Lul", "Sl3t"
            };
            for (int i = 0; i < bad.Length; i++)
            {
                SelfTests.Check(NameRules.Check(bad[i], "Name", filter) != null, "names: '" + bad[i] + "' is refused");
            }
            SelfTests.Check(NameRules.Check("Abcdefghijklmnopqrst", "Name", filter) == null, "names: exactly 20 letters is allowed");
            SelfTests.Check(NameRules.Check("Jo", "Name", filter) == null, "names: exactly 2 letters is allowed");
            SelfTests.Check(NameRules.Check("Zoë", "Name", filter) != null, "names: decomposed text is refused (the client sends it composed)");
            SelfTests.Check(NameRules.Tidy("  Zoë ") == "Zoë", "names: Tidy trims and composes");
            SelfTests.Check(NameRules.CheckFull("Kan", "Ker", filter) != null, "names: a bad word split over first and last name is refused");
            SelfTests.Check(NameRules.CheckFull("Jan", "Jansen", filter) == null, "names: an ordinary full name is allowed");
        }

        private static void Filter()
        {
            NameFilter filter = new NameFilter("# test list\n*kanker\n*fucker\nkut\nass\nnazi\n");
            SelfTests.Check(filter.Count == 5, "filter: list read with comments skipped");
            string[] caught = { "kanker", "KANKER", "k4nk3r", "kaaannnkkkeeer", "Kán-kér", "xxkankerxx", "f.u.c.k.e.r", "phucker", "fuuucker", "kut", "KUT", "Jan Kut", "k u t",
                "@ss", "4ss", "n4z1", "Nazi" };
            for (int i = 0; i < caught.Length; i++)
            {
                SelfTests.Check(filter.IsBad(caught[i]), "filter: catches '" + caught[i] + "'");
            }
            string[] clean = { "Cassandra", "Kutlu", "Nazir", "Assen", "Jan", "Bass", "Passchier", "Kantoor" };
            for (int i = 0; i < clean.Length; i++)
            {
                SelfTests.Check(!filter.IsBad(clean[i]), "filter: leaves '" + clean[i] + "' alone");
            }
            SelfTests.Check(NameFilter.Simplify("Ph1ll1p") == "filip", "filter: leetspeak and ph are undone");
            NameFilter real = NameFilter.FromResources();
            SelfTests.Check(real.Count > 50, "filter: Resources/NameFilter.txt has Dutch and English words (" + real.Count + ")");
            SelfTests.Check(real.IsBad("Klootzak") && real.IsBad("Motherfucker") && real.IsBad("Tyfus") && real.IsBad("Bitch"), "filter: the real list catches basic Dutch and English words");
        }

        private static void Citizens()
        {
            Random random = new Random(7);
            HashSet<string> used = new HashSet<string>();
            bool allGood = true;
            for (int i = 0; i < 5000; i++)
            {
                string number = CitizenNumbers.Generate(random, used.Contains);
                allGood &= number != null && CitizenNumbers.IsWellFormed(number) && !CitizenNumbers.PassesElfproef(number) && used.Add(number);
            }
            SelfTests.Check(allGood && used.Count == 5000, "citizen numbers: 5000 numbers, all 9 digits, all different, none a possible real BSN");

            // Collision: the first draws of a fixed seed are "taken", so the generator must retry and return the next free one.
            Random first = new Random(11);
            HashSet<string> taken = new HashSet<string>();
            for (int i = 0; i < 3; i++)
            {
                taken.Add(CitizenNumbers.Generate(first, n => false));
            }
            int asked = 0;
            string retried = CitizenNumbers.Generate(new Random(11), n => { asked++; return taken.Contains(n); });
            SelfTests.Check(retried != null && !taken.Contains(retried) && asked == 4, "citizen numbers: on a collision a new number is drawn (" + asked + " draws)");
            SelfTests.Check(CitizenNumbers.Generate(new Random(1), n => true, 20) == null, "citizen numbers: gives up after the given number of tries");
            SelfTests.Check(CitizenNumbers.PassesElfproef("111222333") && !CitizenNumbers.PassesElfproef("111222334"), "citizen numbers: elfproef is computed right");
            SelfTests.Check(!CitizenNumbers.IsWellFormed("012345678") && !CitizenNumbers.IsWellFormed("12345678") && !CitizenNumbers.IsWellFormed("12345678a"),
                "citizen numbers: wrong forms are recognised");
            SelfTests.Check(CitizenNumbers.Format("123456789") == "123 456 789", "citizen numbers: shown in groups of three");
        }

        private static void Looks()
        {
            SelfTests.Check(AppearanceRules.Check(CharacterLooks.Default) == null, "looks: the default is valid");
            Random random = new Random(3);
            bool allValid = true;
            for (int i = 0; i < 500; i++)
            {
                CharacterLooks looks = CharacterService.RandomLooks(random);
                allValid &= AppearanceRules.Check(looks) == null && CharacterLooks.Unpack(looks.PackBody(), looks.PackOutfit(), looks.uniform, looks.width).Equals(looks);
            }
            SelfTests.Check(allValid, "looks: 500 random looks are valid and survive packing");
            CharacterLooks[] wrong = new CharacterLooks[14];
            for (int i = 0; i < wrong.Length; i++)
            {
                wrong[i] = CharacterLooks.Default;
            }
            wrong[0].bodyType = 3;
            wrong[1].skinTone = 8;
            wrong[2].faceShape = 5;
            wrong[3].hairStyle = 10;
            wrong[4].hairColor = 12;
            wrong[5].eyeColor = 6;
            wrong[6].facialHair = 6;
            wrong[7].height = CharacterCatalog.HeightSteps;
            wrong[8].gender = 3;
            wrong[9].top = 1;
            wrong[10].ears = 1;
            wrong[11].uniform = 1;
            wrong[12].width = 79;
            wrong[13].width = 126;
            for (int i = 0; i < wrong.Length; i++)
            {
                SelfTests.Check(AppearanceRules.Check(wrong[i]) != null, "looks: invalid value " + i + " is refused");
            }
            CharacterLooks dressed = CharacterLooks.Default;
            dressed.uniform = 4;
            CharacterLooks chosen = CharacterLooks.Default;
            chosen.hairStyle = 7;
            chosen.top = 9;
            CharacterLooks merged = AppearanceRules.TakeChoices(dressed, chosen);
            SelfTests.Check(merged.hairStyle == 7 && merged.top == 0 && merged.uniform == 4, "looks: only choosable parts are taken from the client");
            CharacterLooks slots = default;
            slots.ReadSlots("{\"top\":0,\"bottom\":0,\"shoes\":0,\"uniform\":2}", "{\"ears\":1,\"neck\":0,\"wrist\":0,\"face\":0}");
            SelfTests.Check(slots.uniform == 2 && slots.ears == 1 && CharacterLooks.Default.AccessoriesJson().Contains("\"ears\":0"),
                "looks: clothing and accessory slots read and write as JSON");
            SelfTests.Check(Math.Abs(CharacterCatalog.HeightMetres(0) - 1.55f) < 0.001f && Math.Abs(CharacterCatalog.HeightMetres(20) - 1.95f) < 0.001f,
                "looks: height slider runs from 1.55 m to 1.95 m");
            SelfTests.Check(CharacterCatalog.HairColors.Length == CharacterCatalog.HairColorNames.Length && CharacterCatalog.SkinTones.Length == 8
                && CharacterCatalog.HairStyles.Length == 10 && CharacterCatalog.FaceShapes.Length == 5 && CharacterCatalog.BodyTypes.Length == 3,
                "looks: the catalog has the promised choices");
        }

        private static void Settings()
        {
            CharacterSettings settings = CharacterSettings.Current;
            SelfTests.Check(settings.fee_name_change_cents == 5000 && settings.fee_look_change_cents == 2500 && settings.fee_lost_id_cents == 1500
                && settings.fee_gender_change_cents == 5000 && settings.starting_money_cents == 50000, "settings: fees and starting money come from CharacterSettings.json");
            SelfTests.Check(settings.InArrivalArea(settings.ArrivalPosition), "settings: the arrival spot lies inside the arrival area");
            SelfTests.Check(!settings.InArrivalArea(new UnityEngine.Vector3(CityGame.World.MapLayout.TownHallX, 0.6f, CityGame.World.MapLayout.TownHallFrontZ - 1f)),
                "settings: the town hall counter is outside the arrival area");
            CharacterSettings broken = CharacterSettings.Parse("{ not json", false);
            SelfTests.Check(broken.fee_name_change_cents == 5000, "settings: a broken file falls back to the defaults");
            CharacterSettings negative = CharacterSettings.Parse("{\"fee_lost_id_cents\": -100}");
            SelfTests.Check(negative.fee_lost_id_cents == 0, "settings: negative fees become 0");
        }
    }
}
