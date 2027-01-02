using UnityEngine;

namespace CityGame.Rides
{
    /// <summary>What the calculation asks about the city.</summary>
    public interface IRideWorld
    {
        /// <summary>The first ground under a point.</summary>
        bool Ground(Vector3 from, float length, out float height);

        /// <summary>Nothing solid is where the body would be. Lower than <see cref="RideSpec.stepUp"/> does not count.</summary>
        bool Free(in RideState at, RideSpec spec);

        /// <summary>0..1: how wet the road is.</summary>
        float Wet { get; }
    }

    /// <summary>
    /// Moves a bike or a bus one step. No wheels with springs: two points follow the ground and a box stays out of walls. The same on the server and
    /// on the computer of the driver, so the driver sees their own steering at once.
    /// </summary>
    public static class RideMotion
    {
        /// <summary>Seconds of one step.</summary>
        public const float Step = 1f / 30f;
        private const float Still = 0.05f;
        private const float RiseSpeed = 6f;
        private const float FallSpeed = 9f;
        private const float PitchSpeed = 150f;
        /// <summary>What a wet road takes of the grip, and the share (squared) that is always left for the bend.</summary>
        private const float WetLoss = 0.32f;
        private const float LeastSide = 0.12f;

        /// <summary>Out of something solid one may always creep, at this speed.</summary>
        private const float FreeCreep = 1.3f;

        public static void Move(ref RideState s, RideSpec k, RideCommand c, IRideWorld world)
        {
            const float dt = Step;
            float before = s.speed;
            Speed(ref s, k, c, dt, world.Wet);
            float reach = Mathf.Min(k.maxSteer, Mathf.Atan(k.sideGrip * (k.front - k.rear) / Mathf.Max(1f, s.speed * s.speed)) * Mathf.Rad2Deg);
            float sway = k.wobble > 0f ? Mathf.Sin((s.x + s.z) * 1.7f) * k.wobble * Mathf.Clamp01(Mathf.Abs(s.speed) * 0.5f) : 0f;
            s.steer = Mathf.MoveTowards(s.steer, c.turn * reach + sway, k.steerSpeed * dt);
            float turning = s.speed / (k.front - k.rear) * Mathf.Tan(s.steer * Mathf.Deg2Rad) * Mathf.Rad2Deg;
            turning = Held(turning, s.speed, (s.speed - before) / dt, k, world.Wet);
            if (k.footTurn > 0f && Mathf.Abs(s.speed) < 1.5f)
            {
                turning += c.turn * k.footTurn * (1f - Mathf.Abs(s.speed) / 1.5f) * (s.speed < -0.05f ? -1f : 1f);
            }
            if (s.speed == 0f && turning == 0f)
            {
                Settle(ref s, k, world, dt);
                return;
            }

            // The back wheel follows its own direction, the front swings out: like a real one.
            RideState next = s;
            Vector3 rear = s.Position + s.Forward * k.rear + s.Forward * (s.speed * dt);
            next.yaw = Mathf.Repeat(s.yaw + turning * dt, 360f);
            Vector3 middle = rear - next.Forward * k.rear;
            next.x = middle.x;
            next.z = middle.z;
            if (Fits(ref next, k, world, dt))
            {
                s = next;
                return;
            }
            if (!world.Free(s, k) && Mathf.Abs(s.speed) <= FreeCreep)
            {
                // Somehow inside something (a car stopped on top of it): slowly out in any direction.
                s = next;
                return;
            }
            Slide(ref s, next, k, world, dt);
        }

        /// <summary>For something a computer driver moves: height and slope there, coming from where it stood before.</summary>
        public static void Ground(ref RideState s, in RideState before, RideSpec k, IRideWorld world, float dt)
        {
            s.y = before.y;
            s.pitch = before.pitch;
            Settle(ref s, k, world, dt);
        }

        private static float Grip(RideSpec k, float wet)
        {
            return k.tyres * (1f - WetLoss * wet);
        }

        /// <summary>Degrees per second the tyres can hold: what braking or pulling away takes is not there for the bend, and then it runs wide.</summary>
        private static float Held(float turning, float speed, float along, RideSpec k, float wet)
        {
            if (k.tyres <= 0f || Mathf.Abs(speed) < 1f)
            {
                return turning;
            }
            float grip = Grip(k, wet);
            float side = Mathf.Sqrt(Mathf.Max(grip * grip * LeastSide, grip * grip - along * along));
            float most = side / Mathf.Abs(speed) * Mathf.Rad2Deg;
            return Mathf.Clamp(turning, -most, most);
        }

