using System;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>Where a boat is and how it moves. Height, rolling and pitching are not in here: every computer reads them from the waves.</summary>
    public struct BoatPose : INetworkSerializable, IEquatable<BoatPose>
    {
        public float x;
        public float z;
        public float yaw;
        public float speed;
        public float turning;

        /// <summary>Metres per second to the right: a boat slides outwards in a turn, there is no road to hold it.</summary>
        public float slip;

        public Vector3 Forward => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref x);
            serializer.SerializeValue(ref z);
            serializer.SerializeValue(ref yaw);
            serializer.SerializeValue(ref speed);
            serializer.SerializeValue(ref turning);
            serializer.SerializeValue(ref slip);
        }

        public bool Equals(BoatPose other)
        {
            return x == other.x && z == other.z && yaw == other.yaw && speed == other.speed && turning == other.turning && slip == other.slip;
        }
    }

    /// <summary>What the one at the helm does, for everybody who sees or hears the boat. In steps, so it is only sent when it really changes.</summary>
    public struct BoatHelm : INetworkSerializable, IEquatable<BoatHelm>
    {
        private const float Step = 10f;
        public sbyte push;
        public sbyte turn;

        /// <summary>Percent of a full tank.</summary>
        public byte fuel;

        public float Push => push / Step;
        public float Turn => turn / Step;

        public static BoatHelm Of(float push, float turn, float fuel)
        {
            return new BoatHelm { push = (sbyte)Mathf.RoundToInt(push * Step), turn = (sbyte)Mathf.RoundToInt(turn * Step), fuel = (byte)Mathf.CeilToInt(Mathf.Clamp01(fuel) * 100f) };
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref push);
            serializer.SerializeValue(ref turn);
            serializer.SerializeValue(ref fuel);
        }

        public bool Equals(BoatHelm other)
        {
            return push == other.push && turn == other.turn && fuel == other.fuel;
        }
    }

    /// <summary>Light boat physics, only on the server: push, water drag, a rudder that needs speed, and bumping into quays, bridges and shallow ground.</summary>
    public static class BoatMotion
    {
        /// <summary>Without fuel people paddle: nobody is stuck at sea.</summary>
        public const float PaddlePower = 0.12f;
        private const float ReversePart = 0.35f;
        private const float StillSpeed = 0.03f;

        /// <summary>Somebody on board pushes off from a quay or a post, metres per second.</summary>
        private const float PushOff = 0.45f;
        private const float PushOffLooks = 0.35f;

        /// <param name="free">True when the boat fits at a place.</param>
        /// <returns>The litres that were used.</returns>
        public static float Step(ref BoatPose s, BoatSpec spec, float throttle, float steer, bool hasFuel, float dt, Func<BoatPose, bool> free)
        {
            throttle = Mathf.Clamp(throttle, -ReversePart, 1f);
            steer = Mathf.Clamp(steer, -1f, 1f);
            float power = spec.UsesFuel && !hasFuel ? PaddlePower : 1f;
            float drag = spec.acceleration / spec.topSpeed;
            if (spec.climbs > 0f)
            {
                // A fast hull first pushes a hill of water in front of it, and then climbs over it.
                float over = (Mathf.Abs(s.speed) - spec.climbs) / (spec.climbs * 0.35f);
                drag *= 1f + 0.55f * Mathf.Exp(-over * over);
            }
            s.speed += (throttle * power * spec.acceleration - s.speed * drag) * dt;
            if (throttle == 0f)
            {
                // The water stops a boat that nobody pushes.
                s.speed = Mathf.MoveTowards(s.speed, 0f, 0.25f * dt);
            }
            s.speed = Mathf.Abs(s.speed) < StillSpeed && throttle == 0f ? 0f : Mathf.Clamp(s.speed, -spec.topSpeed, spec.topSpeed);
            float rudder = Mathf.Clamp(s.speed / (spec.topSpeed * 0.3f), -1f, 1f);
            // A little thrust to the side, to turn away from a quay.
            rudder = Mathf.Abs(rudder) < 0.3f && throttle != 0f ? 0.3f * Mathf.Sign(throttle) : rudder;
            // With oars one turns on the spot: one side forward, the other side back.
            rudder = !spec.UsesFuel && throttle == 0f && Mathf.Abs(rudder) < 0.6f ? 0.6f : rudder;
            s.turning = Mathf.MoveTowards(s.turning, steer * rudder * spec.turn, spec.turn * 1.5f * dt);

            bool stuck = !free(s);
            BoatPose turned = s;
            turned.yaw = Mathf.Repeat(s.yaw + s.turning * dt, 360f);
            if (stuck || free(turned))
            {
                s.yaw = turned.yaw;
            }
            else
            {
                s.turning = 0f;
                if (steer != 0f || throttle != 0f)
                {
                    Off(ref s, steer, dt, free);
                }
            }
            float round = s.turning * Mathf.Deg2Rad;
            s.slip = (s.slip - round * s.speed * dt) * Mathf.Exp(-spec.keel * dt);
            s.slip = Mathf.Abs(s.slip) < StillSpeed && s.turning == 0f ? 0f : s.slip;
            s.speed = Mathf.MoveTowards(s.speed, 0f, Mathf.Abs(round * s.slip) * dt);
            if ((s.speed != 0f || s.slip != 0f) && !Move(ref s, dt, stuck, free) && throttle != 0f)
            {
                Off(ref s, steer, dt, free);
            }
            return spec.UsesFuel && hasFuel ? Mathf.Abs(throttle) * spec.litresPerMinute / 60f * dt : 0f;
        }

        /// <summary>Sideways away from what is in the way, to the side with room; with room on both sides, to where one steers.</summary>
        private static void Off(ref BoatPose s, float steer, float dt, Func<BoatPose, bool> free)
        {
            Vector3 right = new Vector3(s.Forward.z, 0f, -s.Forward.x);
            float first = steer < 0f ? -1f : 1f;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? first : -first;
                BoatPose look = s;
                look.x += right.x * side * PushOffLooks;
                look.z += right.z * side * PushOffLooks;
                if (free(look))
                {
                    s.x += right.x * side * PushOff * dt;
                    s.z += right.z * side * PushOff * dt;
                    return;
                }
            }
        }

        /// <returns>False when something stopped it.</returns>
        private static bool Move(ref BoatPose s, float dt, bool stuck, Func<BoatPose, bool> free)
        {
            Vector3 ahead = s.Forward;
            Vector3 step = (ahead * s.speed + new Vector3(ahead.z, 0f, -ahead.x) * s.slip) * dt;
            BoatPose next = s;
            next.x += step.x;
            next.z += step.z;
            // Somehow inside something: slowly out in any direction.
            if (free(next) || stuck && Mathf.Abs(s.speed) < 1f)
            {
                s = next;
                return true;
            }
            // Along the wall.
            s.slip = 0f;
            next = s;
            next.x += step.x;
            if (Mathf.Abs(step.x) > Mathf.Abs(step.z) && free(next))
            {
                s.x = next.x;
                s.speed *= Mathf.Exp(-3f * dt);
                return true;
            }
            next = s;
            next.z += step.z;
            if (Mathf.Abs(step.z) >= Mathf.Abs(step.x) && free(next))
            {
                s.z = next.z;
                s.speed *= Mathf.Exp(-3f * dt);
                return true;
            }
            s.speed *= -0.15f;
            return false;
        }
    }
}
