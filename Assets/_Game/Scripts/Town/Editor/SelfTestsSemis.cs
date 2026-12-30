using System.Collections.Generic;
using System.Globalization;
using CityGame.Core.EditorTools;
using CityGame.Vehicles;
using CityGame.World.Roads;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>
    /// Edit-mode checks of the trucks with a trailer in the traffic: the turns fit on the streets as they are now, and four of them drive a long time through
    /// a busy town without coming over a kerb, into a car or to a standstill.
    /// </summary>
    public static class SelfTestsSemis
    {
        public static void Run()
        {
            Wire();
            using (TownRig rig = TownRig.Make())
            {
                if (rig == null)
                {
                    return;
                }
                rig.Town.Prepare();
                Routes(rig.Town);
                Drive(rig, "n_mid>n_west", 40f, new Vector3(-60f, 0.15f, 22f));
                Drive(rig, "m8>m9", 40f, new Vector3(655f, 0.15f, -30f));
                Drive(rig, "m30>m29", 120f, new Vector3(650f, 0.15f, -150f));
                Count(rig);
            }
        }

        /// <summary>The trailer and how far it is turned come over; anything else costs no byte more than before.</summary>
        private static void Wire()
        {
            FastBufferWriter writer = new FastBufferWriter(64, Allocator.Temp);
            TownWire.Write(ref writer, new TownLook { id = 7, kind = TownKind.Car, variant = 12, paint = 3, trailer = 15 });
            TownWire.Write(ref writer, new TownMove { at = new Vector3(-117.3f, 0f, 8.2f), yaw = 171.5f, speed = 3.6f, pose = TownPose.Tows, bend = -64.6f, extra = 5 });
            SelfTests.Check(writer.Length == TownWire.LookBytes + TownWire.MostMoveBytes, "semis: a message has the size it says (" + writer.Length + ")");
            FastBufferReader reader = new FastBufferReader(writer, Allocator.Temp);
            TownLook look = TownWire.ReadLook(ref reader);
            TownMove move = TownWire.ReadMove(ref reader);
            reader.Dispose();
            writer.Dispose();
            SelfTests.Check(look.trailer == 15 && move.pose == TownPose.Tows && Mathf.Abs(move.bend + 64.6f) < 0.5f && move.extra == 5, "semis: the trailer survives the trip (" + Text(move.bend) + ")");
        }

        private static string Text(float value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static void Routes(TownWorld town)
        {
            SemiRoads roads = town.SemiRoads;
            SelfTests.Check(roads.lanes.Count >= 30, "semis: " + roads.lanes.Count + " lanes to drive on (run City > Traffic > Work out the routes of semis after a change of the streets)");
            SemiRig rig = Rig();
            SelfTests.Check(Mathf.Abs(rig.Whole - roads.whole) < 0.01f && Mathf.Abs(rig.Whole - 14.1f) < 0.3f, "semis: " + Text(rig.Whole) + " m from nose to tail");
            List<SemiPlace> places = new List<SemiPlace>();
            int turns = 0;
            foreach (int lane in roads.lanes)
            {
                string name = SemiRoads.NameOf(town.Roads, lane);
                SelfTests.Check(SemiRoutes.LaneFits(town.Roads.lanes[lane]), "semis: they fit on " + name);
                foreach (DrivePiece bend in roads.Ways(lane))
                {
                    turns++;
                    bool brief = SemiRoads.TooShort(town.Roads, bend.to, roads.whole);
                    bool stops = town.Roads.crossing[bend.node] && (town.Roads.crossing[town.Roads.lanes[bend.to].node] || town.Roads.arm[bend.to] >= 0);
                    SelfTests.Check(brief || !stops || town.Roads.lanes[bend.to].length - bend.skip > roads.whole, "semis: room behind the crossing for all of it, " + name);
                    if (!brief)
                    {
                        Clean(town, rig, new[] { town.Roads.lanes[lane], bend, town.Roads.lanes[bend.to] }, places);
                        continue;
                    }
                    foreach (DrivePiece then in roads.Ways(bend.to))
                    {
                        Clean(town, rig, new[] { town.Roads.lanes[lane], bend, town.Roads.lanes[bend.to], then, town.Roads.lanes[then.to] }, places);
                    }
                }
            }
            Debug.Log("[Semis] " + roads.lanes.Count + " lanes, " + turns + " turns");
        }

        private static SemiRig Rig()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            return SemiRig.Of(System.Array.Find(config.models, m => m.IsSemi), System.Array.Find(config.models, m => m.IsTrailer));
        }

        /// <summary>Against the real ground and not the squares the routes were made with.</summary>
        private static void Clean(TownWorld town, SemiRig rig, DrivePiece[] way, List<SemiPlace> places)
        {
            rig.Follow(way, 0.8f, places);
            int off = 0;
            float loose = 0f;
            Vector2 where = Vector2.zero;
            foreach (SemiPlace p in places)
            {
                int bad = Off(p.truck, p.truckYaw, rig.truckLength, rig.truckWidth) + Off(p.trailer, p.trailerYaw, rig.trailerLength, rig.trailerWidth);
                off += bad;
                where = bad > 0 ? p.trailer : where;
                Vector2 pin = p.trailer + SemiRig.Way(p.trailerYaw) * rig.pin;
                loose = Mathf.Max(loose, Vector2.Distance(pin, p.truck + SemiRig.Way(p.truckYaw) * rig.plate));
            }
            string name = SemiRoads.NameOf(town.Roads, way[0].lane) + " to " + SemiRoads.NameOf(town.Roads, way[way.Length - 1].lane);
            SelfTests.Check(off == 0, "semis: no part comes over a kerb or against something, " + name + " (" + off + " at " + where + ")");
            SelfTests.Check(loose < 0.01f, "semis: the trailer stays on the truck, " + name);
        }

        /// <summary>Points of the rim that are off the road. The body may hang 30 cm over flat grass; the wheels stay on the asphalt.</summary>
        private static int Off(Vector2 at, float yaw, float length, float width)
        {
            Vector2 along = SemiRig.Way(yaw);
            Vector2 right = new Vector2(along.y, -along.x);
            int n = Mathf.CeilToInt(length / 0.9f);
            int off = 0;
            for (int i = 0; i <= n; i++)
            {
                float z = length * ((float)i / n - 0.5f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 inner = at + right * (side * (width * 0.5f - 0.15f)) + along * z * 0.98f;
                    byte under = SemiGround.At(inner);
                    off += under == SemiGround.Kerb || under == SemiGround.Verge && SemiGround.At(inner - right * (side * 0.3f) - along * (Mathf.Sign(z) * 0.3f)) != SemiGround.Road ? 1 : 0;
                }
            }
            return off;
        }

        // ---------------------------------------------------------------- driving

        private sealed class Log
        {
            public TownAgent semi;
            public float still;
            public float most;
            public Vector3 stillAt;
            public float metres;
            public Vector3 at;
            public int turns;
            public bool turned;
        }

        /// <summary>Some minutes with a player who keeps the traffic going around the place, and semis that were put there.</summary>
        private static void Drive(TownRig rig, string lane, float s, Vector3 stand)
        {
            TownWorld town = rig.Town;
            town.Clear();
            float seconds = 0f;
            town.LookForPlayers = list => list.Add(TownRig.Eye(300, stand, seconds * 9f, 16f / 9f));
            int start = -1;
            foreach (int l in town.Roads.all)
            {
                start = SemiRoads.NameOf(town.Roads, l) == lane ? l : start;
            }
            VehicleConfig config = VehicleConfigStore.Current;
            List<Log> logs = new List<Log>();
            List<int> trailers = new List<int>();
            for (int i = 0; i < config.models.Length; i++)
            {
                if (config.models[i].IsTrailer)
                {
                    trailers.Add(i);
                }
            }
            for (int i = 0; i < 2; i++)
            {
                TownAgent a = town.PutSemi(start, s - i * 21f, trailers[(i + Mathf.RoundToInt(s)) % trailers.Count]);
                SelfTests.Check(a != null, "semis: one can start on " + lane);
                if (a == null)
                {
                    return;
                }
                a.busy = true;
                logs.Add(new Log { semi = a, at = a.now.at });
            }
            int into = 0;
            int over = 0;
            int lost = 0;
            int fold = 0;
            string where = string.Empty;
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            for (; seconds < 300f && watch.Elapsed.TotalSeconds < 28d; seconds += TownRig.Step)
            {
                // The player goes along with the first one, so that there is always traffic around it.
                stand = logs[0].semi.now.at + new Vector3(9f, 0f, 9f);
                rig.clock += TownRig.Step;
                town.Frame(TownRig.Step);
                foreach (Log g in logs)
                {
                    TownAgent a = g.semi;
                    float step = Vector3.Distance(a.now.at, g.at);
                    g.metres += step;
                    g.still = step < 0.002f ? g.still + TownRig.Step : 0f;
                    if (g.still > g.most)
                    {
                        g.most = g.still;
                        g.stillAt = a.now.at;
                    }
                    g.at = a.now.at;
                    bool turning = Mathf.Abs(a.now.bend) > 25f;
                    g.turns += turning && !g.turned ? 1 : 0;
                    g.turned = turning || g.turned && Mathf.Abs(a.now.bend) > 5f;
                    TownTow tow = a.drive.tow;
                    Vector3 pin = tow.at + tow.Forward * tow.rig.pin;
                    lost += Vector3.Distance(pin, a.now.at + a.Forward * tow.rig.plate) > 0.02f ? 1 : 0;
                    fold += Mathf.Abs(a.now.bend) > TrailerShape.MostDegrees ? 1 : 0;
                    if (Mathf.RoundToInt(seconds / TownRig.Step) % 5 != 0)
                    {
                        continue;
                    }
                    if (Mathf.Abs(a.drive.aside) < 0.05f && Off(Flat(a.now.at), a.now.yaw, a.drive.length, a.drive.width) + Off(Flat(tow.at), tow.yaw, tow.HalfLength * 2f, tow.HalfWidth * 2f) > 0)
                    {
                        over++;
                        where += over < 4 ? " kerb" + tow.at : string.Empty;
                    }
                    foreach (TownAgent o in town.Agents)
                    {
                        if (o != a && !o.gone && o.drive != null && !o.drive.ghost && (o.drive.tow == null || o.look.id > a.look.id) && Hit(a, o))
                        {
                            into++;
                            where += into < 4 ? " " + o.look.kind + o.now.at.ToString("0") + " at " + a.now.at.ToString("0") + "/" + tow.at.ToString("0") : string.Empty;
                        }
                    }
                }
            }
            string told = string.Empty;
            foreach (Log g in logs)
            {
                told += " " + Mathf.RoundToInt(g.metres) + " m with " + g.turns + " turns, longest stop " + Mathf.RoundToInt(g.most) + " s at " + g.stillAt.ToString("0") + ";";
                SelfTests.Check(!g.semi.gone && g.metres > seconds * 1.2f, "semis: it comes on from " + lane + "," + told);
                SelfTests.Check(g.most < 100f, "semis: none stands still for ever, " + told);
            }
            Debug.Log("[Semis] " + lane + ": " + Mathf.RoundToInt(seconds) + " s," + told + " overlaps " + into + where);
            SelfTests.Check(lost == 0 && fold == 0, "semis: the trailer never comes loose (" + lost + ") and never folds up (" + fold + ")");
            SelfTests.Check(over == 0, "semis: on the road all the time (" + over + ")" + where);
            SelfTests.Check(into == 0, "semis: never into another vehicle (" + into + ")" + where);
            town.Clear();
        }

        private static Vector2 Flat(Vector3 p)
        {
            return new Vector2(p.x, p.z);
        }

        /// <summary>The middle line of the other vehicle lies in the truck or trailer.</summary>
        private static bool Hit(TownAgent a, TownAgent o)
        {
            TownTow tow = a.drive.tow;
            for (int i = -2; i <= 2; i++)
            {
                Vector3 p = o.now.at + o.Forward * (o.drive.length * 0.23f * i);
                float side = o.drive.width * 0.5f - 0.15f;
                if (In(a.now.at, a.now.yaw, a.drive.width * 0.5f + side, a.drive.length * 0.5f, p) || In(tow.at, tow.yaw, tow.HalfWidth + side, tow.HalfLength, p))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool In(Vector3 at, float yaw, float halfWidth, float halfLength, Vector3 p)
        {
            Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * (p - at);
            return Mathf.Abs(local.x) < halfWidth && Mathf.Abs(local.z) < halfLength;
        }

        private static bool OnALane(TownWorld town, Vector3 at)
        {
            foreach (int l in town.Roads.all)
            {
                DrivePiece line = town.Roads.lanes[l];
                Vector2 way = (line.points[1] - line.points[0]).normalized;
                Vector2 to = Flat(at) - line.points[0];
                float along = Vector2.Dot(to, way);
                if (along > 0f && along < line.length && Mathf.Abs(to.x * way.y - to.y * way.x) < 1.2f)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- how many

        /// <summary>They come by themselves, a few, whole and with all four kinds of trailer; and tractors too.</summary>
        private static void Count(TownRig rig)
        {
            TownWorld town = rig.Town;
            VehicleConfig config = VehicleConfigStore.Current;
            HashSet<int> kinds = new HashSet<int>();
            HashSet<ushort> known = new HashSet<ushort>();
            int most = 0;
            int tractors = 0;
            int cars = 0;
            int wrong = 0;
            int inTheRoad = 0;
            Vector3[] stands = { new Vector3(60f, 0.15f, 22f), new Vector3(450f, 0.15f, 22f), new Vector3(500f, 0.15f, -150f), new Vector3(60f, 0.15f, -165f) };
            for (int round = 0; round < 60; round++)
            {
                Vector3 stand = stands[round % stands.Length];
                town.LookForPlayers = list => list.Add(TownRig.Eye(301, stand, 0f, 16f / 9f));
                town.Clear();
                for (int i = 0; i < 14; i++)
                {
                    rig.clock += TownRig.Step;
                    town.Frame(TownRig.Step);
                }
                most = Mathf.Max(most, town.Semis);
                foreach (TownAgent a in town.Agents)
                {
                    inTheRoad += a.walk != null && a.walk.group != null && OnALane(town, a.walk.spot) ? 1 : 0;
                    if (a.look.kind != TownKind.Car || !known.Add(a.look.id))
                    {
                        continue;
                    }
                    cars++;
                    VehicleModelConfig m = config.models[a.look.variant];
                    tractors += m.kind == "tractor" ? 1 : 0;
                    bool towed = a.look.trailer > 0;
                    wrong += m.IsTrailer || m.kind == "lifter" || m.IsSemi != towed || towed && !config.models[a.look.trailer - 1].IsTrailer ? 1 : 0;
                    if (towed)
                    {
                        kinds.Add(a.look.trailer);
                    }
                }
            }
            SelfTests.Check(inTheRoad == 0, "town: nobody stops for a chat in the middle of the road (" + inTheRoad + ")");
            SelfTests.Check(wrong == 0, "semis: no loose trailer, no truck without one and no forklift among " + cars + " cars (" + wrong + ")");
            SelfTests.Check(kinds.Count == 4, "semis: all four kinds of trailer (" + kinds.Count + ")");
            SelfTests.Check(most >= 1 && most <= 2, "semis: not too many at once around one player (" + most + ")");
            SelfTests.Check(tractors > 0 && tractors < cars / 5, "tractors: some, " + tractors + " of " + cars + " cars");
            rig.rig.life.TownRules.Set("test", TownWorld.SemisMostRule, "0");
            rig.rig.life.TownRules.Set("test", TownWorld.TractorsRule, "0");
            town.Clear();
            for (int i = 0; i < 40; i++)
            {
                rig.clock += TownRig.Step;
                town.Frame(TownRig.Step);
            }
            int left = 0;
            foreach (TownAgent a in town.Agents)
            {
                left += a.look.kind == TownKind.Car && (a.look.trailer > 0 || config.models[a.look.variant].kind == "tractor") ? 1 : 0;
            }
            SelfTests.Check(left == 0, "semis: an admin can switch them off");
            rig.rig.life.TownRules.Set("test", TownWorld.SemisMostRule, "file");
            rig.rig.life.TownRules.Set("test", TownWorld.TractorsRule, "file");
        }
    }
}
