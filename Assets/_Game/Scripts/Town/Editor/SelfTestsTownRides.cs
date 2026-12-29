using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Medical;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>Rides with the police and the ambulance of the town: the whole way, a blocked road, a car that is taken away, somebody who leaves, and time that ends on the way.</summary>
    public static class SelfTestsTownRides
    {
        private static readonly Vector3 Street = new Vector3(231f, 0.15f, 24f);

        public static void Run()
        {
            using (TownRig t = TownRig.Make())
            {
                if (t == null)
                {
                    return;
                }
                LifeRig rig = t.rig;
                rig.Join(LifeRig.Ann, LifeRig.Bob);
                rig.life.config.law.new_player_minutes = 0;
                rig.life.config.medical.new_player_minutes = 0;
                t.Town.Rules.people_percent = 0;
                t.Town.Rules.traffic_percent = 0;
                t.Town.LookForPlayers = list =>
                {
                    if (rig.places.TryGetValue(LifeRig.Ann, out Vector3 at))
                    {
                        list.Add(TownRig.Eye(LifeRig.Ann, at, 0f, 16f / 9f));
                    }
                };
                t.Town.Prepare();
                Ways(t);
                HowLong(t);
                Arrested(t);
                HurtFirst(t);
                Patient(t);
                Trouble(t);
                Ends(t);
            }
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "rides: " + what);
        }

        /// <summary>Runs the town and everything that happens every second, and keeps the player where the car or officer is.</summary>
        private static float Pass(TownRig t, float seconds, System.Func<bool> until = null)
        {
            float second = 0f;
            for (float s = 0f; s < seconds; s += TownRig.Step)
            {
                if (until != null && until())
                {
                    return s;
                }
                t.clock += TownRig.Step;
                t.rig.now = t.rig.now.AddSeconds(TownRig.Step);
                t.Town.Frame(TownRig.Step);
                LifePlayer ann = t.rig.life.Player(LifeRig.Ann);
                TownAgent on = ann != null && ann.rideSeat != RideSeat.None ? t.Town.Find(ann.rideId) : null;
                if (on != null)
                {
                    t.rig.places[LifeRig.Ann] = on.now.at;
                }
                if ((second += TownRig.Step) >= 1f)
                {
                    second -= 1f;
                    t.rig.life.Tick(1f);
                }
            }
            return seconds;
        }

        private static void Ways(TownRig t)
        {
            TownRoads roads = t.Town.Roads;
            foreach (RideGoal goal in new[] { RideGoal.Station, RideGoal.Prison, RideGoal.Hospital })
            {
                Vector3 door = TownWorld.DoorOf(goal);
                int lane = roads.Nearest(new Vector2(door.x, door.z), out _, out float metres);
                float[] plan = roads.NewPlan();
                roads.Plan(lane, plan);
                int lost = 0;
                float most = 0f;
                for (int i = 0; i < roads.all.Count; i++)
                {
                    float left = Drives(roads, plan, roads.all[i], lane);
                    lost += float.IsPositiveInfinity(left) ? 1 : 0;
                    most = float.IsPositiveInfinity(left) ? most : Mathf.Max(most, left);
                }
                Check(lost == 0 && metres < 130f, "every street leads to the " + goal + " (" + lost + " do not, the car stops " + metres.ToString("0") + " m from the door, the longest way is " + most.ToString("0") + " m)");
            }
        }

        /// <summary>Chooses at every crossing as a driver does. Infinity for who never gets there, for example by driving round a block for ever.</summary>
        private static float Drives(TownRoads roads, float[] plan, int from, int goal)
        {
            float metres = 0f;
            for (int turns = 0; turns < 200; turns++)
            {
                int to = -1;
                float best = float.PositiveInfinity;
                for (int i = 0; i < roads.Choices(from); i++)
                {
                    int option = roads.Next(from, i);
                    float left = option == goal ? 0f : roads.lanes[option].length + plan[option];
                    to = left < best ? option : to;
                    best = Mathf.Min(best, left);
                }
                if (to < 0 || to == goal)
                {
                    return to < 0 ? float.PositiveInfinity : metres;
                }
                metres += roads.lanes[to].length;
                from = to;
            }
            return float.PositiveInfinity;
        }

        /// <summary>From three places in the city, with ordinary traffic in the street: a short time in a cell may not be over before they are there.</summary>
        private static void HowLong(TownRig t)
        {
            t.Town.Rules.traffic_percent = 100;
            string times = string.Empty;
            float most = 0f;
            foreach (Vector3 from in new[] { Street, new Vector3(480f, 0.15f, 13f), new Vector3(820f, 0.15f, -330f) })
            {
                foreach (float minutes in new[] { 9f, 11f })
                {
                    LifePlayer ann = Arrest(t, from, minutes);
                    Pass(t, 90f, () => ann.rideSeat == RideSeat.Back);
                    float took = Pass(t, 480f, () => !ann.Riding);
                    times += " " + took.ToString("0");
                    most = Mathf.Max(most, minutes > 10f ? took - 60f : took);
                    Free(t);
                }
            }
            t.Town.Rules.traffic_percent = 0;
            Check(most < 270f, "a drive to the station takes at most four and a half minutes, to the prison a minute more (station, prison from three places:" + times + ")");
            Debug.Log("RIDES took" + times);
        }

        private static LifePlayer Arrest(TownRig t, Vector3 at, float minutes)
        {
            t.rig.places[LifeRig.Ann] = at;
            Pass(t, 0.2f);
            t.rig.life.Detain(1, "test", minutes, "Town police", false);
            return t.rig.life.Player(LifeRig.Ann);
        }

        private static void Free(TownRig t)
        {
            t.rig.life.Admin("test", "release", new List<string> { "Ann" });
            t.Town.Clear();
        }

        private static void Arrested(TownRig t)
        {
            t.Town.Rules.police_percent = 100;
            TownAgent officer = t.Town.PutAt(TownKind.Officer, Street);
            LifePlayer ann = Arrest(t, officer.now.at + officer.Forward * 1.5f, 5f);
            Detention d = t.rig.life.DetentionOf(1);
            Check(ann.Riding && ann.cuffed && ann.rideSeat == RideSeat.Beside, "after an arrest the officer has them by the arm");
            Vector3 before = t.rig.places[LifeRig.Ann];
            float waited = Pass(t, 90f, () => ann.rideSeat == RideSeat.Back);
            Check(ann.rideSeat == RideSeat.Back, "they are in the back of the police car after " + waited.ToString("0") + " seconds");
            float jump = 0f;
            Vector3 last = t.rig.places[LifeRig.Ann];
            float drove = Pass(t, 400f, () =>
            {
                Vector3 at = t.rig.places[LifeRig.Ann];
                jump = ann.Riding ? Mathf.Max(jump, Vector3.Distance(at, last)) : jump;
                last = at;
                return !ann.Riding;
            });
            Check(!ann.Riding && LawRooms.StationCellAt(t.rig.places[LifeRig.Ann]) == d.cell && !ann.cuffed, "the car brings them to the cell in " + drove.ToString("0") + " seconds, without handcuffs");
            Check(jump < 9f, "and never jumps on the way (at most " + jump.ToString("0.0") + " m at once)");
            Check((float)(d.until - t.rig.now).TotalSeconds < 300f - drove && Vector3.Distance(before, last) > 50f, "the drive counts as part of the time");
            Free(t);
        }

        private static void HurtFirst(TownRig t)
        {
            BodyState body = t.rig.life.Medical.BodyOf(LifeRig.Ann);
            body.Add(t.rig.life.Medical.Rules, BodyPart.LeftLeg, InjuryKind.Break, 2);
            LifePlayer ann = Arrest(t, Street, 11f);
            Check(ann.Riding && t.Town.RideOf(LifeRig.Ann).goal == RideGoal.Hospital, "a hurt prisoner goes to the hospital first");
            Pass(t, 400f, () => ann.bed >= 0);
            Check(ann.bed >= 0 && ann.cuffed, "and lies there, handcuffed to the bed");
            t.rig.life.Medical.GiveUp(LifeRig.Ann);
            Check(ann.bed >= 0, "getting up is not possible");
            Pass(t, 300f, () => ann.Riding);
            Check(ann.Riding && !body.NeedsDoctor && t.Town.RideOf(LifeRig.Ann).goal == RideGoal.Prison, "when the doctor is done the police come for them");
            float nearest = 1000f;
            int both = 0;
            Pass(t, 400f, () =>
            {
                both += ann.bed >= 0 && ann.rideSeat != RideSeat.None ? 1 : 0;
                nearest = ann.Riding ? Mathf.Min(nearest, Vector3.Distance(t.rig.places[LifeRig.Ann], LawRooms.PrisonGate)) : nearest;
                return !ann.Riding;
            });
            Check(both == 0, "never in the bed and in the car at once (" + both + ")");
            Check(nearest < 6f, "the police car drives up to the gate, also at the end of a dead-end road (" + nearest.ToString("0.0") + " m)");
            Check(LawRooms.InPrisonBlock(t.rig.places[LifeRig.Ann]) && ann.bed < 0, "and drive them to the prison");
            Free(t);
            body.injuries.Clear();
        }

        private static void Patient(TownRig t)
        {
            t.rig.places[LifeRig.Ann] = Street;
            LifePlayer ann = t.rig.life.Player(LifeRig.Ann);
            Pass(t, 0.2f);
            bool down = t.rig.life.Medical.Falls(LifeRig.Ann, "test", out _);
            Pass(t, 200f, () => ann.rideSeat == RideSeat.Stretcher);
            Check(down && ann.rideSeat == RideSeat.Stretcher, "somebody who is knocked out lies in the ambulance");
            Pass(t, 400f, () => ann.bed >= 0);
            Check(ann.bed >= 0 && !ann.Riding && !t.rig.life.Medical.BodyOf(LifeRig.Ann).down, "and wakes up in a hospital bed");
            t.rig.life.Medical.LeaveBed(ann);
            t.Town.Clear();
        }

        private static void Trouble(TownRig t)
        {
            // Something in the road that never goes away.
            LifePlayer ann = Arrest(t, Street, 5f);
            Pass(t, 90f, () => ann.rideSeat == RideSeat.Back);
            Pass(t, 6f);
            TownAgent car = t.Town.Find(ann.rideId);
            Vector3 wall = car.now.at + car.Forward * 14f;
            t.Town.LookForMovers = list => list.Add(new TownMover { at = wall, yaw = car.now.yaw + 90f, halfWidth = 4f, halfLength = 4f, driver = ulong.MaxValue });
            float took = Pass(t, 480f, () => !ann.Riding);
            Check(!ann.Riding && LawRooms.StationCellAt(t.rig.places[LifeRig.Ann]) > 0, "a blocked road does not stop them: " + took.ToString("0") + " seconds");
            t.Town.LookForMovers = list => { };
            Free(t);

            ann = Arrest(t, Street, 5f);
            Pass(t, 90f, () => ann.rideSeat == RideSeat.Back);
            ushort first = ann.rideId;
            t.Town.Clear();
            Pass(t, 3f);
            Check(ann.Riding && ann.rideId != first && t.Town.Find(ann.rideId) != null, "when the car is taken away there is another one");
            t.Town.Rules.paused = true;
            Pass(t, 3f);
            Check(!ann.Riding && LawRooms.StationCellAt(t.rig.places[LifeRig.Ann]) > 0, "when the town stands still they are put in the cell");
            t.Town.Rules.paused = false;
            Free(t);

            ann = Arrest(t, new Vector3(-1500f, 0.15f, -1500f), 5f);
            Pass(t, 490f, () => !ann.Riding);
            Check(!ann.Riding && LawRooms.StationCellAt(t.rig.places[LifeRig.Ann]) > 0, "also from a place without streets they get there");
            Free(t);
        }

        private static void Ends(TownRig t)
        {
            LifePlayer ann = Arrest(t, Street, 5f);
            Pass(t, 90f, () => ann.rideSeat == RideSeat.Back);
            t.rig.life.Leave(LifeRig.Ann);
            int fines = t.rig.life.OpenFines(1).Count;
            t.rig.life.Join(LifeRig.Ann);
            ann = t.rig.life.Player(LifeRig.Ann);
            Check(!ann.Riding && LawRooms.StationCellAt(t.rig.places[LifeRig.Ann]) > 0 && fines == 0, "who leaves the game on the way is in the cell when they come back, without a fine for it");
            Free(t);

            ann = Arrest(t, Street, 1.2f);
            Pass(t, 90f, () => ann.rideSeat == RideSeat.Back);
            Vector3 there = t.rig.places[LifeRig.Ann];
            Pass(t, 90f, () =>
            {
                there = ann.Riding ? t.rig.places[LifeRig.Ann] : there;
                return !ann.Riding;
            });
            Check(!t.rig.life.IsDetained(1) && !ann.cuffed && Vector3.Distance(there, t.rig.places[LifeRig.Ann]) < 6f, "when the time ends on the way they get out right there");
            t.Town.Clear();
        }
    }
}
