using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Characters.Seats;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>What people do besides walking: a talk, a bench, a shop.</summary>
    public sealed partial class TownWorld
    {
        private sealed class Outing
        {
            public DoorSpec door;
            public Vector3 outside;
            public Vector3 inside;
            public Vector3 deeper;
        }

        private static readonly string[] Welcoming = { "cafe", "market", "shop", "hall", "bank", "post" };

        private readonly Dictionary<int, List<int>> seatsAt = new Dictionary<int, List<int>>();
        private readonly Dictionary<int, List<Outing>> doorsAt = new Dictionary<int, List<Outing>>();
        private readonly List<Outing> outings = new List<Outing>();

        /// <summary>Which benches and shop doors are beside which place on the pavement.</summary>
        private void FindOutings()
        {
            for (int i = 0; i < SeatRegistry.Count; i++)
            {
                SeatRegistry.TryGet(i, out SeatInfo seat);
                int place = walks.Nearest(seat.standSpot, 11f);
                if (place >= 0 && TownWalks.Clear(walks.places[place], seat.standSpot, false))
                {
                    At(seatsAt, place).Add(i);
                }
            }
            foreach (DoorSpec door in DoorPlan.All)
            {
                if (door.kind != DoorKind.Entrance || System.Array.IndexOf(Welcoming, door.building.kind) < 0)
                {
                    continue;
                }
                Vector3 way = Quaternion.Euler(0f, door.Yaw, 0f) * Vector3.forward;
                // Out of the building, whichever way the door was written down.
                way *= Vector3.Dot(door.World - door.building.World(new Vector3(0f, 0f, -door.building.depth * 0.5f)), way) < 0f ? -1f : 1f;
                Outing o = new Outing { door = door, outside = door.World + way * 1.3f, inside = door.World - way * 1.1f, deeper = door.World - way * 1.1f };
                for (float d = 1.6f; d < 5f && TownWalks.Stands(new Vector2(door.World.x - way.x * d, door.World.z - way.z * d), false, out Vector3 spot); d += 0.5f)
                {
                    o.deeper = spot;
                }
                int place = walks.Nearest(o.outside, 12f);
                if (place >= 0 && TownWalks.Clear(walks.places[place], o.outside, false))
                {
                    outings.Add(o);
                    At(doorsAt, place).Add(o);
                }
            }
        }

        public int BenchPlaces => seatsAt.Count;
        public int ShopPlaces => doorsAt.Count;

        private static List<T> At<T>(Dictionary<int, List<T>> all, int place)
        {
            if (!all.TryGetValue(place, out List<T> list))
            {
                all[place] = list = new List<T>();
            }
            return list;
        }

        /// <summary>Now and then somebody who walks thinks of something else to do.</summary>
        private void Idea(TownAgent a, WalkBrain b, double now)
        {
            if (b.crossing)
            {
                return;
            }
            int near = Flat(a.now.at, walks.places[b.from]) < Flat(a.now.at, walks.places[b.to]) ? b.from : b.to;
            if (doorsAt.TryGetValue(near, out List<Outing> doors) && Chance(0.45f))
            {
                b.state = WalkState.Visit;
                b.visit = outings.IndexOf(doors[random.Next(doors.Count)]);
                b.step = 0;
                b.until = now + 25d;
                return;
            }
            if (seatsAt.TryGetValue(near, out List<int> seats) && Chance(0.5f))
            {
                int seat = seats[random.Next(seats.Count)];
                if (SeatService.IsFree(seat) && !SeatTaken(seat))
                {
                    b.state = WalkState.Bench;
                    b.seat = seat;
                    b.step = 0;
                    b.until = now + 25d;
                    return;
                }
            }
            if (!Chance(0.5f))
            {
                return;
            }
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent o = agents[i];
                if (o != a && o.walk != null && !o.busy && o.look.kind == TownKind.Person && o.walk.state == WalkState.Walk && !o.walk.crossing && Flat(o.now.at, a.now.at) < 20f && MayMeet(a, o))
                {
                    TownGroup group = new TownGroup { middle = (a.now.at + o.now.at) * 0.5f, until = now + Rand(15f, 55f) };
                    Join(group, a, 0, 2);
                    Join(group, o, 1, 2);
                    a.Emote(Emotes.Wave);
                    return;
                }
            }
        }

        /// <summary>For the benches: a person of the town sits there.</summary>
        public bool SeatTaken(int seat)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                if (agents[i].walk != null && agents[i].walk.seat == seat)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- a talk

        private const float BesideLane = 2.1f;
        private const float NearCrossing = 9f;

        /// <summary>Nothing of the way between them is road. From both sides of a street they would meet in the middle of it.</summary>
        private bool MayMeet(TownAgent a, TownAgent o)
        {
            for (int i = 0; i <= 4; i++)
            {
                if (!OffTheRoad(Vector3.Lerp(a.now.at, o.now.at, i * 0.25f)))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Not where cars drive: beside the lanes, and near a crossing only on the pavement.</summary>
        private bool OffTheRoad(Vector3 at)
        {
            Vector2 p = new Vector2(at.x, at.z);
            bool pavement = TownWalks.Stands(p, true, out _);
            for (int i = 0; i < roads.all.Count; i++)
            {
                DrivePiece line = roads.lanes[roads.all[i]];
                Vector2 end = line.points[line.points.Length - 1];
                Vector2 way = end - line.points[0];
                float along = Mathf.Clamp01(Vector2.Dot(p - line.points[0], way) / Mathf.Max(0.01f, way.sqrMagnitude));
                if ((line.points[0] + way * along - p).sqrMagnitude < BesideLane * BesideLane || !pavement && (end - p).sqrMagnitude < NearCrossing * NearCrossing)
                {
                    return false;
                }
            }
            return true;
        }

        private void Join(TownGroup group, TownAgent a, int index, int count)
        {
            WalkBrain b = a.walk;
            float angle = index * Mathf.PI * 2f / count + 0.6f;
            Vector3 spot = group.middle + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (count > 2 ? 0.75f : 0.6f);
            // Who meets on the pavement stays on it, also on a corner.
            bool pavement = TownWalks.Stands(new Vector2(group.middle.x, group.middle.z), true, out _);
            b.spot = TownWalks.Stands(new Vector2(spot.x, spot.z), pavement, out Vector3 good) ? good
                : pavement && TownWalks.Stands(new Vector2(spot.x + group.middle.x, spot.z + group.middle.z) * 0.5f, true, out good) ? good : a.now.at;
            b.group = group;
            b.state = WalkState.Chat;
            group.members.Add(a);
        }

        private void Chat(TownAgent a, WalkBrain b, float dt, double now)
        {
            TownGroup g = b.group;
            if (g == null || g.members.Count < 2 || now > g.until)
            {
                if (g != null && now > g.until && g.members.Count > 1)
                {
                    a.Emote(Emotes.Wave);
                }
                Leave(a, b);
                return;
            }
            if (!Go(a, b, b.spot, b.pace, dt))
            {
                a.now.pose = TownPose.Free;
                return;
            }
            Turn(a, Yaw(g.middle - a.now.at), dt);
            if (now >= g.turnAt)
            {
                g.turnAt = now + Rand(2.5f, 7f);
                g.speaks = g.members[random.Next(g.members.Count)];
            }
            bool speaks = g.speaks == a;
            a.now.pose = speaks ? TownPose.Talk : TownPose.Listen;
            if (now >= b.nextEmote)
            {
                b.nextEmote = now + Rand(2f, 6f);
                a.Emote(speaks ? Chance(0.4f) ? Emotes.Point : Chance(0.6f) ? Emotes.Shrug : Emotes.ThumbsUp : Chance(0.75f) ? Emotes.Nod : Emotes.ShakeHead);
            }
        }

        // ---------------------------------------------------------------- a bench

        private void Bench(TownAgent a, WalkBrain b, float dt, double now)
        {
            if (!SeatRegistry.TryGet(b.seat, out SeatInfo seat))
            {
                Leave(a, b);
                return;
            }
            if (b.step == 0)
            {
                if (now > b.until || !SeatService.IsFree(b.seat))
                {
                    Leave(a, b);
                }
                else if (Go(a, b, seat.standSpot, b.pace, dt))
                {
                    b.step = 1;
                    b.until = now + Rand(25f, 120f);
                }
                return;
            }
            if (now > b.until)
            {
                a.now.at = new Vector3(seat.standSpot.x, a.now.at.y, seat.standSpot.z);
                Leave(a, b);
                return;
            }
            a.now.pose = TownPose.Sit;
            a.now.at = seat.position;
            a.now.yaw = seat.yaw;
        }

        // ---------------------------------------------------------------- a shop

        private void Visit(TownAgent a, WalkBrain b, float dt, double now)
        {
            Outing o = outings[b.visit];
            switch (b.step)
            {
                case 0:
                    if (now > b.until)
                    {
                        Leave(a, b);
                    }
                    else if (Go(a, b, o.outside, b.pace, dt))
                    {
                        OpenDoor(o.door);
                        b.step = 1;
                        b.until = now + 0.7d;
                    }
                    break;
                case 1:
                case 5:
                    // The door needs a moment.
                    Turn(a, Yaw((b.step == 1 ? o.inside : o.outside) - a.now.at), dt);
                    b.step += now > b.until ? 1 : 0;
                    break;
                case 2:
                    b.step += Go(a, b, o.inside, b.pace, dt) ? 1 : 0;
                    break;
                case 3:
                    if (Go(a, b, o.deeper, b.pace * 0.8f, dt))
                    {
                        b.step = 4;
                        b.until = now + Rand(8f, 30f);
                        b.faceYaw = a.now.yaw;
                    }
                    break;
                case 4:
                    // Looking round. Behind a wall, out of sight, they may be through the back door as well.
                    if (now > b.nextEmote)
                    {
                        b.nextEmote = now + Rand(3f, 7f);
                        b.faceYaw = o.door.Yaw + Rand(-140f, 140f);
                        if (Chance(0.3f))
                        {
                            a.Emote(Emotes.Nod);
                        }
                    }
                    Turn(a, b.faceYaw, dt * 0.4f);
                    if (now > b.until)
                    {
                        if (Chance(0.3f) && Hidden(a))
                        {
                            Remove(a);
                            return;
                        }
                        OpenDoor(o.door);
                        b.step = 5;
                        b.until = now + 0.7d;
                    }
                    break;
                case 6:
                    b.step += Go(a, b, o.inside, b.pace, dt) ? 1 : 0;
                    break;
                default:
                    if (Go(a, b, o.outside, b.pace, dt))
                    {
                        Leave(a, b);
                    }
                    break;
            }
        }

        private static void OpenDoor(DoorSpec door)
        {
            if (CityDoorsNet.Instance != null && CityDoorsNet.Instance.IsSpawned)
            {
                CityDoorsNet.Instance.ServerOpen(door);
            }
        }
    }
}
