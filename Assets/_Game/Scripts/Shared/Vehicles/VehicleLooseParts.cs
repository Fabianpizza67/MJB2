using System;

namespace CityGame.Vehicles
{
    /// <summary>The parts that can come off a car, one bit each in <see cref="SavedVehicle.missingParts"/> (stored, so never renumber).</summary>
    public static class VehicleLooseParts
    {
        public const int FrontBumper = 0;
        public const int RearBumper = 1;
        public const int Hood = 2;
        public const int Boot = 3;
        public const int DoorFrontLeft = 4;
        public const int DoorFrontRight = 5;
        public const int DoorRearLeft = 6;
        public const int DoorRearRight = 7;
        public const int MirrorLeft = 8;
        public const int MirrorRight = 9;
        public const int Count = 10;

        /// <summary>The names in vehicles.config.json and on the console.</summary>
        public static readonly string[] Ids =
        {
            "front_bumper", "rear_bumper", "hood", "boot", "door_front_left", "door_front_right", "door_rear_left", "door_rear_right",
            "mirror_left", "mirror_right"
        };

        /// <summary>What players read.</summary>
        public static readonly string[] Names =
        {
            "front bumper", "rear bumper", "hood", "boot", "front left door", "front right door", "rear left door", "rear right door",
            "left mirror", "right mirror"
        };

        /// <summary>The damage group (see <see cref="VehicleParts"/>) whose health decides whether the part comes off.</summary>
        public static int ZoneOf(int part)
        {
            switch (part)
            {
                case FrontBumper:
                case Hood: return VehicleParts.Front;
                case RearBumper:
                case Boot: return VehicleParts.Rear;
                case DoorFrontLeft:
                case DoorRearLeft:
                case MirrorLeft: return VehicleParts.Left;
                default: return VehicleParts.Right;
            }
        }

        /// <summary>The parts a car with this many seats has: no rear doors on a two-seater.</summary>
        public static ushort Existing(int seats)
        {
            int all = (1 << Count) - 1;
            return (ushort)(seats > 2 ? all : all & ~(1 << DoorRearLeft | 1 << DoorRearRight));
        }

        /// <summary>Only parts this car has; a front door takes its mirror along.</summary>
        public static ushort WithAttached(ushort missing, int seats)
        {
            int all = missing & Existing(seats);
            if (Has((ushort)all, DoorFrontLeft))
            {
                all |= 1 << MirrorLeft;
            }
            if (Has((ushort)all, DoorFrontRight))
            {
                all |= 1 << MirrorRight;
            }
            return (ushort)all;
        }

        public static bool Has(ushort parts, int part)
        {
            return (parts & (1 << part)) != 0;
        }

        /// <summary>The part with this id, or -1. "front bumper" and "Front-Bumper" are fine too.</summary>
        public static int Find(string id)
        {
            string wanted = (id ?? string.Empty).Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_');
            return Array.IndexOf(Ids, wanted);
        }

        /// <summary>Bits the game does not know (a newer database) are dropped.</summary>
        public static ushort Clean(long stored)
        {
            return (ushort)(stored & ((1 << Count) - 1));
        }
    }
}
