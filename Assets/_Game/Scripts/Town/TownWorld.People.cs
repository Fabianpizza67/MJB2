using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Rides;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>People on the pavement: walking, waiting at the lights, and getting out of the way.</summary>
    public sealed partial class TownWorld
    {
        /// <summary>From this number on it is ordinary clothes instead of a uniform (see CharacterMeshBuilder).</summary>
        public const byte FirstClothes = 32;
        private const int ClothesKinds = 216;
        private const float PersonTurn = 420f;
        private const float MostAside = 1.1f;
        private const float PatienceSeconds = 7f;

        private int AddPeople(in TownWatcher w, int most)
        {
            int place = HiddenPlace(w, PeopleFrom, PeopleTo);
            if (place < 0)
            {
                return 0;
            }
            int n = most >= 3 && Chance(0.16f) && OffTheRoad(walks.places[place]) ? Chance(0.4f) ? 3 : 2 : 1;
            TownGroup group = n > 1 ? new TownGroup { middle = walks.places[place], until = Clock() + Rand(25f, 90f) } : null;
            for (int i = 0; i < n; i++)
            {
                TownAgent a = AddPerson(TownKind.Person, walks.places[place], place);
                if (a == null)
                {
                    return i;
                }
                if (group != null)
                {
                    Join(group, a, i, n);
                    a.now.at = a.walk.spot;
                }
            }
            return n;
        }

        private TownAgent AddPerson(TownKind kind, Vector3 at, int place)
        {
            TownAgent a = Make(kind, at, Rand(0f, 360f));
            if (a == null)
            {
                return null;
            }
            a.look.variant = kind == TownKind.Officer ? Characters.Body.CharacterMeshBuilder.Police : kind == TownKind.Medic ? Characters.Body.CharacterMeshBuilder.Medic
                : (byte)(FirstClothes + random.Next(ClothesKinds));
            a.walk = new WalkBrain
            {
                from = place, to = place, pace = Rand(1.05f, 1.6f), side = Rand(0.2f, 0.5f), floor = at.y, reaction = Rand(0.05f, 0.45f), nextIdea = Clock() + Rand(3f, 20f)
            };
            if (place >= 0)
            {
                Onward(a, a.walk);
                Vector3 way = walks.places[a.walk.to] - at;
                a.now.yaw = Yaw(way);
            }
            return a;
        }

        private static float Yaw(Vector3 way)
        {
            return Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }

        /// <summary>At a place: which way now. Rather not back, and not over the road every time.</summary>
        private void Onward(TownAgent a, WalkBrain b)
        {
            int at = b.to;
            List<WalkLink> ways = walks.links[at];
            float best = float.MinValue;
            WalkLink go = default;
            bool found = false;
            for (int i = 0; i < ways.Count; i++)
            {
                float score = Rand(0f, 1f) - (ways[i].to == b.from ? 5f : 0f) - (ways[i].cross ? 0.45f : 0f);
                if (b.state == WalkState.Flee)
                {
                    score = Mathf.Sqrt(Flat(walks.places[ways[i].to], b.danger)) - (ways[i].to == b.from ? 3f : 0f);
                }
                if (score > best)
                {
                    best = score;
                    go = ways[i];
                    found = true;
                }
            }
            if (!found)
            {
                return;
            }
            b.from = at;
            b.to = go.to;
            b.crossing = go.cross;
            b.arm = go.arm;
            if (go.cross && b.state == WalkState.Walk)
            {
                b.state = WalkState.Wait;
                b.until = Clock() + PatienceSeconds;
            }
        }

        private void Walk(TownAgent a, WalkBrain b, float dt, double now)
        {
            a.now.speed = 0f;
            if (now < b.wayUntil && now >= b.wayFrom && MakesWay(a, b, dt))
            {
                Dodge(a, b, dt, now);
                return;
            }
            switch (b.state)
            {
                case WalkState.Walk:
                    if (b.crossing && LetsPass(a, b))
                    {
                        break;
                    }
                    AlongTheWay(a, b, b.pace * (b.crossing ? 1.2f : 1f), dt);
                    if (now >= b.nextIdea)
                    {
                        b.nextIdea = now + Rand(2f, 6f);
                        Idea(a, b, now);
                    }
                    break;
                case WalkState.Wait:
                    Turn(a, Yaw(walks.places[b.to] - a.now.at), dt);
                    if (MayCross(a, b, now))
                    {
                        b.state = WalkState.Walk;
                    }
                    break;
                case WalkState.Chat:
                    Chat(a, b, dt, now);
                    break;
                case WalkState.Bench:
                    Bench(a, b, dt, now);
                    break;
                case WalkState.Visit:
                    Visit(a, b, dt, now);
                    break;
                case WalkState.Flee:
                case WalkState.Call:
                case WalkState.Scared:
                    Fear(a, b, dt, now);
                    break;
                case WalkState.Down:
                    LieDown(a, b, dt, now);
                    return;
                case WalkState.Orders:
                    Follow(a, b, dt);
                    return;
                case WalkState.Bed:
                    return;
            }
            if (b.state != WalkState.Bench || b.step == 0)
            {
                Dodge(a, b, dt, now);
            }
        }

        // ---------------------------------------------------------------- feet

        private static void Turn(TownAgent a, float yaw, float dt)
        {
            a.now.yaw = Mathf.MoveTowardsAngle(a.now.yaw, yaw, PersonTurn * dt);
        }

        /// <summary>One step to a point. True when it is there.</summary>
        private bool Go(TownAgent a, WalkBrain b, Vector3 goal, float speed, float dt)
        {
            Vector3 way = goal - a.now.at;
            way.y = 0f;
            float left = way.magnitude;
            float step = speed * dt;
            if (left <= Mathf.Max(step, 0.06f))
            {
                Floor(a, b, dt);
                return true;
            }
            way /= left;
            Turn(a, Yaw(way), dt);
            a.now.at.x += way.x * step;
            a.now.at.z += way.z * step;
            a.now.speed = speed;
            Floor(a, b, dt);
            return false;
        }

        /// <summary>Feet on the ground: felt a few times a second, smooth in between.</summary>
        private void Floor(TownAgent a, WalkBrain b, float dt)
        {
            if ((b.feelIn -= dt) <= 0f)
            {
                b.feelIn = 0.15f;
                if (StandSpots.Floor(a.now.at, 0.6f, 1.2f, out float y))
                {
                    b.floor = y;
                }
            }
            a.now.at.y = Mathf.MoveTowards(a.now.at.y, b.floor, 2.2f * dt);
        }

        private void AlongTheWay(TownAgent a, WalkBrain b, float speed, float dt)
        {
            if (b.from < 0 || b.to < 0)
            {
                Leave(a, b);
                return;
            }
            Vector3 from = walks.places[b.from];
            Vector3 to = walks.places[b.to];
            Vector3 way = to - from;
            way.y = 0f;
            float length = Mathf.Max(0.01f, way.magnitude);
            way /= length;
            Vector3 right = new Vector3(way.z, 0f, -way.x);
            GiveRoom(a, b, way, dt);
            float left = Vector3.Dot(to - a.now.at, way);
            // Everybody keeps a little to the right, so two who meet pass each other.
            Vector3 goal = to - way * Mathf.Max(0f, left - 1.6f) + right * (b.crossing ? 0f : b.side) + b.aside;
            if (left < 0.45f)
            {
                b.crossing = false;
                Onward(a, b);
                return;
            }
            Go(a, b, goal, speed, dt);
        }

        /// <summary>Steps aside for players and for others who come the other way or stand still.</summary>
        private void GiveRoom(TownAgent a, WalkBrain b, Vector3 way, float dt)
        {
            Vector3 right = new Vector3(way.z, 0f, -way.x);
            float push = 0f;
            for (int i = 0; i < watchers.Count; i++)
            {
                if (!watchers[i].rides)
                {
                    push += Shy(a, watchers[i].at, way, right, 2.6f, 1.25f);
                }
            }
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent o = agents[i];
                if (o != a && o.look.IsPerson && (o.now.speed < 0.2f || Mathf.Abs(Mathf.DeltaAngle(o.now.yaw, a.now.yaw)) > 90f))
                {
                    push += Shy(a, o.now.at, way, right, 1.8f, 0.8f);
                }
            }
            float have = Vector3.Dot(b.aside, right);
            float want = Mathf.Clamp(push, -MostAside, MostAside);
            float next = Mathf.MoveTowards(have, want, (want == 0f ? 0.7f : 1.9f) * dt);
            // Only as far as there is pavement.
            if (Mathf.Abs(next) > Mathf.Abs(have) && Mathf.Abs(next) > 0.3f && b.feelIn <= dt
                && !TownWalks.Stands(new Vector2(a.now.at.x + right.x * (next - have) * 3f, a.now.at.z + right.z * (next - have) * 3f), false, out _))
            {
                next = have;
            }
            b.aside = right * next;
        }

        private static float Shy(TownAgent a, Vector3 other, Vector3 way, Vector3 right, float ahead, float beside)
        {
            Vector3 to = other - a.now.at;
            if (Mathf.Abs(to.x) > ahead || Mathf.Abs(to.z) > ahead || Mathf.Abs(to.y) > 1.5f)
            {
                return 0f;
            }
            float front = Vector3.Dot(to, way);
            float side = Vector3.Dot(to, right);
            if (front < -0.4f || front > ahead || Mathf.Abs(side) > beside)
            {
                return 0f;
            }
            // Away from where the other is; straight in front: to the right.
            float gone = side > 0.05f ? -1f : 1f;
            return gone * (beside - Mathf.Abs(side)) * 1.3f;
        }

        // ---------------------------------------------------------------- over the road

        private bool MayCross(TownAgent a, WalkBrain b, double now)
        {
            if (b.arm >= 0)
            {
                LightArm arm = TrafficLights.Arms[b.arm];
                return TrafficLights.Walkers(arm.junction, arm.alongZ, now) == WalkSign.Green;
            }
            Vector3 middle = (a.now.at + walks.places[b.to]) * 0.5f;
            bool patient = now < b.until;
            for (int i = 0; i < movers.Count; i++)
            {
                if (Comes(movers[i].at, movers[i].velocity, middle, movers[i].bus ? 9f : 5.5f))
                {
                    return false;
                }
            }
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent o = agents[i];
                // After a while they step out, when the driver can still stop easily.
                if (o.drive != null && o.now.speed > 0.8f && Comes(o.now.at, o.Forward * o.now.speed, middle, patient ? 4f : 2.2f))
                {
                    return false;
                }
                if (o.drive != null && o.drive.tow != null && TrailerThere(o, a.now.at, walks.places[b.to]))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Halfway over the road and something comes through the piece in front of their feet: stand still for a moment.</summary>
        private bool LetsPass(TownAgent a, WalkBrain b)
        {
            Vector3 way = walks.places[b.to] - a.now.at;
            way.y = 0f;
            Vector3 ahead = a.now.at + way.normalized * 2.4f;
            for (int i = 0; i < movers.Count; i++)
            {
                TownMover m = movers[i];
                if (m.speed > 1.5f && Mathf.Abs(m.at.x - ahead.x) < 45f && Mathf.Abs(m.at.z - ahead.z) < 45f && Strip(m, ahead, 0.5f) && !Strip(m, a.now.at, 0.35f))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>In the strip of road that it drives over in the next seconds.</summary>
        private static bool Strip(in TownMover m, Vector3 point, float room)
        {
            Vector3 way = m.velocity / m.speed;
            Vector3 to = point - m.at;
            float along = to.x * way.x + to.z * way.z;
            return along > -m.halfLength - 0.5f && along < m.speed * 3f + m.halfLength && Mathf.Abs(to.x * way.z - to.z * way.x) < m.halfWidth + room;
        }

        /// <summary>It reaches a point within some seconds.</summary>
        private static bool Comes(Vector3 at, Vector3 velocity, Vector3 point, float seconds)
        {
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            if (speed < 0.8f)
            {
                return false;
            }
            Vector3 to = point - at;
            float along = (to.x * velocity.x + to.z * velocity.z) / speed;
            float aside = Mathf.Abs(to.x * velocity.z - to.z * velocity.x) / speed;
            return along > -3f && along < speed * seconds + 4f && aside < 5f;
        }

        // ---------------------------------------------------------------- out of the way of cars

        /// <summary>A car of a player that comes at them: they jump aside, after a moment that is different for everybody.</summary>
        private void Dodge(TownAgent a, WalkBrain b, float dt, double now)
        {
            for (int i = 0; i < movers.Count; i++)
            {
                TownMover m = movers[i];
                Vector3 to = a.now.at - m.at;
                if (m.speed < 3f || Mathf.Abs(to.x) > 40f || Mathf.Abs(to.z) > 40f || Mathf.Abs(to.y) > 2.5f)
                {
                    continue;
                }
                Vector3 way = m.velocity / m.speed;
                float along = to.x * way.x + to.z * way.z;
                float aside = to.x * way.z - to.z * way.x;
                if (along < 0f || along > m.speed * 1.25f + m.halfLength + 1f || Mathf.Abs(aside) > m.halfWidth + 0.75f)
                {
                    continue;
                }
                b.carFor += dt;
                if (b.carFor < b.reaction)
                {
                    return;
                }
                Vector3 away = new Vector3(way.z, 0f, -way.x) * (aside >= 0f ? 1f : -1f);
                Vector3 next = a.now.at + away * (4.2f * dt);
                if (!TownWalks.Stands(new Vector2(next.x + away.x * 0.4f, next.z + away.z * 0.4f), false, out _))
                {
                    away = -away;
                    next = a.now.at + away * (4.2f * dt);
                    if (!TownWalks.Stands(new Vector2(next.x + away.x * 0.4f, next.z + away.z * 0.4f), false, out _))
                    {
                        return;
                    }
                }
                if (b.state == WalkState.Chat || b.state == WalkState.Bench || b.state == WalkState.Scared || b.state == WalkState.Call)
                {
                    Leave(a, b);
                }
                a.now.pose = TownPose.Free;
                a.now.at = new Vector3(next.x, a.now.at.y, next.z);
                a.now.yaw = Mathf.MoveTowardsAngle(a.now.yaw, Yaw(away), 900f * dt);
                a.now.speed = 4.2f;
                Floor(a, b, dt);
                if (now > b.nextEmote)
                {
                    b.nextEmote = now + 6d;
                    a.Emote(Chance(0.5f) ? Emotes.ShakeHead : Emotes.Shrug);
                }
                return;
            }
            b.carFor = Mathf.Max(0f, b.carFor - dt);
        }

        /// <summary>Stops what they were doing and walks on from the nearest place.</summary>
        private void Leave(TownAgent a, WalkBrain b)
        {
            b.group?.members.Remove(a);
            b.group = null;
            b.seat = -1;
            b.visit = -1;
            b.step = 0;
            b.aside = Vector3.zero;
            b.crossing = false;
            b.wayUntil = 0d;
            b.state = WalkState.Walk;
            b.nextIdea = Clock() + Rand(6f, 25f);
            a.now.pose = TownPose.Free;
            int place = walks.Nearest(a.now.at, 40f);
            // Who got out of a car has no place of their own yet: then the nearest one will do, however far it is.
            place = place < 0 && b.to < 0 ? walks.Nearest(a.now.at, 5000f) : place;
            if (place >= 0)
            {
                b.from = b.to = place;
            }
        }

        /// <summary>For police and medics: straight to a goal and face something there.</summary>
        private void Follow(TownAgent a, WalkBrain b, float dt)
        {
            Vector3 step = b.route != null ? RouteStep(a, b, dt) : b.goal;
            b.there = Go(a, b, step, b.hurry, dt) && step == b.goal || Flat(a.now.at, b.goal) < 0.3f;
            if (b.there)
            {
                Turn(a, b.faceYaw, dt);
            }
        }
    }
}
