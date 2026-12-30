using UnityEngine;

namespace CityGame.Town
{
    public enum TownKind : byte
    {
        Person = 0,
        Officer = 1,
        Medic = 2,
        Car = 3,
        PoliceCar = 4,
        Ambulance = 5,
        Bike = 6,
        /// <summary>A police dog, with somebody who follows it.</summary>
        Dog = 7,
        Helicopter = 8,
        /// <summary>A strip of nails across a lane.</summary>
        Spikes = 9
    }

    /// <summary>What a figure does with its body. Four bits on the wire.</summary>
    public enum TownPose : byte
    {
        Free = 0,
        Sit = 1,
        Down = 2,
        /// <summary>In a group, saying something (murmur).</summary>
        Talk = 3,
        /// <summary>In a group, listening.</summary>
        Listen = 4,
        Phone = 5,
        HandsUp = 6,
        Aim = 7,
        Kneel = 8,
        /// <summary>Straight on the back, in a hospital bed.</summary>
        Bed = 9,
        /// <summary>A truck with a trailer: how far that is turned comes along (see <see cref="TownMove.bend"/>).</summary>
        Tows = 10
    }

    /// <summary>Lamps and sounds of a vehicle: these bits take the place of the emote.</summary>
    public static class TownLamps
    {
        public const byte Left = 1;
        public const byte Right = 2;
        public const byte Brake = 4;
        public const byte Blue = 8;
        public const byte Siren = 16;
        public const byte Horn = 32;
        public const byte Hazard = 64;
    }

    /// <summary>What everybody near has to know about one person or vehicle of the town.</summary>
    public struct TownLook
    {
        public ushort id;
        public TownKind kind;

        /// <summary>For the face and body of a person, or of who is on a bike.</summary>
        public byte seed;

        /// <summary>Clothes of a person; model of a car; kind of a bike.</summary>
        public byte variant;
        public byte paint;

        /// <summary>A truck: the model of the trailer behind it plus one, or 0 without.</summary>
        public byte trailer;

        public bool IsPerson => kind <= TownKind.Medic;
        public bool IsCar => kind == TownKind.Car || kind == TownKind.PoliceCar || kind == TownKind.Ambulance;
    }

    /// <summary>Where it is now and what it does.</summary>
    public struct TownMove
    {
        public Vector3 at;
        public float yaw;
        public float speed;
        public TownPose pose;

        /// <summary>Only with <see cref="TownPose.Tows"/>: degrees the trailer is turned against the truck.</summary>
        public float bend;

        /// <summary>People: the emote in the low three bits and a counter above. Vehicles: <see cref="TownLamps"/>.</summary>
        public byte extra;

        public byte Emote => (byte)(extra & 7);
        public byte EmoteSerial => (byte)(extra >> 3);
    }

    /// <summary>Server: somebody or something the computer plays. What it thinks is in the brain of its kind.</summary>
    public sealed class TownAgent
    {
        public TownLook look;
        public TownMove now;
        public bool gone;

        /// <summary>Punches they got from players before they fell.</summary>
        public int punches;

        /// <summary>Somebody took their gun.</summary>
        public bool robbed;

        /// <summary>An officer: when they can shoot again.</summary>
        public double shootAt;

        /// <summary>The seat in the tables of who knows whom (see TownSender).</summary>
        public int slot;
        public WalkBrain walk;
        public DriveBrain drive;
        public ChaseBrain chase;

        /// <summary>It may be taken away or is needed for something: a victim, an officer in a chase, an ambulance.</summary>
        public bool busy;
        public double bornAt;

        /// <summary>The police car an officer or a dog belongs to, and whether they run back to it now.</summary>
        public TownAgent home;
        public bool boards;
        public double boardsSince;

        public Vector3 Forward => Quaternion.Euler(0f, now.yaw, 0f) * Vector3.forward;

        public void Emote(byte emote)
        {
            now.extra = (byte)((((now.extra >> 3) + 1) & 31) << 3 | emote & 7);
        }
    }
}
