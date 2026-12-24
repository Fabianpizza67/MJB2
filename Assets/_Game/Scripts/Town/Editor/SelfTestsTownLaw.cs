using CityGame.Core.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>Accidents and the police of the town, with made-up cars: who falls, who comes, who gets a fine, who is caught and who escapes.</summary>
    public static class SelfTestsTownLaw
    {
        private static readonly Vector3 Here = new Vector3(231f, 0.15f, 24f);

        public static void Run()
        {
            using (TownRig t = TownRig.Make())
            {
                if (t == null)
                {
                    return;
                }
                t.rig.Join(LifeRig.Ann, LifeRig.Bob);
                t.Town.Prepare();
                t.rig.life.config.law.new_player_minutes = 0;
                t.Town.Rules.people_percent = 0;
                t.Town.Rules.traffic_percent = 0;
                t.Town.LookForPlayers = list =>
                {
                    if (t.rig.places.TryGetValue(LifeRig.Ann, out Vector3 at))
                    {
                        list.Add(TownRig.Eye(LifeRig.Ann, at, 0f, 16f / 9f));
                    }
                };
                Accident(t);
                Caught(t);
                Escaped(t);
                Admin(t);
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

        private static void Accident(TownRig t)
        {
            TownWorld town = t.Town;
            town.Rules.police_percent = 0;
            TownAgent victim = town.PutAt(TownKind.Person, Here);
            SelfTests.Check(victim != null, "accident: somebody walks there");
            t.rig.places[LifeRig.Ann] = victim.now.at + new Vector3(3f, 0f, 0f);
            float speed = 2f;
            town.LookForMovers = list => list.Add(new TownMover { at = victim.now.at, velocity = Vector3.forward * speed, speed = speed, halfWidth = 0.9f, halfLength = 2f, driver = LifeRig.Ann });
            Pass(t, 0.3f);
            SelfTests.Check(victim.now.pose != TownPose.Down && town.Casualties == 0, "accident: a push at 7 km/h hurts nobody");
            speed = 12f;
            Pass(t, 0.3f);
            SelfTests.Check(victim.now.pose == TownPose.Down && town.Casualties == 1, "accident: 43 km/h knocks somebody down");
            SelfTests.Check(t.rig.told.Exists(s => s.Contains("You hit somebody")), "accident: the driver hears it");
            town.LookForMovers = list => { };
            bool came = false;
            bool knelt = false;
            Pass(t, 170f, () =>
            {
                for (int i = 0; i < town.Agents.Count; i++)
                {
                    came |= town.Agents[i].look.kind == TownKind.Ambulance;
                    knelt |= town.Agents[i].look.kind == TownKind.Medic && town.Agents[i].now.pose == TownPose.Kneel;
                }
                return town.Casualties == 0;
            });
            SelfTests.Check(came && knelt, "accident: an ambulance comes (" + came + ") and a medic helps (" + knelt + ")");
            SelfTests.Check(town.Casualties == 0 && (victim.gone || victim.now.pose != TownPose.Down), "accident: nobody is left lying there");
            t.Town.Clear();
        }

        private static void Caught(TownRig t)
        {
            TownWorld town = t.Town;
            town.Rules.police_percent = 100;
            TownAgent officer = town.PutAt(TownKind.Officer, Here);
            Vector3 beside = officer.now.at + officer.Forward * 6f;
            t.rig.places[LifeRig.Ann] = beside;
            Pass(t, 0.1f);
            t.rig.life.TownCrime("assault", beside, 1, "test");
            SelfTests.Check(town.CaseOf(LifeRig.Ann) != null && town.CaseOf(LifeRig.Ann).step == CaseStep.Chase, "police: an officer who sees an assault acts");
            Pass(t, 40f, () => t.rig.life.IsDetained(1));
            SelfTests.Check(t.rig.life.IsDetained(1) && town.OpenCases == 0, "police: who stands still is arrested");
            t.rig.life.Admin("test", "release", new System.Collections.Generic.List<string> { "Ann" });
            t.Town.Clear();
        }

        private static void Escaped(TownRig t)
        {
            TownWorld town = t.Town;
            SelfTests.Check(!t.rig.life.IsDetained(1), "police: Ann is free again");
            TownAgent officer = town.PutAt(TownKind.Officer, Here);
            Vector3 beside = officer.now.at + officer.Forward * 12f;
            t.rig.places[LifeRig.Ann] = beside;
            Pass(t, 0.1f);
            t.rig.life.TownCrime("pickpocket", beside, 1, "test");
            bool chased = town.CaseOf(LifeRig.Ann) != null;
            t.rig.places[LifeRig.Ann] = new Vector3(820f, 0.15f, -330f);
            Pass(t, 60f, () => town.OpenCases == 0);
            SelfTests.Check(chased && town.OpenCases == 0 && !t.rig.life.IsDetained(1) && t.rig.told.Exists(s => s.Contains("lost you")), "police: out of sight for long enough is an escape");
            t.Town.Clear();
            // Nobody of the police near: only a witness could tell.
            town.Rules.police_percent = 0;
            t.rig.life.TownCrime("pickpocket", t.rig.places[LifeRig.Ann], 1, "test");
            SelfTests.Check(town.OpenCases == 0, "police: what nobody sees has no consequences");
        }

        private static void Admin(TownRig t)
        {
            System.Collections.Generic.List<string> none = new System.Collections.Generic.List<string>();
            string kept = null;
            TownWorld.Keep = json => kept = json;
            t.rig.life.Admin("test", "townpeople", new System.Collections.Generic.List<string> { "50" });
            t.rig.life.Admin("test", "townpause", none);
            TownWorld.Keep = null;
            SelfTests.Check(t.Town.Rules.people_percent == 50 && t.Town.Rules.paused && kept != null && kept.Contains("50"), "admin: amounts and pause are set and kept");
            t.Town.Rules.people_percent = 1;
            t.Town.Restore(kept);
            SelfTests.Check(t.Town.Rules.people_percent == 50, "admin: and come back after a restart");
            SelfTests.Check(LifeWorld.IsAdminCommand("townclear") && t.rig.life.Admin("test", "townclear", none).Contains("gone") && t.Town.Agents.Count == 0, "admin: clear takes all away");
            SelfTests.Check(t.rig.life.Admin("test", "towntraffic", new System.Collections.Generic.List<string> { "9999" }).StartsWith("Use"), "admin: a silly number is refused");
        }
    }
}
