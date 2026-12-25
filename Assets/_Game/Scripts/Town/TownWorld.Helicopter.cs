using System.Collections.Generic;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// For big chases a helicopter comes and looks from above. It sees over houses, but not through a roof, and it has to leave after a while. Its place is
    /// the point on the ground below it; how high it flies is the same for everybody.
    /// </summary>
    public sealed partial class TownWorld
    {
        /// <summary>Metres above the street.</summary>
        public const float FlyingHeight = 62f;
        private const float FarAway = 640f;
        private const float FliesAt = 40f;
        private const float SeesFromAbove = 105f;
        private const double StaysSeconds = 75d;
        private const double RestsSeconds = 100d;

        private readonly List<TownAgent> leaving = new List<TownAgent>();

        private void Helicopter(TownCase c, double now)
        {
            if (c.helicopter != null || Rules.helicopter <= 0 || now < c.helicopterAgain || !PoliceForce.Helicopter(c.level, c.ran) || HelicoptersOut() > 1)
            {
                return;
            }
            // It comes from so far away that nobody has it on their screen yet.
            float angle = Rand(0f, 360f);
            Vector3 from = c.lastPlace + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * (FarAway + 30f);
            from.y = 0f;
            if (NearestWatcher(from) < FarAway)
            {
                return;
            }
            c.helicopter = Make(TownKind.Helicopter, from, angle + 180f);
            if (c.helicopter != null)
            {
                c.helicopter.busy = true;
                c.helicopterUntil = now + StaysSeconds + FarAway / FliesAt;
                life.TownRadio("Air support is on its way to " + LifeWorld.PlaceName(c.lastPlace) + ".");
                life.Tell(c.client, "A helicopter is coming. It does not see you under a roof.");
            }
        }

        private int HelicoptersOut()
        {
            int n = 0;
            for (int i = 0; i < agents.Count; i++)
            {
                n += agents[i].look.kind == TownKind.Helicopter ? 1 : 0;
            }
            return n;
        }

        private bool SeenFromAbove(TownCase c, Vector3 at)
        {
            TownAgent h = c.helicopter;
            return h != null && !h.gone && !c.disguised && Flat(h.now.at, at) < SeesFromAbove * SeesFromAbove
                && !Blocked(h.now.at + Vector3.up * FlyingHeight, at + Vector3.up * 1.7f);
        }

        /// <summary>Every frame: they fly to whom they follow and circle there; the others fly home.</summary>
        private void Fly(float dt, double now)
        {
            for (int i = 0; i < open.Count; i++)
            {
                TownCase c = open[i];
                TownAgent h = c.helicopter;
                if (h == null)
                {
                    continue;
                }
                if (now > c.helicopterUntil)
                {
                    c.helicopter = null;
                    c.helicopterAgain = now + RestsSeconds;
                    leaving.Add(h);
                    life.Tell(c.client, "The helicopter has to go back.");
                    continue;
                }
                float round = c.searching ? 70f : 28f;
                Vector3 out_ = h.now.at - c.lastPlace;
                float angle = Yaw(out_.sqrMagnitude > 1f ? out_ : Vector3.forward) + 25f;
                FlyTo(h, c.lastPlace + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * round, dt);
            }
            for (int i = leaving.Count - 1; i >= 0; i--)
            {
                TownAgent h = leaving[i];
                if (h.gone || NearestWatcher(h.now.at) > FarAway)
                {
                    Remove(h);
                    leaving.RemoveAt(i);
                    continue;
                }
                FlyTo(h, h.now.at + h.Forward * 200f, dt);
            }
        }

        private static void FlyTo(TownAgent h, Vector3 goal, float dt)
        {
            Vector3 way = goal - h.now.at;
            way.y = 0f;
            float left = way.magnitude;
            float top = Mathf.Min(FliesAt, 9f + left * 0.45f);
            h.now.speed = Mathf.MoveTowards(h.now.speed, top, 9f * dt);
            h.now.yaw = Mathf.MoveTowardsAngle(h.now.yaw, Yaw(way), Mathf.Lerp(75f, 30f, h.now.speed / FliesAt) * dt);
            h.now.at += h.Forward * (h.now.speed * dt);
            h.now.at.y = 0f;
            h.now.extra = TownLamps.Blue;
        }

        private void SendHome(TownCase c)
        {
            if (c.dog != null && !c.dog.gone)
            {
                DogHome(c);
            }
            if (c.helicopter != null)
            {
                leaving.Add(c.helicopter);
                c.helicopter = null;
            }
        }
    }
}
