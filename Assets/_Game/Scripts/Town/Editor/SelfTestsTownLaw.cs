using CityGame.Core.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Roads;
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
                HitByOfficer(t);
                PlayerOfficer(t);
                Escaped(t);
                Chased(t);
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

        /// <summary>The siren excuses speed, never knocking somebody down.</summary>
        private static void HitByOfficer(TownRig t)
        {
            TownWorld town = t.Town;
            town.Rules.police_percent = 100;
            // After an arrest they leave somebody alone for a minute.
            t.clock += 90d;
            LifePlayer ann = t.rig.life.Player(LifeRig.Ann);
            ann.duty = Jobs.Police;
            t.rig.life.SirenOf = id => SirenCar.Police;
            TownAgent officer = town.PutAt(TownKind.Officer, Here);
            Vector3 beside = officer.now.at + officer.Forward * 6f;
            t.rig.places[LifeRig.Ann] = beside;
            Pass(t, 0.1f);
            t.rig.life.TownCrime("shots", beside, 1, "test");
            SelfTests.Check(town.CaseOf(LifeRig.Ann) == null, "police: an officer who shoots at work is left alone");
            t.rig.life.TownCrime("hit_person", beside, 1, "test");
            SelfTests.Check(town.CaseOf(LifeRig.Ann) != null, "police: an officer who hits somebody is not, also with the siren on");
            ann.duty = string.Empty;
            t.rig.life.SirenOf = id => SirenCar.None;
            t.Town.Clear();
        }

        /// <summary>A player who is an officer gets the arrest first, but nobody stands there for ever by keeping their hands down.</summary>
        private static void PlayerOfficer(TownRig t)
        {
            TownWorld town = t.Town;
            t.rig.Join(LifeRig.Bob);
            LifePlayer bob = t.rig.life.Player(LifeRig.Bob);
            bob.duty = Jobs.Police;
            TownAgent officer = town.PutAt(TownKind.Officer, Here);
            Vector3 beside = officer.now.at + officer.Forward * 6f;
            t.rig.places[LifeRig.Ann] = beside;
            t.rig.places[LifeRig.Bob] = beside + Vector3.right * 1.5f;
            Pass(t, 0.1f);
            t.rig.life.Admin("test", "townchase", new System.Collections.Generic.List<string> { "Ann", "hit_person" });
            Pass(t, 12f, () => t.rig.life.IsDetained(1));
            SelfTests.Check(!t.rig.life.IsDetained(1) && town.OpenCases == 1, "police: the arrest is for the player officer who stands there");
            Pass(t, 40f, () => t.rig.life.IsDetained(1));
            SelfTests.Check(t.rig.life.IsDetained(1), "police: when that does not happen the town does it");
            bob.duty = string.Empty;
            t.rig.places[LifeRig.Bob] = beside + Vector3.right * 500f;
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
            Pass(t, 4f);
            t.rig.places[LifeRig.Ann] = new Vector3(-1500f, 0.15f, -1500f);
            Pass(t, 41f);
            SelfTests.Check(town.OpenCases == 1 && town.CaseOf(LifeRig.Ann).searching && t.rig.life.TaskOf(1).text.Contains("search for you"), "police: after 45 seconds out of sight they still search, and the screen says so");
            Pass(t, 90f, () => town.OpenCases == 0);
            SelfTests.Check(chased && town.OpenCases == 0 && !t.rig.life.IsDetained(1) && t.rig.told.Exists(s => s.Contains("lost you")), "police: out of sight for long enough is an escape");
            t.Town.Clear();
            // Nobody of the police near: only a witness could tell.
            town.Rules.police_percent = 0;
            t.rig.life.TownCrime("pickpocket", t.rig.places[LifeRig.Ann], 1, "test");
            SelfTests.Check(town.OpenCases == 0, "police: what nobody sees has no consequences");
        }

        /// <summary>Somebody drives off through the streets at 60 km/h and stops after a while: the police stay close, hit no wall and arrest them.</summary>
        private static void Chased(TownRig t)
        {
            TownWorld town = t.Town;
            town.Rules.police_percent = 100;
            RoadRoute route = new RoadRoute();
            SelfTests.Check(RoadGraph.City.Find(new Vector2(190f, 13f), new Vector2(560f, 13f), route), "chase: there is a way to drive");
            float metres = 0f;
            float speed = 0f;
            Vector3 at = On(route, 0f, out Vector3 way);
            t.rig.places[LifeRig.Ann] = at;
            TownAgent officer = town.PutAt(TownKind.Officer, at);
            SelfTests.Check(town.PutAt(TownKind.PoliceCar, On(route, 45f, out _)) != null, "chase: a patrol car in the same street");
            town.LookForMovers = list => list.Add(new TownMover { at = at, velocity = way * speed, speed = speed, yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, halfWidth = 0.9f, halfLength = 2.2f, driver = LifeRig.Ann });
            Pass(t, 0.2f);
            t.rig.life.TownCrime("robbery", officer.now.at + officer.Forward * 4f, 1, "test");
            TownCase c = town.CaseOf(LifeRig.Ann);
            SelfTests.Check(c != null && c.step == CaseStep.Chase, "chase: it begins");
            float nearest = float.MaxValue;
            float fastest = 0f;
            int inside = 0;
            int backup = 0;
            for (float s = 0f; s < 45f && c != null && town.CaseOf(LifeRig.Ann) != null; s += TownRig.Step)
            {
                speed = s < 30f ? Mathf.Min(16f, s * 3f) : Mathf.Max(0f, speed - 8f * TownRig.Step);
                metres += speed * TownRig.Step;
                at = On(route, metres, out way);
                t.rig.places[LifeRig.Ann] = at;
                Pass(t, TownRig.Step * 0.9f);
                foreach (TownAgent unit in c.units)
                {
                    float far = Vector3.Distance(unit.now.at, at);
                    nearest = s > 12f ? Mathf.Min(nearest, far) : nearest;
                    fastest = Mathf.Max(fastest, unit.now.speed);
                    inside += Physics.CheckSphere(unit.now.at + Vector3.up * 1.2f, 0.4f, Vehicles.VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore) ? 1 : 0;
                }
                backup = Mathf.Max(backup, c.units.Count);
            }
            SelfTests.Check(backup >= 1 && nearest < 60f, "chase: a police car comes within 60 m, " + Mathf.RoundToInt(nearest) + " m, " + backup + " cars, up to " + Mathf.RoundToInt(fastest * 3.6f) + " km/h");
            SelfTests.Check(inside == 0, "chase: they do not drive through walls (" + inside + ")");
            speed = 0f;
            Pass(t, 60f, () => t.rig.life.IsDetained(1));
            SelfTests.Check(t.rig.life.IsDetained(1), "chase: whoever stops in the end is arrested");
            town.LookForMovers = list => { };
            Pass(t, 60f);
            TownRide ride = town.RideOf(LifeRig.Ann);
            int waits = 0;
            foreach (TownAgent a in town.Agents)
            {
                waits += a.busy && (ride == null || ride.car != a && ride.leader != a) ? 1 : 0;
            }
            SelfTests.Check(town.OpenCases == 0 && waits == 0, "chase: afterwards everybody goes back to work (" + waits + " do not)");
            t.rig.life.Admin("test", "release", new System.Collections.Generic.List<string> { "Ann" });
            t.Town.Clear();
        }

        private static Vector3 On(RoadRoute route, float metres, out Vector3 way)
        {
            for (int i = 1; i < route.points.Count; i++)
            {
                float length = Vector2.Distance(route.points[i - 1], route.points[i]);
                Vector2 along = (route.points[i] - route.points[i - 1]) / Mathf.Max(0.01f, length);
                if (metres <= length || i == route.points.Count - 1)
                {
                    Vector2 p = route.points[i - 1] + along * Mathf.Min(metres, length) + new Vector2(along.y, -along.x) * TownRoads.CarOffset;
                    way = new Vector3(along.x, 0f, along.y);
                    return new Vector3(p.x, 0.02f, p.y);
                }
                metres -= length;
            }
            way = Vector3.forward;
            return Vector3.zero;
        }

        private static void Admin(TownRig t)
        {
            System.Collections.Generic.List<string> none = new System.Collections.Generic.List<string>();
            CityGame.Net.SavedTown kept = default;
            int times = 0;
            TownWorld.Keep = changed =>
            {
                kept = changed;
                times++;
            };
            t.rig.life.Admin("test", "town", none);
            SelfTests.Check(times == 0 && !t.Town.IsChanged, "admin: looking stores nothing");
            t.rig.life.Admin("test", "townpeople", new System.Collections.Generic.List<string> { "50" });
            t.rig.life.Admin("test", "townpause", none);
            TownWorld.Keep = null;
            SelfTests.Check(t.Town.Rules.people_percent == 50 && t.Town.Rules.paused && times == 2 && kept.people == 50 && kept.paused == true, "admin: amounts and pause are set and kept");
            SelfTests.Check(!kept.traffic.HasValue && !kept.police.HasValue, "admin: what was not changed is not stored");
            t.Town.Rules.people_percent = 1;
            t.Town.Rules.police_percent = 70;
            t.Town.Restore(kept);
            SelfTests.Check(t.Town.Rules.people_percent == 50 && t.Town.Rules.paused, "admin: and come back after a restart");
            SelfTests.Check(t.Town.Rules.police_percent == 70, "admin: the rest follows the config");
            t.Town.Restore(default);
            SelfTests.Check(t.Town.Rules.people_percent == 50 && !t.Town.IsChanged, "admin: nothing stored changes nothing");
            SelfTests.Check(LifeWorld.IsAdminCommand("townclear") && t.rig.life.Admin("test", "townclear", none).Contains("gone") && t.Town.Agents.Count == 0, "admin: clear takes all away");
            SelfTests.Check(t.rig.life.Admin("test", "towntraffic", new System.Collections.Generic.List<string> { "9999" }).StartsWith("Use"), "admin: a silly number is refused");
        }
    }
}
