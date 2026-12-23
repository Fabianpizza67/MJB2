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

        public Vector3 Forward => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref x);
            serializer.SerializeValue(ref z);
            serializer.SerializeValue(ref yaw);
            serializer.SerializeValue(ref speed);
            serializer.SerializeValue(ref turning);
        }

        public bool Equals(BoatPose other)
        {
            return x == other.x && z == other.z && yaw == other.yaw && speed == other.speed && turning == other.turning;
        }
    }

    /// <summary>Light boat physics, only on the server: push, water drag, a rudder that needs speed, and bumping into quays, bridges and shallow ground.</summary>
    public static class BoatMotion
    {
        /// <summary>Without fuel people paddle: nobody is stuck at sea.</summary>
        public const float PaddlePower = 0.12f;
        private const float ReversePart = 0.35f;
        private const float StillSpeed = 0.03f;

        /// <param name="free">True when the boat fits at a place.</param>
        /// <returns>The litres that were used.</returns>
        public static float Step(ref BoatPose s, BoatSpec spec, float throttle, float steer, bool hasFuel, float dt, Func<BoatPose, bool> free)
        {
            throttle = Mathf.Clamp(throttle, -ReversePart, 1f);
            steer = Mathf.Clamp(steer, -1f, 1f);
            float power = spec.UsesFuel && !hasFuel ? PaddlePower : 1f;
            float drag = spec.acceleration / spec.topSpeed;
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
            }
            if (s.speed != 0f)
            {
                Move(ref s, dt, stuck, free);
            }
            return spec.UsesFuel && hasFuel ? Mathf.Abs(throttle) * spec.litresPerMinute / 60f * dt : 0f;
        }

        private static void Move(ref BoatPose s, float dt, bool stuck, Func<BoatPose, bool> free)
        {
            Vector3 step = s.Forward * (s.speed * dt);
            BoatPose next = s;
            next.x += step.x;
            next.z += step.z;
            // Somehow inside something: slowly out in any direction.
            if (free(next) || stuck && Mathf.Abs(s.speed) < 1f)
            {
                s = next;
                return;
            }
            // Along the wall.
            next = s;
            next.x += step.x;
            if (Mathf.Abs(step.x) > Mathf.Abs(step.z) && free(next))
            {
                s.x = next.x;
                s.speed *= Mathf.Exp(-3f * dt);
                return;
            }
            next = s;
            next.z += step.z;
            if (Mathf.Abs(step.z) >= Mathf.Abs(step.x) && free(next))
            {
                s.z = next.z;
                s.speed *= Mathf.Exp(-3f * dt);
                return;
            }
            s.speed *= -0.15f;
        }
    }
}
