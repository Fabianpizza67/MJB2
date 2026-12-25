using CityGame.Core.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>The police lose sight of a driver: they search around that place with more than one car, find who comes back, and give up on who hides.</summary>
    public static class SelfTestsTownSearch
    {
        public static void Run()
        {
            using (TownRig t = TownRig.Make())
            {
                if (t != null)
                {
                    t.rig.Join(LifeRig.Ann);
                    t.Town.Prepare();
                    t.rig.life.config.law.new_player_minutes = 0;
                    t.Town.Rules.people_percent = 0;
                    t.Town.Rules.traffic_percent = 0;
                    t.Town.LookForPlayers = list => list.Add(TownRig.Eye(LifeRig.Ann, t.rig.places[LifeRig.Ann], 0f, 16f / 9f));
                    string corner = null;
                    t.rig.life.Changed += (owner, view) => corner = owner == 1 && view == LifeView.Task ? t.rig.life.TaskOf(1).text : corner;
                    Searched(t);
                    SelfTests.Check(corner != null && t.Town.CaseOf(LifeRig.Ann) == null && !corner.Contains("olice"), "search: when it is over the corner of the screen is told so: " + corner);
                }
            }
        }

        private static void Pass(TownRig t, float seconds, System.Func<bool> until = null)
        {
            for (float s = 0f; s < seconds && (until == null || !until()); s += TownRig.Step)
            {
                t.clock += TownRig.Step;
                t.Town.Frame(TownRig.Step);
            }
        }

        private static void Searched(TownRig t)
        {
            TownWorld town = t.Town;
            Vector3 seen = new Vector3(190f, 0.05f, 13f);
            Vector3 hidden = new Vector3(-1500f, 0.15f, -1500f);
            Vector3 at = seen;
            t.rig.places[LifeRig.Ann] = at;
            TownAgent officer = town.PutAt(TownKind.Officer, seen);
            TownAgent car = town.PutAt(TownKind.PoliceCar, seen);
            SelfTests.Check(officer != null && car != null, "search: an officer and a car");
            town.LookForMovers = list => list.Add(new TownMover { at = at, velocity = Vector3.zero, speed = 0f, halfWidth = 0.9f, halfLength = 2.2f, driver = LifeRig.Ann });
            Pass(t, 0.2f);
            t.rig.life.TownCrime("robbery", officer.now.at + officer.Forward * 4f, 1, "test");
            TownCase c = town.CaseOf(LifeRig.Ann);
            SelfTests.Check(c != null && c.step == CaseStep.Chase, "search: a chase begins");
            if (c == null)
            {
                return;
            }
            Pass(t, 1f);
            at = hidden;
            t.rig.places[LifeRig.Ann] = at;
            float furthest = 0f;
            float moved = 0f;
            int cars = 0;
            for (float s = 0f; s < 60f && town.CaseOf(LifeRig.Ann) == c; s += 0.5f)
            {
                Pass(t, 0.5f);
                cars = Mathf.Max(cars, c.units.Count);
                foreach (TownAgent u in c.units)
                {
                    if (u.chase != null && s > 20f)
                    {
                        furthest = Mathf.Max(furthest, Vector3.Distance(u.now.at, c.lastPlace));
                        moved += u.now.speed * 0.5f;
                    }
                }
            }
            SelfTests.Check(town.CaseOf(LifeRig.Ann) == c && c.searching, "search: a minute later they still search");
            SelfTests.Check(cars > 1, "search: others come to help, " + cars + " units");
            SelfTests.Check(moved > 100f && furthest > 30f && furthest < 450f, "search: they drive around the area, " + (int)moved + " m, up to " + (int)furthest + " m away");
            TownAgent near = c.units.Find(u => u.chase != null);
            SelfTests.Check(near != null, "search: a car is there");
            if (near == null)
            {
                return;
            }
            at = near.now.at + near.Forward * 9f;
            t.rig.places[LifeRig.Ann] = at;
            Pass(t, 0.6f);
            SelfTests.Check(!c.searching && t.rig.told.Exists(s => s.Contains("see you again")), "search: who shows up again is chased again");
            at = hidden;
            t.rig.places[LifeRig.Ann] = at;
            Pass(t, 150f, () => town.CaseOf(LifeRig.Ann) == null);
            SelfTests.Check(town.CaseOf(LifeRig.Ann) == null && !t.rig.life.IsDetained(1) && t.rig.told.Exists(s => s.Contains("lost you")), "search: who hides long enough gets away");
            town.Clear();
            LeavesTheGame(t, seen);
        }

        /// <summary>Whoever closes the game in the middle of a chase is still searched for when they come back.</summary>
        private static void LeavesTheGame(TownRig t, Vector3 seen)
        {
            TownWorld town = t.Town;
            town.LookForMovers = list => { };
            t.rig.life.Admin("test", "release", new System.Collections.Generic.List<string> { "Ann" });
            t.clock += 700d;
            t.rig.places[LifeRig.Ann] = seen;
            TownAgent officer = town.PutAt(TownKind.Officer, seen);
            Pass(t, 0.2f);
            t.rig.life.TownCrime("robbery", officer.now.at + officer.Forward * 4f, 1, "test");
            SelfTests.Check(town.CaseOf(LifeRig.Ann) != null, "search: another chase");
            t.rig.life.Leave(LifeRig.Ann);
            Pass(t, 1f);
            SelfTests.Check(town.CaseOf(LifeRig.Ann) == null, "search: they left the game");
            town.Clear();
            t.rig.Join(LifeRig.Ann);
            officer = town.PutAt(TownKind.Officer, seen);
            t.rig.places[LifeRig.Ann] = officer.now.at + officer.Forward * 5f;
            Pass(t, 5f, () => town.CaseOf(LifeRig.Ann) != null);
            SelfTests.Check(town.CaseOf(LifeRig.Ann) != null, "search: back in the game, and an officer knows them");
            town.Clear();
        }
    }
}
