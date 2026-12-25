using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>How much police comes for what, that it never appears near a player, that officers jump out and get back in, and the dog, the helicopter and the road blocks.</summary>
    public static class SelfTestsTownForce
    {
        private static readonly Vector3 Start = new Vector3(231f, 0.05f, 13f);
        private static readonly HashSet<TownAgent> known = new HashSet<TownAgent>();
        private static Vector3 at;
        private static Vector3 velocity;
        private static bool drives;
        private static float nearestNew;
        private static int visibleNew;

        public static void Run()
        {
            Rules();
            using (TownRig t = TownRig.Make())
            {
                if (t == null)
                {
                    return;
                }
                t.rig.Join(LifeRig.Ann);
                t.Town.Prepare();
                t.rig.life.config.law.new_player_minutes = 0;
                t.Town.Rules.people_percent = 0;
                t.Town.Rules.traffic_percent = 0;
                t.Town.Rules.police_percent = 100;
                t.Town.LookForPlayers = list =>
                {
                    TownWatcher eye = TownRig.Eye(LifeRig.Ann, at, 0f, 16f / 9f);
                    eye.rides = drives;
                    list.Add(eye);
                };
                t.Town.LookForMovers = list =>
                {
                    if (drives)
                    {
                        list.Add(new TownMover { at = at, velocity = velocity, speed = velocity.magnitude, yaw = velocity.sqrMagnitude > 0.1f ? Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg : 90f, halfWidth = 0.9f, halfLength = 2.2f, driver = LifeRig.Ann });
                    }
                };
                known.Clear();
                nearestNew = float.MaxValue;
                visibleNew = 0;
                t.Town.Rules.police_dogs = 0;
                OnFootThenAway(t);
                t.Town.Rules.police_dogs = 1;
                Dog(t);
                KeepsRunning(t);
                SelfTests.Check(nearestNew > 68f && visibleNew == 0, "force: police appeared at least " + Mathf.RoundToInt(nearestNew) + " m from the player, " + visibleNew + " times in view");
            }
        }

        private static void Rules()
        {
            SelfTests.Check(PoliceForce.First(PoliceForce.Level("speeding")) == 1 && PoliceForce.Cars(1, 200f, 6) <= 3 && PoliceForce.Cars(1, 45f, 6) == 2, "force: speeding is one car, two when they run");
            SelfTests.Check(PoliceForce.First(PoliceForce.Level("hit_person")) == 3 && PoliceForce.Cars(3, 45f, 6) == 4, "force: hitting somebody is three cars, then four");
            SelfTests.Check(PoliceForce.First(PoliceForce.Level("robbery")) == 4 && PoliceForce.Cars(4, 900f, 6) == 6 && PoliceForce.Cars(4, 900f, 3) == 3, "force: a robbery four at once, and never more than the most");
            SelfTests.Check(!PoliceForce.Dog(1, 999f) && !PoliceForce.Helicopter(2, 999f) && !PoliceForce.Spikes(1, 999f), "force: no dog, helicopter or nails for something small");
            TownMover car = new TownMover { at = Vector3.zero, yaw = 0f, halfWidth = 0.9f, halfLength = 2.2f };
            SelfTests.Check(TownWorld.WheelsOn(car, new Vector3(0f, 0f, 1.36f), 0f, 0f) == 3 && TownWorld.WheelsOn(car, new Vector3(0f, 0f, -1.36f), 180f, 0f) == 12, "force: a strip under the front wheels, and under the rear wheels");
            SelfTests.Check(TownWorld.WheelsOn(car, new Vector3(2.2f, 0f, 1.36f), 0f, 0f) == 2 && TownWorld.WheelsOn(car, new Vector3(4f, 0f, 1.36f), 0f, 0f) == 0, "force: half on it, and beside it");
        }

        private static void Pass(TownRig t, float seconds, System.Func<bool> until = null)
        {
            for (float s = 0f; s < seconds && (until == null || !until()); s += TownRig.Step)
            {
                t.clock += TownRig.Step;
                at += velocity * TownRig.Step;
                t.rig.places[LifeRig.Ann] = at;
                t.Town.Frame(TownRig.Step);
                for (int i = 0; i < t.Town.Agents.Count; i++)
                {
                    TownAgent a = t.Town.Agents[i];
                    if (known.Add(a) && a.look.kind == TownKind.PoliceCar)
                    {
                        float far = Vector3.Distance(a.now.at, at);
                        nearestNew = Mathf.Min(nearestNew, far);
                        visibleNew += TownWorld.LineOfSight(a.now.at, at) && Mathf.Abs(Mathf.DeltaAngle(0f, Mathf.Atan2(a.now.at.x - at.x, a.now.at.z - at.z) * Mathf.Rad2Deg)) < 45f ? 1 : 0;
                    }
                }
            }
        }

        private static string Say(TownRig t, string name, params string[] args)
        {
            return t.rig.life.Admin("test", name, new List<string>(args));
        }

        private static void OnFootThenAway(TownRig t)
        {
            TownWorld town = t.Town;
            drives = false;
            velocity = Vector3.zero;
            at = Start;
            Pass(t, 0.5f);
            SelfTests.Check(Say(t, "townchases").Contains("nobody") && Say(t, "townchase", "Ann", "hit_person").Contains("after"), "force: an admin can start one");
            TownCase c = town.CaseOf(LifeRig.Ann);
            int cars = 0;
            int officers = 0;
            // Runs along the street, a little faster than they do.
            for (int i = 0; i < 50 && town.CaseOf(LifeRig.Ann) == c && officers < 2; i++)
            {
                velocity = Vector3.right * 6.4f;
                Pass(t, 0.5f);
                cars = Mathf.Max(cars, c.units.Count);
                officers = Mathf.Max(officers, c.officers.Count);
            }
            SelfTests.Check(cars >= 3 && cars <= 4, "force: on foot too three or four cars come (" + cars + ")");
            SelfTests.Check(officers >= 2, "force: most jump out and run (" + officers + "): " + Say(t, "townchases"));
            SelfTests.Check(!t.rig.life.IsDetained(1), "force: running straight on they do not catch somebody");
            // Into a car and away along the street.
            Vector3 left = at;
            drives = true;
            velocity = Vector3.right * 9f;
            Pass(t, 14f, () => town.CaseOf(LifeRig.Ann) != c);
            bool still = town.CaseOf(LifeRig.Ann) == c;
            float near = Nearest(c, at);
            SelfTests.Check(still && c.officers.Count == 0, "force: they are all back in their cars or on their round (" + c.officers.Count + " still run): " + Say(t, "townchases"));
            SelfTests.Check(near < 70f, "force: and a car is close behind, " + Mathf.RoundToInt(near) + " m after driving " + Mathf.RoundToInt(Vector3.Distance(left, at)) + " m");
            town.Clear();
            Pass(t, 0.2f);
        }

        /// <summary>Whoever goes round the corner on foot is followed by its nose; a car ends the trail.</summary>
        private static void Dog(TownRig t)
        {
            TownWorld town = t.Town;
            drives = false;
            velocity = Vector3.zero;
            at = Start;
            Pass(t, 0.5f);
            Say(t, "townchase", "Ann", "robbery");
            TownCase c = town.CaseOf(LifeRig.Ann);
            velocity = Vector3.right * 6.4f;
            c.ran = 17f;
            Pass(t, 36f, () => c.dog != null || town.CaseOf(LifeRig.Ann) != c);
            TownAgent dog = c.dog;
            SelfTests.Check(dog != null && t.rig.told.Exists(s => s.Contains("They have a dog")), "force: a dog jumps out, " + Say(t, "townchases"));
            if (dog == null)
            {
                return;
            }
            float before = Vector3.Distance(dog.now.at, at);
            Pass(t, 5f, () => town.CaseOf(LifeRig.Ann) != c || Vector3.Distance(dog.now.at, at) < before - 3f);
            float after = Vector3.Distance(dog.now.at, at);
            SelfTests.Check(after < before - 2f, "force: it is faster than somebody who runs (" + before.ToString("F1") + " to " + after.ToString("F1") + " m)");
            drives = true;
            velocity = Vector3.right * 14f;
            Pass(t, 3f);
            SelfTests.Check(c.dog == null && town.CaseOf(LifeRig.Ann) == c, "force: getting into a car ends its trail");
            town.Clear();
            Pass(t, 0.2f);
        }

        private static float Nearest(TownCase c, Vector3 to)
        {
            float near = 9999f;
            foreach (TownAgent u in c.units)
            {
                near = Mathf.Min(near, Vector3.Distance(u.now.at, to));
            }
            return near;
        }

        private static void KeepsRunning(TownRig t)
        {
            TownWorld town = t.Town;
            RoadRoute route = new RoadRoute();
            SelfTests.Check(RoadGraph.City.Find(new Vector2(190f, 13f), new Vector2(900f, 13f), route), "force: a long way to drive");
            float metres = 0f;
            float length = 0f;
            for (int i = 1; i < route.points.Count; i++)
            {
                length += Vector2.Distance(route.points[i - 1], route.points[i]);
            }
            drives = true;
            velocity = Vector3.zero;
            at = Place(route, 0f, out _);
            Pass(t, 0.3f);
            t.rig.life.Admin("test", "release", new List<string> { "Ann" });
            string began = Say(t, "townchase", "Ann", "robbery");
            TownCase c = town.CaseOf(LifeRig.Ann);
            SelfTests.Check(c != null, "force: another chase: " + began);
            if (c == null)
            {
                return;
            }
            bool helicopter = false;
            bool strip = false;
            int blocks = 0;
            int most = 0;
            float side = 1f;
            float worst = 0f;
            for (float s = 0f; s < 150f && town.CaseOf(LifeRig.Ann) == c; s += TownRig.Step)
            {
                metres += side * 13f * TownRig.Step;
                if (metres > length - 5f || metres < 0f)
                {
                    side = -side;
                }
                at = Place(route, metres, out Vector3 way);
                velocity = Vector3.zero;
                Vector3 drove = way * (13f * side);
                t.Town.LookForMovers = list => list.Add(new TownMover { at = at, velocity = drove, speed = 13f, yaw = Mathf.Atan2(drove.x, drove.z) * Mathf.Rad2Deg, halfWidth = 0.9f, halfLength = 2.2f, driver = LifeRig.Ann });
                Pass(t, TownRig.Step * 0.9f);
                most = Mathf.Max(most, c.units.Count);
                blocks = Mathf.Max(blocks, c.blocks);
                helicopter |= c.helicopter != null && Vector3.Distance(c.helicopter.now.at, at) < 120f;
                for (int i = 0; i < town.Agents.Count; i++)
                {
                    strip |= town.Agents[i].look.kind == TownKind.Spikes;
                }
                worst = s > 30f ? Mathf.Max(worst, Nearest(c, at)) : 0f;
            }
            SelfTests.Check(town.CaseOf(LifeRig.Ann) == c && most >= 5 && most <= town.Rules.chase_cars_most + 1, "force: whoever keeps running gets more of them (" + most + "), the nearest never farther than " + Mathf.RoundToInt(worst) + " m");
            SelfTests.Check(blocks >= 2 && strip, "force: road blocks (" + blocks + ") and a spike strip (" + strip + ")");
            SelfTests.Check(helicopter, "force: the helicopter follows them: " + Say(t, "townchases"));
            town.LookForMovers = list => { };
            drives = false;
            velocity = Vector3.zero;
            at = new Vector3(-1500f, 0.15f, -1500f);
            Pass(t, 200f, () => town.CaseOf(LifeRig.Ann) == null);
            SelfTests.Check(town.CaseOf(LifeRig.Ann) == null && !t.rig.life.IsDetained(1), "force: even then hiding ends it");
            Pass(t, 90f);
            int left = 0;
            foreach (TownAgent a in town.Agents)
            {
                left += a.busy || a.look.kind == TownKind.Helicopter || a.look.kind == TownKind.Spikes || a.look.kind == TownKind.Dog ? 1 : 0;
            }
            SelfTests.Check(left == 0 && town.RoadBlocks == 0, "force: nothing of it stays behind (" + left + ", " + town.RoadBlocks + ")");
        }

        private static Vector3 Place(RoadRoute route, float metres, out Vector3 way)
        {
            for (int i = 1; i < route.points.Count; i++)
            {
                float length = Vector2.Distance(route.points[i - 1], route.points[i]);
                Vector2 along = (route.points[i] - route.points[i - 1]) / Mathf.Max(0.01f, length);
                if (metres <= length || i == route.points.Count - 1)
                {
                    Vector2 p = route.points[i - 1] + along * Mathf.Clamp(metres, 0f, length) + new Vector2(along.y, -along.x) * TownRoads.CarOffset;
                    way = new Vector3(along.x, 0f, along.y);
                    return new Vector3(p.x, 0.02f, p.y);
                }
                metres -= length;
            }
            way = Vector3.forward;
            return Vector3.zero;
        }
    }
}
