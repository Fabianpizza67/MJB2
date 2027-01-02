using System;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Rides
{
    /// <summary>Where a bike or a bus is and how it moves: all that the calculation needs to go on from here.</summary>
    public struct RideState : INetworkSerializable, IEquatable<RideState>
    {
        public float x;
        public float y;
        public float z;
        public float yaw;

        /// <summary>Degrees the nose points down, like the x of a rotation in Unity.</summary>
        public float pitch;
        public float speed;

        /// <summary>Degrees the front wheel is turned, right is positive.</summary>
        public float steer;

        /// <summary>The last command of the driver that is in this, so their computer can compare.</summary>
        public int handled;

        public Vector3 Position => new Vector3(x, y, z);
        public Quaternion Rotation => Quaternion.Euler(pitch, yaw, 0f);
        public Vector3 Forward => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        public static RideState At(Vector3 position, float yaw)
        {
            return new RideState { x = position.x, y = position.y, z = position.z, yaw = Mathf.Repeat(yaw, 360f) };
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref x);
            serializer.SerializeValue(ref y);
            serializer.SerializeValue(ref z);
            serializer.SerializeValue(ref yaw);
            serializer.SerializeValue(ref pitch);
            serializer.SerializeValue(ref speed);
            serializer.SerializeValue(ref steer);
            serializer.SerializeValue(ref handled);
        }

        public bool Equals(RideState o)
        {
            return x == o.x && y == o.y && z == o.z && yaw == o.yaw && pitch == o.pitch && speed == o.speed && steer == o.steer && handled == o.handled;
        }
    }

    /// <summary>What the driver does during one step.</summary>
    public struct RideCommand
    {
        /// <summary>-1 (backwards) to 1.</summary>
        public float push;
        public float turn;
        public bool brake;

        /// <summary>In two bytes, so both sides calculate with exactly the same numbers.</summary>
        public ushort Pack()
        {
            int p = Mathf.RoundToInt(Mathf.Clamp(push, -1f, 1f) * 63f) + 64;
            int t = Mathf.RoundToInt(Mathf.Clamp(turn, -1f, 1f) * 63f) + 64;
            return (ushort)(p | t << 7 | (brake ? 1 << 14 : 0));
        }

        public static RideCommand Unpack(ushort packed)
        {
            return new RideCommand
            {
                push = Mathf.Clamp(((packed & 127) - 64) / 63f, -1f, 1f), turn = Mathf.Clamp(((packed >> 7 & 127) - 64) / 63f, -1f, 1f), brake = (packed & 1 << 14) != 0
            };
        }
    }

    /// <summary>How a kind of bike or bus drives. Lengths in metres, z along it from its middle on the ground.</summary>
    public sealed class RideSpec
    {
        public float topSpeed;
        public float reverseSpeed;
        public float acceleration;
        public float braking;

        /// <summary>How fast it slows down when nobody pushes.</summary>
        public float roll;

        /// <summary>Pull on a slope: 9.8 is all of it.</summary>
        public float hills;

        /// <summary>Where the wheels touch the ground.</summary>
        public float front;
        public float rear;

        /// <summary>Degrees, and degrees per second.</summary>
        public float maxSteer;
        public float steerSpeed;

        /// <summary>The sharpest turn at speed, in m/s2 to the side.</summary>
        public float sideGrip;

        /// <summary>What the tyres hold in every direction together, in m/s2 on a dry road. 0: it never slides (a bike).</summary>
        public float tyres;

        /// <summary>The engine gives all of <see cref="acceleration"/> up to this speed, and less above it. 0: always.</summary>
        public float pullsTo;

        /// <summary>Degrees per second it can be turned by hand while (almost) standing still.</summary>
        public float footTurn;

        /// <summary>The solid body: from the ground up to its height, z from back to nose.</summary>
        public float width;
        public float height;
        public float back;
        public float nose;

        /// <summary>The highest kerb it goes up, and the deepest it goes down. A drop deeper than this is a wall when it cannot fall.</summary>
        public float stepUp;

        /// <summary>The solid body starts this high above the ground, or just above the kerb it can climb: a long nose passes over the foot of a ramp.</summary>
        public float clearance;
        public float stepDown;
        public bool falls;

        /// <summary>How much it sways, in degrees of the front wheel.</summary>
        public float wobble;
    }
}
