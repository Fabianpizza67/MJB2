using CityGame.Characters.Animation;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>A player honks: people on the road in front of it step aside, also those who stand there and talk.</summary>
    public sealed partial class TownWorld
    {
        private const float HonkAhead = 16f;
        private const float HonkPerSpeed = 1.4f;
        private const float HonkBeside = 0.9f;
        private const float HonkRoom = 0.75f;
        private const float HonkPace = 2.7f;
        private const double HonkStays = 4.5d;
        private const float Furthest = 9f;

        /// <summary>Every frame, once the vehicles of the players are known.</summary>
        private void Honks(double now)
        {
            for (int i = 0; i < movers.Count; i++)
            {
                if (movers[i].honks)
                {
                    HearHorn(movers[i], now);
                }
            }
        }

        private void HearHorn(in TownMover m, double now)
        {
            Vector3 way = Quaternion.Euler(0f, m.yaw, 0f) * Vector3.forward;
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                if (a.gone || a.busy || a.look.kind != TownKind.Person || a.walk == null || now < a.walk.wayUntil || !Hears(a.walk) || !InFrontOf(m, way, a.now.at, 0f))
                {
                    continue;
                }
                if (a.walk.group != null)
                {
                    GroupAside(a.walk.group, m, way, now);
                }
                else if (Room(m, way, a.now.at, out Vector3 spot))
                {
                    StepAside(a, a.walk, spot, now);
                }
            }
        }

        private static bool Hears(WalkBrain b)
        {
            return b.state == WalkState.Walk || b.state == WalkState.Wait || b.state == WalkState.Chat || b.state == WalkState.Call;
        }

        /// <summary>In the strip that the vehicle would drive over next.</summary>
        private static bool InFrontOf(in TownMover m, Vector3 way, Vector3 at, float more)
        {
            Vector3 to = at - m.at;
            float along = to.x * way.x + to.z * way.z;
            float aside = Mathf.Abs(to.x * way.z - to.z * way.x);
            return Mathf.Abs(to.y) < 2f && along > -1f && along < m.halfLength + HonkAhead + m.speed * HonkPerSpeed && aside < m.halfWidth + HonkBeside + more;
        }

        /// <summary>The nearest place beside the strip where somebody can stand: rather on the pavement than on the other half of the road.</summary>
        private static bool Room(in TownMover m, Vector3 way, Vector3 at, out Vector3 spot)
        {
            Vector3 right = new Vector3(way.z, 0f, -way.x);
            float now = (at.x - m.at.x) * right.x + (at.z - m.at.z) * right.z;
            float edge = m.halfWidth + HonkBeside + HonkRoom;
            float first = now >= 0f ? 1f : -1f;
            for (int pass = 0; pass < 2; pass++)
            {
                for (float more = 0f; more <= Furthest; more += 0.6f)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        float to = (side == 0 ? first : -first) * (edge + more);
                        // Not in front of the car to the other side when this side will do as well.
                        if (side == 1 && more < 1.8f)
                        {
                            continue;
                        }
                        Vector3 p = at + right * (to - now);
                        if (TownWalks.Stands(new Vector2(p.x, p.z), pass == 0, out spot))
                        {
                            return true;
                        }
                    }
                }
            }
            spot = at;
            return false;
        }

        private void StepAside(TownAgent a, WalkBrain b, Vector3 spot, double now)
        {
            b.waySpot = spot;
            b.wayFrom = now + b.reaction;
            b.wayUntil = now + HonkStays;
        }

        /// <summary>Who stands and talks goes on talking a few metres further.</summary>
        private void GroupAside(TownGroup g, in TownMover m, Vector3 way, double now)
        {
            if (!Room(m, way, g.middle, out Vector3 middle))
            {
                return;
            }
            Vector3 step = middle - g.middle;
            Vector3 right = new Vector3(way.z, 0f, -way.x);
            // Far enough for everybody in the group.
            step += right * (Mathf.Sign(Vector3.Dot(step, right)) * 0.6f);
            g.middle += step;
            for (int i = 0; i < g.members.Count; i++)
            {
                TownAgent a = g.members[i];
                WalkBrain b = a.walk;
                Vector3 p = b.spot + step;
                b.spot = TownWalks.Stands(new Vector2(p.x, p.z), false, out Vector3 good) ? good : middle;
                StepAside(a, b, b.spot, now);
            }
            if (g.members.Count > 0)
            {
                g.members[0].Emote(Emotes.Wave);
            }
        }

        /// <summary>On the way to the side, and then a moment there until the car is past. False: back to what they were doing.</summary>
        private bool MakesWay(TownAgent a, WalkBrain b, float dt)
        {
            a.now.pose = TownPose.Free;
            if (Go(a, b, b.waySpot, HonkPace, dt) && b.state == WalkState.Chat)
            {
                b.wayUntil = 0d;
                return false;
            }
            return true;
        }
    }
}
