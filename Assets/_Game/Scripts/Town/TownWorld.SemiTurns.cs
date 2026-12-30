using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Vehicles;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// A semi at a crossing. It only goes when all of it can leave again on the other side: the way is free, there is room behind the crossing, and the piece
    /// of the other lane that it needs to swing out is empty. Two crossings close to each other are taken together or not at all.
    /// </summary>
    public sealed partial class TownWorld
    {
        /// <summary>From here on others already leave room for it.</summary>
        private const float ClaimMetres = 30f;
        /// <summary>Who has to stay back for it stops this much further away than it needs.</summary>
        private const float KeptMore = 0.6f;
        /// <summary>The bend that it holds is still to come.</summary>
        private const float NotYet = -1000f;
        /// <summary>This near its stop line it wants the short piece behind the crossing to be empty.</summary>
        private const float ReserveMetres = 8f;
        /// <summary>After waiting this long at green the others let it go first.</summary>
        private const float FirstAfter = 4f;
        /// <summary>For somebody beside the trailer in a bend it waits no longer than this.</summary>
        private const float SqueezeSeconds = 10f;

        private void ChooseSemi(DriveBrain b)
        {
            List<DrivePiece> ways = semis.Ways(b.on.lane);
            b.next = b.then != null && b.then.from == b.on.lane ? b.then : ways[random.Next(ways.Count)];
        }

        /// <summary>The tail left the crossing: the next may go. With a second one right behind it, that is the one it is on now.</summary>
        private static void LeaveCrossing(DriveBrain b)
        {
            if (b.holds != null && b.on.lane == b.holds.from && b.speed < 0.3f && b.inTheWay != InTheWay.Nothing && b.clear < b.on.length - b.s)
            {
                // Somebody got in front of it before the stop line. They wait for who has the crossing, so it gives that back and asks again.
                b.holds = b.then = null;
            }
            if (b.holds != null && b.past > b.Whole + 0.5f)
            {
                b.holds = b.then;
                b.then = null;
                b.past = b.holds != null && b.on.lane == b.holds.to ? b.s - b.holds.skip : NotYet;
            }
        }

        /// <summary>Two ways over a crossing that cannot be driven at once.</summary>
        private static bool Cross(DrivePiece mine, DriveBrain b, DrivePiece other, DriveBrain d)
        {
            if (other == null || other.node != mine.node)
            {
                return false;
            }
            if (mine.swept != null || other.swept != null)
            {
                return SemiRoads.Touches(mine, other, b.bike || d.bike);
            }
            return d.net == b.net ? b.net.Conflict(mine, other) : TownRoads.Touches(mine, other, 1.7f);
        }

        /// <summary>
        /// It is in front of the semi and goes the same way, so the semi cannot go before this one has gone. Not only by the number of the lane: at the side
        /// roads of the polder two lanes lie over each other. Somebody on a bike beside a semi that has the crossing already does wait.
        /// </summary>
        private static bool StandsBefore(DriveBrain b, DriveBrain semi)
        {
            int lane = b.on.lane;
            return semi.tow != null && lane >= 0 && (lane == semi.on.lane && b.s > semi.s && semi.holds == null
                || semi.behind != null && semi.behind.drive == b && (semi.holds != null && lane == semi.holds.to || Mathf.Abs(Mathf.DeltaAngle(semi.behind.now.yaw, semi.tow.yaw)) < 40f));
        }

        /// <summary>
        /// It took its turn, but something still stands between it and the stop line. A semi does not wait for that, or both would wait for ever; when the
        /// semi goes, this one loses its turn and asks again.
        /// </summary>
        private static bool Queues(DriveBrain d)
        {
            return d.tow == null && d.holds != null && d.on.lane == d.holds.from && d.speed < 0.5f && d.clear < d.on.length - d.s;
        }

        /// <summary>Somebody took a crossing in a way that is against this one.</summary>
        private static bool Against(DrivePiece bend, DriveBrain b, DriveBrain d)
        {
            return !StandsBefore(b, d) && (!(b.tow != null && Queues(d)) && Cross(bend, b, d.holds, d) || Cross(bend, b, d.then, d));
        }

        /// <summary>
        /// Metres before its stop line where a car has to wait because a semi will come over its lane there, or 0. <paramref name="turns"/>: the semi is
        /// turning now.
        /// </summary>
        private float KeptBack(DriveBrain b, out bool turns)
        {
            turns = false;
            float back = 0f;
            int lane = b.on.lane;
            for (int i = 0; i < rigs.Count; i++)
            {
                DriveBrain d = rigs[i].drive;
                if (d.holds != null)
                {
                    float now = Mathf.Max(Needs(d.holds, lane), Needs(d.then, lane));
                    turns |= now > 0f;
                    back = Mathf.Max(back, now);
                }
                else if (d.on.lane >= 0 && d.next != null && d.on.length - d.s < ClaimMetres)
                {
                    back = Mathf.Max(back, Needs(d.next, lane));
                    List<DrivePiece> after = SemiRoads.TooShort(roads, d.next.to, semis.whole) ? semis.Ways(d.next.to) : null;
                    for (int k = 0; after != null && k < after.Count; k++)
                    {
                        back = Mathf.Max(back, Needs(after[k], lane));
                    }
                }
            }
            return back;
        }

        /// <summary>A car waits a moment: a semi needs the short piece behind this turn, or stood long enough and can go now.</summary>
        private bool LeavesToSemi(DriveBrain b, DrivePiece bend, double now)
        {
            // Who already stands where the semi will come has to get away from there.
            if (!b.bike && KeptBack(b, out bool turning) > b.on.length - b.s + 0.4f && !turning)
            {
                return false;
            }
            for (int i = 0; i < rigs.Count; i++)
            {
                DriveBrain d = rigs[i].drive;
                bool turns = d.holds != null;
                DrivePiece way = turns ? d.holds : d.next;
                if (b.on == d.on || StandsBefore(b, d) || way == null || !turns && (d.on.lane < 0 || d.on.length - d.s > ReserveMetres))
                {
                    continue;
                }
                bool brief = turns ? d.then != null : SemiRoads.TooShort(roads, way.to, semis.whole);
                if (brief && (bend.to | 1) == (way.to | 1) || !turns && now < d.first && Cross(bend, b, way, d))
                {
                    return true;
                }
            }
            return false;
        }

        private static float Needs(DrivePiece bend, int lane)
        {
            return bend != null && bend.clear > 0f && (bend.to ^ 1) == lane ? bend.clear + KeptMore : 0f;
        }

        /// <summary>Takes the crossing, or both when there is no room to wait in between.</summary>
        private bool HoldSemi(TownAgent a, DriveBrain b, bool light, double now)
        {
            DrivePiece bend = b.next;
            DrivePiece then = null;
            bool brief = SemiRoads.TooShort(roads, bend.to, semis.whole);
            if (b.waits > FirstAfter && (!brief || GreenThen(b, bend, now) || GreenThen(b, bend, now + 3d)))
            {
                b.first = now + 0.7d;
            }
            if (brief)
            {
                List<DrivePiece> after = semis.Ways(bend.to);
                int from = random.Next(after.Count);
                for (int i = 0; then == null && i < after.Count; i++)
                {
                    DrivePiece way = after[(from + i) % after.Count];
                    then = GreenThen(b, bend, now) && MayTurn(a, b, way) ? way : null;
                }
                if (then == null || !Empty(roads.lanes[bend.to], 0f, roads.lanes[bend.to].length) || !Room(a, bend.to, 0f, roads.lanes[bend.to].length))
                {
                    return false;
                }
            }
            DrivePiece last = then ?? bend;
            float needs = last.skip + b.Whole + 1.5f;
            if (!MayTurn(a, b, bend) || !Room(a, last.to, 0f, needs) || !Empty(roads.lanes[last.to], 0f, needs))
            {
                return false;
            }
            Vector2 node = roads.graph.nodes[bend.node].At;
            if (PlayerComes(a, bend, light, new Vector3(node.x, a.now.at.y, node.y)))
            {
                return false;
            }
            for (int i = 0; i < agents.Count; i++)
            {
                DriveBrain d = agents[i].drive;
                if (d != null && Queues(d) && (Cross(bend, b, d.holds, d) || then != null && Cross(then, b, d.holds, d)))
                {
                    d.holds = null;
                }
            }
            b.holds = bend;
            b.then = then;
            b.past = NotYet;
            return true;
        }

        /// <summary>The light at the end of a short lane is green when the semi gets there, and long enough.</summary>
        private bool GreenThen(DriveBrain b, DrivePiece bend, double now)
        {
            int arm = roads.arm[bend.to];
            if (arm < 0)
            {
                return true;
            }
            float metres = bend.length + roads.lanes[bend.to].length - bend.skip + Mathf.Max(0f, b.on.length - b.s);
            float seconds = Mathf.Abs(bend.turn) > 25f ? metres / BendSemi + (b.speed < 1f ? 1.5f : 0f) : b.speed < 3f ? Mathf.Sqrt(2f * metres / b.push) : metres / b.speed;
            LightArm there = TrafficLights.Arms[arm];
            return TrafficLights.Cars(there, now + seconds) == LightColour.Green && TrafficLights.Cars(there, now + seconds + 2d) == LightColour.Green;
        }

        /// <summary>Nobody is on the way of this turn, and the piece of the other lane that it needs is empty.</summary>
        private bool MayTurn(TownAgent a, DriveBrain b, DrivePiece bend)
        {
            int other = bend.to ^ 1;
            DrivePiece back = bend.clear > 0f ? roads.lanes[other] : null;
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent o = agents[i];
                if (o == a || o.drive == null || o.gone)
                {
                    continue;
                }
                DriveBrain d = o.drive;
                if (Against(bend, b, d) || d.on.lane < 0 && Cross(bend, b, d.on, d))
                {
                    return false;
                }
                if (back != null && d.net == b.net && back.length < bend.clear + KeptMore + d.length && (d.on == back || d.holds != null && d.holds.to == other))
                {
                    // On that lane or on its way there, and there is no room on it to stay back.
                    return false;
                }
                if (back != null && d.on == back && back.length - d.s < bend.clear + 0.1f + (d.speed > 1f ? d.speed * d.speed / (2f * Braking) + 3f : 0f))
                {
                    return false;
                }
            }
            if (back == null)
            {
                return true;
            }
            Vector2 stop = back.points[1];
            Vector2 way = (back.points[1] - back.points[0]).normalized;
            for (int i = 0; i < movers.Count; i++)
            {
                // A player on that lane does not know that they should stay back: nobody close, nobody who comes.
                TownMover m = movers[i];
                Vector2 to = stop - new Vector2(m.at.x, m.at.z);
                float metres = Vector2.Dot(to, way);
                float comes = m.velocity.x * way.x + m.velocity.z * way.y;
                if (Mathf.Abs(to.x * way.y - to.y * way.x) < 1.7f && metres > -3f && metres < bend.clear + m.halfLength + Mathf.Max(0f, comes) * 6f)
                {
                    return false;
                }
            }
            return Empty(back, back.length - Mathf.Min(bend.clear, back.length), back.length);
        }

        /// <summary>No other vehicle of the town stands or crawls on this part of a lane.</summary>
        private bool Room(TownAgent a, int lane, float from, float to)
        {
            DrivePiece line = roads.lanes[lane];
            // On a short piece somebody on a bike counts too; on a longer one they have their own lane.
            bool bikes = line.length < semis.whole;
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent o = agents[i];
                if (o != a && !o.gone && o.drive != null && (o.drive.on == line || bikes && o.drive.on.lane == lane) && o.drive.s > from && o.drive.s - o.drive.Whole < to + o.drive.speed * -2f)
                {
                    return false;
                }
            }
            // Behind a short piece the street goes on: there has to be room as well.
            List<DrivePiece> on = to > line.length ? semis.Ways(lane) : null;
            return on == null || Room(a, on[0].to, 0f, to - line.length);
        }

        /// <summary>Nothing of the real world stands on this part of a lane, like a parked car. People walk on.</summary>
        private bool Empty(DrivePiece line, float from, float to)
        {
            Vector2 way = (line.points[1] - line.points[0]).normalized;
            Quaternion turn = Quaternion.LookRotation(new Vector3(way.x, 0f, way.y));
            for (float s = from + 2f; s < to + 2f; s += 4f)
            {
                Vector2 p = line.At(Mathf.Min(s, line.length));
                int n = Physics.OverlapBoxNonAlloc(new Vector3(p.x, 1.1f, p.y), new Vector3(1.1f, 0.5f, 2f), InFront, turn, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (!(InFront[i] is CharacterController) && !bodies.ContainsKey(InFront[i].GetInstanceID()))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>It is too long to overtake. Only something that really stands on the road, like a car that somebody left there, it goes round, and only with a lot of room.</summary>
        private bool SemiPasses(DriveBrain b)
        {
            return b.inTheWay == InTheWay.Pass && b.behind == null && b.holds == null && b.s > b.Whole + 5f && b.on.length - b.s > 90f;
        }

        /// <summary>A car that overtakes now would end up beside a semi in front of it, or meet one that comes the other way.</summary>
        private bool SemiAhead(DriveBrain b)
        {
            for (int i = 0; i < rigs.Count; i++)
            {
                DriveBrain d = rigs[i].drive;
                int lane = d.on.lane >= 0 ? d.on.lane : d.on.to;
                int then = d.on.lane >= 0 && d.next != null && d.on.length - d.s < 100f ? d.next.to : -1;
                if (d.on.lane == b.on.lane && d.s > b.s && d.s - d.Whole - b.s < 45f || (lane ^ 1) == b.on.lane || then >= 0 && (then ^ 1) == b.on.lane)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>In a bend the trailer comes in to the inside: the driver looks in the mirror and waits for who stands there.</summary>
        private void Squeeze(TownAgent a, DriveBrain b)
        {
            DrivePiece turn = b.on.lane < 0 ? b.on : b.holds;
            bool there = false;
            if (turn != null && Mathf.Abs(turn.turn) > 25f && Mathf.Abs(a.now.bend) > 4f)
            {
                float side = Mathf.Sign(turn.turn);
                for (int i = 0; i < agents.Count && !there; i++)
                {
                    TownAgent o = agents[i];
                    there = !o.gone && (o.look.IsPerson || o.look.kind == TownKind.Bike) && InMirror(b.tow, side, 0.4f, o.now.at);
                }
                for (int i = 0; i < movers.Count && !there; i++)
                {
                    there = InMirror(b.tow, side, movers[i].halfWidth + 0.3f, movers[i].at);
                }
                for (int i = 0; i < watchers.Count && !there; i++)
                {
                    there = !watchers[i].rides && InMirror(b.tow, side, 0.4f, watchers[i].at);
                }
            }
            b.squeezed = there ? b.squeezed + 0.2f : Mathf.Max(0f, b.squeezed - 0.1f);
            if (there && b.squeezed < SqueezeSeconds)
            {
                b.clear = 0f;
                b.inTheWay = InTheWay.Person;
            }
        }

        private static bool InMirror(TownTow tow, float side, float room, Vector3 at)
        {
            Vector3 local = Quaternion.Euler(0f, -tow.yaw, 0f) * (at - tow.at);
            float x = local.x * side;
            return Mathf.Abs(local.y) < 2f && Mathf.Abs(local.z) < tow.HalfLength + 0.3f && x > 0.3f && x < tow.HalfWidth + room;
        }
    }
}
