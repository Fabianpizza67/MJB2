using CityGame.Rides;
using CityGame.Vehicles;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>A police car off its lane: straight at somebody it sees, else along the streets, never through a wall and never over people.</summary>
    public sealed partial class TownWorld
    {
        private const float ThinkSeconds = 0.6f;
        private const float SeesStraight = 60f;

        private void StartChase(TownAgent a, TownCase c)
        {
            if (a.chase == null)
            {
                a.chase = new ChaseBrain { state = new RideState { x = a.now.at.x, y = a.now.at.y, z = a.now.at.z, yaw = a.now.yaw, speed = a.drive.speed }, world = new RideWorld(a.drive.body) { peopleStop = true } };
            }
            a.chase.work = c;
            a.chase.look = null;
            a.chase.returns = false;
            a.drive.holds = null;
            a.drive.ghost = false;
            a.drive.arrived = false;
            a.busy = true;
        }

        private void DriveFree(TownAgent a, ChaseBrain b, float dt, double now)
        {
            if (b.returns && BackToLane(a, b))
            {
                return;
            }
            bool parked = b.work == null && !b.returns;
            Vector3 goal = parked ? a.now.at : b.returns ? LaneAhead(a) : b.look ?? b.work.lastPlace;
            if ((b.thinkIn -= dt) <= 0f)
            {
                b.thinkIn = ThinkSeconds;
                b.direct = Flat(a.now.at, goal) < SeesStraight * SeesStraight && StraightTo(a, goal);
                if (!b.direct && !RoadGraph.City.Find(new Vector2(a.now.at.x, a.now.at.z), new Vector2(goal.x, goal.z), b.route))
                {
                    b.direct = true;
                }
            }
            RideCommand command = Steer(a, b, goal, parked, dt);
            b.rest = Mathf.Min(b.rest + dt, RideMotion.Step * 4f);
            while (b.rest >= RideMotion.Step)
            {
                b.rest -= RideMotion.Step;
                RideMotion.Move(ref b.state, ChaseBrain.Spec, command, b.world);
            }
            a.now.at = b.state.Position;
            a.now.yaw = b.state.yaw;
            a.now.speed = Mathf.Abs(b.state.speed);
            a.drive.speed = a.now.speed;
            int lamps = b.returns ? 0 : TownLamps.Blue;
            lamps |= b.work != null && b.work.step == CaseStep.Chase ? TownLamps.Siren : 0;
            lamps |= command.brake || a.now.speed < 0.3f ? TownLamps.Brake : 0;
            a.now.extra = (byte)lamps;
            if (a.drive.body != null)
            {
                a.drive.body.enabled = true;
                a.drive.body.transform.SetPositionAndRotation(a.now.at, Quaternion.Euler(b.state.pitch, b.state.yaw, 0f));
            }
        }

        private RideCommand Steer(TownAgent a, ChaseBrain b, Vector3 goal, bool parked, float dt)
        {
            float v = b.state.speed;
            float end = Mathf.Sqrt(Flat(a.now.at, goal));
            float keep = b.returns ? 0f : b.keep;
            if (parked || end < keep)
            {
                b.stuck = 0f;
                return new RideCommand { brake = true };
            }
            if (b.reverse > 0f)
            {
                b.reverse -= dt;
                return new RideCommand { push = -1f, turn = b.backTurn };
            }
            // Before a corner it looks less far ahead, or it would cut it, over the kerb and into the posts.
            Vector3 soon = b.direct ? goal : Ahead(a, b.route, 5f + Mathf.Abs(v) * 0.9f, goal);
            float corner = Mathf.InverseLerp(12f, 45f, Mathf.Abs(Mathf.DeltaAngle(b.state.yaw, Yaw(soon - a.now.at))));
            Vector3 near = b.direct ? goal : Ahead(a, b.route, Mathf.Lerp(6f + Mathf.Abs(v) * 0.55f, 3.5f + Mathf.Abs(v) * 0.3f, corner), goal);
            Vector3 later = b.direct ? goal : Ahead(a, b.route, 10f + Mathf.Abs(v) * 1.5f, goal);
            Vector3 to = near - a.now.at;
            float angle = Mathf.DeltaAngle(b.state.yaw, Yaw(to));
            float bend = Mathf.Abs(Mathf.DeltaAngle(b.state.yaw, Yaw(later - a.now.at)));
            // The sharper what comes, the slower; and slower close to the end.
            float top = Mathf.Lerp(ChaseBrain.Spec.topSpeed * Mathf.Lerp(0.55f, 1f, b.effort), 6.5f, Mathf.Clamp01((Mathf.Max(bend, Mathf.Abs(angle)) - 4f) / 50f));
            top = Mathf.Min(top, Mathf.Sqrt(2f * 6.5f * Mathf.Max(0f, end - keep)) + TargetSpeed(b));
            top = b.returns ? Mathf.Min(top, 9f) : top;
            top = Mathf.Min(top, PeopleAhead(a, v));
            b.stuck = Mathf.Abs(v) < 0.5f && top > 1f ? b.stuck + dt : 0f;
            // Turning round in a street: a little back with the wheel the other way, and on.
            bool turnsRound = Mathf.Abs(angle) > 60f;
            if (b.stuck > (turnsRound ? 0.4f : 1.2f))
            {
                b.stuck = 0f;
                b.stuckTimes++;
                b.reverse = turnsRound ? 1.5f : 1.1f;
                b.backTurn = turnsRound ? -Mathf.Sign(angle) : b.stuckTimes % 2 == 0 ? 0.8f : -0.8f;
                b.thinkIn = 0f;
                if (b.stuckTimes > 5 && Hidden(a))
                {
                    Remove(a);
                }
            }
            float turn = Mathf.Clamp(angle / 28f, -1f, 1f);
            return v > top + 1.5f ? new RideCommand { turn = turn, push = -0.9f } : v > top ? new RideCommand { turn = turn } : new RideCommand { turn = turn, push = Mathf.Clamp01((top - v) / 4f + 0.25f) };
        }

        /// <summary>Somebody drives away from officers on foot: they get in again, or go back to their round when there is no car. Nobody runs in front of a police car.</summary>
        private void BackIn(TownCase c, Vector3 at)
        {
            for (int i = c.officers.Count - 1; i >= 0; i--)
            {
                TownAgent o = c.officers[i];
                if (Flat(o.now.at, at) < 30f * 30f)
                {
                    continue;
                }
                bool near = false;
                for (int k = 0; k < c.units.Count; k++)
                {
                    near |= Flat(c.units[k].now.at, o.now.at) < 12f * 12f;
                }
                c.officers.RemoveAt(i);
                o.now.pose = TownPose.Free;
                if (near)
                {
                    Remove(o);
                }
                else
                {
                    o.busy = false;
                    Leave(o, o.walk);
                }
            }
        }

        /// <summary>How fast the one in front drives: there is no need to stop behind somebody who does not.</summary>
        private float TargetSpeed(ChaseBrain b)
        {
            for (int i = 0; b.work != null && !b.look.HasValue && i < movers.Count; i++)
            {
                if (movers[i].driver == b.work.client)
                {
                    return movers[i].speed;
                }
            }
            return 0f;
        }

        /// <summary>They never drive over people, whatever the hurry.</summary>
        private float PeopleAhead(TownAgent a, float speed)
        {
            float top = 100f;
            Vector3 way = a.Forward;
            float far = 5f + speed * speed / 14f;
            for (int i = 0; i < agents.Count + watchers.Count; i++)
            {
                bool npc = i < agents.Count;
                if (npc && !agents[i].look.IsPerson || !npc && watchers[i - agents.Count].rides)
                {
                    continue;
                }
                Vector3 to = (npc ? agents[i].now.at : watchers[i - agents.Count].at) - a.now.at;
                float along = to.x * way.x + to.z * way.z;
                float aside = Mathf.Abs(to.x * way.z - to.z * way.x);
                if (along > 0f && along < far && aside < 1.5f)
                {
                    top = Mathf.Min(top, Mathf.Sqrt(14f * Mathf.Max(0f, along - 3.6f)));
                }
            }
            return top;
        }

        /// <summary>A point so many metres further along the streets, on the right side of the road.</summary>
        private static Vector3 Ahead(TownAgent a, RoadRoute route, float metres, Vector3 goal)
        {
            Vector2 at = new Vector2(a.now.at.x, a.now.at.z);
            int from = 1;
            float least = float.MaxValue;
            Vector2 on = at;
            for (int i = 1; i < route.points.Count; i++)
            {
                float t = RoadGraph.Along(route.points[i - 1], route.points[i], at);
                Vector2 p = Vector2.Lerp(route.points[i - 1], route.points[i], t);
                float far = (p - at).sqrMagnitude;
                if (far < least)
                {
                    least = far;
                    from = i;
                    on = p;
                }
            }
            for (int i = from; i < route.points.Count; i++)
            {
                float left = Vector2.Distance(on, route.points[i]);
                if (left >= metres)
                {
                    Vector2 way = (route.points[i] - on) / left;
                    Vector2 p = on + way * metres + new Vector2(way.y, -way.x) * TownRoads.CarOffset;
                    return new Vector3(p.x, goal.y, p.y);
                }
                metres -= left;
                on = route.points[i];
            }
            return goal;
        }

        /// <summary>Room for a car all the way, but for what is around the goal itself.</summary>
        private bool StraightTo(TownAgent a, Vector3 goal)
        {
            Vector3 way = goal - a.now.at;
            way.y = 0f;
            float length = way.magnitude;
            if (length < 7f)
            {
                return true;
            }
            way /= length;
            int n = Physics.BoxCastNonAlloc(a.now.at + Vector3.up * 1.05f, new Vector3(0.95f, 0.45f, 0.2f), way, Rays, Quaternion.LookRotation(way), length - 5f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Rays[i].collider != a.drive.body && !(Rays[i].collider is CharacterController))
                {
                    return false;
                }
            }
            // No short cut through a canal.
            for (float d = 4f; d < length; d += 4f)
            {
                if (!StandSpots.Floor(a.now.at + way * d, 1f, 2f, out float y) || y < -0.25f)
                {
                    return false;
                }
            }
            return true;
        }

        // ---------------------------------------------------------------- back to work

        private Vector3 LaneAhead(TownAgent a)
        {
            int lane = roads.Nearest(new Vector2(a.now.at.x, a.now.at.z), out float s, out _);
            Vector2 p = roads.lanes[lane].At(Mathf.Min(s + 11f, roads.lanes[lane].length));
            return new Vector3(p.x, a.now.at.y, p.y);
        }

        /// <summary>On a lane and looking along it: an ordinary patrol again.</summary>
        private bool BackToLane(TownAgent a, ChaseBrain b)
        {
            if (Hidden(a))
            {
                Remove(a);
                return true;
            }
            int lane = roads.Nearest(new Vector2(a.now.at.x, a.now.at.z), out float s, out float far);
            DrivePiece on = roads.lanes[lane];
            Vector2 way = on.points[1] - on.points[0];
            float turn = Mathf.Abs(Mathf.DeltaAngle(a.now.yaw, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg));
            if (far > 0.8f || turn > 22f || s > on.length - 4f || s < 3f)
            {
                return false;
            }
            DriveBrain d = a.drive;
            Vector2 ahead = way.normalized;
            Vector2 off = new Vector2(a.now.at.x, a.now.at.z) - on.At(s);
            d.on = on;
            d.before = null;
            d.next = null;
            d.s = s + d.length * 0.5f;
            d.aside = off.x * -ahead.y + off.y * ahead.x;
            d.wantAside = 0f;
            d.passing = false;
            d.speed = Mathf.Max(0f, b.state.speed);
            a.chase = null;
            Wander(a);
            return true;
        }
    }
}
