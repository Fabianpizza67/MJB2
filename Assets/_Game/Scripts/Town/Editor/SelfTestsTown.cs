using System.Collections.Generic;
using System.Globalization;
using CityGame.Core.EditorTools;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Roads;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>Edit-mode checks of the living town: numbers, messages, pavements, lanes, and two minutes of life around players with very wide screens.</summary>
    public static class SelfTestsTown
    {
        private static readonly Vector3 Square = new Vector3(231f, 0.15f, 24f);

        public static void Run()
        {
            Numbers();
            Wire();
            SelfTestsTownPeople.Run();
            using (TownRig rig = TownRig.Make())
            {
                if (rig == null)
                {
                    return;
                }
                rig.Town.Prepare();
                Models(rig.Town);
                Pavements(rig.Town.Walks);
                Lanes(rig.Town.Roads, "roads");
                Lanes(rig.Town.BikeLanes, "bike lanes");
                TwoMinutes(rig);
            }
        }

        private static void Numbers()
        {
            TownRules r = new TownRules();
            r.Limit();
            int one = TownRules.Share(r.people_alone, r.people_crowded, 1, r.crowded_from, 100);
            int few = TownRules.Share(r.people_alone, r.people_crowded, 8, r.crowded_from, 100);
            int full = TownRules.Share(r.people_alone, r.people_crowded, 90, r.crowded_from, 100);
            SelfTests.Check(one == r.people_alone && few < one && full < few && full == r.people_crowded, "town: fewer people of the computer with more players: " + one + ", " + few + ", " + full);
            SelfTests.Check(TownRules.Share(44, 12, 1, 40, 0) == 0 && TownRules.Share(44, 12, 1, 40, 200) == 88, "town: the percent of an admin counts");
            SelfTests.Check(TownWorld.Bustle(3f) < 0.4f && TownWorld.Bustle(13f) == 1f && TownWorld.Bustle(23f) < 0.6f, "town: quiet at night");
            SelfTests.Check(TownSender.BeatsAt(true, 10f) < TownSender.BeatsAt(true, 90f) && TownSender.BeatsAt(false, 20f) < TownSender.BeatsAt(false, 200f), "town: near is sent more often than far");
        }

        /// <summary>What drives about in the town can drive alone: no trailers without a truck, no forklifts.</summary>
        private static void Models(TownWorld town)
        {
            VehicleConfig config = VehicleConfigStore.Current;
            bool[] seen = new bool[config.models.Length];
            for (int i = 0; i < 4000; i++)
            {
                seen[town.OrdinaryModel()] = true;
            }
            int kinds = 0;
            for (int i = 0; i < seen.Length; i++)
            {
                VehicleModelConfig m = config.models[i];
                kinds += seen[i] ? 1 : 0;
                SelfTests.Check(!seen[i] || !m.IsTrailer && !m.IsSemi && !m.OpenSeat && !m.HasSiren, "traffic: " + m.id + " does not drive about by itself");
            }
            SelfTests.Check(kinds > 8, "traffic: still many different cars (" + kinds + ")");
        }

        private static void Wire()
        {
            TownLook look = new TownLook { id = 4321, kind = TownKind.Bike, seed = 201, variant = 2, paint = 7 };
            TownMove move = new TownMove { at = new Vector3(812.34f, 1.87f, -333.21f), yaw = 271.5f, speed = 12.4f, pose = TownPose.Talk, extra = 0xA5 };
            using (FastBufferWriter filled = Fill(look, move))
            {
                SelfTests.Check(filled.Length == TownWire.LookBytes + TownWire.MoveBytes, "town: a message has the size it says (" + filled.Length + ")");
                FastBufferReader reader = new FastBufferReader(filled, Allocator.Temp);
                TownLook l = TownWire.ReadLook(ref reader);
                TownMove m = TownWire.ReadMove(ref reader);
                reader.Dispose();
                SelfTests.Check(l.id == look.id && l.kind == look.kind && l.seed == look.seed && l.variant == look.variant && l.paint == look.paint, "town: a look survives the trip");
                SelfTests.Check((m.at - move.at).magnitude < 0.08f && Mathf.Abs(Mathf.DeltaAngle(m.yaw, move.yaw)) < 1.5f && Mathf.Abs(m.speed - move.speed) < 0.2f && m.pose == move.pose && m.extra == move.extra,
                    "town: a place survives the trip, " + (m.at - move.at).magnitude.ToString("0.000", CultureInfo.InvariantCulture) + " m off");
            }
            int most = 5 + TownWire.MostMoves * (2 + TownWire.MostMoveBytes);
            SelfTests.Check(most < 1200, "town: a message of places fits in one packet (" + most + " bytes)");
        }

        private static FastBufferWriter Fill(in TownLook look, in TownMove move)
        {
            FastBufferWriter writer = new FastBufferWriter(64, Allocator.Temp);
            TownWire.Write(ref writer, look);
            TownWire.Write(ref writer, move);
            return writer;
        }

        // ---------------------------------------------------------------- the map

        private static void Pavements(TownWalks walks)
        {
            int joined = 0;
            int wrong = 0;
            int bad = 0;
            string where = string.Empty;
            for (int i = 0; i < walks.places.Count; i++)
            {
                joined += walks.links[i].Count > 0 ? 1 : 0;
                wrong += walks.links[i].Count > 0 && !TownWalks.Stands(new Vector2(walks.places[i].x, walks.places[i].z), false, out _) ? 1 : 0;
                foreach (WalkLink link in walks.links[i])
                {
                    if (!walks.links[link.to].Exists(back => back.to == i))
                    {
                        bad++;
                        where = " " + walks.places[i];
                    }
                }
            }
            Debug.Log("[Town] Parts of the pavement: " + Parts(walks));
            SelfTests.Check(joined > 1200, "town: " + joined + " places on the pavement of " + walks.places.Count);
            SelfTests.Check(walks.Largest > joined * 0.6f, "town: " + walks.Largest + " of them hang together");
            SelfTests.Check(wrong == 0 && bad == 0, "town: one can stand on every place (" + wrong + " not) and walk back everywhere (" + bad + " not)" + where);
            SelfTests.Check(walks.Crossings >= 40, "town: " + walks.Crossings + " places to cross a road");
        }

        /// <summary>The size of every part that hangs together, and a place in it: to find where a corner is missing.</summary>
        private static string Parts(TownWalks walks)
        {
            string text = string.Empty;
            bool[] had = new bool[walks.places.Count];
            Stack<int> open = new Stack<int>();
            for (int i = 0; i < had.Length; i++)
            {
                if (had[i] || walks.links[i].Count == 0)
                {
                    continue;
                }
                int n = 0;
                Bounds box = new Bounds(walks.places[i], Vector3.zero);
                had[i] = true;
                open.Push(i);
                while (open.Count > 0)
                {
                    int at = open.Pop();
                    n++;
                    box.Encapsulate(walks.places[at]);
                    foreach (WalkLink link in walks.links[at])
                    {
                        if (!had[link.to])
                        {
                            had[link.to] = true;
                            open.Push(link.to);
                        }
                    }
                }
                text += " | " + n + ": x " + Mathf.RoundToInt(box.min.x) + ".." + Mathf.RoundToInt(box.max.x) + " z " + Mathf.RoundToInt(box.min.z) + ".." + Mathf.RoundToInt(box.max.z);
            }
            return text;
        }

        private static void Lanes(TownRoads roads, string name)
        {
            int dead = 0;
            string where = string.Empty;
            for (int i = 0; i < roads.all.Count; i++)
            {
                if (roads.Choices(roads.all[i]) == 0)
                {
                    dead++;
                    where += " " + roads.lanes[roads.all[i]].points[0];
                }
            }
            SelfTests.Check(roads.all.Count > 20 && dead == 0, "town: " + roads.all.Count + " " + name + ", no way ends in nothing" + where);
        }

        // ---------------------------------------------------------------- life

        private sealed class Followed
        {
            public Vector3 at;
            public float still;
            public float mostStill;
            public TownKind kind;
            public Vector3 stillAt;
        }

        private static void TwoMinutes(TownRig rig)
        {
            TownWorld town = rig.Town;
            Vector3[] stands = { Square, Square + new Vector3(40f, 0f, -6f), new Vector3(450f, 0.15f, -60f) };
            float[] wide = { 32f / 9f, 21f / 9f, 16f / 9f };
            float seconds = 0f;
            town.LookForPlayers = list =>
            {
                for (int i = 0; i < stands.Length; i++)
                {
                    // They look around slowly.
                    list.Add(TownRig.Eye((ulong)(200 + i), stands[i], i * 120f + seconds * 12f, wide[i]));
                }
            };
            Dictionary<ushort, Followed> known = new Dictionary<ushort, Followed>();
            HashSet<ushort> here = new HashSet<ushort>();
            List<ushort> left = new List<ushort>();
            int seenComing = 0;
            int seenGoing = 0;
            int fast = 0;
            int mostPeople = 0;
            int mostCars = 0;
            float metres = 0f;
            string where = string.Empty;
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            int frames = 0;
            for (; seconds < 120f && watch.Elapsed.TotalSeconds < 60d; seconds += TownRig.Step)
            {
                rig.clock += TownRig.Step;
                town.Frame(TownRig.Step);
                frames++;
                here.Clear();
                int people = 0;
                int cars = 0;
                for (int i = 0; i < town.Agents.Count; i++)
                {
                    TownAgent a = town.Agents[i];
                    here.Add(a.look.id);
                    people += a.look.IsPerson ? 1 : 0;
                    cars += a.look.IsPerson ? 0 : 1;
                    if (!known.TryGetValue(a.look.id, out Followed f))
                    {
                        known[a.look.id] = f = new Followed { at = a.now.at, kind = a.look.kind };
                        // In the first moment nobody has seen the street yet.
                        if (seconds > 0.5f && Visible(town, a.now.at, a.look.IsPerson))
                        {
                            seenComing++;
                            where += " +" + a.look.kind + a.now.at;
                        }
                    }
                    float step = Vector3.Distance(f.at, a.now.at);
                    metres += step;
                    fast += step > (a.look.IsPerson ? 8f : 45f) * TownRig.Step + 0.5f ? 1 : 0;
                    f.still = step < 0.02f * TownRig.Step ? f.still + TownRig.Step : 0f;
                    if (f.still > f.mostStill)
                    {
                        f.mostStill = f.still;
                        f.stillAt = a.now.at;
                    }
                    f.at = a.now.at;
                }
                mostPeople = Mathf.Max(mostPeople, people);
                mostCars = Mathf.Max(mostCars, cars);
                left.Clear();
                foreach (KeyValuePair<ushort, Followed> pair in known)
                {
                    if (!here.Contains(pair.Key))
                    {
                        left.Add(pair.Key);
                    }
                }
                for (int i = 0; i < left.Count; i++)
                {
                    Followed f = known[left[i]];
                    if (Visible(town, f.at, f.kind <= TownKind.Medic) && f.kind != TownKind.Medic && f.kind != TownKind.Officer)
                    {
                        seenGoing++;
                        where += " -" + f.kind + f.at;
                    }
                    known.Remove(left[i]);
                }
            }
            float ms = (float)watch.Elapsed.TotalMilliseconds / frames;
            SelfTests.Check(seconds >= 119f, "town: two minutes were played in " + watch.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture) + " s, " + ms.ToString("0.00", CultureInfo.InvariantCulture) + " ms a frame with the checks");
            SelfTests.Check(mostPeople >= 40 && mostCars >= 12, "town: it is busy, " + mostPeople + " people and " + mostCars + " vehicles around three players");
            SelfTests.Check(seenComing == 0 && seenGoing == 0, "town: nobody appears (" + seenComing + ") or goes (" + seenGoing + ") in sight, up to 32:9" + (where.Length > 400 ? where.Substring(0, 400) : where));
            SelfTests.Check(fast == 0, "town: nobody jumps (" + fast + ")");
            int stuck = 0;
            string places = string.Empty;
            foreach (Followed f in known.Values)
            {
                if (f.kind >= TownKind.Car && f.mostStill > 75f)
                {
                    stuck++;
                    places += " " + f.kind + f.stillAt;
                }
            }
            SelfTests.Check(stuck == 0, "town: no vehicle stands still for more than 75 s (" + stuck + ")" + places);
            Debug.Log("[Town] " + known.Count + " there now, most " + mostPeople + " people and " + mostCars + " vehicles, " + ms.ToString("0.00", CultureInfo.InvariantCulture) + " ms a frame with the checks, town itself " + town.Milliseconds.ToString("0.00", CultureInfo.InvariantCulture));
            SelfTests.Check(metres > 3000f, "town: together they went " + Mathf.RoundToInt(metres) + " m");
        }

        /// <summary>A plain check of its own: in the angle of the screen, near enough to be drawn, and no wall before the chest.</summary>
        private static bool Visible(TownWorld town, Vector3 at, bool person)
        {
            for (int i = 0; i < town.Watchers.Count; i++)
            {
                TownWatcher w = town.Watchers[i];
                Vector3 eye = w.at + Vector3.up * w.eye;
                Vector3 chest = at + Vector3.up * 1.2f;
                Vector3 way = chest - eye;
                float half = Mathf.Atan(Mathf.Tan(w.fov * 0.5f * Mathf.Deg2Rad) * w.aspect) * Mathf.Rad2Deg;
                float metres = way.magnitude;
                if (metres > (person ? 80f : 300f) || Mathf.Abs(Mathf.DeltaAngle(w.yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg)) > half)
                {
                    continue;
                }
                if (!Physics.Raycast(eye, way / metres, metres, CityGame.Vehicles.VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