        private static void Speed(ref RideState s, RideSpec k, RideCommand c, float dt, float wet)
        {
            float braking = k.tyres > 0f ? Mathf.Min(k.braking, Grip(k, wet) * 0.9f) : k.braking;
            float hard = k.tyres > 0f ? Grip(k, wet) * 0.95f : k.braking * 1.25f;
            float weak = k.pullsTo > 0f ? Mathf.Min(1f, k.pullsTo / Mathf.Max(0.1f, Mathf.Abs(s.speed))) : 1f;
            bool forward = c.push > 0f;
            if (c.brake)
            {
                s.speed = Mathf.MoveTowards(s.speed, 0f, hard * dt);
            }
            else if (c.push != 0f && (Mathf.Abs(s.speed) < Still || s.speed > 0f == forward))
            {
                float top = (forward ? k.topSpeed : k.reverseSpeed) * Mathf.Lerp(0.35f, 1f, Mathf.Abs(c.push));
                float part = Mathf.Clamp01(Mathf.Abs(s.speed) / top);
                s.speed += c.push * k.acceleration * weak * (1f - part * part) * dt;
            }
            else
            {
                s.speed = Mathf.MoveTowards(s.speed, 0f, (c.push != 0f ? braking * Mathf.Abs(c.push) : k.roll) * dt);
            }
            if (Mathf.Abs(s.speed) > 0.3f)
            {
                s.speed += Mathf.Sin(s.pitch * Mathf.Deg2Rad) * k.hills * dt;
            }
            s.speed = Mathf.Abs(s.speed) < Still && (c.push == 0f || c.brake) ? 0f : Mathf.Clamp(s.speed, -k.reverseSpeed, k.topSpeed * 1.3f);
        }

        /// <summary>Puts it on the ground there. False when it does not fit or would drop too deep.</summary>
        private static bool Fits(ref RideState at, RideSpec k, IRideWorld world, float dt)
        {
            return Settle(ref at, k, world, dt) && world.Free(at, k);
        }

        /// <summary>Height and slope from the ground under both wheels.</summary>
        private static bool Settle(ref RideState s, RideSpec k, IRideWorld world, float dt)
        {
            Vector3 f = s.Forward;
            float slope = -Mathf.Tan(s.pitch * Mathf.Deg2Rad);
            bool front = Wheel(s, f, k.front, slope, k, world, dt, out float a);
            bool back = Wheel(s, f, k.rear, slope, k, world, dt, out float b);
            float y = (a * -k.rear + b * k.front) / (k.front - k.rear);
            float pitch = -Mathf.Atan2(a - b, k.front - k.rear) * Mathf.Rad2Deg;
            s.y = Mathf.MoveTowards(s.y, y, (y > s.y ? RiseSpeed : FallSpeed) * dt);
            s.pitch = Mathf.MoveTowards(s.pitch, Mathf.Clamp(pitch, -40f, 40f), PitchSpeed * dt);
            return front && back || k.falls;
        }

        private static bool Wheel(in RideState s, Vector3 forward, float along, float slope, RideSpec k, IRideWorld world, float dt, out float height)
        {
            float expected = s.y + slope * along;
            Vector3 from = s.Position + forward * along;
            from.y = expected + k.stepUp;
            if (world.Ground(from, k.stepUp + k.stepDown, out height))
            {
                return true;
            }
            height = k.falls ? expected - FallSpeed * dt : expected;
            return false;
        }

        /// <summary>Along the wall, or stop with a small bump.</summary>
        private static void Slide(ref RideState s, in RideState wanted, RideSpec k, IRideWorld world, float dt)
        {
            float dx = wanted.x - s.x;
            float dz = wanted.z - s.z;
            bool alongX = Mathf.Abs(dx) > Mathf.Abs(dz);
            RideState next = s;
            next.x += alongX ? dx : 0f;
            next.z += alongX ? 0f : dz;
            if (k.footTurn > 0f && Fits(ref next, k, world, dt))
            {
                s = next;
                s.speed *= Mathf.Exp(-4f * dt);
                return;
            }
            if (k.footTurn <= 0f)
            {
                // A long one that only touches something with its side: straight on or back along it, without turning.
                next = s;
                next.x += s.Forward.x * s.speed * dt;
                next.z += s.Forward.z * s.speed * dt;
                if (Fits(ref next, k, world, dt))
                {
                    s = next;
                    s.speed *= Mathf.Exp(-1.2f * dt);
                    return;
                }
            }
            next = s;
            next.yaw = wanted.yaw;
            if (k.footTurn > 0f && world.Free(next, k))
            {
                s.yaw = next.yaw;
            }
            s.speed = Mathf.Abs(s.speed) < 0.6f ? 0f : s.speed * -0.12f;
        }
    }
}
